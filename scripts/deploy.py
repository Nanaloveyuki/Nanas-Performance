#!/usr/bin/env python3
"""Build and stage Nana's Performance, optionally updating its local installation."""

import argparse
import os
from pathlib import Path
import platform
import re
import shutil
import stat
import subprocess
import sys
from tempfile import NamedTemporaryFile, TemporaryDirectory
from xml.etree import ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
MOD_NAME = "nanas_performance"
PACKAGE_ID = "Nanaloveyuki.NanasPerformance"
PROJECT = ROOT / "Source/NanasPerformance.csproj"
ASSEMBLY = ROOT / "Source/bin/Release/net10.0/NanasPerformance.dll"
ABOUT = Path("About/About.xml")
STAGE = ROOT / "artifacts" / MOD_NAME
IS_WSL = sys.platform == "linux" and "microsoft" in platform.release().lower()
GAME_NAMES = {"rimworld", "rimworldwin", "rimworldwin64", "rimworldwin64steam", "rimworldlinux", "rimworldmac"}


def local_path(value):
    value = os.path.expanduser(value)
    if IS_WSL and (re.match(r"^[a-zA-Z]:[\\/]", value) or value.startswith("\\\\")):
        value = subprocess.check_output(["wslpath", "-u", value], text=True).strip()
    return Path(os.path.abspath(value))


def check_path(path):
    for part in (path, *path.parents):
        try:
            info = part.lstat()
        except FileNotFoundError:
            continue
        if stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & 0x400:
            raise RuntimeError(f"Refusing a symbolic link or reparse point: {part}")
        if part != path and not stat.S_ISDIR(info.st_mode):
            raise RuntimeError(f"Expected a directory: {part}")


def require_file(path):
    check_path(path)
    if not path.is_file() or not path.stat().st_size:
        raise RuntimeError(f"Missing or empty file: {path}")


def check_identity(directory):
    about = directory / ABOUT
    require_file(about)
    metadata = ET.parse(about).getroot()
    package_ids = metadata.findall("packageId")
    if metadata.tag != "ModMetaData" or len(package_ids) != 1 or (package_ids[0].text or "").strip().casefold() != PACKAGE_ID.casefold():
        raise RuntimeError(f"Unexpected Mod identity in {about}; expected {PACKAGE_ID}")


def release_files():
    check_identity(ROOT)
    load_path = ROOT / "LoadFolders.xml"
    require_file(load_path)
    load_folders = ET.parse(load_path).getroot()
    paths = {(entry.text or "").strip() for entry in load_folders.findall("v1.7/li") if not entry.attrib}
    if load_folders.tag != "loadFolders" or not {"Common", "1.7"} <= paths:
        raise RuntimeError(f"Expected unconditional Common and 1.7 folders in {load_path}")

    files = {ABOUT: ROOT / ABOUT, Path("LoadFolders.xml"): load_path, Path("LICENSE"): ROOT / "LICENSE",
             Path("LICENSE-SYSTEM"): ROOT / "LICENSE-SYSTEM", Path("1.7/Assemblies/NanasPerformance.dll"): ASSEMBLY}
    for name in ("Preview.png", "ModIcon.png"):
        relative = Path("About") / name
        source = ROOT / relative
        if source.exists() or source.is_symlink():
            files[relative] = source

    for language in ("English", "ChineseSimplified"):
        keyed = ROOT / "Common" / "Languages" / language / "Keyed"
        check_path(keyed)
        translations = sorted(keyed.glob("*.xml"))
        if not translations:
            raise RuntimeError(f"No XML translations in {keyed}")
        for source in translations:
            require_file(source)
            if ET.parse(source).getroot().tag != "LanguageData":
                raise RuntimeError(f"Expected LanguageData in {source}")
            files[source.relative_to(ROOT)] = source

    for source in files.values():
        require_file(source)
    return files


def stage_release(files):
    check_path(STAGE)
    if STAGE.exists():
        check_identity(STAGE)
    STAGE.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(prefix=".release-", dir=STAGE.parent) as temporary:
        new_stage = Path(temporary) / "new"
        previous = Path(temporary) / "previous"
        for relative, source in files.items():
            destination = new_stage / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, destination)
        check_identity(new_stage)
        if STAGE.exists():
            STAGE.rename(previous)
        try:
            new_stage.rename(STAGE)
        except OSError:
            if previous.exists():
                previous.rename(STAGE)
            raise


def powershell(script):
    names = ("powershell.exe",) if IS_WSL else ("powershell.exe", "pwsh.exe")
    executable = next((path for name in names if (path := shutil.which(name))), None)
    if executable is None:
        raise RuntimeError("PowerShell is required to verify Windows RimWorld is closed")
    return subprocess.check_output(
        [executable, "-NoProfile", "-NonInteractive", "-Command", "$ErrorActionPreference='Stop'; " + script],
        text=True,
    ).strip()


def check_game_closed():
    if IS_WSL or os.name == "nt":
        names = ",".join(f"'{name}'" for name in sorted(GAME_NAMES))
        count = powershell(f"$names=@({names}); @(Get-Process | Where-Object {{ $names -contains $_.ProcessName }}).Count")
        if count != "0":
            raise RuntimeError("Exit Windows RimWorld before deploying")
    if os.name != "nt":
        output = subprocess.check_output(["ps", "-A", "-o", "comm="], text=True)
        processes = {Path(name).name.lower().removesuffix(".exe") for line in output.splitlines() if (name := line.strip())}
        if not processes or processes & GAME_NAMES:
            raise RuntimeError("Cannot confirm RimWorld is closed; deployment refused")


def check_windows_paths(game, paths):
    if not IS_WSL or not re.match(r"^/mnt/[a-zA-Z](?:/|$)", str(game)):
        return
    # Check native junctions that WSL may report as directories.
    win_game = subprocess.check_output(["wslpath", "-w", str(game)], text=True).strip().rstrip("\\/")
    native_paths = {win_game + "\\" + "\\".join(path.relative_to(game).parts) for path in paths}
    quoted_paths = ",".join("'" + path.replace("'", "''") + "'" for path in sorted(native_paths))
    powershell(f"foreach ($path in @({quoted_paths})) {{ "
               "while ($path) { if (Test-Path -LiteralPath $path) { "
               "$item=Get-Item -LiteralPath $path -Force; "
               "if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw ('Unsafe reparse path: '+$path) } }; "
               "$parent=[IO.Directory]::GetParent($path); if ($null -eq $parent) { break }; $path=$parent.FullName } }")


def deployment_target(game, files):
    mods = game / "Mods"
    target = mods / MOD_NAME
    sibling = ROOT.parent / "RimworldMods"
    parts = [part.casefold() for part in game.parts]
    if any(path in (target, *target.parents) for path in (ROOT, sibling)) or any(
        left == "workshop" and right == "content" for left, right in zip(parts, parts[1:])
    ):
        raise RuntimeError(f"Refusing deployment outside an installed game's Mods directory: {target}")

    check_path(target)
    if not mods.is_dir():
        raise RuntimeError(f"Installed game Mods directory missing: {mods}")
    for name in ("Version.txt", "Assembly-CSharp.dll", "UnityStubs.dll"):
        require_file(game / name)
    if not re.match(r"^1\.7(?:[.\s]|$)", (game / "Version.txt").read_text(encoding="utf-8-sig").strip()):
        raise RuntimeError(f"Expected a RimWorld 1.7 installation: {game}")

    if target.exists():
        if not target.is_dir():
            raise RuntimeError(f"Expected a Mod directory: {target}")
        check_identity(target)
    destinations = [target / relative for relative in files]
    for destination in destinations:
        check_path(destination)
        if destination.exists() and not destination.is_file():
            raise RuntimeError(f"Expected a file: {destination}")
    check_windows_paths(game, [target, *destinations])
    return target


def deploy(target, files):
    for relative in files:
        destination = target / relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        with NamedTemporaryFile(prefix=".deploy-", dir=destination.parent, delete=False) as temporary:
            temporary_path = Path(temporary.name)
        try:
            shutil.copy2(STAGE / relative, temporary_path)
            temporary_path.replace(destination)
        finally:
            temporary_path.unlink(missing_ok=True)


def parse_args():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--build-only", action="store_true", help="Build and stage without deploying")
    mode.add_argument("--deploy", action="store_true", help="Build, stage and update the local RimWorld Mods directory")
    parser.add_argument("--rimworld-dir", default=os.environ.get("RimWorldDir") or os.environ.get("RIMWORLD_DIR"), help="RimWorld 1.7 install root (RimWorldDir or RIMWORLD_DIR)")
    parser.add_argument("--iris-menus-assembly-path", default=os.environ.get("IrisMenusAssemblyPath"), help="Override the IrisMenus.dll reference path (IrisMenusAssemblyPath)")
    parser.add_argument("--harmony-assembly-path", default=os.environ.get("HarmonyAssemblyPath"), help="Override the 0Harmony.dll reference path (HarmonyAssemblyPath)")
    args = parser.parse_args()
    if args.deploy and not args.rimworld_dir:
        parser.error("--deploy requires --rimworld-dir, RimWorldDir or RIMWORLD_DIR")
    return args


def main():
    args = parse_args()
    try:
        properties = {"RimWorldDir": args.rimworld_dir, "IrisMenusAssemblyPath": args.iris_menus_assembly_path,
                      "HarmonyAssemblyPath": args.harmony_assembly_path}
        command = ["dotnet", "build", str(PROJECT), "-c", "Release"]
        command.extend(f"-p:{name}={local_path(value)}" for name, value in properties.items() if value)
        subprocess.run(command, cwd=ROOT, check=True)
        files = release_files()
        stage_release(files)
        print(f"Staged {len(files)} files in {STAGE}", flush=True)
        if args.deploy:
            target = deployment_target(local_path(args.rimworld_dir), files)
            print(f"Deploy target: {target}", flush=True)
            check_game_closed()
            deploy(target, files)
            print(f"Updated {len(files)} files; existing PublishedFileId.txt and other files retained")
    except (OSError, RuntimeError, ET.ParseError, subprocess.CalledProcessError) as error:
        print(f"Deploy error: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
