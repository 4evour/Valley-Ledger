"""Reuse exact, linked machine-table rows from the reviewed offline Wiki.

No category expansion, fuzzy item names, probabilities or missing output counts
are inferred. Shared/ambiguous linked articles remain unresolved. Original row
conditions and the machine's explanatory text travel with each related item.
"""

from __future__ import annotations

import hashlib
import re
from collections import defaultdict

from collection_articles import append_block, ordered_nodes, row_cells
from item_identity import normalized_name
from wiki_document import DocumentParser, extract_document, nearest, plain, tidy

LINKED_PAGE = re.compile(r"(?:^|/)zh/pages/(\d+)\.html(?:#.*)?$")


def linked_items(cell, by_page, names=None):
    found = set()
    for link in cell.descendants("a"):
        match = LINKED_PAGE.search(link.attrs.get("href", ""))
        if not match:
            continue
        candidates = by_page.get(match[1], set())
        if len(candidates) > 1 and names is not None:
            label = normalized_name(tidy(plain(link)))
            candidates = {i for i in candidates if normalized_name(names[i]) == label}
        if len(candidates) == 1:
            found.update(candidates)
    return found


def source_page_items(book):
    by_page = defaultdict(set)
    for item_id, item in book["items"].items():
        title = item.get("identityBinding", {}).get("articleTitle")
        if not title or item.get("coverageScope") == "item_table_row":
            continue
        for ref in item["fields"]["sources"]["sourceRefs"]:
            source = book["sources"].get(ref, {})
            if source.get("title") == title:
                by_page[str(source["pageId"])].add(item_id)
    return by_page


def machine_rows(parser):
    roots = [n for n in parser.root.descendants() if "mw-parser-output" in n.classes]
    if len(roots) != 1:
        raise ValueError("Machine article has no unique content root")
    for table in ordered_nodes(roots[0]):
        if table.tag != "table":
            continue
        rows = [r for r in table.descendants("tr") if nearest(r, "table") is table]
        if not rows:
            continue
        headers = [tidy(plain(c)) for c in row_cells(rows[0])]
        if "原料" not in headers or not any(h in headers for h in ["产物", "名称"]):
            continue
        # Recipe tables with unlock columns describe building a machine, not
        # running it. A time column is required to identify a processing table.
        if any(h in headers for h in ["配方来源", "食谱来源"]):
            continue
        if not any("时间" in h for h in headers):
            continue
        input_col = headers.index("原料")
        output_col = headers.index("产物" if "产物" in headers else "名称")
        for row_index, row in enumerate(rows[1:], 1):
            cells = row_cells(row)
            if len(cells) != len(headers) or any(
                c.attrs.get("rowspan", "1") != "1" or c.attrs.get("colspan", "1") != "1"
                for c in cells
            ):
                yield None, row_index
                continue
            values = [
                f"{header}：{tidy(plain(cell))}"
                for header, cell in zip(headers, cells)
                if header not in {"图片", "图像", "描述", "游戏描述"}
                and tidy(plain(cell))
            ]
            yield (cells[input_col], cells[output_col], "\n".join(values)), row_index


def add_machine_relations(book, snapshot, index, source_metadata):
    by_page = source_page_items(book)
    names = {i: item["name"] for i, item in book["items"].items()}
    index_by_id = {str(p["id"]): p for p in index}
    used_inputs, used_outputs = set(), set()
    accepted, skipped, machine_pages = 0, 0, 0
    for page_id, items in list(by_page.items()):
        if len(items) != 1 or not next(iter(items)).startswith("(BC)"):
            continue
        machine_id = next(iter(items))
        page = index_by_id.get(page_id)
        if page is None:
            continue
        raw = (snapshot / "content/zh/pages" / f"{page_id}.html").read_bytes()
        parser = DocumentParser()
        parser.feed(raw.decode("utf-8"))
        rows = list(machine_rows(parser))
        if not rows:
            continue
        machine_pages += 1
        source_id, source = source_metadata(page, raw, parser)
        if source.get("renderedSha256") != hashlib.sha256(raw).hexdigest():
            raise ValueError("Machine source checksum disagrees")
        blocks, warnings = extract_document(raw.decode("utf-8"))
        if warnings:
            skipped += len(rows)
            book["diagnostics"].append(
                {"kind": "machine_relation_upstream_errors", "pageId": page_id}
            )
            continue
        context = "\n".join(
            b["text"]
            for b in blocks
            if b["kind"] == "text"
            and (
                b["field"] in {"overview", "processing", "uses"}
                or b["heading"].split(" / ")[0]
                in {"注意", "注意事项", "机制", "特殊规则"}
            )
        )
        footnotes = []
        for reference_list in parser.root.descendants("ol"):
            if "references" not in reference_list.classes:
                continue
            footnotes.extend(
                f"[{number}] {tidy(plain(note))}"
                for number, note in enumerate(
                    (
                        n
                        for n in reference_list.descendants("li")
                        if nearest(n, "ol") is reference_list
                    ),
                    1,
                )
            )
        if footnotes:
            context += "\n原文参考与注释：\n" + "\n".join(footnotes)
        for row, row_index in rows:
            if row is None:
                skipped += 1
                continue
            input_cell, output_cell, text = row
            input_ids = linked_items(input_cell, by_page, names) - {machine_id}
            output_ids = linked_items(output_cell, by_page, names) - {machine_id}
            if not input_ids and not output_ids:
                skipped += 1
                continue
            accepted += 1
            book["sources"][source_id] = source
            for field, related in [
                ("processing", input_ids),
                ("acquisition", output_ids),
            ]:
                for item_id in related:
                    fields = book["items"][item_id]["fields"]
                    if context:
                        append_block(
                            fields,
                            field,
                            context,
                            f"{source['title']} / 机器说明与条件",
                            source_id,
                        )
                    append_block(
                        fields,
                        field,
                        "机器：" + book["items"][machine_id]["name"] + "\n" + text,
                        f"{source['title']} / 原表第{row_index}行",
                        source_id,
                        "table",
                    )
                    append_block(
                        fields,
                        "sources",
                        "加工关系摘自原机器页的明确链接表格行，保留原料、产物、时间和原文条件；共用页需名称唯一吻合，通用类别未扩展到具体物品，未推算概率或未列出的产出数量。",
                        f"{source['title']} / 加工关系来源",
                        source_id,
                    )
                    (used_inputs if field == "processing" else used_outputs).add(
                        item_id
                    )
    book["machineCompilation"] = {
        "method": "unique_linked_page_machine_table_rows",
        "machinePages": machine_pages,
        "acceptedRows": accepted,
        "skippedRows": skipped,
        "inputItemsWithProcessing": len(used_inputs),
        "outputItemsWithAcquisition": len(used_outputs),
        "categoryExpansion": False,
        "sharedPageRequiresUniqueVisibleName": True,
        "sourceFootnotesRetained": True,
        "inferredOutputCounts": False,
        "originalConditionsPreserved": True,
    }
