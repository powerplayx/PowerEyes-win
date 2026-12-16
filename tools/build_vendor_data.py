"""Build the compact offline MAC-vendor table bundled into PowerEyes.

Sources (public IEEE Registration Authority listings):
  https://standards-oui.ieee.org/oui/oui.csv       (MA-L, 24-bit)
  https://standards-oui.ieee.org/oui28/mam.csv     (MA-M, 28-bit)
  https://standards-oui.ieee.org/oui36/oui36.csv   (MA-S, 36-bit)

Usage: python tools/build_vendor_data.py artifacts resources/vendor.tsv.gz
"""
import csv
import gzip
import os
import re
import sys


def load(path, expected_len):
    table = {}
    if not os.path.exists(path):
        print("missing", path)
        return table
    with open(path, "r", encoding="utf-8-sig", newline="") as fh:
        for row in csv.DictReader(fh):
            prefix = (row.get("Assignment") or "").strip().upper()
            org = (row.get("Organization Name") or "").strip()
            if len(prefix) != expected_len or not re.fullmatch(r"[0-9A-F]+", prefix) or not org:
                continue
            table.setdefault(prefix, org)
    print("%s: %d prefixes (%d bit)" % (os.path.basename(path), len(table), expected_len * 4))
    return table


def main():
    src = sys.argv[1] if len(sys.argv) > 1 else "artifacts"
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join("resources", "vendor.tsv.gz")
    table = {}
    table.update(load(os.path.join(src, "oui.csv"), 6))
    table.update(load(os.path.join(src, "ma-m.csv"), 7))
    table.update(load(os.path.join(src, "ma-s.csv"), 9))
    lines = "".join("%s\t%s\n" % (k, v) for k, v in sorted(table.items()))
    os.makedirs(os.path.dirname(out) or ".", exist_ok=True)
    with gzip.GzipFile(filename=out, mode="wb", compresslevel=9, mtime=0) as fh:
        fh.write(lines.encode("utf-8"))
    print("wrote %s: %d prefixes, %.0f KB compressed (%.1f MB raw)" % (
        out, len(table), os.path.getsize(out) / 1024.0, len(lines) / 1048576.0))


if __name__ == "__main__":
    main()
