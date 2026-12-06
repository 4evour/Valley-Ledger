"""Original fixtures for batch planting/common-fact routing and readable text."""

import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "knowledge"))
from collection_articles import append_block, blank_fields  # noqa: E402
from planting_articles import route_common_details, route_planting_details  # noqa: E402
from wiki_document import DocumentParser, plain, tidy  # noqa: E402


class PlantingChecks(unittest.TestCase):
    def test_routes_multiple_seed_names_and_keeps_source_conditions(self):
        book = {"items": {}}
        for i, name in enumerate(["原创南瓜种子", "原创春种子", "原创树苗"]):
            f = blank_fields("s1")
            for target, text, heading in [
                ("overview", "作物：原创产物", "百科信息框：信息"),
                ("overview", "杂货店：金100", "百科信息框：购买价格"),
                ("acquisition", "季节：秋季", "百科信息框：信息"),
                ("specific", "成熟需：13天", "百科信息框：信息"),
            ]:
                append_block(f, target, text, heading, "s1", "infobox")
            append_block(
                f, "specific", "13天；每7天可再次收获", "生长阶段", "s1", "table"
            )
            book["items"][str(i)] = {"name": name, "fields": f}
        before = [
            [b["text"] for f in i["fields"].values() for b in f["blocks"]]
            for i in book["items"].values()
        ]
        route_common_details(book)
        route_planting_details(book)
        for item, original in zip(book["items"].values(), before):
            fields = item["fields"]
            self.assertCountEqual(
                original, [b["text"] for f in fields.values() for b in f["blocks"]]
            )
            self.assertIn("金100", fields["acquisition"]["blocks"][0]["text"])
            self.assertEqual(len(fields["uses"]["blocks"]), 4)
            self.assertTrue(
                all(b["sourceRefs"] == ["s1"] for b in fields["uses"]["blocks"])
            )
        self.assertEqual(book["plantingRouting"]["items"], 3)

    def test_general_purchase_routing_leaves_attributes_and_actual_gaps(self):
        f = blank_fields("s1")
        append_block(f, "overview", "伤害：10-20", "百科信息框", "s1", "infobox")
        append_block(f, "overview", "可以在原创商店买到，第二年才出售。", "总览", "s1")
        append_block(
            f, "overview", "本物品对应共用页面中的明确名称。", "共用资料范围", "s1"
        )
        book = {"items": {"(O)1": {"fields": f}}}
        route_common_details(book)
        route_planting_details(book)
        self.assertEqual(f["overview"]["blocks"][0]["text"], "伤害：10-20")
        self.assertIn("第二年", f["acquisition"]["blocks"][0]["text"])
        self.assertEqual(f["sources"]["state"], "value")
        self.assertEqual(f["uses"]["state"], "not_covered")

    def test_decorative_labels_removed_without_removing_item_prices_or_quality(self):
        parser = DocumentParser()
        parser.feed(
            '<p><img alt="Fall.png">秋季 <img alt="Pierre Icon.png">杂货店 '
            'data-sort-value="50"<img alt="Gold.png">150 '
            '<img alt="Gold Quality Icon.png"><img alt="Unknown Item.png"></p>'
        )
        text = tidy(plain(parser.root))
        self.assertEqual(text, "秋季 杂货店 金150 金星Unknown Item")


if __name__ == "__main__":
    unittest.main()
