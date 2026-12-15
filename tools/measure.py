"""Calculate E1/E2 metrics from anonymized measurements. Never reads audio or saves."""
import argparse
import csv
import sys
from collections import Counter, defaultdict
from decimal import Decimal, InvalidOperation
from pathlib import Path

CLIENTS = tuple("ABCD")
COLUMNS = {
    "frames": ("client", "mode", "run", "frame_ms"),
    "latency": ("direction", "trial", "rtt_ms", "mic_ms", "playback_ms", "miss_reason"),
}


def measurements(stream, metric):
    rows = csv.DictReader(stream, strict=True)
    if tuple(rows.fieldnames or ()) != COLUMNS[metric]:
        raise ValueError("unexpected column names or order")
    for row in rows:
        if None in row or None in row.values():
            raise ValueError("wrong number of columns")
        yield row


def number(value):
    try:
        result = Decimal(value)
    except (TypeError, InvalidOperation):
        raise ValueError("missing or invalid number") from None
    if not result.is_finite() or result < 0 or result > 10**15:
        raise ValueError("measurement outside supported range")
    return result


def p95(samples):
    if not samples:
        raise ValueError("no samples")
    return sorted(samples)[(95 * len(samples) + 99) // 100 - 1]


def frames(rows):
    """Pool three runs per condition, never pool different computers."""
    groups = defaultdict(list)
    for row in rows:
        client, mode, run = row["client"], row["mode"], row["run"]
        if client not in CLIENTS or mode not in ("vanilla", "voice") or run not in ("1", "2", "3"):
            raise ValueError("expected A-D, vanilla/voice, run 1-3")
        frame = number(row["frame_ms"])
        if not frame:
            raise ValueError("frame duration must be positive")
        groups[client, mode, run].append(frame)

    results = []
    for client in CLIENTS:
        stats = []
        complete = True
        for mode in ("vanilla", "voice"):
            runs = [groups[client, mode, str(i)] for i in range(1, 4)]
            if any(sum(run) < 60000 for run in runs):
                complete = False
                results.append((False, f"{client} {mode} needs three runs of at least 60 s each"))
                continue
            stats.append(p95([t for run in runs for t in run]))
        if complete:
            base, voice = stats
            delta = (voice - base) * 100 / base
            results.append((delta <= 5, f"{client} vanilla_p95_ms={base} voice_p95_ms={voice} delta={delta:.3f}%"))
    return results


def latency(rows):
    """One pair per CSV. Mic and playback onset must share a clock."""
    groups = defaultdict(list)
    misses = Counter()
    rtts = defaultdict(list)
    seen = set()
    for row in rows:
        direction, trial = row["direction"], row["trial"]
        if direction not in ("AB", "BA") or not trial or not trial.isdecimal():
            raise ValueError("expected direction AB/BA and a numeric trial")
        key = direction, int(trial)
        if key in seen:
            raise ValueError("duplicate trial in the same direction")
        seen.add(key)
        rtts[direction].append(number(row["rtt_ms"]))
        mic = number(row["mic_ms"])
        if not row["playback_ms"]:
            if not row["miss_reason"] or not row["miss_reason"].strip():
                raise ValueError("missing playback onset requires a reason")
            misses[direction] += 1
            continue
        if row["miss_reason"] is None or row["miss_reason"].strip():
            raise ValueError("detected playback must have an empty miss_reason field")
        delay = number(row["playback_ms"]) - mic
        if delay < 0:
            raise ValueError("playback precedes microphone input")
        groups[direction].append(delay)

    results = []
    for direction in ("AB", "BA"):
        samples = groups[direction]
        peak = max(rtts[direction], default=None)
        metric = p95(samples) if samples else None
        # Review every miss, even if enough successful samples met the delay target.
        ok = len(samples) >= 100 and not misses[direction] and peak < 50 and metric <= 250
        results.append((ok, f"{direction} detected={len(samples)} missed={misses[direction]} "
                            f"max_rtt_ms={peak} detected_p95_ms={metric}"))
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("metric", choices=["frames", "latency"])
    parser.add_argument("file", type=Path)
    args = parser.parse_args()
    try:
        with args.file.open(encoding="utf-8-sig", newline="") as stream:
            rows = measurements(stream, args.metric)
            results = (frames if args.metric == "frames" else latency)(rows)
    except (OSError, UnicodeError, csv.Error, KeyError, ValueError, InvalidOperation):
        sys.exit("Invalid data. Check CSV fields, units and trial IDs against docs/testing/checklist.md.")
    for ok, text in results:
        print("WITHIN_TARGET" if ok else "CHECK_REQUIRED", text)
    return 0 if all(ok for ok, _ in results) else 1


if __name__ == "__main__":
    sys.exit(main())
