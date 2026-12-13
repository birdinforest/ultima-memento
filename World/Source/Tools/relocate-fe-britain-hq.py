#!/usr/bin/env python3
"""Rebuild the FE map1 overlay with Britain HQ moved west of its first west-gate site."""
import argparse
from collections import Counter
import hashlib
import json
import mmap
from pathlib import Path
import struct

BLOCK_HEIGHT = 512
LAND_SIZE = 196
INDEX = struct.Struct("<iii")
STATIC = struct.Struct("<HBBbH")
SOURCE = (3008, 1067, 3036, 1097)
FIRST_WEST_X, FIRST_WEST_Y = -137, -19
TILEDATA_LENGTH = 3188736  # The hash-pinned Expedition 7.0.9.0 layout.
ITEM_NAMES_OFFSET = 493568
ITEM_RECORD_SIZE = 41
NATURAL_NAMES = ("tree", "leaves", "needles", "sapling", "rock", "flower",
                 "snowdrop", "poppies", "fern", "mushroom", "stump", "grass",
                 "fallen log", "rushes", "twigs", "plant")


def mapped(path):
    with path.open("rb") as handle:
        return mmap.mmap(handle.fileno(), 0, access=mmap.ACCESS_READ)


def block_id(x, y):
    return x // 8 * BLOCK_HEIGHT + y // 8


def records(data):
    return [value for (value,) in struct.iter_unpack("<I", data)]


def static_blocks(index, data, ids):
    if len(index) != len(ids) * INDEX.size:
        raise ValueError("Static index and block list have different lengths")
    result = {}
    for block, (offset, length, extra) in zip(ids, INDEX.iter_unpack(index)):
        if length > 0 and (offset < 0 or offset + length > len(data) or length % STATIC.size):
            raise ValueError(f"Invalid statics at block {block}")
        result[block] = (data[offset:offset + length] if length > 0 else b"", extra)
    return result


def item_name(tiledata, art):
    address = ITEM_NAMES_OFFSET + 4 * (art // 32 + 1) + ITEM_RECORD_SIZE * art
    return tiledata[address + 21:address + ITEM_RECORD_SIZE].split(b"\0", 1)[0].decode("ascii")


def relocate(baseline, original, output, west):
    dx, dy = FIRST_WEST_X - west, FIRST_WEST_Y
    def read(name):
        return (original / f"fe-{name}1.mul").read_bytes()

    land = mapped(baseline / "map1.mul")
    idx = mapped(baseline / "staidx1.mul")
    statics = mapped(baseline / "statics1.mul")
    baseline_hashes = json.loads(Path(__file__).with_name("fe-client-baseline-sha256.json").read_text())
    tiledata = (baseline / "tiledata.mul").read_bytes()
    if len(tiledata) != TILEDATA_LENGTH:
        raise ValueError("Unexpected Expedition tiledata format")
    for name, data in (("map1.mul", land), ("staidx1.mul", idx), ("statics1.mul", statics),
                       ("tiledata.mul", tiledata)):
        if hashlib.sha256(data).hexdigest() != baseline_hashes[name]:
            raise ValueError(f"Unexpected Expedition map1 baseline: {name}")
    land_ids = records(read("mapdifl"))
    land_data = read("mapdif")
    if len(land_data) != len(land_ids) * LAND_SIZE:
        raise ValueError("Land data and block list have different lengths")
    land_patch = dict(zip(land_ids, (chunk for (chunk,) in struct.iter_unpack("196s", land_data))))
    static_patch = static_blocks(read("stadifi"), read("stadif"), records(read("stadifl")))

    def base_land(block):
        return land[block * LAND_SIZE:(block + 1) * LAND_SIZE]

    def base_static(block):
        start = block * INDEX.size
        return static_blocks(idx[start:start + INDEX.size], statics, [block])[block]

    def land_cell(block, x, y):
        offset = 4 + ((y % 8) * 8 + x % 8) * 3
        return block[offset:offset + 3]

    def cell(items, x, y):
        return [(art, z, hue) for art, a, b, z, hue in STATIC.iter_unpack(items)
                if (a, b) == (x % 8, y % 8)]

    changed_land, changed_statics = {}, {}
    x0, y0, x1, y1 = SOURCE
    moved_land = moved_statics = 0
    removed_natural_statics = Counter()
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            source = block_id(x, y)
            tx, ty = x + dx, y + dy
            target = block_id(tx, ty)
            if target in land_patch or target in static_patch:
                raise ValueError(f"Existing FE changes overlap target block {target}")
            previous = land_cell(base_land(source), x, y)
            updated = land_cell(land_patch.get(source, base_land(source)), x, y)
            before = base_static(source)[0]
            after = static_patch.get(source, (before, 0))[0]
            additions = Counter(cell(after, x, y)) - Counter(cell(before, x, y))
            if updated == previous and not additions:
                continue
            old_records, extra = base_static(target)
            target_ground = land_cell(base_land(target), tx, ty)
            land_id, elevation = struct.unpack("<Hb", target_ground)
            if not 0 <= elevation <= 2 or not (3 <= land_id <= 6 or 192 <= land_id <= 223 or land_id == 2):
                raise ValueError(f"Unexpected terrain {(land_id, elevation)} at {(tx, ty)}")
            if updated != previous:
                dest = changed_land.setdefault(target, bytearray(base_land(target)))
                offset = 4 + ((ty % 8) * 8 + tx % 8) * 3
                dest[offset:offset + 3] = updated
                moved_land += 1
            dest, _ = changed_statics.setdefault(target, (list(STATIC.iter_unpack(old_records)), extra))
            local_cell = (tx % 8, ty % 8)
            for art, _, _ in cell(old_records, tx, ty):
                name = item_name(tiledata, art)
                if not any(natural in name for natural in NATURAL_NAMES):
                    raise ValueError(f"Non-woodland static {art:#06x} ({name}) at {(tx, ty)}")
                removed_natural_statics[name] += 1
            keep = [record for record in dest if record[1:3] != local_cell]
            keep.extend((art, *local_cell, z, hue) for art, z, hue in additions.elements())
            dest[:] = keep
            moved_statics += sum(additions.values())

    # The original patch's Britain cluster is the lakeside redevelopment.
    def old_hq(block):
        bx, by = divmod(block, BLOCK_HEIGHT)
        return 3000 <= bx * 8 <= 3040 and 1064 <= by * 8 <= 1096

    old_land = [block for block in land_patch if old_hq(block)]
    old_statics = [block for block in static_patch if old_hq(block)]
    if (len(old_land), len(old_statics)) != (26, 22):
        raise ValueError("Expected the original Britain HQ overlay (26 land / 22 static blocks)")
    assert moved_statics and moved_land
    land_patch = {b: v for b, v in land_patch.items() if not old_hq(b)}
    static_patch = {b: v for b, v in static_patch.items() if not old_hq(b)}
    land_patch.update(changed_land)
    for block, (items, extra) in changed_statics.items():
        updated = b"".join(STATIC.pack(*item) for item in items)
        if updated != base_static(block)[0]:
            static_patch[block] = updated, extra

    payload, lookup = bytearray(), bytearray()
    for data, extra in (static_patch[b] for b in sorted(static_patch)):
        lookup.extend(INDEX.pack(len(payload) if data else -1, len(data), extra))
        payload.extend(data)
    files = {
        "mapdifl": b"".join(struct.pack("<I", b) for b in sorted(land_patch)),
        "mapdif": b"".join(land_patch[b] for b in sorted(land_patch)),
        "stadifl": b"".join(struct.pack("<I", b) for b in sorted(static_patch)),
        "stadifi": lookup,
        "stadif": payload,
    }
    output.mkdir(parents=True, exist_ok=False)
    for name, data in files.items():
        (output / f"fe-{name}1.mul").write_bytes(data)
    print(json.dumps(dict(westwardTiles=west, center=(3022 + dx, 1082 + dy),
                          footprint=(x0 + dx, y0 + dy, x1 + dx, y1 + dy),
                          landCells=moved_land, staticObjects=moved_statics,
                          removedWoodlandStatics=removed_natural_statics, oldLandBlocks=len(old_land),
                          oldStaticBlocks=len(old_statics), landBlocks=len(land_patch),
                          staticBlocks=len(static_patch),
                          sha256={k: hashlib.sha256(v).hexdigest() for k, v in files.items()}), indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("original_overlay", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--west", type=int, required=True, help="tiles west of the first west-gate HQ")
    arguments = parser.parse_args()
    if not 0 <= arguments.west <= SOURCE[0] + FIRST_WEST_X:
        parser.error("--west places the headquarters outside map1")
    relocate(arguments.baseline, arguments.original_overlay, arguments.output, arguments.west)
