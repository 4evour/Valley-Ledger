"""Polite, resumable public MediaWiki captures. Raw responses stay in work/ only.

No authentication, challenge solving, alternate proxy or 403 retries. A blocked or
rate-limited response stops the run; a missing page is recorded, not invented.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import time
from datetime import datetime, timezone
from pathlib import Path
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen

SITE = "https://wiki.biligame.com/stardewvalley"
MAX_BYTES = 8 * 1024 * 1024
USER_AGENT = "ValleyLedger/0.1 (https://github.com/4evour/Valley-Ledger; offline encyclopedia research)"


def digest(value: dict) -> str:
    body = json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
    return hashlib.sha256(body.encode("utf-8")).hexdigest()


def validate_titles(titles: list[str]) -> list[str]:
    if not isinstance(titles, list) or len(titles) > 5000:
        raise ValueError("expected at most 5000 page titles")
    result = []
    for title in titles:
        if (
            not isinstance(title, str)
            or not title.strip()
            or len(title) > 255
            or any(ord(char) < 32 for char in title)
            or "|" in title
        ):
            raise ValueError("invalid page title")
        if title not in result:
            result.append(title)
    return result


def request_parameters(titles: list[str], kind: str) -> dict:
    titles = validate_titles(titles)
    common = {"format": "json", "formatversion": 2, "maxlag": 5}
    if kind == "parse" and len(titles) == 1:
        return {
            **common,
            "action": "parse",
            "page": titles[0],
            "prop": "text|revid|templates|displaytitle",
            "redirects": 1,
            "disableeditsection": 1,
        }
    if kind == "revisions" and 1 <= len(titles) <= 20:
        return {
            **common,
            "action": "query",
            "prop": "revisions",
            "titles": "|".join(titles),
            "rvprop": "ids|timestamp|content",
            "rvslots": "main",
        }
    raise ValueError("unsupported capture kind or batch size")


def capture(titles: list[str], kind: str, opener=urlopen) -> dict:
    url = SITE + "/api.php?" + urlencode(request_parameters(titles, kind))
    request = Request(
        url, headers={"User-Agent": USER_AGENT, "Accept": "application/json"}
    )
    with opener(request, timeout=40) as response:
        # Do not silently follow a redirect to another site/login service.
        if not response.geturl().startswith(SITE + "/api.php?"):
            raise ValueError("unexpected response origin")
        if "application/json" not in response.headers.get("Content-Type", ""):
            raise ValueError(
                "expected public JSON response, not a challenge/login page"
            )
        raw = response.read(MAX_BYTES + 1)
    if len(raw) > MAX_BYTES:
        raise ValueError("response exceeds byte limit")
    result = json.loads(raw)
    if not isinstance(result, dict):
        raise ValueError("invalid API document")
    error = result.get("error", {})
    if error and error.get("code") not in {"missingtitle", "invalidtitle"}:
        raise ValueError("API refused capture: " + str(error.get("code")))
    return {
        "schemaVersion": 1,
        "captureFormat": "valleyledger-mediawiki-v1",
        "sourceSite": SITE,
        "requestedTitles": titles,
        "kind": kind,
        "requestUrl": url,
        "fetchedAt": datetime.now(timezone.utc).isoformat(),
        "responseSha256": digest(result),
        "hashFormat": "canonical-json-utf8-v1",
        "response": result,
    }


def valid_cache(value: dict, titles: list[str], kind: str) -> bool:
    return (
        value.get("captureFormat") == "valleyledger-mediawiki-v1"
        and value.get("sourceSite") == SITE
        and value.get("requestedTitles") == titles
        and value.get("kind") == kind
        and value.get("responseSha256") == digest(value.get("response", {}))
    )


def atomic_json(path: Path, value: dict) -> None:
    temporary = path.with_name(path.name + ".tmp")
    temporary.write_text(
        json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    temporary.replace(path)


def run(titles: list[str], output: Path, kind: str, delay: float, limit: int = 0):
    if "work" not in {part.lower() for part in output.resolve().parts}:
        raise ValueError("raw captures must remain inside a work directory")
    if not math.isfinite(delay) or not 0 <= delay <= 60 or limit < 0:
        raise ValueError("invalid delay or item limit")
    output.mkdir(parents=True, exist_ok=True)
    batch_size = 1 if kind == "parse" else 20
    requested = validate_titles(titles)
    if limit:
        requested = requested[:limit]
    counts = {"cached": 0, "captured": 0, "missing": 0}
    for index in range(0, len(requested), batch_size):
        batch = requested[index : index + batch_size]
        key = hashlib.sha256((kind + "\n" + "\n".join(batch)).encode()).hexdigest()[:24]
        path = output / (key + ".json")
        if path.exists():
            value = json.loads(path.read_text(encoding="utf-8"))
            if not valid_cache(value, batch, kind):
                raise ValueError("existing capture failed checksum/identity validation")
            counts["cached"] += len(batch)
            continue
        try:
            value = capture(batch, kind)
        except HTTPError as error:
            body = error.read(65536) if error.fp is not None else b""
            atomic_json(
                output / "_capture-stop.json",
                {
                    "status": "stopped",
                    "httpStatus": error.code,
                    "requestedTitles": batch,
                    "kind": kind,
                    "receivedAt": datetime.now(timezone.utc).isoformat(),
                    "bodySha256": hashlib.sha256(body).hexdigest(),
                    "automaticRetries": 0,
                },
            )
            raise
        atomic_json(path, value)
        counts["captured"] += len(batch)
        if "error" in value["response"]:
            counts["missing"] += len(batch)
        print(f"{index + len(batch)}/{len(requested)} {batch[0]} {counts}", flush=True)
        time.sleep(max(1.5, delay))
    return counts


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("titles", type=Path, help="JSON array of page titles")
    parser.add_argument("output", type=Path)
    parser.add_argument("--kind", choices=["parse", "revisions"], default="parse")
    parser.add_argument("--delay", type=float, default=2)
    parser.add_argument("--limit", type=int, default=0)
    args = parser.parse_args()
    try:
        counts = run(
            json.loads(args.titles.read_text(encoding="utf-8-sig")),
            args.output,
            args.kind,
            args.delay,
            args.limit,
        )
        print(json.dumps(counts, ensure_ascii=False))
    except (ValueError, OSError, HTTPError) as error:
        parser.exit(1, f"Capture stopped without bypass/retry: {error}\n")


if __name__ == "__main__":
    main()
