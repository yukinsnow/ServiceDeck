"""Create the self-contained Windows release archive from built project files."""
from __future__ import annotations

import hashlib
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VERSION = "1.2.0"
PACKAGE_ROOT = f"ServiceDeck-{VERSION}"
OUT = ROOT / f"ServiceDeck-{VERSION}-win.zip"
TOP_LEVEL = [
    "README.md",
    "ServiceDeck.exe",
    "启动服务管家.cmd",
    "build.cmd",
    "build.ps1",
    "app.manifest",
    "Program.cs",
    "Core.cs",
    "Theme.cs",
    "Controls.cs",
    "Panels.cs",
    "Dialogs.cs",
    "MainForm.cs",
    ".gitignore",
]
DIRECTORIES = ["assets", "tests", "tools", "screenshots"]


def files():
    result = [ROOT / name for name in TOP_LEVEL]
    for name in DIRECTORIES:
        result.extend(sorted(p for p in (ROOT / name).rglob("*") if p.is_file() and "__pycache__" not in p.parts))
    return sorted(set(result), key=lambda p: p.as_posix())


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def main():
    entries = []
    files_list = files()
    for path in files_list:
        arc = Path(PACKAGE_ROOT) / path.relative_to(ROOT)
        entries.append((arc.as_posix(), path.read_bytes()))
    checksums = "\n".join(f"{sha256(data)}  {name.removeprefix(PACKAGE_ROOT + '/')}" for name, data in entries) + "\n"
    entries.append((f"{PACKAGE_ROOT}/SHA256SUMS.txt", checksums.encode("utf-8")))
    with zipfile.ZipFile(OUT, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for name, data in entries:
            info = zipfile.ZipInfo(name, date_time=(2026, 12, 17, 12, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            zf.writestr(info, data)
    print(f"archive: {OUT} ({OUT.stat().st_size:,} bytes, {len(entries)} entries)")
    print(f"sha256: {sha256(OUT.read_bytes())}")


if __name__ == "__main__":
    main()
