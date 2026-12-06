"""Bind shared tool grades, shop rows and the farm-cave machine to reviewed text.

All identities are exact IDs plus named rows, never fuzzy names. Full family
rules retain their qualifiers; each grade's own cost/effect row is isolated.
"""

from __future__ import annotations

from collection_articles import append_block, blank_fields, ordered_nodes, row_cells
from item_identity import normalized_name
from machine_articles import linked_items, source_page_items
from wiki_document import DocumentParser, extract_document, nearest, plain, tidy

TOOL_FAMILIES = {
    "斧头": "Axe",
    "锄头": "Hoe",
    "十字镐": "Pickaxe",
    "喷壶": "WateringCan",
    "淘盘": "Pan",
    "垃圾桶（工具）": "TrashCan",
}
OMIT = {"图片", "图像", "图标", "描述", "游戏描述", "说明"}


def read_page(snapshot, page, source_metadata):
    raw = (snapshot / "content/zh/pages" / f"{page['id']}.html").read_bytes()
    parser = DocumentParser()
    parser.feed(raw.decode("utf-8"))
    source_id, source = source_metadata(page, raw, parser)
    blocks, warnings = extract_document(raw.decode("utf-8"))
    roots = [n for n in parser.root.descendants() if "mw-parser-output" in n.classes]
    if len(roots) != 1 or warnings:
        raise ValueError(f"Unresolved topic page: {page['title']}")
    return parser, roots[0], source_id, source, blocks


def ensure_article(book, item, source_id, source, method, scope):
    item_id = item["itemId"]
    if item_id not in book["items"]:
        book["items"][item_id] = {
            "itemId": item_id,
            "name": item["name"],
            "coverageScope": scope,
            "identityBinding": {
                "method": method,
                "gameName": item["name"],
                "articleTitle": source["title"],
                "articleRenderedSha256": source["renderedSha256"],
            },
            "fields": blank_fields(source_id),
        }
    book["sources"][source_id] = source
    fields = book["items"][item_id]["fields"]
    append_block(
        fields,
        "sources",
        "按明确物品名称和原版ID对应本页的独立表格行；共用说明保留原文条件。",
        "物品身份与资料范围",
        source_id,
    )
    return fields


def table_rows(root):
    for table in ordered_nodes(root):
        if table.tag != "table":
            continue
        rows = [r for r in table.descendants("tr") if nearest(r, "table") is table]
        if not rows:
            continue
        headers = [tidy(plain(c)) for c in row_cells(rows[0])]
        if "名称" not in headers:
            continue
        for row in rows[1:]:
            cells = row_cells(row)
            if len(cells) != len(headers) or any(
                c.attrs.get("rowspan", "1") != "1" or c.attrs.get("colspan", "1") != "1"
                for c in cells
            ):
                continue
            yield table, headers, cells


def add_topic_articles(book, snapshot, catalog, index, source_metadata):
    pages = {p["title"]: p for p in index}
    by_id = {x["itemId"]: x for x in catalog["items"]}
    added_before = len(book["items"])
    grades, material_links = 0, 0
    general = read_page(snapshot, pages["工具"], source_metadata)
    upgrade_rules = [
        b for b in general[4] if b["heading"] == "升级" and b["kind"] == "text"
    ]
    for title, suffix in TOOL_FAMILIES.items():
        parser, root, source_id, source, blocks = read_page(
            snapshot, pages[title], source_metadata
        )
        targets = {
            "(T)" + grade + suffix
            for grade in ("", "Copper", "Steel", "Gold", "Iridium")
        }
        targets &= by_id.keys()
        by_name = {normalized_name(by_id[i]["name"]): i for i in targets}
        if suffix == "Pan":
            by_name[normalized_name("淘盘")] = "(T)Pan"
        rows = [
            (table, headers, cells)
            for table, headers, cells in table_rows(root)
            if any("材料" in h or h == "原料" for h in headers)
            and any("提升" in h or "特点" in h or "改造" in h for h in headers)
        ]
        for table, headers, cells in rows:
            label = normalized_name(tidy(plain(cells[headers.index("名称")])))
            item_id = by_name.get(label)
            if item_id is None:
                continue
            fields = ensure_article(
                book,
                by_id[item_id],
                source_id,
                source,
                "exact_tool_family_and_grade_row",
                "tool_grade_article",
            )
            grades += 1
            for b in blocks:
                # The complete grade matrix is replaced by the selected grade row.
                if b["kind"] == "table" and any(
                    b["text"].startswith(h + " |") for h in ("名称", "图片")
                ):
                    continue
                target = "uses" if "使用" in b["heading"] else b["field"]
                append_block(
                    fields,
                    target,
                    b["text"],
                    title + " / " + b["heading"],
                    source_id,
                    b["kind"],
                )
            values = {
                h: tidy(plain(c)) for h, c in zip(headers, cells) if h not in OMIT
            }
            acquisition = "\n".join(
                f"{h}：{value}"
                for h, value in values.items()
                if h == "名称" or "材料" in h or h == "原料" or "费" in h or "金币" in h
            )
            effect = "\n".join(
                f"{h}：{value}"
                for h, value in values.items()
                if "提升" in h or "特点" in h or "改造" in h
            )
            append_block(
                fields,
                "acquisition",
                acquisition,
                "本等级获取与升级",
                source_id,
                "table",
            )
            append_block(fields, "uses", effect, "本等级能力", source_id, "table")
            for b in upgrade_rules:
                book["sources"][general[2]] = general[3]
                append_block(
                    fields, "acquisition", b["text"], "工具升级规则", general[2]
                )
            material_cell = next(
                c for h, c in zip(headers, cells) if "材料" in h or h == "原料"
            )
            by_page = source_page_items(book)
            names = {i: v["name"] for i, v in book["items"].items()}
            for material_id in linked_items(material_cell, by_page, names):
                append_block(
                    book["items"][material_id]["fields"],
                    "uses",
                    "升级工具："
                    + by_id[item_id]["name"]
                    + "\n"
                    + acquisition
                    + "\n"
                    + effect,
                    title + " / 工具升级材料",
                    source_id,
                    "table",
                )
                material_links += 1

    # The shop article, not its redirects named after the goods, owns these rows.
    _, root, source_id, source, blocks = read_page(
        snapshot, pages["哈维的诊所"], source_metadata
    )
    shop_ids = {"能量滋补水": "(O)349", "肌肉回复药": "(O)351"}
    shop_items = 0
    for _, headers, cells in table_rows(root):
        label = tidy(plain(cells[headers.index("名称")]))
        if label not in shop_ids or "购买价格" not in headers or "效果" not in headers:
            continue
        item_id = shop_ids[label]
        fields = ensure_article(
            book,
            by_id[item_id],
            source_id,
            source,
            "exact_shop_item_row",
            "shop_item_row",
        )
        for h, cell in zip(headers, cells):
            if h in OMIT or h == "名称":
                continue
            text = h + "：" + tidy(plain(cell))
            target = (
                "uses"
                if h == "效果"
                else "acquisition"
                if h in {"购买价格", "其他来源"}
                else "overview"
            )
            append_block(fields, target, text, "哈维的诊所 / " + label, source_id)
        for b in blocks:
            if b["kind"] == "text" and (
                "柜台工作" in b["text"] or "开放时间" in b["heading"]
            ):
                append_block(
                    fields, "acquisition", b["text"], "诊所购买条件", source_id
                )
        shop_items += 1

    _, _, source_id, source, blocks = read_page(
        snapshot, pages["山洞"], source_metadata
    )
    item_id = "(BC)128"
    fields = ensure_article(
        book,
        by_id[item_id],
        source_id,
        source,
        "vanilla_mushroom_box_and_cave_section",
        "machine_topic_section",
    )
    count = 0
    for b in blocks:
        if b["heading"].split(" / ")[0] != "蘑菇":
            continue
        # Keep objective production paragraphs and probability table, not the advice paragraph.
        if b["kind"] == "text" and any(
            w in b["text"] for w in ("好方法", "不错的选择", "建议")
        ):
            continue
        append_block(
            fields,
            "processing",
            b["text"],
            "山洞 / " + b["heading"],
            source_id,
            b["kind"],
        )
        count += 1
    # Preserve original notes referenced by the mushroom section.
    parser, _, _, _, _ = read_page(snapshot, pages["山洞"], source_metadata)
    notes = [
        tidy(plain(n))
        for ol in parser.root.descendants("ol")
        if "references" in ol.classes
        for n in ol.descendants("li")
        if nearest(n, "ol") is ol
    ]
    if notes:
        append_block(
            fields,
            "processing",
            "\n".join(f"[{i}] {n}" for i, n in enumerate(notes, 1)),
            "山洞 / 原文注释",
            source_id,
        )
    # Source editorial notices belong in Sources; seasonal shop rows in Acquisition.
    bait_routed = 0
    bait = book["items"].get("(O)SpecificBait")
    if bait:
        bait_fields = bait["fields"]
        remaining = []
        for block in bait_fields["specific"]["blocks"]:
            target = None
            if block["text"] == "以下内容请结合讨论页查看：":
                target = "sources"
            elif block["heading"] == "鱼店出售":
                target = "acquisition"
            if target is None:
                remaining.append(block)
                continue
            for ref in block["sourceRefs"]:
                append_block(
                    bait_fields,
                    target,
                    block["text"],
                    block["heading"],
                    ref,
                    block["kind"],
                )
            bait_routed += 1
        bait_fields["specific"]["blocks"] = remaining
    book["topicCompilation"] = {
        "baitMovedIntactBlocks": bait_routed,
        "addedItems": len(book["items"]) - added_before,
        "toolGradeRows": grades,
        "materialUpgradeLinks": material_links,
        "shopItemRows": shop_items,
        "mushroomMachineBlocks": count,
        "method": "exact_tool_grades_shop_rows_and_machine_section",
        "fuzzyMatching": False,
    }
