import json
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from zipfile import ZipFile, ZipInfo

from tools import package, release


class ArchiveTests(unittest.TestCase):
    def test_tag(self):
        tag = "v" + package.version() + "-test.3"
        self.assertEqual(package.filename(tag), "Spire2Voice-" + tag[1:] + ".zip")
        for value in ["v999.0.0-test.1", tag + "/x", tag[:-1] + "0", "v" + package.version()]:
            with self.assertRaises(ValueError):
                package.filename(value)

    def test_allowlist(self):
        with TemporaryDirectory() as tmp, patch.object(package, "CODEC_SHA", sha256(b"codec").hexdigest()):
            file = Path(tmp) / "example.zip"
            entries = {k: v.read_bytes() for k, v in package.FIXED.items()}
            entries.update({package.MOD: b"sample", package.CODEC: b"codec"})

            def write(changes):
                with ZipFile(file, "w") as archive:
                    for name, data in (entries | changes).items():
                        info = ZipInfo(name)
                        info.external_attr = 0o100644 << 16
                        archive.writestr(info, data)

            write({})
            self.assertEqual(package.verify(file), b"sample")
            for changes in [{"sts2.dll": b""}, {"../x": b""}, {package.CODEC: b"other"},
                            {"BEFORE_INSTALL.txt": b""}, {"Spire2Voice/LICENSE": b""}]:
                write(changes)
                with self.assertRaises(ValueError):
                    package.verify(file)

    def test_draft_only_and_exact_assets(self):
        tag = "v" + package.version() + "-test.1"
        notes = package.ROOT / "BEFORE_INSTALL.txt"
        asset = dict(id=3, name=package.filename(tag), state="uploaded", size=128)
        assets = [asset, dict(asset, id=4, name=asset["name"] + ".sha256")]
        draft = dict(id=1, tag_name=tag, target_commitish="abc", draft=True, prerelease=True,
                     body=notes.read_text(encoding="utf-8"), assets=assets)

        def check(**changes):
            with patch.object(release, "api", return_value=json.dumps([draft | changes])):
                return release.draft(tag, "abc", notes)

        self.assertEqual(check()[0], 1)
        for change in [dict(draft=False), dict(prerelease=False), dict(target_commitish="other"),
                       dict(assets=assets[:1]), dict(assets=assets + [asset]), dict(body="")]:
            with self.assertRaises(SystemExit):
                check(**change)

    def test_digest_required_before_publish(self):
        tag = "v" + package.version() + "-test.1"
        name = package.filename(tag)
        with patch.dict("os.environ", GITHUB_REF="refs/heads/main", GITHUB_SHA="abc"), \
                patch.object(release, "draft", return_value=(1, {name: 2, name + ".sha256": 3})), \
                patch.object(release, "api", return_value=b"corrupt") as api:
            with self.assertRaisesRegex(SystemExit, "Checksum"):
                release.review(tag, "abc", None, "0" * 64, True)
            self.assertEqual(api.call_count, 2)
            self.assertTrue(all("PATCH" not in call.args for call in api.call_args_list))
