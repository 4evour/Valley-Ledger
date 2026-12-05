"""Normalize cached MediaWiki modules into a research-only knowledge index.

Input stays local; no network, save-file access, or packaging is performed.
Unreviewed sources always set releaseEligible=false. Missing fields remain
not_covered. The index does NOT claim to be a complete item encyclopedia.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
from pathlib import Path
from urllib.parse import quote

from lua_literal import LiteralError, read_table

FIELDS = (
    "overview",
    "acquisition",
    "uses",
    "processing",
    "gifts",
    "requirements",
    "specific",
    "sources",
)
KNOWN_PREFIXES = {"O", "BC", "F", "W", "T", "H", "B", "P", "S", "TR", "M", "WP", "FL"}
TASTES = {
    "最爱": "love",
    "喜欢": "like",
    "一般": "neutral",
    "不喜欢": "dislike",
    "讨厌": "hate",
}
SUPPORTED = {
    "Items/zh/id/name",
    "Items/en/id/name",
    "GiftTastes/Data",
    "GiftsByItem/data",
    "FishPond/data",
}


def normalize_id(raw: str):
    match = re.fullmatch(r"\(([a-zA-Z]+)\)([^/\s]+)(/.*)?", raw)
    if not match or match[1].upper() not in KNOWN_PREFIXES:
        raise ValueError("unknown qualified item ID syntax or type")
    return f"({match[1].upper()}){match[2]}", match[3] or ""


def normalize(
    snapshot: dict, source_site: str = "https://wiki.biligame.com/stardewvalley"
):
    source_site = source_site.rstrip("/")
    output = {
        "schemaVersion": 1,
        "purpose": "research_only",
        "releaseEligible": False,
        "licenseReview": "unresolved_for_this_source",
        "items": {},
        "variants": {},
        "sources": {},
        "diagnostics": [],
        "giftRecords": {},
        "fishPondRecords": {},
    }
    diagnostics = output["diagnostics"]
    modules = {}
    seen_modules = set()
    # Both newly captured envelopes and historical raw API responses are accepted.
    response = snapshot.get("response", snapshot)
    fetched_at = snapshot.get("fetchedAt")
    pages = response.get("query", {}).get("pages", [])
    if isinstance(pages, dict):
        pages = list(pages.values())
    for page in pages:
        title = page.get("title", "")
        module = title.split(":", 1)[-1]
        if module not in SUPPORTED:
            continue
        if module in seen_modules:
            diagnostics.append({"kind": "duplicate_module", "title": title})
            modules.pop(module, None)
            continue
        seen_modules.add(module)
        revisions = page.get("revisions", [])
        if not revisions:
            diagnostics.append({"kind": "missing_revision", "title": title})
            continue
        revision = revisions[0]
        slot = revision.get("slots", {}).get("main", {})
        text = slot.get("content", slot.get("*"))
        if not isinstance(text, str):
            diagnostics.append({"kind": "missing_content", "title": title})
            continue
        source_key = f"{source_site}|{page.get('pageid')}|{revision.get('revid')}"
        output["sources"][source_key] = {
            "site": source_site,
            "title": title,
            "pageId": page.get("pageid"),
            "revisionId": revision.get("revid"),
            "upstreamTimestamp": revision.get("timestamp"),
            "fetchedAt": fetched_at,
            "sha256": hashlib.sha256(text.encode("utf-8")).hexdigest(),
            "url": f"{source_site}/{quote(title, safe='')}",
            "licenseStatus": "unresolved",
            "verification": "source_only",
        }
        try:
            modules[module] = (read_table(text), source_key)
        except LiteralError as error:
            diagnostics.append(
                {"kind": "parse_error", "title": title, "message": str(error)}
            )
    if fetched_at is None:
        diagnostics.append({"kind": "historical_capture_time_not_recorded"})
    names = {}
    for language in ("zh", "en"):
        module = modules.get(f"Items/{language}/id/name")
        if module is None:
            diagnostics.append(
                {"kind": "module_not_covered", "module": f"Items/{language}/id/name"}
            )
            continue
        mapping, source_key = module
        if not isinstance(mapping, dict):
            diagnostics.append({"kind": "invalid_name_map", "language": language})
            continue
        for raw_id, name in mapping.items():
            try:
                qid, variant = normalize_id(raw_id)
                if not isinstance(name, str) or not name:
                    raise ValueError("name must be a nonempty string")
            except (ValueError, TypeError) as error:
                diagnostics.append(
                    {
                        "kind": "invalid_identity",
                        "sourceId": str(raw_id),
                        "message": str(error),
                    }
                )
                continue
            container = output["variants"] if variant else output["items"]
            key = qid + variant
            record = container.setdefault(
                key,
                {
                    "baseItemId": qid,
                    "sourceVariant": variant,
                    "names": {},
                    "sourceRefs": [],
                    "fields": {field: "not_covered" for field in FIELDS},
                },
            )
            if language in record["names"] and record["names"][language] != name:
                diagnostics.append(
                    {"kind": "conflicting_name", "itemId": key, "language": language}
                )
                continue
            record["names"][language] = name
            record["sourceRefs"].append(source_key)
            # Name-based gift records can only join when the mapping is unambiguous.
            if language == "zh":
                names.setdefault(name, []).append(key)
    for module_name in ("GiftTastes/Data", "GiftsByItem/data"):
        if module_name not in modules:
            continue
        rows, source_key = modules[module_name]
        if not isinstance(rows, dict):
            diagnostics.append({"kind": "invalid_gift_table", "module": module_name})
            continue
        for name, tastes in rows.items():
            if not isinstance(name, str) or not name:
                diagnostics.append(
                    {
                        "kind": "invalid_gift_identity",
                        "name": str(name),
                        "module": module_name,
                    }
                )
                continue
            if not isinstance(tastes, dict) or set(tastes) != set(TASTES):
                diagnostics.append(
                    {
                        "kind": "unsupported_gift_schema",
                        "name": str(name),
                        "module": module_name,
                    }
                )
                continue
            preferences = {}
            seen = set()
            valid = True
            for label, category in TASTES.items():
                npcs = tastes[label]
                if not isinstance(npcs, list) or any(
                    not isinstance(npc, str) for npc in npcs
                ):
                    valid = False
                    break
                if len(npcs) != len(set(npcs)) or seen.intersection(npcs):
                    valid = False
                    break
                seen.update(npcs)
                preferences[category] = npcs
            if not valid:
                diagnostics.append(
                    {
                        "kind": "conflicting_or_invalid_gifts",
                        "name": name,
                        "module": module_name,
                    }
                )
                continue
            record_key = module_name + "|" + name
            output["giftRecords"][record_key] = {
                "sourceName": name,
                "candidateItemIds": sorted(set(names.get(name, []))),
                "preferences": preferences,
                "sourceRefs": [source_key],
                "verification": "source_only",
            }
            candidates = list(set(names.get(name, [])))
            if len(candidates) == 1:
                key = candidates[0]
                target = output["variants"] if "/" in key else output["items"]
                # Multiple independent sources are retained; agreement is not assumed.
                target[key].setdefault("giftRecordRefs", []).append(record_key)
            else:
                diagnostics.append(
                    {
                        "kind": "gift_identity_ambiguous_or_missing",
                        "name": name,
                        "candidateCount": len(candidates),
                    }
                )
    if "FishPond/data" in modules:
        data, source_key = modules["FishPond/data"]
        if isinstance(data, dict) and isinstance(data.get("fish"), dict):
            # Preserve conditional structures verbatim until a semantic adapter is verified.
            for key, value in data["fish"].items():
                output["fishPondRecords"][key] = {
                    "rawStructuredValue": value,
                    "sourceRefs": [source_key],
                    "state": "not_covered",
                    "note": "parsed literals only; semantic adapter not verified",
                }
        else:
            diagnostics.append({"kind": "unsupported_fishpond_schema"})
    output["coverage"] = {
        "catalogItems": len(output["items"]),
        "instanceVariants": len(output["variants"]),
        "giftSourceRecords": len(output["giftRecords"]),
        "fishPondSourceRecords": len(output["fishPondRecords"]),
        "diagnostics": len(diagnostics),
        "completeEncyclopediaItems": 0,
        "note": "Catalog/source counts are not complete encyclopedia coverage; all semantic fields still need verified adapters.",
    }
    return output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("snapshot", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    # Do not accidentally copy unreviewed research data into tracked assets.
    if "work" not in {part.lower() for part in args.output.resolve().parts}:
        parser.error("research-only output must be inside a work directory")
    data = json.loads(args.snapshot.read_text(encoding="utf-8-sig"))
    normalized = normalize(data)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(
        json.dumps(normalized, ensure_ascii=False, sort_keys=True, indent=2) + "\n",
        encoding="utf-8",
    )
    print(json.dumps(normalized["coverage"], ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
