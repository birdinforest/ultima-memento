#!/usr/bin/env python3
"""Stage the independent FE client files and a Launcher manifest fragment.

The output is relative to Launcher's clientRoot. Set --exe-dir to `TazUO`
when the executable is in a subfolder; ExternalImages must sit beside it.
This tool never edits or copies the regular client map, art or tiledata files.
"""

import argparse
import hashlib
import json
import shutil
from pathlib import Path
from typing import Optional

MAP_NAMES = [f"fe-{kind}{map_id}.mul" for map_id in (1, 3) for kind in
             ("mapdifl", "mapdif", "stadifl", "stadifi", "stadif")]
MUSIC = [(88, "WhispersOfAscension", True),
         (89, "ConfrontationLoop", True),
         (90, "Ascension", False),
         (91, "AscensionLoop", True)]
ART_IDS = list(range(0x7000, 0x7010)) + list(range(0xF000, 0xF006))
BASELINE_HASHES = Path(__file__).with_name("fe-client-baseline-sha256.json")


def verify_baseline(directory: Path, patch_dir: Path) -> None:
    expected = json.loads(BASELINE_HASHES.read_text())
    tiledata_hash = (patch_dir / "fe-tiledata-base.sha256").read_text().strip()
    if expected["tiledata.mul"] != tiledata_hash:
        raise ValueError("FE tiledata patch baseline does not match the release baseline")
    for name, wanted in expected.items():
        file = directory / name
        if not file.is_file():
            raise FileNotFoundError(f"Missing client baseline file: {file}")
        actual = hashlib.sha256(file.read_bytes()).hexdigest()
        if actual != wanted:
            raise ValueError(f"Client baseline changed: {name}; rebuild and audit the FE overlay")


def stage_file(source: Path, destination: Path, root: Path, files: list) -> None:
    if not source.is_file() or source.stat().st_size == 0:
        raise FileNotFoundError(f"Missing FE source file: {source}")
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, destination)
    data = destination.read_bytes()
    entry = {"path": destination.relative_to(root).as_posix(),
             "hash": hashlib.sha256(data).hexdigest(), "size": len(data)}
    if entry["path"].startswith("Data Files/"):
        entry["targetRoot"] = "dataFiles"
    files.append(entry)


def merge_manifest(base_path: Path, fe_files: list, version: str) -> dict:
    base = json.loads(base_path.read_text())
    if base.get("hashAlgorithm", "sha256") != "sha256" or not isinstance(base.get("files"), list):
        raise ValueError("Base manifest must use Launcher sha256 files format")
    combined = {}
    for entry in base["files"]:
        if not isinstance(entry, dict) or not isinstance(entry.get("path"), str):
            raise ValueError("Invalid base manifest file entry")
        if entry["path"] in combined:
            raise ValueError(f"Duplicate base manifest path: {entry['path']}")
        combined[entry["path"]] = entry
    for entry in fe_files:
        if entry["path"] in combined:
            raise ValueError(f"FE package collides with a regular manifest path: {entry['path']}")
        combined[entry["path"]] = entry
    return {"version": version, "hashAlgorithm": "sha256",
            "files": [combined[key] for key in sorted(combined)]}


def build(patch_dir: Path, music_dir: Path, output: Path, exe_dir: Path,
          version: str, base_manifest: Optional[Path] = None,
          baseline_dir: Optional[Path] = None) -> None:
    if exe_dir.is_absolute() or ".." in exe_dir.parts:
        raise ValueError("--exe-dir must be a safe path relative to clientRoot")
    if baseline_dir is not None:
        verify_baseline(baseline_dir, patch_dir)
    root = output / "clientRoot"
    if root.exists():
        raise FileExistsError(f"Output already exists: {root}")
    files = []
    data_dir = root / "Data Files"
    for name in MAP_NAMES + ["fe-verdata.mul", "fe-tiledata-base.sha256"]:
        stage_file(patch_dir / name, data_dir / name, root, files)
    for art_id in ART_IDS:
        name = f"{art_id}.png"
        stage_file(patch_dir / "ExternalImages" / "art" / name,
                   root / exe_dir / "ExternalImages" / "art" / name, root, files)
    music_target = data_dir / "Music" / "Digital"
    for _, title, _ in MUSIC:
        stage_file(music_dir / f"{title}.mp3", music_target / f"fe-{title}.mp3", root, files)
    config = music_target / "fe-Config.txt"
    config.write_text("".join(f"{index} fe-{title}.mp3{',loop' if loop else ''}\n"
                              for index, title, loop in MUSIC))
    data = config.read_bytes()
    files.append({"path": config.relative_to(root).as_posix(),
                  "targetRoot": "dataFiles",
                  "hash": hashlib.sha256(data).hexdigest(), "size": len(data)})
    fragment = {"version": version, "hashAlgorithm": "sha256",
                "files": sorted(files, key=lambda entry: entry["path"])}
    output.mkdir(parents=True, exist_ok=True)
    (output / "fe-manifest-fragment.json").write_text(json.dumps(fragment, indent=2) + "\n")
    if base_manifest is not None:
        merged = merge_manifest(base_manifest, files, version)
        (output / "manifest.json").write_text(json.dumps(merged, indent=2) + "\n")
    print(f"Staged {len(files)} FE files ({sum(f['size'] for f in files)} bytes)")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("patch_directory", type=Path)
    parser.add_argument("music_directory", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--exe-dir", type=Path, default=Path("."))
    parser.add_argument("--version", default="fe-dev")
    parser.add_argument("--base-manifest", type=Path)
    parser.add_argument("--baseline-dir", type=Path, help="verify the seven official client MUL baselines before packaging")
    args = parser.parse_args()
    build(args.patch_directory, args.music_directory, args.output, args.exe_dir,
        args.version, args.base_manifest, args.baseline_dir)
