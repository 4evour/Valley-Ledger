"""Focused synthetic checks for primary-icon identity and changed sprite rejection."""

from __future__ import annotations

import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "knowledge"))
from subject_articles import validate_match  # noqa: E402
from subject_images import primary_images  # noqa: E402
from wiki_document import DocumentParser  # noqa: E402


class SubjectChecks(unittest.TestCase):
    def test_only_primary_row_can_identify_item(self):
        parser = DocumentParser()
        parser.feed("""<div id="infoboxborder"><table>
        <tr><th id="infoboxheader">测试物品</th></tr>
        <tr><td><img alt="Egg A" src="a.png"><img alt="Egg B" src="b.png"></td></tr>
        <tr><td class="infoboxdetail"><img alt="Ingredient" src="ingredient.png"></td></tr>
        </table></div><p><img alt="Product" src="product.png"></p>""")
        self.assertEqual(
            primary_images(parser),
            [
                {"label": "Egg A", "src": "a.png"},
                {"label": "Egg B", "src": "b.png"},
            ],
        )
        invalid = DocumentParser()
        invalid.feed("""<div id="infoboxborder"><table><tr><th id="infoboxheader">测试</th></tr>
        <tr><th>用途</th><td><img src="product.png"></td></tr></table></div>""")
        self.assertEqual(primary_images(invalid), [])

    def test_same_name_does_not_override_changed_sprite_evidence(self):
        item = {
            "itemId": "(O)1",
            "name": "同名蛋",
            "spriteIndex": 3,
            "textureName": "fixture",
            "iconFingerprint": {
                "format": "trimmed-rgba-dimensions-v1",
                "sha256": "a" * 64,
                "width": 8,
                "height": 9,
            },
        }
        match = {
            "itemId": "(O)1",
            "gameName": "同名蛋",
            "gameSpriteIndex": 3,
            "gameTextureName": "fixture",
            "pixelSha256": "a" * 64,
            "width": 8,
            "height": 9,
        }
        self.assertIs(validate_match(match, {"(O)1": item}), item)
        for changed in (
            {"pixelSha256": "b" * 64},
            {"gameSpriteIndex": 4},
            {"width": 9},
            {"gameName": "另一个蛋"},
        ):
            with self.subTest(changed=changed), self.assertRaises(ValueError):
                validate_match({**match, **changed}, {"(O)1": item})


if __name__ == "__main__":
    unittest.main()
