"""Create and validate a Spire2Voice test archive. Never include game files."""
import argparse
from hashlib import sha256
from json import loads
from pathlib import Path
import re
from xml.etree import ElementTree
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "src/bin/Release/net9.0"
OUTPUT = ROOT / "artifacts"
CODEC_SHA = "9a16c901fbf32deccfb9560cdc86c467e0b209f77d5b2ed43803ef13ababe771"
MOD = "Spire2Voice/Spire2Voice.dll"
CODEC = "Spire2Voice/Concentus.dll"
FIXED = {
    "BEFORE_INSTALL.txt": ROOT / "BEFORE_INSTALL.txt",
    "Spire2Voice/Spire2Voice.json": ROOT / "src/Spire2Voice.json",
    "Spire2Voice/LICENSE": ROOT / "LICENSE",
    "Spire2Voice/Concentus.LICENSE.txt": ROOT / "Concentus.LICENSE.txt",
}


def version():
    manifest = loads((ROOT / "src/Spire2Voice.json").read_text(encoding="utf-8"))
    value = ElementTree.parse(ROOT / "Directory.Build.props").findtext("PropertyGroup/Version")
    if not re.fullmatch(r"\d+\.\d+\.\d+", value or "") or manifest["version"] != value:
        raise ValueError("Manifest and project versions differ")
    if (manifest["id"] != "Spire2Voice" or manifest["affects_gameplay"] is not False
            or manifest["extra_dlls"] != ["Concentus.dll"]):
        raise ValueError("Unexpected mod settings or dependency list")
    return value


def filename(tag):
    if not re.fullmatch("v" + re.escape(version()) + r"-test\.[1-9][0-9]*", tag):
        raise ValueError("Expected v<manifest version>-test.<number>")
    return "Spire2Voice-" + tag[1:] + ".zip"


def verify(archive):
    with ZipFile(archive) as package:
        if sorted(package.namelist()) != sorted([*FIXED, MOD, CODEC]):
            raise ValueError("Unexpected package contents")
        if any(item.file_size > 4_000_000 or item.external_attr >> 16 != 0o100644
               for item in package.infolist()):
            raise ValueError("Unexpected file type, mode or size")
        for name, path in FIXED.items():
            if package.read(name) != path.read_bytes():
                raise ValueError(f"Unexpected contents of {name}")
        if sha256(package.read(CODEC)).hexdigest() != CODEC_SHA:
            raise ValueError("Unexpected Concentus binary")
        return package.read(MOD)


def checksum(archive):
    return f"{sha256(archive.read_bytes()).hexdigest()}  {archive.name}\n"


def build(tag):
    archive = OUTPUT / filename(tag)
    OUTPUT.mkdir(exist_ok=True)
    if (SOURCE / "Spire2Voice.json").read_bytes() != FIXED["Spire2Voice/Spire2Voice.json"].read_bytes():
        raise ValueError("Stale mod manifest. Rebuild Release.")
    entries = {**FIXED, MOD: SOURCE / "Spire2Voice.dll", CODEC: SOURCE / "Concentus.dll"}
    with ZipFile(archive, "w") as package:
        for name, file in entries.items():
            info = ZipInfo(name)
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            package.writestr(info, file.read_bytes(), compress_type=ZIP_DEFLATED)
    if verify(archive) != entries[MOD].read_bytes():
        raise ValueError("Packaged mod differs from build")
    archive.with_suffix(".zip.sha256").write_bytes(checksum(archive).encode("ascii"))
    return archive


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("tag", help="e.g. v0.1.1-test.3")
    print(checksum(build(parser.parse_args().tag)), end="")
