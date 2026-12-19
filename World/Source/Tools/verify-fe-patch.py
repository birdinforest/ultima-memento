#!/usr/bin/env python3
"""Check the FE overlay before launching a server, without changing any files."""
import argparse
import hashlib
import json
import sys
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path, help="UO_FE_MAP_PATCH_DIRECTORY")
    parser.add_argument("--map", choices=("1", "3"), help="single-map test only, other map must be absent")
    args = parser.parse_args()
    manifest = Path(__file__).with_name("fe-patch-sha256.json")
    hashes = json.loads(manifest.read_text(encoding="utf-8"))
    checked = 0
    errors = []
    for name, expected in hashes.items():
        path = args.directory / name
        if args.map and name.endswith("3.mul" if args.map == "1" else "1.mul"):
            if path.exists():
                errors.append(f"{path}: unexpected file in single-map test")
            continue
        try:
            actual = hashlib.sha256(path.read_bytes()).hexdigest()
        except OSError as exc:
            errors.append(str(exc))
            continue
        if actual != expected:
            errors.append(f"{path}: expected SHA256 {expected}, got {actual}")
        checked += 1
    if errors:
        print("\n".join(errors), file=sys.stderr)
        return 1
    print(f"FE patch verified ({checked} files): {args.directory}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
