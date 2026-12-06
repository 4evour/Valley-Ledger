"""Audit the priority encyclopedia additions against alpha.11 and local facts.

No game launches, raw source redistribution, or claims that all Wiki columns
have been exhaustively verified. Checks target the agreed useful item scope.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import zipfile
from pathlib import Path


def load(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def blocks(item):
    return [
        block
        for field, value in item["fields"].items()
        if field != "sources"
        for block in value["blocks"]
    ]


def normalized(text):
    # An image-caption column is presentation, not a recipe quantity or fact.
    return re.sub(r"(?m)^图标：[^\n]*\n?", "", text).strip()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("book", type=Path)
    parser.add_argument("previous_zip", type=Path)
    parser.add_argument("game_facts", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    book = load(args.book)
    with zipfile.ZipFile(args.previous_zip) as archive:
        previous = json.loads(archive.read("ValleyLedger/assets/knowledge/ledger.json"))
    machines = load(args.game_facts / "Machines.json")
    tools = load(args.game_facts / "Tools.json")
    objects = load(args.game_facts / "Objects.json")
    missing_prior = sorted(previous["items"].keys() - book["items"].keys())
    lost = []
    for item_id, old in previous["items"].items():
        if item_id not in book["items"]:
            continue
        after = {normalized(b["text"]) for b in blocks(book["items"][item_id])}
        for block in blocks(old):
            if normalized(block["text"]) not in after:
                lost.append(
                    {
                        "itemId": item_id,
                        "heading": block["heading"],
                        "text": block["text"],
                    }
                )
    artisan = {
        "(O)" + key for key, data in objects.items() if data["Category"] in {-26, -27}
    }
    useful_tools = {"(T)" + key for key in tools if key != "Lantern"}
    corrected = []
    unexplained = []
    for difference in lost:
        item_id, heading, text = (
            difference["itemId"],
            difference["heading"],
            difference["text"],
        )
        red_exclusion = (
            item_id == "(O)420"
            and heading.startswith("烘干机 / ")
            and ("红蘑菇除外" in text or heading == "烘干机 / 机器说明与条件")
        )
        grape_exclusion = (
            item_id == "(O)398"
            and heading == "烘干机 / 原表第2行"
            and "葡萄除外" in text
        )
        if red_exclusion or grape_exclusion:
            corrected.append(
                {
                    **difference,
                    "reason": "Removed a positive input relation to an item explicitly excluded by that same source row; corroborated by the native dehydrator input rules.",
                }
            )
        else:
            unexplained.append(difference)
    checks = {
        "allPriorItemsRetained": not missing_prior,
        "priorApplicableFactsRetainedAfterReviewedCorrections": not unexplained,
        "allArtisanBaseIdsHaveArticles": artisan <= book["items"].keys(),
        "allDeclaredMachinesHaveArticles": machines.keys() <= book["items"].keys(),
        "allNonLanternToolIdsHaveArticles": useful_tools <= book["items"].keys(),
        "commonMedicineAndSpecificBaitPresent": {"(O)349", "(O)351", "(O)SpecificBait"}
        <= book["items"].keys(),
        "genericMachineInputsActuallyCompiled": book["machineCompilation"][
            "genericInputLinks"
        ]
        > 0,
        "genericRecipeInputsActuallyCompiled": book["recipeCompilation"][
            "genericIngredientLinks"
        ]
        > 0,
        "noRecipeRowsSkipped": book["recipeCompilation"]["skippedRows"] == 0,
    }
    report = {
        "schemaVersion": 1,
        "recordedAt": "2026-12-06",
        "requirementIds": ["ENC-01", "ENC-02", "ENC-03", "REL-01"],
        "dataVersion": book["dataVersion"],
        "dataSha256": hashlib.sha256(args.book.read_bytes()).hexdigest(),
        "itemsBefore": len(previous["items"]),
        "itemsAfter": len(book["items"]),
        "addedIds": sorted(book["items"].keys() - previous["items"].keys()),
        "retainedPriorIds": not missing_prior,
        "missingPriorIds": missing_prior,
        "priorFactNormalization": "Known image-caption-only 图标 lines removed; provenance wording excluded from content comparison; column relocation allowed.",
        "unexplainedFactLosses": unexplained,
        "correctedPriorRelations": corrected,
        "checks": checks,
        "artisan": {
            "total": len(artisan),
            "withArticle": len(artisan & book["items"].keys()),
        },
        "operatingMachines": {
            "total": len(machines),
            "withArticle": len(machines.keys() & book["items"].keys()),
        },
        "tools": {
            "nonLanternTotal": len(useful_tools),
            "nonLanternWithArticle": len(useful_tools & book["items"].keys()),
            "withoutWikiArticle": ["(T)Lantern"],
        },
        "topicCompilation": book["topicCompilation"],
        "machineCompilation": book["machineCompilation"],
        "recipeCompilation": book["recipeCompilation"],
        "coverage": book["coverage"],
        "rawGameFactsHashes": {
            name: hashlib.sha256(
                (args.game_facts / (name + ".json")).read_bytes()
            ).hexdigest()
            for name in ("Objects", "Machines", "Tools", "CookingRecipes")
        },
        "scope": "Article presence, named row relations, generic input bounds and old-content preservation. Neither exhaustive Wiki truth nor fresh game-runtime proof.",
        "rawGameDataBundled": False,
        "completeEncyclopedia": False,
        "freshGameRun": False,
        "freshMultiplayerRun": False,
    }
    args.output.write_text(
        json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(
        json.dumps(
            {
                "items": report["itemsAfter"],
                "added": len(report["addedIds"]),
                "checks": checks,
                "unexplainedFactLosses": len(unexplained),
                "output": str(args.output),
            },
            ensure_ascii=False,
            indent=2,
        )
    )
    return 0 if all(checks.values()) else 1


if __name__ == "__main__":
    raise SystemExit(main())
