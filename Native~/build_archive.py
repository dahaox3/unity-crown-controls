"""Pack the Android libraries without machine-specific timestamps or path prefixes."""

import io
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo


def zip_bytes(files):
    target = io.BytesIO()
    with ZipFile(target, "w") as archive:
        for name, data in sorted(files.items()):
            info = ZipInfo(name, date_time=(2020, 1, 1, 0, 0, 0))
            info.create_system = 0
            info.compress_type = ZIP_DEFLATED
            archive.writestr(info, data)
    return target.getvalue()


def pack_menu(classes, output):
    files = {"META-INF/MANIFEST.MF": b"Manifest-Version: 1.0\r\n\r\n"}
    for entry in classes.rglob("*.class"):
        files[entry.relative_to(classes).as_posix()] = entry.read_bytes()
    native = Path(__file__).resolve().parent
    for entry in (native / "META-INF").rglob("*"):
        if entry.is_file():
            files[entry.relative_to(native).as_posix()] = entry.read_bytes()
    output.write_bytes(zip_bytes(files))


if __name__ == "__main__":
    pack_menu(Path(sys.argv[1]), Path(sys.argv[2]))
