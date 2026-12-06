"""Focused original fixtures for safe table expansion and bounded relations."""

import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts/knowledge"))
from machine_articles import (  # noqa: E402
    generic_inputs,
    machine_rows,
    operation_items,
    route_machine_details,
)
from collection_articles import blank_fields, append_block  # noqa: E402
from recipe_articles import generic_recipe_inputs, recipe_rows  # noqa: E402
from wiki_document import DocumentParser, plain  # noqa: E402


def parse(text):
    parser = DocumentParser()
    parser.feed('<div class="mw-parser-output">' + text + "</div>")
    return parser


class EnrichmentChecks(unittest.TestCase):
    def test_native_machine_routes_intact_operations_only(self):
        fields = blank_fields("fixture")
        append_block(
            fields, "overview", "设备每天生产一件物品，冬天除外。", "总览", "fixture"
        )
        append_block(fields, "overview", "可以从商店购买。", "总览", "fixture")
        append_block(
            fields,
            "specific",
            "材料（5）与产物（1）",
            "可放入的物品",
            "fixture",
            "table",
        )
        book = {"items": {"(BC)Native": {"fields": fields}}}
        stats = route_machine_details(book, {"(BC)Native": {}})
        self.assertEqual(stats["movedIntactBlocks"], 2)
        self.assertEqual(
            fields["uses"]["blocks"][0]["text"], "设备每天生产一件物品，冬天除外。"
        )
        self.assertEqual(fields["overview"]["blocks"][0]["text"], "可以从商店购买。")
        self.assertEqual(fields["specific"]["state"], "not_covered")
        self.assertEqual(fields["processing"]["blocks"][0]["sourceRefs"], ["fixture"])

    def test_rowspan_keeps_shared_input_and_each_output_time(self):
        parser = parse("""<table><tr><th>输入</th><th>输出</th><th>冶炼时间</th></tr>
          <tr><td rowspan="2">材料（5）</td><td>产物甲（1）</td><td>20分钟</td></tr>
          <tr><td>产物乙（2）</td><td>30分钟</td></tr>
          <tr><td colspan="3">分组，不生成配方</td></tr></table>""")
        rows = list(machine_rows(parser))
        self.assertEqual(len(rows), 3)
        self.assertEqual(plain(rows[0][0][0]), plain(rows[1][0][0]))
        self.assertIn("产物乙（2）", rows[1][0][2])
        self.assertIn("30分钟", rows[1][0][2])
        self.assertIsNone(rows[2][0])
        title = parse(
            '<table><tr><th colspan="3">总标题</th></tr><tr><td>正文</td></tr></table>'
        )
        self.assertEqual(list(recipe_rows(title)), [])

    def test_generic_machine_inputs_keep_exclusions_and_unknowns(self):
        objects = {
            "398": {"Category": -79},
            "613": {"Category": -79},
            "420": {"Category": -81},
            "404": {"Category": -81, "ContextTags": ["edible_mushroom"]},
        }
        cell = parse("<p>5个水果（任意，葡萄除外）</p>").root
        found, excluded = generic_inputs(
            "(BC)Dehydrator", {"(O)DriedFruit"}, cell, objects
        )
        self.assertEqual(found, {"(O)613"})
        self.assertIn("(O)398", excluded)
        self.assertEqual(
            generic_inputs("(BC)Unknown", {"(O)DriedFruit"}, cell, objects)[0], set()
        )
        mushroom = parse("<p>5个蘑菇（红蘑菇除外）</p>").root
        self.assertEqual(
            generic_inputs("(BC)Dehydrator", {"(O)DriedMushrooms"}, mushroom, objects)[
                0
            ],
            {"(O)404"},
        )

    def test_generic_recipe_needs_matching_native_recipe(self):
        data = {
            "objects": {"1": {"Category": -4}, "2": {"Category": -5}},
            "cookingrecipes": {"Synthetic": "-4 1/0/900 1"},
        }
        cell = parse("<p>任意鱼（1）</p>").root
        self.assertEqual(generic_recipe_inputs("(O)900", cell, data), {"(O)1"})
        self.assertEqual(generic_recipe_inputs("(O)901", cell, data), set())
        self.assertEqual(
            generic_recipe_inputs("(O)900", parse("<p>材料</p>").root, data), set()
        )

    def test_passive_outputs_and_cask_aging_do_not_turn_source_material_into_input(
        self,
    ):
        passive = parse(
            "<table><tr><th>名称</th><th>季节</th><th>用时</th></tr><tr><td>产物</td><td>春</td><td>1天</td></tr></table>"
        )
        self.assertIsNone(list(machine_rows(passive))[0][0][0])
        self.assertEqual(
            operation_items(
                "(BC)Null", {"machines": {"(BC)Null": {"OutputRules": None}}}
            ),
            (set(), set()),
        )
        aging = parse(
            "<table><tr><th>名字</th><th>材料</th><th>银星品质</th></tr><tr><td>饮料</td><td>水果（1）</td><td>14天</td></tr></table>"
        )
        row = list(machine_rows(aging))[0][0]
        self.assertEqual(plain(row[0]), "饮料")
        self.assertEqual(plain(row[1]), "饮料")


if __name__ == "__main__":
    unittest.main()
