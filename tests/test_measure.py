from io import StringIO
import unittest

from tools.measure import frames, latency, measurements, p95


def frame_rows():
    for client in "ABCD":
        for mode in ("vanilla", "voice"):
            for run in "123":
                for _ in range(600):
                    yield dict(client=client, mode=mode, run=run,
                               frame_ms="100" if mode == "vanilla" else "105")


def tone_rows():
    for direction in ("AB", "BA"):
        for i in range(100):
            yield dict(direction=direction, trial=str(i), rtt_ms="49.99", mic_ms="200.1",
                       playback_ms="450.1", miss_reason="")


class Metrics(unittest.TestCase):
    def test_csv_width_and_header(self):
        header = "client,mode,run,frame_ms\n"
        row = "A,voice,1,16.6"
        self.assertEqual(list(measurements(StringIO(header + row), "frames"))[0]["frame_ms"], "16.6")
        for data in ("", "client,mode,run,run\n", header + row + ",extra", header + "A,voice,1"):
            with self.assertRaises(ValueError):
                list(measurements(StringIO(data), "frames"))

    def test_invalid_frame_time(self):
        for value in ("0", "-1", "NaN", "Infinity", "", "abc"):
            row = dict(client="A", mode="vanilla", run="1", frame_ms=value)
            with self.assertRaises(ValueError):
                frames([row])

    def test_nearest_rank(self):
        self.assertEqual(p95(range(1, 21)), 19)
        self.assertEqual(p95(range(1, 22)), 20)

    def test_boundary_and_individual_client(self):
        rows = list(frame_rows())
        self.assertEqual([ok for ok, _ in frames(rows)], [True]*4)
        for row in rows[-100:]:
            row["frame_ms"] = "105.001"
        self.assertEqual([ok for ok, _ in frames(rows)], [True, True, True, False])

    def test_short_run_and_missing_client(self):
        rows = list(frame_rows())[1:]
        self.assertFalse(frames(rows)[0][0])
        self.assertFalse(all(ok for ok, _ in frames(row for row in rows if row['client'] != 'B')))

    def test_delays_and_network_boundary(self):
        rows = list(tone_rows())
        self.assertEqual([ok for ok, _ in latency(rows)], [True, True])
        rows[0]["rtt_ms"] = "50"
        self.assertEqual([ok for ok, _ in latency(rows)], [False, True])
        for row in rows[-6:]:
            row["playback_ms"] = "450.11"
        self.assertEqual([ok for ok, _ in latency(rows)], [False, False])

    def test_unmeasured_calls_are_counted(self):
        rows = list(tone_rows())
        rows[0]["playback_ms"] = ""
        with self.assertRaises(ValueError):
            latency(rows)
        rows[0]["miss_reason"] = "not detected"
        result = latency(rows)[0]
        self.assertFalse(result[0])
        self.assertIn("missed=1", result[1])
        rows.append(dict(rows[1], trial="100"))
        self.assertEqual([ok for ok, _ in latency(rows)], [False, True])

    def test_duplicate_or_impossible_sample(self):
        rows = list(tone_rows())
        with self.assertRaises(ValueError):
            latency(rows + [rows[0]])
        for value in ("NaN", "Infinity", "199", "-1"):
            rows[0]["playback_ms"] = value
            with self.assertRaises(ValueError):
                latency(rows)
