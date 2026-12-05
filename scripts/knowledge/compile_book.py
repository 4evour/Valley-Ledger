"""Compile checksum-verified captured Wiki pages into a source-backed offline book.

Generic DOM blocks, not hand-written item descriptions. Raw HTML is never copied
into the output. The output is research-only unless a reviewed policy is supplied;
column coverage and distribution permission are deliberately separate gates.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
from pathlib import Path
from urllib.parse import quote

from capture_mediawiki import SITE, digest
from normalize_snapshot import FIELDS, normalize_id
from wiki_document import extract_document

LICENSE = "CC-BY-NC-SA-3.0"


def reviewed_policy(policy: dict) -> bool:
    return (
        policy.get("sourceSite") == SITE
        and policy.get("declaredGeneralLicense") == LICENSE
        and policy.get("policyRevision", 0) > 0
        and bool(policy.get("policyTitle"))
        and re.fullmatch(r"[0-9a-f]{64}", policy.get("policyRenderedSha256", ""))
        is not None
        and len(policy.get("policyRenderedSha256", "")) == 64
        and policy.get("status") == "general_text_policy_reviewed"
        and policy.get("licenseUrl")
        == "https://creativecommons.org/licenses/by-nc-sa/3.0/"
        and policy.get("policyUrl", "").startswith(SITE + "/index.php?")
    )


def compile_book(captures: list[dict], policy: dict, reviews: list[dict] | None = None):
    allowed = reviewed_policy(policy)
    result = {
        "schemaVersion": 1,
        "dataVersion": "bwiki-rendered-v1",
        "distributionEligible": allowed,
        "releaseEligible": False,
        "license": LICENSE if allowed else "unreviewed",
        "licenseReviewId": policy.get("reviewId", ""),
        "licenseUrl": policy.get("licenseUrl", ""),
        "licensePolicyUrl": policy.get("policyUrl", ""),
        "licensePolicyTitle": policy.get("policyTitle", ""),
        "licensePolicyRevision": policy.get("policyRevision", 0),
        "licensePolicySha256": policy.get("policyRenderedSha256", ""),
        "attribution": "星露谷物语中文维基（BWIKI）贡献者；各条目保留原页面及修订链接。",
        "modifications": "转换为离线文本和表格；移除图片、游戏风味描述、导航、历史和建议栏目；不执行网页脚本；列归类不表示已核验所有事实。",
        "items": {},
        "sources": {},
        "diagnostics": [],
    }
    diagnostics = result["diagnostics"]
    seen_pages = {}
    rejected_pages = set()
    duplicate_items = set()
    for capture in sorted(captures, key=lambda c: c.get("requestUrl", "")):
        response = capture.get("response", {})
        if (
            capture.get("captureFormat") != "valleyledger-mediawiki-v1"
            or capture.get("sourceSite") != SITE
            or capture.get("hashFormat") != "canonical-json-utf8-v1"
            or capture.get("responseSha256") != digest(response)
            or not capture.get("fetchedAt")
        ):
            diagnostics.append({"kind": "invalid_capture"})
            continue
        parsed = response.get("parse", {})
        if not parsed:
            if capture.get("kind") == "parse":
                diagnostics.append(
                    {
                        "kind": "missing_or_unparsed_page",
                        "titles": capture.get("requestedTitles", []),
                    }
                )
            continue
        title = parsed.get("title", "")
        page, revision = parsed.get("pageid"), parsed.get("revid")
        if (
            type(page) is not int
            or page <= 0
            or type(revision) is not int
            or revision <= 0
            or not isinstance(title, str)
            or not title
        ):
            diagnostics.append({"kind": "invalid_page_identity", "title": title})
            continue
        if ":" in title and title.split(":", 1)[0] in {
            "帮助",
            "Help",
            "模块",
            "Module",
            "模板",
            "Template",
        }:
            continue
        html = parsed.get("text", "")
        if not isinstance(html, str):
            diagnostics.append({"kind": "invalid_rendered_text", "title": title})
            continue
        sha = hashlib.sha256(html.encode("utf-8")).hexdigest()
        if page in rejected_pages:
            continue
        if page in seen_pages:
            previous = seen_pages[page]
            if previous["revision"] != revision or previous["sha"] != sha:
                result["items"].pop(previous.get("itemId"), None)
                rejected_pages.add(page)
                diagnostics.append(
                    {"kind": "conflicting_page_snapshots", "title": title}
                )
            else:
                diagnostics.append({"kind": "duplicate_page_capture", "title": title})
            continue
        seen_pages[page] = {"revision": revision, "sha": sha}
        try:
            blocks, warnings = extract_document(html)
            identifiers = set()
            for block in blocks:
                if block["kind"] == "infobox" and block["text"].startswith(
                    "物品编号："
                ):
                    value = block["text"].split("：", 1)[1].strip()
                    identifier, variant = normalize_id(value)
                    if variant:
                        raise ValueError(
                            "instance variant requires a separate semantic adapter"
                        )
                    identifiers.add(identifier)
            if len(identifiers) != 1:
                raise ValueError("expected one explicit item ID in rendered infobox")
            identifier = identifiers.pop()
        except (ValueError, RecursionError) as error:
            diagnostics.append(
                {"kind": "document_parse_error", "title": title, "message": str(error)}
            )
            continue
        if identifier in result["items"] or identifier in duplicate_items:
            # Multiple article/variant pages must never silently overwrite a base item.
            result["items"].pop(identifier, None)
            duplicate_items.add(identifier)
            diagnostics.append(
                {
                    "kind": "ambiguous_item_articles",
                    "itemId": identifier,
                    "title": title,
                }
            )
            continue
        sha = hashlib.sha256(html.encode("utf-8")).hexdigest()
        seen_pages[page]["itemId"] = identifier
        source_id = f"bwiki|{page}|{revision}|{sha[:16]}"
        templates = parsed.get("templates", [])
        result["sources"][source_id] = {
            "site": SITE,
            "title": title,
            "pageId": page,
            "revisionId": revision,
            "url": SITE
            + "/index.php?title="
            + quote(title, safe="")
            + "&oldid="
            + str(revision),
            "historyUrl": SITE
            + "/index.php?title="
            + quote(title, safe="")
            + "&action=history",
            "fetchedAt": capture["fetchedAt"],
            "renderedSha256": sha,
            "license": LICENSE if allowed else "unreviewed",
            "licenseReviewId": policy.get("reviewId", ""),
            "dependencyStatus": "rendered_at_capture_unpinned",
            "dependencyTitles": sorted(
                {
                    t.get("title", t.get("*", ""))
                    for t in templates
                    if isinstance(t, dict)
                }
                - {""}
            ),
        }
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
            block = dict(block)
            target = block.pop("field")
            if block["kind"] == "infobox" and block["text"].startswith("物品编号："):
                continue
            block["sourceRefs"] = [source_id]
            fields[target]["blocks"].append(block)
            fields[target]["state"] = "value"
        fields["sources"]["state"] = "value"
        fields["sources"]["blocks"] = [
            {
                "kind": "text",
                "heading": "来源边界",
                "text": "已保存原页面修订与渲染内容哈希；模板依赖为采集时展开结果，未锁定全部模板修订。适用游戏补丁及 Mod 修改尚未全部核验。",
                "sourceRefs": [source_id],
            }
        ]
        for warning in warnings:
            fields[warning["field"]]["state"] = "parse_error"
            fields[warning["field"]]["notes"].append(warning["kind"])
            diagnostics.append({**warning, "itemId": identifier, "title": title})
        for review in reviews or []:
            if review.get("title") != title or review.get("revisionId") != revision:
                continue
            combined = "\n".join(block["text"] for block in blocks)
            if not all(anchor in combined for anchor in review.get("anchors", [])):
                diagnostics.append({"kind": "review_anchor_changed", "title": title})
                for field in review.get("fields", []):
                    fields[field]["state"] = "conflict"
                    fields[field]["notes"].append(
                        "既有来源审查锚点已变化，需重新核对，不能自动视为冲突已解决。"
                    )
                continue
            for field in review.get("fields", []):
                fields[field]["state"] = "conflict"
                fields[field]["notes"].append(review["note"])
            diagnostics.append(
                {
                    "kind": "reviewed_source_conflict",
                    "itemId": identifier,
                    "revisionId": revision,
                }
            )
        result["items"][identifier] = {
            "itemId": identifier,
            "name": title,
            "fields": fields,
        }
    result["coverage"] = {
        "itemsWithFacts": len(result["items"]),
        "sourcePages": len(result["sources"]),
        "completeEncyclopediaItems": 0,
        "fields": {
            field: {
                state: sum(
                    item["fields"][field]["state"] == state
                    for item in result["items"].values()
                )
                for state in (
                    "value",
                    "verified_none",
                    "not_applicable",
                    "not_covered",
                    "parse_error",
                    "conflict",
                )
            }
            for field in FIELDS
        },
        "diagnostics": len(diagnostics),
    }
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("captures", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--license-review", type=Path, required=True)
    parser.add_argument("--source-reviews", type=Path)
    parser.add_argument("--distributable", action="store_true")
    args = parser.parse_args()
    policy = json.loads(args.license_review.read_text(encoding="utf-8-sig"))
    reviews = (
        json.loads(args.source_reviews.read_text(encoding="utf-8-sig"))
        if args.source_reviews
        else []
    )
    book = compile_book(
        [
            json.loads(p.read_text(encoding="utf-8-sig"))
            for p in args.captures.glob("*.json")
            if not p.name.startswith("_")
        ],
        policy,
        reviews,
    )
    if args.distributable and (not book["distributionEligible"] or not book["items"]):
        parser.error("source license review is not sufficient for distribution")
    if not args.distributable and "work" not in {
        part.lower() for part in args.output.resolve().parts
    }:
        parser.error("research output must stay within work")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    temporary = args.output.with_name(args.output.name + ".tmp")
    temporary.write_text(
        json.dumps(book, ensure_ascii=False, sort_keys=True, indent=2) + "\n",
        encoding="utf-8",
    )
    temporary.replace(args.output)
    print(json.dumps(book["coverage"], ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
