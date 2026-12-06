"""Compile official Chinese Wiki text from an imported, hash-pinned snapshot.

Uses exact, unique names from the installed game's catalog, never fuzzy matching.
Explicit exceptions resolve genuine name collisions; they do not author prose.
Every accepted page must carry the reviewed text-specific license notice.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
from collections import defaultdict
from pathlib import Path
from urllib.parse import parse_qs, quote, urlparse

from normalize_snapshot import FIELDS, normalize_id
from item_identity import normalized_name
from collection_articles import add_clothing_articles
from subject_articles import add_subject_articles
from machine_articles import add_machine_relations
from shared_output_articles import add_shared_output_articles
from topic_articles import add_topic_articles
from planting_articles import route_common_details, route_planting_details
from recipe_articles import add_recipe_relations, route_weapon_details
from wiki_document import DocumentParser, extract_document, plain, tidy

SITE = "https://zh.stardewvalleywiki.com"
LICENSE = "CC-BY-SA-3.0"
LICENSE_URL = "https://creativecommons.org/licenses/by-sa/3.0/"
# Only explicit article classifications narrow an otherwise exact-name join.
# Never assign an ID just because a page sounds like a particular item.
CATEGORY_TYPES = {
    "家具": {"F", "BC"},
    "墙壁装饰": {"F", "BC"},
    "地毯": {"F"},
    "床": {"F"},
    "帽子": {"H"},
    "古物": {"O"},
    "矿物": {"O"},
    "动物制品": {"O"},
    "鱼": {"O"},
    "蔬菜": {"O"},
    "水果": {"O"},
    "烹饪": {"O"},
    "种子": {"O"},
}


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def source_identity(parser: DocumentParser):
    footers = [n for n in parser.root.descendants() if "printfooter" in n.classes]
    if len(footers) != 1:
        raise ValueError("Expected one rendered revision footer")
    urls = re.findall(
        r"https://zh[.]stardewvalleywiki[.]com/[^\s<>“”]+",
        "".join(plain(child) for child in footers[0].children),
    )
    for url in urls:
        query = parse_qs(urlparse(url).query)
        if set(("title", "oldid")) <= query.keys():
            revision = query["oldid"][0]
            if revision.isdecimal() and int(revision) > 0:
                return query["title"][0], int(revision)
    raise ValueError("No explicit original revision in the snapshot page")


def text_notice(parser: DocumentParser):
    nodes = [
        n
        for n in parser.root.descendants()
        if n.attrs.get("id") == "footer-info-copyright"
    ]
    if len(nodes) != 1:
        raise ValueError("No unique text-specific license notice")
    notice = nodes[0]
    links = {
        a.attrs.get("data-external-url", a.attrs.get("href", ""))
        for a in notice.descendants("a")
    }
    if links != {LICENSE_URL} or "文字内容采用" not in plain(notice):
        raise ValueError("Text-specific license differs from the reviewed notice")
    return tidy(plain(notice))


def make_source(page, title, revision, rendered_sha, review, notice):
    return {
        "site": SITE,
        "title": title,
        "pageId": page["id"],
        "revisionId": revision,
        "url": SITE
        + "/mediawiki/index.php?title="
        + quote(title, safe="")
        + "&oldid="
        + str(revision),
        "historyUrl": SITE
        + "/mediawiki/index.php?title="
        + quote(title, safe="")
        + "&action=history",
        "fetchedAt": review["snapshotPublishedAt"],
        "timestampKind": "snapshot_published",
        "renderedSha256": rendered_sha,
        "license": LICENSE,
        "licenseReviewId": review["reviewId"],
        "dependencyStatus": "rendered_at_capture_unpinned",
        "dependencyTitles": [],
        "licenseNotice": notice,
    }


def compile_snapshot(
    snapshot: Path,
    catalog: dict,
    review: dict,
    overrides: dict,
    subject_bindings: dict | None = None,
    game_data: dict | None = None,
):
    imported = json.loads((snapshot / "IMPORT.json").read_text(encoding="utf-8"))
    if (snapshot / "IMPORT-FAILED.txt").exists():
        raise ValueError("Snapshot import is incomplete")
    if (
        review.get("archiveSha256") != imported["archiveSha256"]
        or review.get("license") != LICENSE
        or review.get("status") != "text_specific_notice_reviewed"
    ):
        raise ValueError("A text-specific review of this exact archive is required")
    sample = snapshot / "content/zh/pages" / str(review["samplePageFile"])
    if sha256(sample.read_bytes()) != review["sampleRenderedSha256"]:
        raise ValueError("License evidence sample checksum changed")
    sample_parser = DocumentParser()
    sample_parser.feed(sample.read_text(encoding="utf-8"))
    policy_title, policy_revision = source_identity(sample_parser)
    text_notice(sample_parser)
    by_name = defaultdict(set)
    by_normalized_name = defaultdict(set)
    catalog_by_id = {}
    for item in catalog["items"]:
        try:
            item_id, variant = normalize_id(item["itemId"])
        except ValueError:
            continue
        if not variant:
            by_name[item["name"]].add(item_id)
            by_normalized_name[normalized_name(item["name"])].add(item_id)
            catalog_by_id[item_id] = item
    result = {
        "schemaVersion": 1,
        "dataVersion": "official-zh-"
        + imported["snapshotId"]
        + ("-subject-pixels-v1" if subject_bindings else "-collections-v1")
        + "-recipes-v4-topics-v1",
        "distributionEligible": True,
        "releaseEligible": False,
        "license": LICENSE,
        "licenseReviewId": review["reviewId"],
        "licenseUrl": LICENSE_URL,
        "licensePolicyTitle": policy_title,
        "licensePolicyRevision": policy_revision,
        "licensePolicyUrl": SITE
        + "/mediawiki/index.php?title="
        + quote(policy_title, safe="")
        + "&oldid="
        + str(policy_revision),
        "licensePolicySha256": review["sampleRenderedSha256"],
        "attribution": "星露谷物语官方中文维基贡献者；文本依各来源页面的 CC BY-SA 3.0 文字声明使用。离线快照由 cristinakity/offline-stardew-valley-wiki 提供；保留逐页原文修订与贡献历史链接。",
        "modifications": "提取文字及表格，按八栏目重新编排；移除图像、游戏风味描述、导航、历史、建议、注释和网页脚本。不把来源事实当作当前存档需求判断。",
        "snapshotArchiveSha256": imported["archiveSha256"],
        "items": {},
        "sources": {},
        "diagnostics": [],
    }
    diagnostics = result["diagnostics"]
    index = json.loads(
        (snapshot / "content/search/zh.json").read_text(encoding="utf-8")
    )
    ambiguous_ids = set()
    seen_articles = {}
    # Canonical game-name articles before aliases; redirects can contain copies.
    index.sort(key=lambda page: (page["title"] not in by_name, page["title"]))
    for page in index:
        path = snapshot / "content/zh/pages" / (str(page["id"]) + ".html")
        raw = path.read_bytes()
        html = raw.decode("utf-8")
        if 'id="infoboxborder"' not in html and 'class="infoboxborder' not in html:
            continue
        try:
            parser = DocumentParser()
            parser.feed(html)
            title, revision = source_identity(parser)
            categories = {
                tidy(plain(a))
                for node in parser.root.descendants()
                if node.attrs.get("id") == "mw-normal-catlinks"
                for a in node.descendants("a")
            }
            if categories & {"建筑", "农场建筑", "村民", "地点", "节日", "游戏机制"}:
                continue
            notice = text_notice(parser)
            headers = [
                n
                for n in parser.root.descendants()
                if n.attrs.get("id") == "infoboxheader" or "infoboxheader" in n.classes
            ]
            names = {title, page["title"]}
            names.update(tidy(plain(n)).split("\n")[0] for n in headers)
            candidates = set().union(*(by_name[name] for name in names))
            normalized_match = not candidates
            if normalized_match:
                candidates = set().union(
                    *(by_normalized_name[normalized_name(name)] for name in names)
                )
            type_evidence = (
                sorted(categories & CATEGORY_TYPES.keys())
                if len(candidates) > 1
                else []
            )
            allowed_types = set().union(
                *(CATEGORY_TYPES[category] for category in type_evidence)
            )
            if allowed_types:
                candidates = {
                    candidate
                    for candidate in candidates
                    if candidate.split(")", 1)[0][1:] in allowed_types
                }
            override = overrides.get(title)
            if override is not None:
                item_id = override["itemId"]
                if (
                    item_id not in catalog_by_id
                    or catalog_by_id[item_id]["name"]
                    not in override["expectedGameNames"]
                ):
                    raise ValueError(
                        "Identity override no longer matches the installed game"
                    )
                candidates = {item_id}
            if not candidates:
                continue
            if len(candidates) != 1:
                diagnostics.append(
                    {
                        "kind": "ambiguous_item_name",
                        "title": title,
                        "candidates": sorted(candidates),
                    }
                )
                continue
            item_id = candidates.pop()
            blocks, warnings = extract_document(html)
        except (ValueError, RecursionError) as error:
            diagnostics.append(
                {"kind": "page_rejected", "title": page["title"], "message": str(error)}
            )
            continue
        article_signature = (
            title,
            revision,
            sha256(
                json.dumps(blocks, ensure_ascii=False, sort_keys=True).encode("utf-8")
            ),
        )
        if item_id in seen_articles and seen_articles[item_id] == article_signature:
            diagnostics.append(
                {
                    "kind": "duplicate_redirect_article",
                    "itemId": item_id,
                    "alias": page["title"],
                    "title": title,
                }
            )
            continue
        if item_id in result["items"] or item_id in ambiguous_ids:
            result["items"].pop(item_id, None)
            ambiguous_ids.add(item_id)
            diagnostics.append(
                {"kind": "ambiguous_item_articles", "itemId": item_id, "title": title}
            )
            continue
        seen_articles[item_id] = article_signature
        if revision != page.get("revision"):
            diagnostics.append(
                {
                    "kind": "search_revision_differs",
                    "title": title,
                    "searchRevision": page.get("revision"),
                    "renderedRevision": revision,
                    "resolution": "Use explicit rendered original revision, not stale search metadata",
                }
            )
        rendered_sha = sha256(raw)
        source_id = (
            "official-zh|"
            + str(page["id"])
            + "|"
            + str(revision)
            + "|"
            + rendered_sha[:16]
        )
        result["sources"][source_id] = make_source(
            page, title, revision, rendered_sha, review, notice
        )
        fields = {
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
        for block in blocks:
            target = block.pop("field")
            block["sourceRefs"] = [source_id]
            fields[target]["blocks"].append(block)
            fields[target]["state"] = "value"
        fields["sources"]["state"] = "value"
        fields["sources"]["blocks"] = [
            {
                "kind": "text",
                "heading": "离线资料与来源范围",
                "text": "来自官方中文维基的离线文字快照；原页面修订以页面内的原始来源页脚为准，不冒用可能滞后的搜索索引修订。快照发布时间不是原站逐页抓取时间。模板修订未逐一固定；版本更新及其他 Mod 可能改变规则。",
                "sourceRefs": [source_id],
            }
        ]
        for warning in warnings:
            fields[warning["field"]]["state"] = "parse_error"
            fields[warning["field"]]["notes"].append(warning["kind"])
            diagnostics.append({**warning, "itemId": item_id, "title": title})
        result["items"][item_id] = {
            "itemId": item_id,
            "name": override.get("displayName", catalog_by_id[item_id]["name"])
            if override
            else catalog_by_id[item_id]["name"],
            "identityBinding": {
                "method": "reviewed_override"
                if override
                else "presentation_normalized_unique_name_and_article_type"
                if normalized_match and type_evidence
                else "presentation_normalized_unique_name"
                if normalized_match
                else "exact_unique_name_and_article_type"
                if type_evidence
                else "exact_unique_name",
                "gameVersion": catalog.get("gameVersion", "unknown"),
                "gameName": catalog_by_id[item_id]["name"],
                "articleTitle": title,
                "articleCategoriesUsed": type_evidence,
                "overrideReason": override.get("reason", "") if override else "",
            },
            "fields": fields,
        }

    def collection_source(page, raw, parser):
        title, revision = source_identity(parser)
        notice = text_notice(parser)
        rendered_sha = sha256(raw)
        source_id = f"official-zh|{page['id']}|{revision}|{rendered_sha[:16]}"
        return source_id, make_source(
            page, title, revision, rendered_sha, review, notice
        )

    add_clothing_articles(result, snapshot, catalog, index, collection_source)
    add_subject_articles(
        result, snapshot, catalog, index, collection_source, subject_bindings
    )
    add_topic_articles(result, snapshot, catalog, index, collection_source)
    add_shared_output_articles(result, snapshot, catalog, index, collection_source)
    add_machine_relations(result, snapshot, index, collection_source, game_data)
    add_recipe_relations(result, snapshot, index, collection_source, game_data)
    route_weapon_details(result)
    route_common_details(result)
    route_planting_details(result)
    result["coverage"] = {
        "sourcePages": len(index),
        "items": len(result["items"]),
        "completeItems": 0,
        "gameCatalogItems": len(catalog_by_id),
        "fields": {
            field: {
                state: sum(
                    item["fields"][field]["state"] == state
                    for item in result["items"].values()
                )
                for state in ["value", "not_covered", "parse_error"]
            }
            for field in FIELDS
        },
        "diagnostics": len(diagnostics),
    }
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("snapshot", type=Path)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--review", type=Path, required=True)
    parser.add_argument("--identities", type=Path, required=True)
    parser.add_argument(
        "--subject-bindings",
        type=Path,
        default=Path(__file__).with_name("official_zh_subject_bindings.json"),
    )
    parser.add_argument(
        "--game-facts",
        type=Path,
        help="Local read-only definition export; never bundled",
    )
    args = parser.parse_args()
    game_data = (
        {
            name.lower(): json.loads(
                (args.game_facts / (name + ".json")).read_text(encoding="utf-8")
            )
            for name in ("Objects", "Machines", "CookingRecipes")
        }
        if args.game_facts
        else None
    )
    book = compile_snapshot(
        args.snapshot,
        json.loads(args.catalog.read_text(encoding="utf-8-sig")),
        json.loads(args.review.read_text(encoding="utf-8-sig")),
        json.loads(args.identities.read_text(encoding="utf-8-sig")),
        json.loads(args.subject_bindings.read_text(encoding="utf-8-sig"))
        if args.subject_bindings.exists()
        else None,
        game_data,
    )
    if not book["items"]:
        parser.error("No item articles were accepted")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    temporary = args.output.with_suffix(".json.tmp")
    temporary.write_text(
        json.dumps(book, ensure_ascii=False, separators=(",", ":")) + "\n",
        encoding="utf-8",
    )
    temporary.replace(args.output)
    print(json.dumps(book["coverage"], ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
