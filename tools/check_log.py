"""Check a single run without printing any raw game log lines or identifiers."""
import argparse
import os
from pathlib import Path
import re
import sys


def counters(line):
    return {key: int(value) for key, value in re.findall(r"\b([A-Za-z]+)=(\d+)\b(?!\.)", line)}


def summary(lines, mode):
    records = []
    args = None
    warnings = 0
    profile = "unknown"
    nomods = False
    for line in lines:
        if line.startswith("User Command Line Args:"):
            args = line.partition(":")[2].strip().split()
        if line.startswith("[INFO] 'nomods' passed as executable argument, skipping mod initialization"):
            nomods = True
        if line.startswith("[INFO] Profile-scoped data path initialized:"):
            # Keep only the category. Never forward a profile path or Steam ID.
            match = re.search(r"/(modded/)?profile[0-9]+/?$", line.strip().replace("\\", "/"))
            profile = ("modded" if match[1] else "vanilla") if match else "unknown"
        if "ERROR: Invalid Task ID" in line:
            warnings += 1
        if line.startswith("[Spire2Voice] "):
            records.append(line.removeprefix("[Spire2Voice] ").strip())
    result = {"engine_task_errors": warnings}
    if mode == "profile":
        result.update(profile=profile, nomods=nomods, spire2voice=any(r.startswith("loading ") for r in records))
        return profile != "unknown", result
    if sum(r.startswith("loading ") for r in records) != 1:
        return False, result
    if any("failed:" in r or "voice disabled:" in r for r in records):
        return False, result
    if mode == "normal":
        ok = (args is not None and not any(a.startswith("--spire2voice-") for a in args)
              and "lobby observer ready probe=False" in records
              and not any(r.startswith(("test ", "local check ", "Steam self test ")) for r in records))
        return ok, result
    if mode == "self":
        tests = [r for r in records if r.startswith("Steam self test ")]
        if not tests:
            return False, result
        data = counters(tests[-1])
        keys = ("sent", "received", "errors", "unknown", "invalid", "expired",
                "gaps", "duplicates", "synthetic", "decoded", "peak")
        result.update({k: data.get(k, -1) for k in keys})
        ok = (all(k in data for k in keys) and data["sent"] == 30 and data["received"] > 0
              and data["received"] + data["expired"] == data["sent"]
              and data["synthetic"] == data["decoded"] == 250 and data["peak"] > 0
              and not any(data[k] for k in ("errors", "unknown", "invalid", "gaps", "duplicates")))
        return ok, result
    probes = [counters(r) for r in records if r.startswith("probe ")]
    result["samples"] = len(probes)
    result["max_members"] = max((p.get("members", 0) for p in probes), default=0)
    result["max_peers"] = max((p.get("peers", 0) for p in probes), default=0)
    result["max_received"] = max((p.get("received", 0) for p in probes), default=0)
    ok = (any(p.get("members", 0) >= 2 and p.get("peers", 0) >= 1 and p.get("received", 0) > 0
              for p in probes)
          and all(p.get("captured") == p.get("mediaSent") == p.get("sendErrors") == 0 for p in probes))
    return ok, result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["normal", "self", "probe", "profile"])
    parser.add_argument("path", type=Path, nargs="?",
                        default=Path(os.getenv("APPDATA", ".")) / "SlayTheSpire2/logs/godot.log")
    args = parser.parse_args()
    try:
        with args.path.open(encoding="utf-8-sig", errors="replace") as stream:
            ok, data = summary(stream, args.mode)
    except OSError:
        sys.exit("Cannot read the game log. Provide its path as the second argument.")
    print(args.mode, "PASS" if ok else "INCOMPLETE", *(f"{k}={v}" for k, v in data.items()))
    sys.exit(0 if ok else 1)
