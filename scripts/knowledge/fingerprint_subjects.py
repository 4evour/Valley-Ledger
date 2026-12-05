"""Fingerprint primary Wiki subjects against local game sprites without saving images.

This developer command keeps only exact unique pixel matches and their evidence.
It never uses recipe images, approximate image comparison or Wiki image numbering.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import tarfile
from collections import defaultdict
from pathlib import Path, PurePosixPath

import zstandard

from fingerprint_decor import pixel_hashes
from import_offline_snapshot import file_hash
from subject_images import primary_images
from wiki_document import DocumentParser


def collect_subjects(snapshot):
    index = json.loads(
        (snapshot / "content/search/zh.json").read_text(encoding="utf-8")
    )
    requested = defaultdict(list)
    pages = {}
    for page in index:
        raw = (snapshot / "content/zh/pages" / f"{page['id']}.html").read_bytes()
        if b"infoboxborder" not in raw:
            continue
        parser = DocumentParser()
        parser.feed(raw.decode("utf-8"))
        images = primary_images(parser)
        if not images:
            continue
        pages[str(page["id"])] = {
            "title": page["title"],
            "renderedSha256": hashlib.sha256(raw).hexdigest(),
            "subjects": images,
        }
        for image in images:
            path = PurePosixPath(image["src"])
            if (
                path.parts[:3] != ("..", "..", "assets")
                or len(path.parts) != 5
                or not image["label"].endswith(".png")
            ):
                continue
            member = "content/" + "/".join(path.parts[2:])
            requested[member].append({"pageId": str(page["id"]), **image})
    return pages, requested


def fingerprint_subjects(archive, snapshot, catalog_path):
    imported = json.loads((snapshot / "IMPORT.json").read_text(encoding="utf-8"))
    if file_hash(archive) != imported["archiveSha256"]:
        raise ValueError("Archive does not match the pinned snapshot")
    catalog = json.loads(catalog_path.read_text(encoding="utf-8-sig"))
    game = defaultdict(list)
    for item in catalog["items"]:
        fp = item.get("iconFingerprint")
        if fp and fp.get("format") == "trimmed-rgba-dimensions-v1":
            game[fp["sha256"]].append(item)
    pages, requested = collect_subjects(snapshot)
    found = {}
    with (
        archive.open("rb") as source,
        zstandard.ZstdDecompressor().stream_reader(source) as decompressed,
        tarfile.open(fileobj=decompressed, mode="r|") as tar,
    ):
        for member in tar:
            if member.name not in requested:
                continue
            if (
                not member.isfile()
                or member.issym()
                or member.islnk()
                or not 0 < member.size <= 2 * 1024 * 1024
            ):
                raise ValueError("Invalid subject image member")
            raw = tar.extractfile(member).read()
            try:
                pixels = pixel_hashes(raw)
            except (ValueError, OSError) as error:
                found[member.name] = {"matches": {}, "error": str(error)}
                continue
            matches = {
                item["itemId"]: (item, pixel)
                for pixel in pixels
                for item in game[pixel["sha256"]]
            }
            found[member.name] = {
                "assetSha256": hashlib.sha256(raw).hexdigest(),
                "matches": matches,
            }
    diagnostics = []
    for member, refs in requested.items():
        asset = found.get(member)
        if not asset or len(asset["matches"]) != 1:
            diagnostics.append(
                {
                    "kind": "subject_pixel_not_unique"
                    if asset and asset["matches"]
                    else "subject_pixel_no_match",
                    "labels": sorted({r["label"] for r in refs}),
                    "reason": asset.get("error", "") if asset else "asset_missing",
                    "matches": sorted(asset["matches"]) if asset else [],
                }
            )
            continue
        item, pixel = next(iter(asset["matches"].values()))
        for ref in refs:
            pages[ref["pageId"]].setdefault("matches", []).append(
                {
                    "itemId": item["itemId"],
                    "gameName": item["name"],
                    "gameSpriteIndex": item["spriteIndex"],
                    "gameTextureName": item["textureName"],
                    "pixelSha256": pixel["sha256"],
                    "assetSha256": asset["assetSha256"],
                    "wikiScale": pixel["scale"],
                    "width": pixel["width"],
                    "height": pixel["height"],
                    "subject": {"label": ref["label"], "src": ref["src"]},
                }
            )
    return {
        "schemaVersion": 1,
        "format": "trimmed-rgba-dimensions-v1",
        "archiveSha256": imported["archiveSha256"],
        "snapshotId": imported["snapshotId"],
        "catalogSha256": file_hash(catalog_path),
        "gameVersion": catalog["gameVersion"],
        "requestedImages": len(requested),
        "foundImages": len(found),
        "pages": {key: value for key, value in pages.items() if value.get("matches")},
        "diagnostics": diagnostics,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("snapshot", type=Path)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    if "work" not in {p.lower() for p in args.output.resolve().parts}:
        parser.error("Unreviewed subject identities must remain under work")
    result = fingerprint_subjects(args.archive, args.snapshot, args.catalog)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(
        json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(
        json.dumps(
            {
                k: v if k not in {"pages", "diagnostics"} else len(v)
                for k, v in result.items()
            },
            ensure_ascii=False,
            indent=2,
        )
    )


if __name__ == "__main__":
    main()
