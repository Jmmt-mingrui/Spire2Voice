"""Build a reproducible test zip from an existing Release build. No game files are redistributed."""
from hashlib import sha256
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED
from json import loads

root = Path(__file__).resolve().parents[1]
output = root / "artifacts"
output.mkdir(exist_ok=True)
source = root / "src/bin/Release/net9.0"
manifest = loads((source / "Spire2Voice.json").read_text(encoding="utf-8"))
if manifest != loads((root / "src/Spire2Voice.json").read_text(encoding="utf-8")):
    raise SystemExit("Stale mod manifest. Rebuild Release.")
version = ElementTree.parse(root / "Directory.Build.props").findtext("PropertyGroup/Version")
if manifest["version"] != version:
    raise SystemExit("Manifest and project versions differ.")
if (manifest["id"] != "Spire2Voice" or manifest["affects_gameplay"] is not False
        or manifest["extra_dlls"] != ["Concentus.dll"]):
    raise SystemExit("Unexpected mod settings or dependency list.")
codec = source / "Concentus.dll"
if sha256(codec.read_bytes()).hexdigest() != "9a16c901fbf32deccfb9560cdc86c467e0b209f77d5b2ed43803ef13ababe771":
    raise SystemExit("Unexpected Concentus binary.")
files = [source / "Spire2Voice.json", source / "Spire2Voice.dll", codec,
         root / "LICENSE", root / "Concentus.LICENSE.txt"]
# Keep the warning visible before installation and outside the game's mod folder.
entries = {"BEFORE_INSTALL.txt": root / "BEFORE_INSTALL.txt"}
entries.update({"Spire2Voice/" + file.name: file for file in files})
archive = output / f"Spire2Voice-{manifest['version']}-test.2.zip"
with ZipFile(archive, "w") as package:
    for name, file in entries.items():
        info = ZipInfo(name)
        info.create_system = 3
        info.external_attr = 0o100644 << 16
        package.writestr(info, file.read_bytes(), compress_type=ZIP_DEFLATED)
with ZipFile(archive) as package:
    for name, file in entries.items():
        if package.read(name) != file.read_bytes():
            raise SystemExit("Archive verification failed.")
result = f"{sha256(archive.read_bytes()).hexdigest()}  {archive.name}\n"
archive.with_suffix(".zip.sha256").write_text(result, encoding="ascii")
print(result, end="")
