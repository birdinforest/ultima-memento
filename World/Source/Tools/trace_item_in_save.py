#!/usr/bin/env python3
"""
trace_item_in_save.py

Read-only CLI: locate item serial(s) in shard Saves (Items.tdb/idx/bin) and report
parent chain, immediate container (type + name), and world/ nesting location.

Reuse parsers from analyze_character_backup.py (same directory).

Usage (from repo root or World/):
  python3 World/Source/Tools/trace_item_in_save.py \\
    --saves World/Saves \\
    --serial 0x4084F0CB

  python3 World/Source/Tools/trace_item_in_save.py \\
    --saves Backups/Automatic/Backup\\(1-12-2026-16-49-55\\)/ \\
    --serial 0x4084F0CB \\
    --serial 0x404CFAAF

Prefer a quiescent Saves copy (server stopped or snapshot) to avoid torn reads.
Hex serials use digits 0-9 and A-F only (letter O is not valid — use zero 0).
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Dict, List, Optional, Set, Tuple

TOOLS_DIR = Path(__file__).resolve().parent
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from analyze_character_backup import (  # noqa: E402
    _scan_mobile_name,
    parse_item_record,
    read_idx,
    read_tdb,
)

MAP_LABELS = {
    0: "Felucca",
    1: "Trammel",
    2: "Ilshenar",
    3: "Malas",
    4: "Tokuno",
    5: "TerMur",
    127: "Internal",
}


def default_saves_path() -> Path:
    # World/Source/Tools -> World/Saves
    return Path(__file__).resolve().parents[2] / "Saves"


def parse_serial(text: str) -> int:
    raw = text.strip()
    if raw.lower().startswith("0x"):
        digits = raw[2:].replace("_", "").replace(" ", "")
        if not digits:
            raise ValueError(f"Empty hex serial after 0x: {text!r}")
        bad = [c for c in digits if c.upper() not in "0123456789ABCDEF"]
        if bad:
            hint = ""
            if any(c in "Oo" for c in bad):
                hint = " — use digit 0, not letter O"
            raise ValueError(
                f"Invalid hex serial {text!r}: invalid character(s) {sorted(set(bad))}{hint}"
            )
        return int(digits, 16)
    if not raw.isdigit():
        raise ValueError(
            f"Invalid serial {text!r}: use 0x........ (hex) or decimal digits."
        )
    return int(raw)


def format_serial(serial: int) -> str:
    return f"0x{serial & 0xFFFFFFFF:08X}"


def format_name(name: Optional[str]) -> str:
    if name is None or name == "":
        return "(no custom name)"
    return name


def format_map_label(map_id: Optional[int]) -> str:
    if map_id is None:
        return "unknown map"
    return MAP_LABELS.get(map_id, f"map#{map_id}")


def format_xyz(props: Dict[str, Any]) -> str:
    x, y, z = props.get("x"), props.get("y"), props.get("z")
    if x is None and y is None and z is None:
        return "—"
    return f"{x}, {y}, {z}"


def load_item_world(saves: Path) -> Tuple[
    Dict[int, Dict[str, Any]],
    Dict[int, int],
    Dict[int, List[int]],
    Dict[int, Dict[str, Any]],
]:
    """Returns serial_to_entry, parent_map, children_map, item_props."""
    items_dir = saves / "Items"
    tdb_path = items_dir / "Items.tdb"
    idx_path = items_dir / "Items.idx"
    bin_path = items_dir / "Items.bin"

    item_types = read_tdb(str(tdb_path))
    idx_entries = read_idx(str(idx_path))
    bin_data = bin_path.read_bytes()

    serial_to_entry: Dict[int, Dict[str, Any]] = {}
    for type_id, serial, pos, length in idx_entries:
        type_full = item_types[type_id] if 0 <= type_id < len(item_types) else "Unknown"
        serial_to_entry[serial] = {
            "type_full": type_full,
            "type_short": type_full.rsplit(".", 1)[-1] if "." in type_full else type_full,
            "pos": pos,
            "length": length,
        }

    parent_map: Dict[int, int] = {}
    children_map: Dict[int, List[int]] = {}
    item_props: Dict[int, Dict[str, Any]] = {}

    for serial, entry in serial_to_entry.items():
        pos = entry["pos"]
        length = entry["length"]
        if pos < 0 or pos + length > len(bin_data):
            item_props[serial] = {"_parse_error": "out of bounds blob"}
            continue
        chunk = bin_data[pos : pos + length]
        try:
            parsed, _ = parse_item_record(chunk)
            item_props[serial] = parsed
            parent = parsed.get("parent")
            if parent is not None and parent != 0:
                parent_map[serial] = parent
                children_map.setdefault(parent, []).append(serial)
            for child_serial in parsed.get("children") or []:
                if child_serial not in parent_map:
                    parent_map[child_serial] = serial
                children_map.setdefault(serial, []).append(child_serial)
        except Exception as exc:
            item_props[serial] = {"_parse_error": str(exc)}

    return serial_to_entry, parent_map, children_map, item_props


def load_mobile_index(saves: Path) -> Tuple[Set[int], Dict[int, str]]:
    mobiles_dir = saves / "Mobiles"
    idx_path = mobiles_dir / "Mobiles.idx"
    bin_path = mobiles_dir / "Mobiles.bin"
    if not idx_path.is_file() or not bin_path.is_file():
        return set(), {}

    bin_data = bin_path.read_bytes()
    mobile_serials: Set[int] = set()
    names: Dict[int, str] = {}

    for _type_id, serial, pos, length in read_idx(str(idx_path)):
        mobile_serials.add(serial)
        if pos < 0 or pos + length > len(bin_data):
            continue
        chunk = bin_data[pos : pos + length]
        name = _scan_mobile_name(chunk)
        if name:
            names[serial] = name

    return mobile_serials, names


def classify_parent(
    parent_serial: Optional[int],
    serial_to_entry: Dict[int, Dict[str, Any]],
    mobile_serials: Set[int],
) -> str:
    if parent_serial is None or parent_serial == 0:
        return "world"
    if parent_serial in mobile_serials:
        return "mobile"
    if parent_serial in serial_to_entry:
        return "item"
    return "unknown"


def node_summary(
    serial: int,
    serial_to_entry: Dict[int, Dict[str, Any]],
    item_props: Dict[int, Dict[str, Any]],
    mobile_serials: Set[int],
    mobile_names: Dict[int, str],
) -> Dict[str, Any]:
    entry = serial_to_entry.get(serial)
    props = item_props.get(serial, {})
    kind = "mobile" if serial in mobile_serials else "item"
    if entry is None and serial not in mobile_serials:
        kind = "unknown"

    out: Dict[str, Any] = {
        "serial": format_serial(serial),
        "kind": kind,
        "type": entry["type_short"] if entry else None,
        "type_full": entry["type_full"] if entry else None,
        "name": props.get("name"),
        "display_name": format_name(props.get("name")),
        "hue": props.get("hue"),
        "layer": props.get("layer"),
        "map": props.get("map"),
        "map_label": format_map_label(props.get("map")),
        "xyz": format_xyz(props),
        "parse_error": props.get("_parse_error"),
    }

    if kind == "mobile":
        out["mobile_name"] = mobile_names.get(serial)

    return out


def build_parent_chain(
    serial: int,
    parent_map: Dict[int, int],
    serial_to_entry: Dict[int, Dict[str, Any]],
    item_props: Dict[int, Dict[str, Any]],
    mobile_serials: Set[int],
    mobile_names: Dict[int, str],
) -> List[Dict[str, Any]]:
    chain: List[Dict[str, Any]] = []
    seen: Set[int] = set()
    cur: Optional[int] = serial
    while cur is not None and cur not in seen:
        seen.add(cur)
        chain.append(
            node_summary(
                cur, serial_to_entry, item_props, mobile_serials, mobile_names
            )
        )
        cur = parent_map.get(cur)
    return chain


def find_root_world_holder(
    serial: int,
    parent_map: Dict[int, int],
    mobile_serials: Set[int],
) -> Tuple[str, int]:
    """Walk parents; return (holder_kind, holder_serial) for world summary."""
    seen: Set[int] = set()
    cur = serial
    while cur not in seen:
        seen.add(cur)
        parent = parent_map.get(cur)
        if parent is None or parent == 0:
            return "world", cur
        if parent in mobile_serials:
            return "mobile", parent
        cur = parent
    return "unknown", cur


def describe_location(
    serial: int,
    parent_map: Dict[int, int],
    serial_to_entry: Dict[int, Dict[str, Any]],
    item_props: Dict[int, Dict[str, Any]],
    mobile_serials: Set[int],
    mobile_names: Dict[int, str],
    immediate_container: Optional[Dict[str, Any]],
) -> Dict[str, Any]:
    props = item_props.get(serial, {})
    parent_serial = parent_map.get(serial)
    parent_kind = classify_parent(parent_serial, serial_to_entry, mobile_serials)

    holder_kind, holder_serial = find_root_world_holder(
        serial, parent_map, mobile_serials
    )

    loc: Dict[str, Any] = {
        "nesting": None,
        "relative_xyz": format_xyz(props),
        "relative_map": format_map_label(props.get("map")),
    }

    if parent_kind == "mobile" and parent_serial is not None:
        mname = mobile_names.get(parent_serial, "?")
        layer = props.get("layer")
        layer_hint = f"layer={layer}" if layer else "container/inventory"
        loc["nesting"] = (
            f"On mobile {mname} ({format_serial(parent_serial)}), {layer_hint}"
        )
    elif parent_kind == "item" and immediate_container:
        loc["nesting"] = (
            f"Inside container {immediate_container['serial']} "
            f"({immediate_container.get('type') or '?'}) "
            f"{immediate_container.get('display_name')}"
        )
    elif parent_serial is None or parent_serial == 0:
        loc["nesting"] = "Top-level (no parent in save)"
    else:
        loc["nesting"] = f"Parent {format_serial(parent_serial)} ({parent_kind})"

    holder_props = item_props.get(holder_serial, {})
    if holder_kind == "mobile":
        loc["world_summary"] = (
            f"Ultimate holder: mobile "
            f"{mobile_names.get(holder_serial, '?')} ({format_serial(holder_serial)})"
        )
    elif holder_kind == "world" or (holder_kind == "item" and holder_serial == serial):
        if holder_props.get("x") is not None or holder_props.get("map") is not None:
            loc["world_summary"] = (
                f"World: {format_map_label(holder_props.get('map'))} "
                f"at {format_xyz(holder_props)}"
            )
        else:
            loc["world_summary"] = "World: coordinates not present on this item record"
    else:
        root_props = item_props.get(holder_serial, {})
        loc["world_summary"] = (
            f"Root container/world item {format_serial(holder_serial)}: "
            f"{format_map_label(root_props.get('map'))} at {format_xyz(root_props)}"
        )

    return loc


def trace_serial(
    serial: int,
    serial_to_entry: Dict[int, Dict[str, Any]],
    parent_map: Dict[int, int],
    children_map: Dict[int, List[int]],
    item_props: Dict[int, Dict[str, Any]],
    mobile_serials: Set[int],
    mobile_names: Dict[int, str],
) -> Dict[str, Any]:
    if serial not in serial_to_entry:
        return {
            "serial": format_serial(serial),
            "status": "NOT_IN_IDX",
            "message": "Serial not found in Items.idx (deleted or never saved).",
        }

    entry = serial_to_entry[serial]
    props = item_props.get(serial, {})
    parent_serial = parent_map.get(serial)

    immediate_container: Optional[Dict[str, Any]] = None
    if parent_serial is not None and parent_serial in serial_to_entry:
        p_props = item_props.get(parent_serial, {})
        p_entry = serial_to_entry[parent_serial]
        immediate_container = {
            "serial": format_serial(parent_serial),
            "type": p_entry["type_short"],
            "type_full": p_entry["type_full"],
            "name": p_props.get("name"),
            "display_name": format_name(p_props.get("name")),
            "child_count": len(children_map.get(parent_serial, [])),
        }
    elif parent_serial is not None and parent_serial in mobile_serials:
        immediate_container = {
            "serial": format_serial(parent_serial),
            "type": "Mobile",
            "type_full": "Server.Mobile",
            "name": mobile_names.get(parent_serial),
            "display_name": mobile_names.get(parent_serial) or format_serial(parent_serial),
            "child_count": len(children_map.get(parent_serial, [])),
        }

    chain = build_parent_chain(
        serial,
        parent_map,
        serial_to_entry,
        item_props,
        mobile_serials,
        mobile_names,
    )

    location = describe_location(
        serial,
        parent_map,
        serial_to_entry,
        item_props,
        mobile_serials,
        mobile_names,
        immediate_container,
    )

    return {
        "serial": format_serial(serial),
        "status": "FOUND",
        "type": entry["type_short"],
        "type_full": entry["type_full"],
        "name": props.get("name"),
        "display_name": format_name(props.get("name")),
        "hue": props.get("hue"),
        "parse_error": props.get("_parse_error"),
        "immediate_container": immediate_container,
        "parent_chain": chain,
        "location": location,
        "direct_children_count": len(children_map.get(serial, [])),
    }


def print_human(result: Dict[str, Any]) -> None:
    print(f"\n{'=' * 60}")
    print(f"Serial: {result['serial']}")
    if result.get("status") != "FOUND":
        print(f"Status: {result['status']}")
        if result.get("message"):
            print(result["message"])
        return

    print("Status: FOUND")
    print(f"Type:   {result['type']} ({result['type_full']})")
    print(f"Name:   {result['display_name']}")
    print(f"Hue:    {result.get('hue')}")
    if result.get("parse_error"):
        print(f"WARNING parse: {result['parse_error']}")

    ic = result.get("immediate_container")
    if ic:
        print("\nImmediate container:")
        print(f"  Serial: {ic['serial']}")
        print(f"  Type:   {ic.get('type')}")
        if ic.get("type_full"):
            print(f"          ({ic['type_full']})")
        print(f"  Name:   {ic.get('display_name')}")
        if "child_count" in ic:
            print(f"  Items in container: {ic['child_count']}")
    else:
        print("\nImmediate container: (none — top-level or parent not in Items.idx)")

    loc = result.get("location") or {}
    print("\nLocation:")
    print(f"  {loc.get('nesting')}")
    print(f"  {loc.get('world_summary')}")
    if loc.get("relative_xyz") and loc.get("relative_xyz") != "—":
        print(
            f"  Relative coords on record: {loc.get('relative_xyz')} "
            f"({loc.get('relative_map')})"
        )

    print("\nParent chain (item → … → root):")
    for i, node in enumerate(result.get("parent_chain") or []):
        prefix = "  " if i == 0 else "  ↑ "
        label = node.get("type") or node.get("kind")
        extra = node.get("display_name")
        if node.get("kind") == "mobile" and node.get("mobile_name"):
            extra = node["mobile_name"]
        print(
            f"{prefix}[{i}] {node['serial']}  {label}  {extra}  "
            f"({node.get('map_label')} {node.get('xyz')})"
        )


def main() -> int:
    parser = argparse.ArgumentParser(
        description="Trace item serial(s) in Memento/RunUO Saves (read-only)."
    )
    parser.add_argument(
        "--saves",
        type=Path,
        default=None,
        help=f"Path to Saves or backup root (default: {default_saves_path()})",
    )
    parser.add_argument(
        "--serial",
        action="append",
        required=True,
        help="Item serial: 0x........ hex (0-9, A-F) or decimal. Repeatable.",
    )
    parser.add_argument("--json", action="store_true", help="Emit JSON only.")
    args = parser.parse_args()

    saves = (args.saves if args.saves is not None else default_saves_path()).resolve()

    for rel in ("Items/Items.tdb", "Items/Items.idx", "Items/Items.bin"):
        if not (saves / rel).is_file():
            print(f"Missing required file: {saves / rel}", file=sys.stderr)
            return 1

    try:
        serials = [parse_serial(s) for s in args.serial]
    except ValueError as exc:
        print(f"Error: {exc}", file=sys.stderr)
        return 2

    print(f"Reading Saves: {saves}", file=sys.stderr)

    serial_to_entry, parent_map, children_map, item_props = load_item_world(saves)
    mobile_serials, mobile_names = load_mobile_index(saves)

    print(
        f"Indexed items: {len(serial_to_entry)}, mobiles: {len(mobile_serials)}",
        file=sys.stderr,
    )

    results = [
        trace_serial(
            s,
            serial_to_entry,
            parent_map,
            children_map,
            item_props,
            mobile_serials,
            mobile_names,
        )
        for s in serials
    ]

    if args.json:
        print(json.dumps(results, indent=2, ensure_ascii=False))
    else:
        for r in results:
            print_human(r)
        print()

    return 0


if __name__ == "__main__":
    raise SystemExit(main())