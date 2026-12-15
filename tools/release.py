"""Stage a locally built prerelease or independently verify the draft on Actions."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory

if __package__:
    from .package import ROOT, build, checksum, filename, verify, version
else:
    from package import ROOT, build, checksum, filename, verify, version


def run(*args):
    return subprocess.check_output(args, cwd=ROOT)


def api(path, *args):
    return run("gh", "api", "repos/{owner}/{repo}/" + path, *args)


def inspect(archive, commit):
    with TemporaryDirectory() as folder:
        binary = Path(folder) / "Spire2Voice.dll"
        binary.write_bytes(verify(archive))
        subprocess.run(["dotnet", "run", "--project", "tests", "-c", "Release", "--no-build",
                        "--", "--check-build", str(binary), version(), commit], cwd=ROOT, check=True)


def stage(tag, commit, notes):
    if run("git", "status", "--porcelain").strip():
        raise SystemExit("Commit all changes before staging")
    if json.loads(api("commits/main"))["sha"] != commit:
        raise SystemExit("Check out the current origin/main commit")
    for args in (["build", "src", "-c", "Release", "--no-incremental"],
                 ["run", "--project", "tests", "-c", "Release", "--", "--realtime"]):
        subprocess.run(["dotnet", *args], cwd=ROOT, check=True)
    archive = build(tag)
    inspect(archive, commit)
    subprocess.run(["gh", "release", "create", tag, str(archive), str(archive) + ".sha256",
                    "--draft", "--prerelease", "--target", commit, "--title", "Spire2Voice " + tag,
                    "--notes-file", str(notes)], cwd=ROOT, check=True)
    print(checksum(archive), end="")
    print(f"gh workflow run prerelease.yml --ref main -f tag={tag} "
          f"-f sha256={checksum(archive).split()[0]} -f publish=false")


def draft(tag, commit, notes):
    releases = json.loads(api("releases?per_page=100"))
    matches = [r for r in releases if r["tag_name"] == tag]
    if len(matches) != 1:
        raise SystemExit("Expected one recent draft for this tag")
    release = matches[0]
    if not (release["draft"] and release["prerelease"] and release["target_commitish"] == commit
            and release["body"].replace("\r\n", "\n").strip() == notes.read_text(encoding="utf-8").strip()):
        raise SystemExit("Draft flags, release notes or target commit differ")
    name = filename(tag)
    assets = release["assets"]
    if (sorted(a["name"] for a in assets) != [name, name + ".sha256"]
            or any(a["state"] != "uploaded" or a["size"] > 4_000_000 for a in assets)):
        raise SystemExit("Unexpected draft assets")
    return release["id"], {a["name"]: a["id"] for a in assets}


def review(tag, commit, notes, expected, publish):
    if not re.fullmatch("[0-9a-f]{64}", expected):
        raise SystemExit("Expected a lowercase SHA-256 digest")
    if os.environ.get("GITHUB_REF") != "refs/heads/main" or os.environ.get("GITHUB_SHA") != commit:
        raise SystemExit("Run the prerelease workflow on main")
    release_id, assets = draft(tag, commit, notes)
    with TemporaryDirectory() as folder:
        for name, asset in assets.items():
            data = api(f"releases/assets/{asset}", "-H", "Accept: application/octet-stream")
            (Path(folder) / name).write_bytes(data)
        archive = Path(folder) / filename(tag)
        if (sha256(archive.read_bytes()).hexdigest() != expected or
                archive.with_suffix(".zip.sha256").read_bytes() != checksum(archive).encode("ascii")):
            raise SystemExit("Checksum mismatch")
        inspect(archive, commit)
        print(checksum(archive), end="")
    if publish:
        if draft(tag, commit, notes) != (release_id, assets) or json.loads(api("commits/main"))["sha"] != commit:
            raise SystemExit("Draft or main changed during verification")
        if json.loads(api("git/matching-refs/tags/" + tag)):
            raise SystemExit("Tag already exists")
        response = json.loads(api(f"releases/{release_id}", "-X", "PATCH", "-F", "draft=false",
                                  "-F", "prerelease=true", "-f", "make_latest=false"))
        print(response["html_url"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=("stage", "review"))
    parser.add_argument("tag")
    parser.add_argument("--sha256", default="")
    parser.add_argument("--publish", action="store_true")
    args = parser.parse_args()
    filename(args.tag)
    notes = ROOT / "docs/releases" / (args.tag + ".md")
    if not notes.is_file():
        parser.error("Missing release notes")
    commit = run("git", "rev-parse", "HEAD").decode().strip()
    if args.action == "stage":
        if args.publish or args.sha256:
            parser.error("Only review accepts --sha256 and --publish")
        stage(args.tag, commit, notes)
    else:
        review(args.tag, commit, notes, args.sha256, args.publish)
