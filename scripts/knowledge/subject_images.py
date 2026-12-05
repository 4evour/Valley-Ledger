"""Read only the primary subject images immediately below an item infobox title."""

from __future__ import annotations

from wiki_document import nearest
from collection_articles import row_cells


def primary_images(parser):
    boxes = [
        n
        for n in parser.root.descendants()
        if n.attrs.get("id") == "infoboxborder" or "infoboxborder" in n.classes
    ]
    if len(boxes) != 1:
        return []
    table = next(boxes[0].descendants("table"), None)
    if table is None:
        return []
    seen_header = False
    for row in table.descendants("tr"):
        if nearest(row, "table") is not table:
            continue
        cells = row_cells(row)
        if any(
            c.attrs.get("id") == "infoboxheader" or "infoboxheader" in c.classes
            for c in cells
        ):
            seen_header = True
            continue
        if not seen_header:
            continue
        # Do not examine ingredient, sale, flavor or product rows for identity.
        if len(cells) != 1 or any(
            c.attrs.get("id") in {"infoboxdetail", "infoboxsection"}
            or c.classes & {"infoboxdetail", "infoboxsection"}
            for c in cells
        ):
            return []
        return [
            {"label": i.attrs.get("alt", ""), "src": i.attrs.get("src", "")}
            for i in row.descendants("img")
        ]
    return []
