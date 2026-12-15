"""Run from the project root with python -m unittest discover -s tests."""
import unittest

from tools.check_log import summary


class LogTests(unittest.TestCase):
    def test_profile_redaction(self):
        for part, mode in [("modded/", "modded"), ("", "vanilla")]:
            with self.subTest(mode=mode):
                line = f"[INFO] Profile-scoped data path initialized: user://steam/12345678901234567/{part}profile1\n"
                ok, data = summary([line], "profile")
                self.assertTrue(ok)
                self.assertEqual(data["profile"], mode)
                self.assertNotIn("12345678901234567", str(data))

    def test_unknown_path_is_not_vanilla(self):
        for lines in ([], ["[INFO] Profile-scoped data path initialized: unknown"]):
            ok, data = summary(lines, "profile")
            self.assertFalse(ok)
            self.assertEqual(data["profile"], "unknown")

    def test_profile_selection(self):
        lines = ["[INFO] Profile-scoped data path initialized: user://steam/01/modded/profile1",
                 "[INFO] Profile-scoped data path initialized: user://steam/01/modded/profile2"]
        ok, data = summary(lines, "profile")
        self.assertTrue(ok)
        self.assertEqual(data["profile"], "modded")
        self.assertFalse(data["spire2voice"])

    def test_probe_needs_peer_and_no_recording(self):
        boot = "[Spire2Voice] loading 0.1.1"
        probe = "[Spire2Voice] probe members=3 peers=1 received=4 sendErrors=0 mediaSent=0 captured=0"
        self.assertTrue(summary([boot, probe], "probe")[0])
        for bad in ["peers=1", "received=4", "mediaSent=0", "sendErrors=0", "captured=0"]:
            self.assertFalse(summary([boot, probe.replace(bad, "")], "probe")[0])

    def test_failed_media_is_not_a_pass(self):
        records = ["[Spire2Voice] loading 0.1.1",
                   "[Spire2Voice] Steam self test sent=30 errors=250 expired=1 unknown=0 invalid=0 "
                   "received=29 gaps=0 duplicates=0 synthetic=0 decoded=0 peak=0"]
        self.assertFalse(summary(records, "self")[0])
