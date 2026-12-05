"""Add previously unmatched item pages using pinned, unique primary-sprite evidence.

Shared articles retain their original variant conditions and source headings.
This adds no inferred recipe/price relations and never replaces existing entries.
"""

from __future__ import annotations

import hashlib
import json
from collections import defaultdict

from collection_articles import append_block, blank_fields
from subject_images import primary_images
from wiki_document import DocumentParser, extract_document, plain, tidy

EXCLUDED_CATEGORIES = {"建筑", "农场建筑", "村民", "地点", "节日", "游戏机制"}


def validate_match(match, catalog):
    item = catalog.get(match["itemId"])
    if item is None:
        raise ValueError("Subject identity no longer exists in the game catalog")
    fp = item.get("iconFingerprint") or {}
    if (
        item["name"] != match["gameName"]
        or item.get("spriteIndex") != match["gameSpriteIndex"]
        or item.get("textureName") != match["gameTextureName"]
        or fp.get("format") != "trimmed-rgba-dimensions-v1"
        or fp.get("sha256") != match["pixelSha256"]
        or fp.get("width") != match["width"]
        or fp.get("height") != match["height"]
    ):
        raise ValueError("Subject identity disagrees with the current game sprite")
    return item


def add_subject_articles(book, snapshot, catalog, index, source_metadata, bindings):
    if not bindings:
        return
    if (
        bindings.get("archiveSha256") != book["snapshotArchiveSha256"]
        or bindings.get("format") != "trimmed-rgba-dimensions-v1"
        or bindings.get("gameVersion") != catalog.get("gameVersion")
    ):
        raise ValueError("Subject identity evidence belongs to another snapshot/game")
    catalog_by_id = {i["itemId"]: i for i in catalog["items"]}
    index_by_id = {str(p["id"]): p for p in index}
    by_item = defaultdict(list)
    for page_id, evidence in bindings["pages"].items():
        page = index_by_id.get(page_id)
        if page is None or page["title"] != evidence["title"]:
            raise ValueError("Subject evidence page identity changed")
        raw = (snapshot / "content/zh/pages" / f"{page_id}.html").read_bytes()
        if hashlib.sha256(raw).hexdigest() != evidence["renderedSha256"]:
            raise ValueError("Subject evidence page checksum changed")
        parser = DocumentParser()
        parser.feed(raw.decode("utf-8"))
        subjects = primary_images(parser)
        if subjects != evidence["subjects"]:
            raise ValueError("Primary subject images changed")
        categories = {
            tidy(plain(a))
            for n in parser.root.descendants()
            if n.attrs.get("id") == "mw-normal-catlinks"
            for a in n.descendants("a")
        }
        if categories & EXCLUDED_CATEGORIES:
            continue
        source_id, source = source_metadata(page, raw, parser)
        blocks, warnings = extract_document(raw.decode("utf-8"))
        signature = (
            source["title"],
            source["revisionId"],
            hashlib.sha256(
                json.dumps(blocks, ensure_ascii=False, sort_keys=True).encode()
            ).hexdigest(),
        )
        for match in evidence["matches"]:
            item = validate_match(match, catalog_by_id)
            if match["subject"] not in subjects:
                raise ValueError("Match is not an infobox primary subject")
            # Hash collisions/identical sprites across distinct game IDs are not unique.
            same_pixels = [
                i["itemId"]
                for i in catalog["items"]
                if (i.get("iconFingerprint") or {}).get("sha256")
                == match["pixelSha256"]
            ]
            if same_pixels != [item["itemId"]]:
                raise ValueError("Subject pixels do not uniquely identify a game item")
            if item["itemId"] in book["items"]:
                continue
            by_item[item["itemId"]].append(
                (signature, source_id, source, blocks, warnings, match, len(subjects))
            )
    added = 0
    for item_id, candidates in by_item.items():
        if len({c[0] for c in candidates}) != 1:
            book["diagnostics"].append(
                {
                    "kind": "ambiguous_subject_articles",
                    "itemId": item_id,
                    "titles": sorted({c[2]["title"] for c in candidates}),
                }
            )
            continue
        _, source_id, source, blocks, warnings, match, subject_count = candidates[0]
        fields = blank_fields(source_id)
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
            book["diagnostics"].append(
                {**warning, "itemId": item_id, "title": source["title"]}
            )
        append_block(
            fields,
            "sources",
            "依据原文章信息框的主体图标与本地游戏唯一精确像素指纹对应物品；图片没有复制进资料。"
            + (
                "这是共用物品页，保留原文中的颜色、材料、数量、价格与其他变体条件，不把这些条件改写成当前物品无条件具备的属性。"
                if subject_count > 1
                else ""
            )
            + "原页面修订、贡献历史与文字授权随来源保留；模板依赖未全部锁定。",
            "物品身份与资料范围",
            source_id,
        )
        book["sources"][source_id] = source
        book["items"][item_id] = {
            "itemId": item_id,
            "name": catalog_by_id[item_id]["name"],
            "coverageScope": "shared_subject_article"
            if subject_count > 1
            else "subject_article",
            "identityBinding": {
                "method": "unique_primary_subject_pixels",
                "gameVersion": catalog["gameVersion"],
                "articleTitle": source["title"],
                "articleRenderedSha256": source["renderedSha256"],
                **match,
            },
            "fields": fields,
        }
        added += 1
    book["subjectCompilation"] = {
        "method": "unique_primary_subject_pixels",
        "addedItems": added,
        "candidateItems": len(by_item),
        "sourcePages": len(bindings["pages"]),
        "imagesBundled": False,
        "approximateMatching": False,
    }
