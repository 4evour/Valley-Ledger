"""Import only text pages and metadata from a hash-pinned public Wiki snapshot.

No executable, image or stylesheet is extracted; no archive path is trusted.
The importer does not fetch websites or grant a distribution license.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import tarfile
from pathlib import Path, PurePosixPath

import zstandard


def file_hash(path: Path) -> str:
    hasher = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(4 * 1024 * 1024), b""):
            hasher.update(chunk)
    return hasher.hexdigest()


def import_snapshot(
    archive: Path, output: Path, expected_sha256: str, languages: list[str]
):
    if not re.fullmatch(r"[0-9a-f]{64}", expected_sha256):
        raise ValueError("Expected an explicit SHA-256 from the published content lock")
    if any(not re.fullmatch(r"[a-z]{2}", language) for language in languages):
        raise ValueError("Invalid language code")
    actual = file_hash(archive)
    if actual != expected_sha256:
        raise ValueError("Snapshot archive checksum mismatch; nothing imported")
    if output.exists():
        raise ValueError("Import output must be a new directory")
    output.mkdir(parents=True)
    extracted, total, names = 0, 0, set()
    try:
        with (
            archive.open("rb") as stream,
            zstandard.ZstdDecompressor().stream_reader(stream) as decompressed,
            tarfile.open(fileobj=decompressed, mode="r|") as tar,
        ):
            for member in tar:
                path = PurePosixPath(member.name)
                if path.is_absolute() or ".." in path.parts or "\\" in member.name:
                    raise ValueError("Unsafe snapshot member")
                selected = (
                    member.name == "manifest.json"
                    or member.name == "content/translations.json"
                )
                selected |= (
                    len(path.parts) == 3
                    and path.parts[:2] == ("content", "search")
                    and path.stem in languages
                    and path.suffix == ".json"
                )
                selected |= (
                    len(path.parts) == 4
                    and path.parts[0] == "content"
                    and path.parts[1] in languages
                    and path.parts[2] == "pages"
                    and path.suffix == ".html"
                    and path.stem.isdecimal()
                )
                if not selected:
                    continue
                if (
                    not member.isfile()
                    or member.issym()
                    or member.islnk()
                    or not 0 < member.size <= 32 * 1024 * 1024
                ):
                    raise ValueError("Invalid selected snapshot member")
                if member.name in names:
                    raise ValueError("Duplicate selected snapshot path")
                names.add(member.name)
                total += member.size
                if total > 2 * 1024 * 1024 * 1024 or len(names) > 50000:
                    raise ValueError("Snapshot extraction limit exceeded")
                target = output.joinpath(*path.parts)
                target.parent.mkdir(parents=True, exist_ok=True)
                with (
                    tar.extractfile(member) as source,
                    target.open("xb") as destination,
                ):
                    while chunk := source.read(1024 * 1024):
                        destination.write(chunk)
                extracted += 1
        manifest = json.loads((output / "manifest.json").read_text(encoding="utf-8"))
        record = {
            "schemaVersion": 1,
            "archiveName": archive.name,
            "archiveSha256": actual,
            "snapshotId": manifest.get("snapshot_id"),
            "languages": languages,
            "textFiles": extracted,
            "bytes": total,
        }
        (output / "IMPORT.json").write_text(
            json.dumps(record, indent=2) + "\n", encoding="utf-8"
        )
        return record
    except Exception:
        # Keep incomplete inputs for diagnosis, but never leave the success marker.
        (output / "IMPORT-FAILED.txt").write_text(
            "Incomplete import; do not compile or distribute.\n", encoding="utf-8"
        )
        raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--sha256", required=True)
    parser.add_argument("--language", action="append", default=[])
    args = parser.parse_args()
    print(
        json.dumps(
            import_snapshot(
                args.archive, args.output, args.sha256, args.language or ["zh"]
            ),
            ensure_ascii=False,
            indent=2,
        )
    )


if __name__ == "__main__":
    main()
