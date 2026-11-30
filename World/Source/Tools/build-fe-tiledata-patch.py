#!/usr/bin/env python3
"""Build FE's additive verdata tile groups from a Memento base tiledata.mul.

Usage: build-fe-tiledata-patch.py BASE_TILEDATA FE_TILEDATA OUTPUT_DIR
The output is a four-group fe-verdata.mul and a base-hash manifest. No input
file is modified. Supports the modern 3,188,736-byte tiledata format.
"""

import argparse
import hashlib
import json
import struct
from pathlib import Path

LAND_SIZE = 493568
GROUP_SIZE = 1316
ENTRY_SIZE = 41
ENTRY_COUNT = 0x10000
EXPECTED_SIZE = LAND_SIZE + (ENTRY_COUNT // 32) * GROUP_SIZE


def build(base_file: Path, fe_file: Path, output: Path) -> None:
    base = base_file.read_bytes()
    fe = fe_file.read_bytes()
    if len(base) != EXPECTED_SIZE or len(fe) != EXPECTED_SIZE:
        raise ValueError("Both tiledata files must use the modern 3,188,736-byte format")
    if base[:LAND_SIZE] != fe[:LAND_SIZE]:
        raise ValueError("FE changes land tiledata; this builder handles static entries only")

    changed = []
    for item_id in range(ENTRY_COUNT):
        pos = LAND_SIZE + (item_id // 32) * GROUP_SIZE + 4 + (item_id % 32) * ENTRY_SIZE
        if base[pos:pos + ENTRY_SIZE] != fe[pos:pos + ENTRY_SIZE]:
            changed.append(item_id)
    expected = {0x0EC4, 0x0EC5, 0x4CF4, 0x4CF5, *range(0x7000, 0x7010), *range(0xF000, 0xF006)}
    if set(changed) != expected:
        raise ValueError(f"Unexpected tiledata differences: {[hex(i) for i in changed]}")

    groups = sorted({item_id // 32 for item_id in changed})
    records = []
    payload = bytearray()
    offset = 4 + len(groups) * 20
    for group in groups:
        start = LAND_SIZE + group * GROUP_SIZE
        data = bytearray(base[start:start + GROUP_SIZE])
        for item_id in changed:
            if item_id // 32 != group:
                continue
            entry = 4 + (item_id % 32) * ENTRY_SIZE
            data[entry:entry + ENTRY_SIZE] = fe[start + entry:start + entry + ENTRY_SIZE]
        records.append(struct.pack("<IIIII", 30, 0x200 + group, offset, GROUP_SIZE, 0))
        payload.extend(data)
        offset += GROUP_SIZE

    output.mkdir(parents=True, exist_ok=True)
    patch = struct.pack("<I", len(groups)) + b"".join(records) + payload
    (output / "fe-verdata.mul").write_bytes(patch)
    (output / "fe-tiledata-base.sha256").write_text(hashlib.sha256(base).hexdigest() + "\n")
    (output / "fe-tiledata-manifest.json").write_text(
        json.dumps({
            "baseTiledataSha256": hashlib.sha256(base).hexdigest(),
            "patchSha256": hashlib.sha256(patch).hexdigest(),
            "changedStaticIds": [f"0x{i:04X}" for i in changed],
            "groups": [f"0x{0x200 + group:04X}" for group in groups],
        }, indent=2) + "\n"
    )
    print(f"Built {len(groups)} verdata groups for {len(changed)} static tiles ({len(patch)} bytes)")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("fe", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    build(args.base, args.fe, args.output)
