import re
import unittest

from tools.package import ROOT, filename


class DocumentationTests(unittest.TestCase):
    def test_local_links(self):
        for page in [*ROOT.glob("README*.md"), *(ROOT / "docs").rglob("*.md")]:
            for link in re.findall(r"\]\(([^)]+)\)", page.read_text(encoding="utf-8")):
                path = link.partition("#")[0]
                if path and "://" not in path:
                    with self.subTest(page=page.name, link=path):
                        target = (page.parent / path).resolve()
                        self.assertTrue(target.is_relative_to(ROOT) and target.is_file())

    def test_release_and_profile_guidance(self):
        readmes = [(ROOT / name).read_text(encoding="utf-8") for name in ("README.md", "README.zh-CN.md")]
        tag = re.search(r"/releases/tag/([\w.-]+)", readmes[0])[1]
        notes = (ROOT / "docs/releases" / (tag + ".md")).read_text(encoding="utf-8")
        for text in [*readmes, notes]:
            self.assertIn(filename(tag), text)
            self.assertIn("--nomods", text)
            self.assertIn(".zip.sha256", text)
        for text in readmes:
            self.assertIn("/releases/tag/" + tag, text)
