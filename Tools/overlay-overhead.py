#!/usr/bin/env python3
"""Compare user-provided, matched single-process frame-time CSVs; never starts a capture."""
import argparse
import csv
import math
import statistics
from pathlib import Path

SCENARIOS = ("hidden", "overlay-only", "overlay-and-capture")


def analyze(path, column, hitch_ms):
    with path.open(encoding="utf-8-sig", newline="") as source:
        reader = csv.DictReader(source)
        if not reader.fieldnames or reader.fieldnames.count(column) != 1:
            raise ValueError(f"{path.name}: expected exactly one {column!r} column")
        values = []
        for index, row in enumerate(reader, 2):
            if index > 2_000_001:
                raise ValueError(f"{path.name}: too many rows")
            try:
                value = float(row[column])
            except (ValueError, TypeError):
                raise ValueError(f"{path.name}: invalid frame time at row {index}") from None
            if not math.isfinite(value) or value <= 0:
                raise ValueError(f"{path.name}: nonpositive or nonfinite frame time at row {index}")
            values.append(value)
    if len(values) < 120:
        raise ValueError(f"{path.name}: at least 120 frames are required")
    values.sort()
    p = lambda percentile: values[math.ceil(percentile * len(values)) - 1]
    hitches = sum(value > hitch_ms for value in values)
    return len(values), 1000 / statistics.mean(values), p(.95), p(.99), hitches, 100 * hitches / len(values)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("paths", nargs=3, type=Path, metavar="CSV",
                        help="in order: hidden, overlay only, overlay + RMPCS capture")
    parser.add_argument("--column", required=True, help="exact column name, in milliseconds")
    parser.add_argument("--hitch-ms", type=float, default=25.0)
    args = parser.parse_args()
    if not math.isfinite(args.hitch_ms) or args.hitch_ms <= 0:
        parser.error("--hitch-ms must be finite and greater than zero")
    try:
        paths = [path.resolve(strict=True) for path in args.paths]
        if len(set(paths)) != 3:
            raise ValueError("provide three different capture files")
        results = [analyze(path, args.column, args.hitch_ms) for path in paths]
    except (OSError, ValueError) as error:
        parser.error(str(error))
    print(f"Scenario              Frames     FPS  P95 ms  P99 ms   >{args.hitch_ms:g} ms")
    for label, (count, fps, p95, p99, hitches, rate) in zip(SCENARIOS, results):
        print(f"{label:<20} {count:>7}  {fps:>6.1f}  {p95:>6.2f}  {p99:>6.2f}  {hitches:>7} ({rate:.2f}%)")


if __name__ == "__main__":
    main()
