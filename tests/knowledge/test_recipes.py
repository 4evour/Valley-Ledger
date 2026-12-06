"""Small original fixtures for exact recipe links and readable item facts."""

import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "knowledge"))
from collection_articles import append_block, blank_fields  # noqa: E402
from recipe_articles import add_recipe_relations, route_weapon_details  # noqa: E402
from wiki_document import DocumentParser, plain  # noqa: E402


class RecipeChecks(unittest.TestCase):
    def test_recipe_keeps_quantities_unlock_and_notes_without_category_expansion(self):
        raw = """<div class="mw-parser-output"><table>
        <tr><th>图片</th><th>名称</th><th>描述</th><th>材料</th><th>配方来源</th></tr>
        <tr><td>NO_IMAGE</td><td><a href="../../zh/pages/2.html">成品</a>（3）</td>
        <td>NO_FLAVOR</td><td><a href="../../zh/pages/1.html">材料</a>（2）
        <a href="../../zh/pages/3.html">任意鱼</a>（1）</td><td>技能6级；前提条件<sup class="reference"><a href="#cite_note-1">[1]</a></sup></td></tr>
        <tr><td colspan="5">合并条件行，不猜配方</td></tr></table>
        <h2>参考</h2><ol><li id="cite_note-1">原文脚注限定条件。</li><li id="cite_note-2">UNRELATED_NOTE</li></ol></div>"""
        book = {"items": {}, "sources": {}, "diagnostics": []}
        for n, name in [(1, "材料"), (2, "成品"), (3, "具体鱼")]:
            ref = f"s{n}"
            book["items"][f"(O){n}"] = {
                "name": name,
                "identityBinding": {"articleTitle": name},
                "fields": blank_fields(ref),
            }
            book["sources"][ref] = {"pageId": n, "title": name}
        with tempfile.TemporaryDirectory() as folder:
            snapshot = Path(folder)
            page = snapshot / "content/zh/pages/10.html"
            page.parent.mkdir(parents=True)
            page.write_text(raw, encoding="utf-8")
            add_recipe_relations(
                book,
                snapshot,
                [{"id": 10, "title": "打造"}],
                lambda p, raw, parser: ("s10", {"title": "打造", "pageId": 10}),
            )
        text = book["items"]["(O)1"]["fields"]["uses"]["blocks"][0]["text"]
        for token in ("成品（3）", "材料（2）", "任意鱼（1）", "技能6级", "原文脚注"):
            self.assertIn(token, text)
        self.assertNotIn("NO_FLAVOR", text)
        self.assertNotIn("NO_IMAGE", text)
        self.assertNotIn("UNRELATED_NOTE", text)
        self.assertEqual(
            book["items"]["(O)3"]["fields"]["uses"]["state"], "not_covered"
        )
        self.assertEqual(book["recipeCompilation"]["acceptedRows"], 1)
        self.assertEqual(book["recipeCompilation"]["skippedRows"], 1)
        self.assertEqual(
            book["items"]["(O)2"]["fields"]["acquisition"]["sourceRefs"], ["s2", "s10"]
        )

    def test_weapon_routing_moves_intact_facts_without_dropping_attributes(self):
        fields = blank_fields("s1")
        append_block(fields, "overview", "伤害：60-80", "百科信息框", "s1", "infobox")
        append_block(fields, "overview", "首次获得需要材料。", "总览", "s1")
        append_block(
            fields, "overview", "可以锻造并花费材料结合成下一把武器。", "总览", "s1"
        )
        book = {"items": {"(W)1": {"fields": fields}}}
        before = {b["text"] for f in fields.values() for b in f["blocks"]}
        route_weapon_details(book)
        self.assertEqual(fields["overview"]["blocks"][0]["text"], "伤害：60-80")
        self.assertEqual(fields["acquisition"]["state"], "value")
        self.assertEqual(fields["processing"]["state"], "value")
        self.assertEqual(
            before, {b["text"] for f in fields.values() for b in f["blocks"]}
        )

    def test_visual_labels_preserve_quality_money_and_unknown_item_names(self):
        parser = DocumentParser()
        parser.feed(
            '<p><img alt="Orange Juice.png"/>720<img alt="Gold.png"/>'
            '<img alt="Gold Quality Icon.png"/><img alt="Mining Skill Icon.png"/>'
            '<img alt="Marker4x7.png"/><img alt="Unknown Precious Item.png"/></p>'
        )
        text = plain(parser.root)
        for word in ("果汁", "720", "金星", "Unknown Precious Item"):
            self.assertIn(word, text)
        self.assertNotIn("Skill Icon", text)
        self.assertNotIn("Marker4x7", text)


if __name__ == "__main__":
    unittest.main()
