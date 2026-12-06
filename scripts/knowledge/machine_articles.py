"""Reuse exact, linked machine-table rows from the reviewed offline Wiki.

Category expansion is restricted to reviewed Wiki rows and native categories.
No fuzzy item names, probabilities or missing output counts are inferred. Shared/ambiguous linked articles remain unresolved. Original row
conditions and the machine's explanatory text travel with each related item.
"""

from __future__ import annotations

import hashlib
import re
from collections import defaultdict

from collection_articles import append_block, ordered_nodes
from item_identity import normalized_name
from table_data import expanded_rows
from wiki_document import DocumentParser, extract_document, nearest, plain, tidy

LINKED_PAGE = re.compile(r"(?:^|/)zh/pages/(\d+)\.html(?:#.*)?$")


def linked_items(cell, by_page, names=None):
    if cell is None:
        return set()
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
        rows = list(expanded_rows(table))
        if not rows or rows[0] is None:
            continue
        headers = [tidy(plain(c)) for c in rows[0]]
        keys = [re.sub(r"\[\d+\]", "", h).replace("\n", "") for h in headers]
        if any(h in keys for h in ["配方来源", "食谱来源"]):
            continue
        time = any("时间" in h or "用时" in h for h in keys)
        input_col = next(
            (
                i
                for i, h in enumerate(keys)
                if h in {"原料", "输入", "材料", "需要", "蛋"}
            ),
            None,
        )
        output_col = next(
            (
                i
                for i, h in enumerate(keys)
                if h
                in {
                    "产物",
                    "输出",
                    "产出",
                    "产出及其概率",
                    "回收产物",
                    "会孵出",
                    "名称",
                }
            ),
            None,
        )
        aging = "名字" in keys and any("品质" in h for h in keys)
        if aging:
            input_col = output_col = keys.index("名字")
        if (
            input_col is None
            and output_col is not None
            and any("复制时间" in h for h in keys)
        ):
            input_col = output_col
        recycling = "回收产物" in keys
        if recycling and input_col is None:
            input_col = keys.index("名称")
        if output_col is None or not (time or aging or recycling):
            continue
        if input_col is None:
            if not any(h in keys for h in {"来源", "季节"}):
                continue
            # Passive producers have no inventory input.
        for row_index, cells in enumerate(rows[1:], 1):
            if cells is None or len(cells) != len(headers):
                yield None, row_index
                continue
            values = [
                f"{'原产品制作材料' if aging and header == '材料' else header}：{tidy(plain(cell))}"
                for header, cell in zip(headers, cells)
                if header
                not in {"图片", "图像", "图标", "描述", "游戏描述", "说明", "介绍"}
                and tidy(plain(cell))
            ]
            yield (
                (
                    cells[input_col] if input_col is not None else None,
                    cells[output_col],
                    "\n".join(values),
                ),
                row_index,
            )


def generic_inputs(machine_id, output_ids, cell, objects):
    """Finite reviewed Wiki machine/output pairs bounded by original categories."""
    if cell is None:
        return set(), set()
    text = tidy(plain(cell))
    category = None
    tag = None
    excluded = set()
    fruit_pairs = {
        ("(BC)12", "(O)348"),
        ("(BC)15", "(O)344"),
        ("(BC)Dehydrator", "(O)DriedFruit"),
    }
    if (
        len(output_ids) == 1
        and (machine_id, next(iter(output_ids))) in fruit_pairs
        and "水果" in text
    ):
        category = -79
        if machine_id == "(BC)Dehydrator":
            excluded.add("(O)398")
    elif (
        machine_id in {"(BC)12", "(BC)15"}
        and output_ids & {"(O)350", "(O)342"}
        and "蔬菜" in text
    ):
        category = -75
    elif (
        machine_id == "(BC)Dehydrator"
        and "(O)DriedMushrooms" in output_ids
        and "蘑菇" in text
    ):
        tag = "edible_mushroom"
        excluded.add("(O)420")
    elif machine_id in {"(BC)FishSmoker", "(BC)BaitMaker"} and "鱼" in text:
        category = -4
    matches = {
        "(O)" + item_id
        for item_id, data in objects.items()
        if (category is not None and data["Category"] == category)
        or (tag is not None and tag in (data.get("ContextTags") or []))
    }
    return matches - excluded, excluded


def operation_items(machine_id, game_data):
    machine = game_data.get("machines", {}).get(machine_id, {})
    inputs, outputs = set(), set()
    for rule in machine.get("OutputRules") or []:
        for trigger in rule.get("Triggers") or []:
            item_id = trigger.get("RequiredItemId")
            if item_id and item_id.startswith("("):
                inputs.add(item_id)
        for output in rule.get("OutputItem") or []:
            item_id = output.get("ItemId")
            if item_id and item_id.startswith("("):
                outputs.add(item_id)
    for consumed in machine.get("AdditionalConsumedItems") or []:
        if consumed.get("ItemId", "").startswith("("):
            inputs.add(consumed["ItemId"])
    return inputs, outputs


def add_machine_relations(book, snapshot, index, source_metadata, game_data=None):
    game_data = game_data or {}
    by_page = source_page_items(book)
    names = {i: item["name"] for i, item in book["items"].items()}
    index_by_id = {str(p["id"]): p for p in index}
    used_inputs, used_outputs = set(), set()
    accepted, skipped, machine_pages = 0, 0, 0
    generic_count, prose_count = 0, 0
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
        if not rows and machine_id not in game_data.get("machines", {}):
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
            generic, excluded = generic_inputs(
                machine_id, output_ids, input_cell, game_data.get("objects", {})
            )
            generic &= book["items"].keys()
            input_ids = (input_ids | generic) - excluded
            generic_count += len(generic)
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
                        "加工关系摘自原机器页的明确链接表格行，保留原料、产物、时间和原文条件；共用页需名称唯一吻合，通用原料仅对明确机器与产物组合按原版类别或标签展开并保留例外，未推算概率或未列出的产出数量。",
                        f"{source['title']} / 加工关系来源",
                        source_id,
                    )
                    (used_inputs if field == "processing" else used_outputs).add(
                        item_id
                    )
        # Named Wiki prose links must also be actual operating input/output IDs.
        # This prevents treating the machine's construction ingredients as input.
        direct_inputs, direct_outputs = operation_items(machine_id, game_data)
        roots = [
            n for n in parser.root.descendants() if "mw-parser-output" in n.classes
        ]
        for node in ordered_nodes(roots[0]):
            if node.tag != "p" or nearest(node, "table") is not None:
                continue
            text = tidy(plain(node))
            if any(word in text for word in ("建议", "最好", "推荐")):
                continue
            mentioned = linked_items(node, by_page, names)
            for field, relevant in (
                ("processing", mentioned & direct_inputs),
                ("acquisition", mentioned & direct_outputs),
            ):
                for item_id in relevant - {machine_id}:
                    book["sources"][source_id] = source
                    append_block(
                        book["items"][item_id]["fields"],
                        field,
                        "机器：" + book["items"][machine_id]["name"] + "\n" + text,
                        source["title"] + " / 运行说明",
                        source_id,
                    )
                    prose_count += 1
                    (used_inputs if field == "processing" else used_outputs).add(
                        item_id
                    )
    routing = route_machine_details(book, game_data.get("machines", {}))
    book["machineCompilation"] = {
        "routing": routing,
        "method": "unique_linked_page_machine_table_rows",
        "machinePages": machine_pages,
        "acceptedRows": accepted,
        "skippedRows": skipped,
        "inputItemsWithProcessing": len(used_inputs),
        "outputItemsWithAcquisition": len(used_outputs),
        "categoryExpansion": bool(generic_count),
        "genericInputLinks": generic_count,
        "proseOperationLinks": prose_count,
        "genericExpansionScope": "reviewed_named_machine_output_pairs_with_installed_categories_tags_and_exclusions",
        "sharedPageRequiresUniqueVisibleName": True,
        "sourceFootnotesRetained": True,
        "inferredOutputCounts": False,
        "originalConditionsPreserved": True,
    }


def route_machine_details(book, machines):
    """Relocate intact operating facts only for native production machines."""
    moved, affected = 0, 0
    processing_headings = {
        "可放入的物品",
        "可能的产物",
        "产物",
        "产出",
        "生产",
        "产品",
        "类型",
        "通常",
        "生日",
        "机制",
    }
    operation = re.compile(
        r"加工|生产|产出|转化|转换|熔炼|陈酿|发酵|放入|放置|工作|运行|重铸|复制|孵化|回收|收集|收获|每天|每日|消耗|需要.*(?:分钟|小时|天)"
    )
    for item_id in machines:
        item = book["items"].get(item_id)
        if item is None:
            continue
        changed = False
        fields = item["fields"]
        for field_name in ("overview", "specific"):
            field = fields[field_name]
            retained = []
            for block in field["blocks"]:
                target = None
                if (
                    field_name == "overview"
                    and block["kind"] == "text"
                    and operation.search(block["text"])
                ):
                    if not any(
                        word in block["text"]
                        for word in ("建议", "最好", "推荐", "利润", "获利")
                    ):
                        target = "uses"
                elif (
                    field_name == "specific"
                    and block["heading"].split(" / ")[0] in processing_headings
                ):
                    target = "processing"
                if target is None:
                    retained.append(block)
                    continue
                for source_id in block["sourceRefs"]:
                    append_block(
                        fields,
                        target,
                        block["text"],
                        block["heading"],
                        source_id,
                        block["kind"],
                    )
                changed = True
                moved += 1
            field["blocks"] = retained
            if not retained and field["state"] == "value":
                field["state"] = "not_covered"
        affected += changed
    return {
        "machines": affected,
        "movedIntactBlocks": moved,
        "inferredOperatingFacts": False,
    }
