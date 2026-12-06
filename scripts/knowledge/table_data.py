"""Expand well-formed HTML rowspans, retaining the original cell nodes."""

from __future__ import annotations

from collection_articles import row_cells
from wiki_document import nearest


def expanded_rows(table):
    pending = {}
    for row in table.descendants("tr"):
        if nearest(row, "table") is not table:
            continue
        cells = row_cells(row)
        if any(c.attrs.get("colspan", "1") != "1" for c in cells):
            pending.clear()
            yield None
            continue
        values = {}
        next_pending = {}
        for column, (cell, remaining) in pending.items():
            values[column] = cell
            if remaining > 1:
                next_pending[column] = (cell, remaining - 1)
        column = 0
        valid = True
        for cell in cells:
            while column in values:
                column += 1
            try:
                span = int(cell.attrs.get("rowspan", "1"))
                if not 1 <= span <= 256:
                    raise ValueError("Invalid rowspan")
            except ValueError:
                valid = False
                break
            values[column] = cell
            if span > 1:
                next_pending[column] = (cell, span - 1)
            column += 1
        pending = next_pending if valid else {}
        if not valid or set(values) != set(range(len(values))):
            yield None
        else:
            yield [values[i] for i in range(len(values))]
