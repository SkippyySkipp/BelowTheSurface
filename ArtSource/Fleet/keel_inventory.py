"""Build the Steam Inventory definitions offline. This script never uploads anything.

Run with --app-id YOUR_PARTNER_ID --check to validate, or add --output FILE
instead to write JSON. Without either option the schema goes to stdout.
Review ID reservations and pricing before publishing in Steamworks. Leave
KeelInventory.PartnerAppId at zero until the matching schema has been tested.

https://partner.steamgames.com/doc/features/inventory/schema
"""

import argparse
import json
import sys
from pathlib import Path


MARK, PACK, CHEST, PAINT, RETURN = 710000, 710010, 710020, 711000, 713000
PACKS = ((2, 400), (5, 1000), (8, 1500), (11, 2000),
         (40, 7000), (60, 10000), (125, 20000))
WEIGHTS = (56,) * 40 + (40,) * 28 + (24,) * 20 + (15,) * 8 + (10,) * 4


def definition(number, kind, name, **fields):
    return dict(itemdefid=number, type=kind, name=name, keel_schema="fleet-v1",
                tradable=False, marketable=False, store_hidden=True, **fields)


def build(app_id):
    if not 0 < app_id <= 0xFFFFFFFF or app_id == 480:
        raise ValueError("Supply your Steam partner App ID. Zero and Spacewar are disabled.")
    # Steam requires a price on bundle contents for revenue allocation. Only the
    # seven explicitly priced bundles are offered by the in-game shop.
    items = [definition(MARK, "item", "Keelmark", auto_stack=True, price="1;USD200",
                        description="One Steam Keelmark opens one fleet paint chest.")]
    for index, (quantity, cents) in enumerate(PACKS):
        items.append(definition(PACK + index, "bundle", f"{quantity} Keelmarks",
                                bundle=f"{MARK}x{quantity}", use_bundle_price=True,
                                price=f"1;USD{cents}",
                                description=f"{quantity} Steam Keelmarks for fleet paint chests."))
    for chest in range(10):
        first = chest * 100 + 1
        drops = ";".join(f"{PAINT + first + i}x{w}" for i, w in enumerate(WEIGHTS))
        items.append(definition(CHEST + chest, "generator", f"Fleet paint chest {chest + 1}",
                                exchange=str(MARK), bundle=drops))
        for design in range(first, first + 100):
            paint = PAINT + design
            items.append(definition(paint, "item", f"Fleet paint #{design:04d}",
                                    auto_stack=True, description="Cosmetic boat finish."))
            # Requiring two copies in the recipe prevents recycling the last
            # design even when another device acts on a stale inventory.
            items.append(definition(RETURN + design, "bundle", f"Recycle spare #{design:04d}",
                                    exchange=f"{paint}x2", bundle=f"{paint};{MARK}"))
    verify(items)
    return {"appid": app_id, "items": items}


def verify(items):
    by_id = {item["itemdefid"]: item for item in items}
    if len(by_id) != 2018 or len(items) != len(by_id):
        raise ValueError("Unexpected item count or overlapping IDs")
    if any(not 0 < i < 1_000_000 or item["tradable"] or item["marketable"]
           for i, item in by_id.items()):
        raise ValueError("Invalid inventory definition")
    if {i for i, item in by_id.items() if "price" in item} != {MARK, *range(PACK, PACK + 7)}:
        raise ValueError("Only the currency and its bundles may have prices")
    for index, (quantity, cents) in enumerate(PACKS):
        pack = by_id[PACK + index]
        if (not pack["use_bundle_price"] or pack["price"] != f"1;USD{cents}"
                or pack["bundle"] != f"{MARK}x{quantity}"):
            raise ValueError("Pack price or contents mismatch")
    for chest in range(10):
        entry = by_id[CHEST + chest]
        drops = [tuple(map(int, row.split("x"))) for row in entry["bundle"].split(";")]
        first = PAINT + chest * 100 + 1
        if (entry["exchange"] != str(MARK) or len(drops) != 100
                or sum(weight for _, weight in drops) != 4000
                or drops != list(zip(range(first, first + 100), WEIGHTS))):
            raise ValueError(f"Incorrect pool for chest {chest + 1}")
        for paint, _ in drops:
            spare = by_id[RETURN + paint - PAINT]
            if (by_id[paint]["type"] != "item" or spare["exchange"] != f"{paint}x2"
                    or spare["bundle"] != f"{paint};{MARK}"):
                raise ValueError("Spare exchange must retain a copy and return one mark")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app-id", required=True, type=int)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check", action="store_true")
    mode.add_argument("--output", type=Path)
    args = parser.parse_args()
    try:
        schema = build(args.app_id)
    except ValueError as exc:
        parser.error(str(exc))
    if args.check:
        print("Validated 7 packs, 10 pools, 1000 finishes and 1000 spare exchanges.")
        return
    payload = json.dumps(schema, indent=2) + "\n"
    if args.output:
        args.output.write_text(payload, encoding="utf-8")
    else:
        sys.stdout.write(payload)


if __name__ == "__main__":
    main()
