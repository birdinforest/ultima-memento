#!/usr/bin/env python3
"""Export FE map differences from two already prepared MUL data directories."""

import argparse
import hashlib
import json
import struct
from pathlib import Path

LAND_SIZE = 196
STATIC_SIZE = 7
BLOCK_ID = struct.Struct("<I")
STATIC_INDEX = struct.Struct("<iii")


def static_block(index, statics, block, dataset):
    offset, length, extra = STATIC_INDEX.unpack_from(index, block * STATIC_INDEX.size)
    if offset < 0 or length <= 0:
        return b"", extra
    if length % STATIC_SIZE or offset + length > len(statics):
        raise ValueError(f"{dataset}: invalid statics bounds for block {block}")
    return statics[offset:offset + length], extra


def build(map_id, baseline, merged, output, blocks):
    map_name = f"map{map_id}.mul"
    index_name = f"staidx{map_id}.mul"
    statics_name = f"statics{map_id}.mul"
    filenames = (map_name, index_name, statics_name)
    before = {name: (baseline / name).read_bytes() for name in filenames}
    after = {name: (merged / name).read_bytes() for name in filenames}

    block_count, remainder = divmod(len(before[map_name]), LAND_SIZE)
    if remainder or not block_count or len(before[map_name]) != len(after[map_name]):
        raise ValueError("baseline and merged maps must have the same complete land blocks")
    if any(len(data[index_name]) != block_count * STATIC_INDEX.size for data in (before, after)):
        raise ValueError("both statics indices must have one entry per land block")
    if blocks and any(block < 0 or block >= block_count for block in blocks):
        raise ValueError(f"block IDs must be in [0, {block_count - 1}]")

    land_list, land_data = bytearray(), bytearray()
    sta_list, sta_lookup, sta_data = bytearray(), bytearray(), bytearray()
    for block in sorted(set(blocks)) if blocks else range(block_count):
        land_start = block * LAND_SIZE
        previous_land = before[map_name][land_start:land_start + LAND_SIZE]
        updated_land = after[map_name][land_start:land_start + LAND_SIZE]
        if previous_land != updated_land:
            land_list.extend(BLOCK_ID.pack(block))
            land_data.extend(updated_land)

        previous_statics, _ = static_block(before[index_name], before[statics_name], block, "baseline")
        updated_statics, extra = static_block(after[index_name], after[statics_name], block, "merged")
        if previous_statics != updated_statics:
            sta_list.extend(BLOCK_ID.pack(block))
            offset = len(sta_data) if updated_statics else -1
            sta_lookup.extend(STATIC_INDEX.pack(offset, len(updated_statics), extra))
            sta_data.extend(updated_statics)

    files = {
        f"fe-mapdifl{map_id}.mul": land_list,
        f"fe-mapdif{map_id}.mul": land_data,
        f"fe-stadifl{map_id}.mul": sta_list,
        f"fe-stadifi{map_id}.mul": sta_lookup,
        f"fe-stadif{map_id}.mul": sta_data,
    }
    output.mkdir()
    for name, data in files.items():
        (output / name).write_bytes(data)

    return {
        "map": map_id,
        "landBlocks": len(land_list) // BLOCK_ID.size,
        "staticBlocks": len(sta_list) // BLOCK_ID.size,
        "baselineSha256": {name: hashlib.sha256(data).hexdigest() for name, data in before.items()},
        "files": [
            {"path": name, "sha256": hashlib.sha256(data).hexdigest(), "size": len(data)}
            for name, data in sorted(files.items())
        ],
    }


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--map", type=int, required=True, choices=(1, 3))
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--merged", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True, help="new directory for the five patch files")
    parser.add_argument("--block", type=int, action="append", help="optional block ID to export, repeatable")
    args = parser.parse_args()
    try:
        result = build(args.map, args.baseline, args.merged, args.output, args.block)
    except (OSError, ValueError) as error:
        parser.exit(1, f"{error}\n")
    print(json.dumps(result, indent=2))
