"""Original synthetic fixtures for field routing and exact machine relations."""

from __future__ import annotations

import hashlib
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "knowledge"))
from collection_articles import blank_fields  # noqa: E402
from machine_articles import add_machine_relations, machine_rows, linked_items  # noqa: E402
from wiki_document import DocumentParser, extract_document  # noqa: E402
from shared_output_articles import add_shared_output_articles, named_parts  # noqa: E402


class MachineChecks(unittest.TestCase):
    def test_routing_keeps_crop_stats_and_pond_subsections(self):
        raw = """<div class="mw-parser-output"><div id="infoboxborder"><table>
        <tr><th>成熟需</th><td>6天</td></tr></table></div>
        <h2>用途</h2><p>用途原文。</p><h2>加工产品</h2><p>加工条件原文。</p>
        <h2>鱼塘</h2><h3>产物</h3><p>鱼塘条件原文。</p>
        <h2>获取途径</h2><p>获取原文。</p></div>"""
        blocks, errors = extract_document(raw)
        self.assertFalse(errors)
        by_text = {b["text"]: b["field"] for b in blocks}
        self.assertEqual(by_text["成熟需：6天"], "specific")
        self.assertEqual(by_text["用途原文。"], "uses")
        self.assertEqual(by_text["加工条件原文。"], "processing")
        self.assertEqual(by_text["鱼塘条件原文。"], "specific")
        self.assertEqual(by_text["获取原文。"], "acquisition")

    def test_machine_row_never_expands_shared_identity_or_spans(self):
        parser = DocumentParser()
        parser.feed("""<div class="mw-parser-output"><table>
        <tr><th>原料</th><th>产物</th><th>时间</th></tr>
        <tr><td><a href="../../zh/pages/1.html">同名材料</a></td><td>成品</td><td>10分钟</td></tr>
        <tr><td colspan="2">条件</td><td>不猜行列</td></tr></table></div>""")
        rows = list(machine_rows(parser))
        self.assertEqual(len(rows), 2)
        self.assertIsNone(rows[1][0])
        self.assertEqual(
            linked_items(
                rows[0][0][0],
                {"1": {"(O)1", "(O)2"}},
                {"(O)1": "同名材料", "(O)2": "另一种材料"},
            ),
            {"(O)1"},
        )
        self.assertEqual(linked_items(rows[0][0][0], {"1": {"(O)1", "(O)2"}}), set())

    def test_linked_rows_keep_fuel_chance_and_conditions_without_flavor(self):
        raw = """<div class="mw-parser-output"><p>本机为合成测试机器。</p>
        <h2>使用</h2><p>每次需要辅料煤1个；任意替代材料只需一种。</p>
        <h2>产品</h2><p>夜间耗时不同，不能按分钟直接推断小时。</p>
        <table><tr><th>图片</th><th>名称</th><th>描述</th><th>原料</th><th>时间</th><th>概率</th></tr>
        <tr><td>NO_IMAGE</td><td><a href="../../zh/pages/2.html">成品（2）</a></td><td>NO_FLAVOR</td>
        <td><a href="../../zh/pages/1.html">材料（3）</a></td><td>20分钟</td><td>25%</td></tr>
        </table><h2>注释</h2><ol class="references"><li>概率受明确的合成条件限制。</li></ol></div>"""
        sources = {
            f"s{n}": {"pageId": n, "title": name}
            for n, name in [(1, "材料"), (2, "成品"), (3, "机器")]
        }
        book = {"items": {}, "sources": sources, "diagnostics": []}
        for item_id, number, name in [
            ("(O)1", 1, "材料"),
            ("(O)2", 2, "成品"),
            ("(BC)3", 3, "机器"),
        ]:
            book["items"][item_id] = {
                "itemId": item_id,
                "name": name,
                "identityBinding": {"articleTitle": name},
                "fields": blank_fields(f"s{number}"),
            }

        def source_metadata(page, content, parser):
            return "s3", {
                "pageId": 3,
                "title": "机器",
                "renderedSha256": hashlib.sha256(content).hexdigest(),
            }

        with tempfile.TemporaryDirectory() as folder:
            snapshot = Path(folder)
            pages = snapshot / "content/zh/pages"
            pages.mkdir(parents=True)
            (pages / "3.html").write_text(raw, encoding="utf-8")
            add_machine_relations(
                book, snapshot, [{"id": 3, "title": "机器"}], source_metadata
            )
        processing = book["items"]["(O)1"]["fields"]["processing"]
        self.assertEqual(processing["state"], "value")
        text = "\n".join(b["text"] for b in processing["blocks"])
        for expected in [
            "辅料煤1个",
            "替代材料只需一种",
            "夜间耗时不同",
            "成品（2）",
            "材料（3）",
            "20分钟",
            "25%",
            "概率受明确的合成条件限制",
        ]:
            self.assertIn(expected, text)
        self.assertNotIn("NO_FLAVOR", text)
        self.assertNotIn("NO_IMAGE", text)
        acquisition = book["items"]["(O)2"]["fields"]["acquisition"]
        self.assertEqual(acquisition["state"], "value")
        self.assertIn("s3", acquisition["sourceRefs"])
        self.assertEqual(book["machineCompilation"]["acceptedRows"], 1)
        self.assertFalse(book["machineCompilation"]["categoryExpansion"])

    def test_shared_output_identity_requires_exact_named_parts_and_preserves_conditions(
        self,
    ):
        self.assertEqual(named_parts("成品甲和成品乙"), {"成品甲", "成品乙"})
        self.assertEqual(named_parts("关于成品甲的总览"), set())
        machine = """<div class="mw-parser-output"><table>
        <tr><th>原料</th><th>产物</th><th>时间</th></tr>
        <tr><td>材料甲</td><td><a href="../../zh/pages/4.html">成品甲</a></td><td>10分钟</td></tr>
        <tr><td>材料乙</td><td><a href="../../zh/pages/4.html">成品乙</a></td><td>20分钟</td></tr>
        <tr><td>材料丙</td><td><a href="../../zh/pages/5.html">成品丙</a></td><td>30分钟</td></tr>
        </table></div>"""
        shared = """<div class="mw-parser-output"><p>成品甲和成品乙是两种不同制品。</p>
        <h2>获取</h2><p>成品甲只能使用原料甲；成品乙只能使用原料乙。</p></div>"""
        book = {
            "items": {
                "(BC)3": {
                    "itemId": "(BC)3",
                    "name": "机器",
                    "identityBinding": {"articleTitle": "机器"},
                    "fields": blank_fields("s3"),
                }
            },
            "sources": {"s3": {"pageId": 3, "title": "机器"}},
            "diagnostics": [],
        }
        index = [
            {"id": 3, "title": "机器"},
            {"id": 4, "title": "成品甲和成品乙"},
            {"id": 5, "title": "关于成品丙的总览"},
        ]
        catalog = {
            "gameVersion": "fixture",
            "items": [
                {"itemId": f"(O){n}", "name": name}
                for n, name in [(1, "成品甲"), (2, "成品乙"), (4, "成品丙")]
            ],
        }

        def metadata(page, raw, parser):
            return f"s{page['id']}", {
                "title": page["title"],
                "pageId": page["id"],
                "renderedSha256": hashlib.sha256(raw).hexdigest(),
            }

        with tempfile.TemporaryDirectory() as folder:
            snapshot = Path(folder)
            pages = snapshot / "content/zh/pages"
            pages.mkdir(parents=True)
            (pages / "3.html").write_text(machine, encoding="utf-8")
            (pages / "4.html").write_text(shared, encoding="utf-8")
            add_shared_output_articles(book, snapshot, catalog, index, metadata)
        self.assertEqual(set(book["items"]), {"(BC)3", "(O)1", "(O)2"})
        for item_id in ["(O)1", "(O)2"]:
            item = book["items"][item_id]
            self.assertEqual(item["coverageScope"], "shared_named_output_article")
            text = "\n".join(
                b["text"] for f in item["fields"].values() for b in f["blocks"]
            )
            self.assertIn("成品甲只能使用原料甲", text)
            self.assertIn("成品乙只能使用原料乙", text)
            self.assertIn("其他变体规则", text)


if __name__ == "__main__":
    unittest.main()
