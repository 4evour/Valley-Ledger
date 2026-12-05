"""Compare decoration identity using exact pixels, retaining hashes only.

Development-only: reads explicitly referenced PNGs in the pinned snapshot in
memory. No picture is saved or copied into the Mod. Native game icon hashes
must be exported separately from the local legitimate game installation.
"""

from __future__ import annotations

import argparse
import hashlib
import io
import json
import tarfile
from collections import defaultdict
from pathlib import Path, PurePosixPath

from PIL import Image
import zstandard

from import_offline_snapshot import file_hash
from wiki_document import DocumentParser, plain, tidy
from collection_articles import ordered_nodes


def rgba_bytes(image):
    pixels = bytearray(image.convert("RGBA").tobytes())
    for offset in range(0, len(pixels), 4):
        if pixels[offset + 3] == 0:
            pixels[offset : offset + 3] = b"\0\0\0"
    return bytes(pixels)


def pixel_hashes(raw):
    with Image.open(io.BytesIO(raw)) as opened:
        if opened.width > 1024 or opened.height > 1024:
            raise ValueError("Source icon exceeds size budget")
        image = opened.convert("RGBA")
    bounds = image.getchannel("A").getbbox()
    if not bounds:
        return []
    image = image.crop(bounds)
    result = []
    for scale in range(1, 9):
        if image.width % scale or image.height % scale:
            continue
        small = image.resize(
            (image.width // scale, image.height // scale), Image.Resampling.NEAREST
        )
        # Only reverse lossless nearest-neighbor scaling, never approximate art.
        if rgba_bytes(small.resize(image.size, Image.Resampling.NEAREST)) != rgba_bytes(
            image
        ):
            continue
        digest = hashlib.sha256(
            f"{small.width}x{small.height}|".encode() + rgba_bytes(small)
        ).hexdigest()
        result.append(
            {
                "scale": scale,
                "width": small.width,
                "height": small.height,
                "sha256": digest,
            }
        )
    return result


def fingerprint_archive(archive: Path, snapshot: Path):
    imported = json.loads((snapshot / "IMPORT.json").read_text(encoding="utf-8"))
    if file_hash(archive) != imported["archiveSha256"]:
        raise ValueError("Archive does not match the reviewed text snapshot")
    requested = defaultdict(list)
    page_hashes = {}
    for page_id, kind in [(245, "FL"), (1765, "WP")]:
        raw = (snapshot / "content/zh/pages" / f"{page_id}.html").read_bytes()
        page_hashes[str(page_id)] = hashlib.sha256(raw).hexdigest()
        parser = DocumentParser()
        parser.feed(raw.decode("utf-8"))
        roots = [
            node
            for node in parser.root.descendants()
            if "mw-parser-output" in node.classes
        ]
        if len(roots) != 1:
            raise ValueError("No unique decoration article content root")
        heading, paragraphs, table_number = "", [], 0
        for node in ordered_nodes(roots[0]):
            if node.tag in {"h2", "h3"}:
                heading = tidy(plain(node)).replace("[编辑]", "").strip()
                paragraphs = []
            elif node.tag == "p" and (text := tidy(plain(node))):
                paragraphs.append(text)
            elif node.tag == "table":
                table_number += 1
                for image in node.descendants("img"):
                    label = image.attrs.get("alt", "")
                    if not label.startswith(
                        "Flooring " if kind == "FL" else "Wallpaper "
                    ) or not label.endswith(" Icon.png"):
                        continue
                    path = PurePosixPath(image.attrs.get("src", ""))
                    if path.parts[:3] != ("..", "..", "assets") or len(path.parts) != 5:
                        raise ValueError("Unexpected local icon reference")
                    member = "content/" + "/".join(path.parts[2:])
                    requested[member].append(
                        {
                            "pageId": page_id,
                            "kind": kind,
                            "label": label,
                            "heading": heading,
                            "table": table_number,
                            "precedingText": paragraphs[-3:],
                        }
                    )
                paragraphs = []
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
                raise ValueError("Invalid referenced icon member")
            raw = tar.extractfile(member).read()
            found[member.name] = {
                "assetSha256": hashlib.sha256(raw).hexdigest(),
                "pixels": pixel_hashes(raw),
                "references": requested[member.name],
            }
    return {
        "format": "trimmed-rgba-dimensions-v1",
        "archiveSha256": imported["archiveSha256"],
        "snapshotId": imported["snapshotId"],
        "pageHashes": page_hashes,
        "requested": len(requested),
        "found": len(found),
        "icons": found,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("snapshot", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    if "work" not in {part.lower() for part in args.output.resolve().parts}:
        parser.error("Fingerprint inputs must remain in a local work directory")
    result = fingerprint_archive(args.archive, args.snapshot)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(
        json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(
        json.dumps(
            {key: value for key, value in result.items() if key != "icons"},
            ensure_ascii=False,
            indent=2,
        )
    )


if __name__ == "__main__":
    main()
