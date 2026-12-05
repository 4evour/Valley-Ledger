"""Write original synthetic Python-to-C# bridge fixtures; not a Wiki license review."""

from __future__ import annotations

import json
import sys
from pathlib import Path

from test_rendered_book import envelope, html, policy

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "knowledge"))
from compile_book import compile_book  # noqa: E402


def main():
    output = Path(sys.argv[1]).resolve()
    if "work" not in {part.lower() for part in output.parts}:
        raise ValueError("synthetic bridge fixtures must remain under work")
    output.mkdir(parents=True, exist_ok=True)
    capture = envelope(html("<h2>加工</h2><p>原创合成材料 2、产出 3，仅限夜间。</p>"))
    valid = compile_book([capture], policy())
    unreviewed = compile_book([capture], {})
    missing_column = json.loads(json.dumps(valid))
    del missing_column["items"]["(O)900001"]["fields"]["processing"]
    conflict = compile_book(
        [capture],
        policy(),
        [
            {
                "title": "原创样本",
                "revisionId": 1001,
                "anchors": ["材料 2", "产出 3"],
                "fields": ["overview"],
                "note": "原创合成冲突说明，仅测试状态传递。",
            }
        ],
    )
    for name, book in [
        ("valid", valid),
        ("unreviewed", unreviewed),
        ("missing-column", missing_column),
        ("conflict", conflict),
    ]:
        (output / (name + ".json")).write_text(
            json.dumps(book, ensure_ascii=False) + "\n", encoding="utf-8"
        )


if __name__ == "__main__":
    main()
