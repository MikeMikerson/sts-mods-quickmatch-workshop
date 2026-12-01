#!/usr/bin/env python3
"""Build the importable QuickMatch package using the launcher's net9.0 ModApi DLL."""

import argparse
import errno
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile


def move_archive(src: Path, dst: Path) -> None:
    try:
        src.replace(dst)
    except OSError as exc:
        if exc.errno != errno.EXDEV:
            raise
        fd, tmp = tempfile.mkstemp(dir=dst.parent, prefix=f".{dst.name}.")
        os.close(fd)
        tmp_path = Path(tmp)
        try:
            shutil.copy2(src, tmp_path)
            tmp_path.replace(dst)
        except BaseException:
            tmp_path.unlink(missing_ok=True)
            raise
        src.unlink(missing_ok=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mod_api", type=Path, help="path to STS2Mobile.ModApi.dll")
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    mod = root / "mod/QuickMatch"
    config_path = os.environ.get("QUICKMATCH_CONFIG")
    config = Path(config_path).resolve() if config_path else root / "QuickMatch.cfg"
    if config_path and not config.is_file():
        parser.error(f"QUICKMATCH_CONFIG file not found: {config}")
    out = root / "mod/out/iphone-package"
    command = ["dotnet", "build", "-c", "Release", "-p:QuickMatchPlatform=iPhone",
               f"-p:ModApiPath={args.mod_api.resolve()}"]
    if beta_data := os.environ.get("STS2_BETA_DATA"):
        command.append(f"-p:Sts2DataPath={Path(beta_data).resolve()}")
    subprocess.run(command, cwd=mod, check=True)

    manifest = json.loads((mod / "QuickMatch.json").read_text())
    manifest["min_game_version"] = "0.114.0"
    version = manifest["version"].removeprefix("v")
    package = out / f"QuickMatch-{version}-iPhone.zip"
    out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as staging:
        archive = Path(staging) / package.name
        with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as output:
            output.write(mod / "bin/iPhone/Release/net9.0/QuickMatch.dll", "QuickMatch.dll")
            output.writestr("QuickMatch.json", json.dumps(manifest, indent=2) + "\n")
            output.write(root / "LICENSE", "LICENSE.txt")
            output.write(mod / "ThirdParty/Concentus/LICENSE", "LICENSE-Concentus.txt")
            if config.is_file():
                output.write(config, "QuickMatch.cfg")
        move_archive(archive, package)
    for old_package in out.glob("QuickMatch-*-iPhone.zip"):
        if old_package != package and old_package.is_file():
            old_package.unlink()
    print(package)


if __name__ == "__main__":
    main()
