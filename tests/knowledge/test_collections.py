"""Focused identity/row checks; all fixtures are original synthetic text."""

from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "knowledge"))
from collection_articles import add_clothing_articles  # noqa: E402
from item_identity import normalized_name  # noqa: E402


class CollectionChecks(unittest.TestCase):
    def test_presentation_spaces_do_not_merge_distinct_names(self):
        self.assertEqual(normalized_name("破损的 CD"), normalized_name("破损的CD"))
        self.assertEqual(normalized_name("Joja 可乐"), normalized_name("Joja可乐"))
        self.assertNotEqual(normalized_name("Red Shirt"), normalized_name("RedShirt"))
        self.assertNotEqual(normalized_name("红色上衣"), normalized_name("蓝色上衣"))

    def test_same_name_requires_sprite_and_keeps_conditions_not_description(self):
        raw = """<div class="mw-parser-output">
        <p>每制作一件衣物需要在送料口消耗一个布料，线轴仅选一个材料。此句为原创测试文字。</p>
        <p>在创建角色时选择的上衣是不可以染色的；此句为原创测试文字。</p>
        <h2>上衣</h2><table><tr><th>图片</th><th>名称</th><th>描述</th><th>是否能染色</th><th>配方（布料+）</th></tr>
        <tr><td><img alt="Shirt007a.png"></td><td>测试上衣</td><td>EXCLUDED_DESCRIPTION</td><td>是</td><td>材料甲 或 材料乙</td></tr></table>
        <h2>下装</h2><table><tr><th>名称</th><th>是否能染色</th><th>配方</th></tr>
        <tr><td>歧义裤子</td><td>否</td><td>EXCLUDED_AMBIGUOUS</td></tr></table></div>"""
        catalog = {
            "gameVersion": "fixture",
            "items": [
                {
                    "itemId": "(S)1",
                    "name": "测试上衣",
                    "spriteIndex": 7,
                    "textureName": "Characters/Farmer/shirts",
                },
                {
                    "itemId": "(S)2",
                    "name": "测试上衣",
                    "spriteIndex": 8,
                    "textureName": "Characters/Farmer/shirts",
                },
                {"itemId": "(P)1", "name": "歧义裤子"},
                {"itemId": "(P)2", "name": "歧义裤子"},
            ],
        }
        book = {"items": {}, "sources": {}, "diagnostics": []}
        with tempfile.TemporaryDirectory() as folder:
            snapshot = Path(folder)
            pages = snapshot / "content/zh/pages"
            pages.mkdir(parents=True)
            (pages / "1.html").write_text(raw, encoding="utf-8")
            add_clothing_articles(
                book,
                snapshot,
                catalog,
                [{"id": 1, "title": "裁缝"}],
                lambda *_: ("source", {"title": "裁缝"}),
            )
        self.assertEqual(set(book["items"]), {"(S)1"})
        fields = book["items"]["(S)1"]["fields"]
        text = "\n".join(
            block["text"] for field in fields.values() for block in field["blocks"]
        )
        self.assertIn("线轴仅选一个材料", text)
        self.assertIn("每次只消耗一个", text)
        self.assertIn("创建角色", text)
        self.assertNotIn("EXCLUDED", text)
        self.assertTrue(
            any(d["kind"] == "ambiguous_clothing_row" for d in book["diagnostics"])
        )
        self.assertEqual(book["items"]["(S)1"]["identityBinding"]["gameSpriteIndex"], 7)


if __name__ == "__main__":
    unittest.main()
