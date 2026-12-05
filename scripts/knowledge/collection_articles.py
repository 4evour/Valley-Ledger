"""Extract item-specific rows from licensed shared clothing articles.

A row needs an exact (presentation-normalized) game name and clothing type.
Repeated shirt names also require the source image's explicit shirt index to
match the installed game's sprite index. We never copy the description column,
images, or recipes from neighboring rows.
"""

from __future__ import annotations

import hashlib
import re
from collections import defaultdict

from item_identity import normalized_name
from normalize_snapshot import FIELDS
from wiki_document import DocumentParser, Node, ignored, nearest, plain, tidy

TYPES = {"上衣": "S", "下装": "P", "帽子": "H"}


def ordered_nodes(node):
    for child in node.children:
        if not isinstance(child, Node) or ignored(child):
            continue
        yield child
        if child.tag != "table":
            yield from ordered_nodes(child)


def row_cells(row):
    return [c for c in row.children if isinstance(c, Node) and c.tag in {"td", "th"}]


def blank_fields(source_id):
    return {
        field: {
            "state": "not_covered",
            "verification": "source_only",
            "complete": False,
            "blocks": [],
            "notes": [],
            "sourceRefs": [source_id],
        }
        for field in FIELDS
    }


def append_block(fields, field, text, heading, source_id, kind="text"):
    if not text:
        return
    target = fields[field]
    if any(
        block["text"] == text and block["heading"] == heading
        for block in target["blocks"]
    ):
        return
    target["blocks"].append(
        {"kind": kind, "heading": heading, "text": text, "sourceRefs": [source_id]}
    )
    if source_id not in target["sourceRefs"]:
        target["sourceRefs"].append(source_id)
    if target["state"] == "not_covered":
        target["state"] = "value"


def add_clothing_articles(book, snapshot, catalog, index, source_metadata):
    pages = [page for page in index if page["title"] == "裁缝"]
    if len(pages) != 1:
        book["diagnostics"].append({"kind": "missing_canonical_clothing_article"})
        return
    by_name = defaultdict(list)
    for item in catalog["items"]:
        prefix = item["itemId"].split(")", 1)[0][1:]
        if prefix in TYPES.values():
            by_name[(prefix, normalized_name(item["name"]))].append(item)
    page = pages[0]
    raw = (snapshot / "content/zh/pages" / (str(page["id"]) + ".html")).read_bytes()
    parser = DocumentParser()
    parser.feed(raw.decode("utf-8"))
    roots = [n for n in parser.root.descendants() if "mw-parser-output" in n.classes]
    if len(roots) != 1:
        raise ValueError("Shared clothing article has no unique content root")
    source_id, source = source_metadata(page, raw, parser)
    source_used = False
    # Keep the article's explicit slot and instance conditions with each row.
    # A list of bobbin materials is a choice, not a combined recipe.
    article_rules = [
        tidy(plain(node))
        for node in roots[0].descendants("p")
        if "每制作一件衣物需要在送料口" in plain(node)
    ]
    dye_rules = [
        tidy(plain(node))
        for node in roots[0].descendants("p")
        if "在创建角色时选择的上衣是不可以染色的" in plain(node)
    ]
    section, prefix, table_index = "", "", 0
    for node in ordered_nodes(roots[0]):
        if node.tag == "h2":
            section = tidy(plain(node)).replace("[编辑]", "").strip()
            prefix = TYPES.get(section, "")
        if node.tag != "table" or not prefix or ignored(node):
            continue
        rows = [row for row in node.descendants("tr") if nearest(row, "table") is node]
        if not rows:
            continue
        headers = [tidy(plain(cell)) for cell in row_cells(rows[0])]
        if not {"名称", "是否能染色"} <= set(headers) or not any(
            h.startswith("配方") for h in headers
        ):
            continue
        table_index += 1
        for row_index, row in enumerate(rows[1:], 1):
            cells = row_cells(row)
            if len(cells) != len(headers) or any(
                c.attrs.get("rowspan", "1") != "1" or c.attrs.get("colspan", "1") != "1"
                for c in cells
            ):
                book["diagnostics"].append(
                    {
                        "kind": "unsupported_clothing_row_layout",
                        "section": section,
                        "row": row_index,
                    }
                )
                continue
            columns = dict(zip(headers, cells))
            name = tidy(plain(columns["名称"]))
            names = {normalized_name(part) for part in name.splitlines() if part}
            candidates = {
                item["itemId"]: item
                for name_part in names
                for item in by_name[(prefix, name_part)]
            }
            image_cell = columns.get("图片")
            image_labels = (
                [image.attrs.get("alt", "") for image in image_cell.descendants("img")]
                if image_cell
                else []
            )
            sprite_indices = {
                int(match[1])
                for label in image_labels
                if (
                    match := re.fullmatch(
                        r"Shirt(\d+)[ab]?[.]png", label, re.IGNORECASE
                    )
                )
            }
            if prefix == "S" and sprite_indices:
                candidates = {
                    item_id: item
                    for item_id, item in candidates.items()
                    if item.get("spriteIndex") in sprite_indices
                    and item.get("textureName", "").replace("\\", "/")
                    == "Characters/Farmer/shirts"
                }
            if len(candidates) != 1:
                book["diagnostics"].append(
                    {
                        "kind": "unmatched_clothing_row"
                        if not candidates
                        else "ambiguous_clothing_row",
                        "section": section,
                        "name": name,
                        "row": row_index,
                        "candidates": sorted(candidates),
                    }
                )
                continue
            item_id, game_item = next(iter(candidates.items()))
            source_used = True
            heading = f"裁缝 / {section} / {name}"
            if item_id not in book["items"]:
                book["items"][item_id] = {
                    "itemId": item_id,
                    "name": game_item["name"],
                    "coverageScope": "item_table_row",
                    "identityBinding": {
                        "method": "clothing_table_name_and_sprite_index"
                        if sprite_indices
                        else "clothing_table_unique_name",
                        "gameVersion": catalog.get("gameVersion", "unknown"),
                        "gameName": game_item["name"],
                        "articleTitle": source["title"],
                        "articleSection": section,
                        "table": table_index,
                        "row": row_index,
                        "sourceName": name,
                        "sourceImageLabels": image_labels,
                        "gameSpriteIndex": game_item.get("spriteIndex"),
                    },
                    "fields": blank_fields(source_id),
                }
            fields = book["items"][item_id]["fields"]
            append_block(
                fields,
                "overview",
                "名称：" + name + "\n类别：" + section,
                heading,
                source_id,
            )
            append_block(
                fields,
                "specific",
                "是否能染色：" + tidy(plain(columns["是否能染色"])),
                heading,
                source_id,
            )
            if prefix == "S":
                for rule in dye_rules:
                    append_block(
                        fields, "specific", rule, "裁缝 / 上衣染色条件", source_id
                    )
            for rule in article_rules:
                append_block(
                    fields, "acquisition", rule, "裁缝 / 缝纫机用料规则", source_id
                )
            if "备注" in columns:
                append_block(
                    fields,
                    "acquisition",
                    tidy(plain(columns["备注"])),
                    heading + " / 来源备注",
                    source_id,
                )
            for header, cell in columns.items():
                if header.startswith("配方") and (ingredients := tidy(plain(cell))):
                    append_block(
                        fields,
                        "acquisition",
                        header
                        + "（列出可选线轴材料；每次只消耗一个，请结合用料规则）："
                        + ingredients,
                        heading + " / 制作",
                        source_id,
                    )
            append_block(
                fields,
                "sources",
                "本条按共同目录页的具体表格行提取，仅收录与此物品对应的名称、染色条件、来源备注和配方；没有套用邻行配方或复制游戏描述列。模板依赖及游戏版本变化仍按原始来源边界处理。",
                "共用目录页中的物品行",
                source_id,
            )
    if source_used:
        book["sources"][source_id] = source
    book["collectionCompilation"] = {
        "article": source["title"],
        "articleRenderedSha256": hashlib.sha256(raw).hexdigest(),
        "itemsWithTableRows": sum(
            any(
                block["heading"].startswith("裁缝 /")
                for field in item["fields"].values()
                for block in field["blocks"]
            )
            for item in book["items"].values()
        ),
        "notCopied": ["description_column", "images", "neighboring_item_rows"],
    }
