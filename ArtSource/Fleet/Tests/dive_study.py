"""Summarize -diveStudy Unity logs. No upload, and no account identifiers."""
import argparse
import csv
from pathlib import Path
import re
import sys

EVENT = re.compile(r"\[DiveStudy\] ([a-f0-9]+) ([\d.,]+)s (\w+) sales=(\d+) run=(\w+)")

def results(paths):
    for number, path in enumerate(paths, 1):
        sessions = {}
        with path.open(encoding="utf-8", errors="replace") as log:
            for line in log:
                hit = EVENT.search(line)
                if not hit:
                    continue
                key, stamp, action, sales, stage = hit.groups()
                elapsed = float(stamp.replace(",", "."))
                row = sessions.setdefault(key, {"log": number, "session": key})
                if action == "start":
                    row["prior_sales"] = int(sales)
                if action == "water" and "sale" in row:
                    row.setdefault("second_entry", elapsed)
                if action == "catch" and "second_entry" in row:
                    row.setdefault("second_catch", elapsed)
                if action == "landed":
                    row["route"] = stage
                row.setdefault(action, elapsed)
        for row in sessions.values():
            if "prior_sales" not in row:
                continue
            start = row.pop("start")
            for field in ("water", "catch", "sale", "second_entry", "second_catch", "landed"):
                if field in row:
                    row[field] = round(row[field] - start, 1)
            yield row

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("logs", nargs="+", type=Path)
    columns = "log session prior_sales water catch sale second_entry second_catch landed route".split()
    writer = csv.DictWriter(sys.stdout, columns, extrasaction="ignore", lineterminator="\n")
    writer.writeheader()
    writer.writerows(results(parser.parse_args().logs))
