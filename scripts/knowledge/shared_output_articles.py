"""Resolve explicitly named outputs whose Wiki article joins those exact names.

This handles a shared article such as A和B only when a machine output links to
that article with the exact unique catalog name A or B. No substring/fuzzy
aliases, generic category expansion, or per-variant condition inference.
"""

from __future__ import annotations

import re
from collections import defaultdict

from collection_articles import append_block, blank_fields
from item_identity import normalized_name
from machine_articles import LINKED_PAGE, machine_rows, source_page_items
from wiki_document import DocumentParser, extract_document, plain, tidy


def named_parts(title):
    parts = [normalized_name(p) for p in re.split(r"[和与、及]", title)]
    return set(parts) if len(parts) >= 2 and all(parts) else set()


def add_shared_output_articles(book, snapshot, catalog, index, source_metadata):
    by_name = defaultdict(list)
    for item in catalog["items"]:
        by_name[normalized_name(item["name"])].append(item)
    by_page = source_page_items(book)
    pages = {str(p["id"]): p for p in index}
    candidates = {}
    for page_id, item_ids in by_page.items():
        if len(item_ids) != 1 or not next(iter(item_ids)).startswith("(BC)"):
            continue
        raw = (snapshot / "content/zh/pages" / f"{page_id}.html").read_text(
            encoding="utf-8"
        )
        parser = DocumentParser()
        parser.feed(raw)
        for row, _ in machine_rows(parser):
            if row is None:
                continue
            for link in row[1].descendants("a"):
                match = LINKED_PAGE.search(link.attrs.get("href", ""))
                if not match or match[1] not in pages:
                    continue
                target = pages[match[1]]
                label = normalized_name(tidy(plain(link)))
                if label not in named_parts(target["title"]):
                    continue
                matches = by_name.get(label, [])
                if len(matches) != 1 or matches[0]["itemId"] in book["items"]:
                    continue
                item = matches[0]
                existing = candidates.get(item["itemId"])
                if existing and existing[1]["id"] != target["id"]:
                    raise ValueError("Conflicting explicit shared-output articles")
                candidates[item["itemId"]] = (item, target, page_id, label)
    for item_id, (item, page, origin, label) in candidates.items():
        raw = (snapshot / "content/zh/pages" / f"{page['id']}.html").read_bytes()
        parser = DocumentParser()
        parser.feed(raw.decode("utf-8"))
        source_id, source = source_metadata(page, raw, parser)
        if label not in named_parts(source["title"]):
            raise ValueError("Canonical shared-output article identity changed")
        blocks, warnings = extract_document(raw.decode("utf-8"))
        fields = blank_fields(source_id)
        append_block(
            fields,
            "overview",
            "本物品对应共用页面中的明确名称：" + item["name"] + "。",
            "共用资料范围",
            source_id,
        )
        for block in blocks:
            append_block(
                fields,
                block["field"],
                block["text"],
                source["title"] + " / " + block["heading"],
                source_id,
                block["kind"],
            )
        for warning in warnings:
            fields[warning["field"]]["state"] = "parse_error"
            fields[warning["field"]]["notes"].append(warning["kind"])
            book["diagnostics"].append({**warning, "itemId": item_id})
        append_block(
            fields,
            "sources",
            "通过机器产物的明确名称链接及共用页标题的完整名称分项对应；原文各变体条件全部保留，不能把其他变体规则视为当前物品无条件适用。",
            "共用页身份与范围",
            source_id,
        )
        book["sources"][source_id] = source
        book["items"][item_id] = {
            "itemId": item_id,
            "name": item["name"],
            "coverageScope": "shared_named_output_article",
            "identityBinding": {
                "method": "explicit_machine_output_link_and_shared_title_name",
                "gameVersion": catalog["gameVersion"],
                "gameName": item["name"],
                "articleTitle": source["title"],
                "articleRenderedSha256": source["renderedSha256"],
                "machinePageId": origin,
                "linkedName": label,
            },
            "fields": fields,
        }
    book["sharedOutputCompilation"] = {
        "addedItems": len(candidates),
        "method": "explicit_machine_output_link_and_shared_title_name",
        "fuzzyMatching": False,
        "sharedConditionsPreserved": True,
    }
