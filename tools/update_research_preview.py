"""Refresh only the price snapshot in docs/previews/research-map.html.

The alternative arrangement lives in the HTML, never in the playable map. Reject
structural drift rather than linking old coordinates to new node definitions.
Use --check in read-only mode after editing the board or preview.
"""
import argparse
import json
from itertools import combinations
from math import dist
from pathlib import Path

from check_v11_balance import EGG, GEMS, NODES


PREVIEW = Path(__file__).resolve().parents[1] / "docs/previews/research-map.html"
CURRENCIES = ["gem.garnet", "gem.topaz", "gem.amethyst", "gem.sapphire", "gem.diamond", "gem.dragon"]


def check_geometry(rows):
    # Coordinates follow the preview convention of 100 units per existing grid cell.
    xy = [r["point"] for r in rows]
    egg = len(rows) - 1
    anchor = next(i for i, r in enumerate(rows) if r["code"] == "cursor.attack.05")
    links = [(p, i) for i, r in enumerate(rows) for p in r["parents"]] + [(anchor, egg)]

    def cross(i, j, k):
        x, y = xy[i]
        u, v = xy[j]
        a, b = xy[k]
        return (u - x) * (b - y) - (v - y) * (a - x)

    for i, j in combinations(range(len(rows)), 2):
        if dist(xy[i], xy[j]) < (200 if j == egg else 120):
            raise ValueError(f"Insufficient spacing between {i} and {j}")
    for (a, b), (c, d) in combinations(links, 2):
        if cross(a, b, c) * cross(a, b, d) < 0 and cross(c, d, a) * cross(c, d, b) < 0:
            raise ValueError(f"Crossed links {a}→{b}, {c}→{d}")
    for i, j in links:
        x, y = xy[i]
        u, v = xy[j]
        for k, (a, b) in enumerate(xy):
            if k in (i, j):
                continue
            t = ((a - x) * (u - x) + (b - y) * (v - y)) / ((u - x) ** 2 + (v - y) ** 2)
            if 0 < t < 1 and abs(cross(i, j, k)) < (130 if k == egg else 60) * dist(xy[i], xy[j]):
                raise ValueError(f"Link {i}→{j} touches node {k}")
    original = [r["original"] for r in rows[:-1]]

    def span(points):
        return [max(values) - min(values) for values in zip(*points)]

    factors = [a / b for a, b in zip(span(xy[:-1]), span(original))]
    print(f"{len(rows)-1} placements + egg, {len(links)-1} prerequisites + egg guide, "
          f"width ×{factors[0]:.3f}, height ×{factors[1]:.3f}, no intersections")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Report stale prices without writing")
    args = parser.parse_args()
    header, delim, rest = PREVIEW.read_text(encoding="utf-8").partition('<script type="application/json" id="data">')
    original, end, footer = rest.partition("</script>")
    rows = json.loads(original)
    if not end or GEMS != CURRENCIES or rows[-1]["id"] != "egg" or set(NODES) != {r["id"] for r in rows[:-1]}:
        raise ValueError("Preview and game no longer share a layout catalog")
    for row in rows[:-1]:
        code, costs, before, need, _ = NODES[row["id"]]
        if (code, before, need) != (row["code"], [rows[i]["id"] for i in row["parents"]], row["need"]):
            raise ValueError(f"Definition or dependencies changed for {row['id']}")
        row["cost"] = costs
    rows[-1]["cost"] = [EGG]
    check_geometry(rows)
    data = "[\n" + ",\n".join(json.dumps(r, separators=(",", ":"), ensure_ascii=False)
                              for r in rows).replace("</", "<\\/") + "\n]"
    if data == original:
        print("Price snapshot is current.")
    elif args.check:
        raise SystemExit("Refresh with python3 -B tools/update_research_preview.py")
    else:
        PREVIEW.write_text(header + delim + data + end + footer, encoding="utf-8")
        print("Updated the HTML price snapshot.")


if __name__ == "__main__":
    main()
