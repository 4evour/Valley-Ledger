"""Synthetic fixtures only: do not embed third-party Wiki snapshots in tests."""

from __future__ import annotations

import hashlib
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "knowledge"))
from lua_literal import LiteralError, LuaLiteral, read_table  # noqa: E402
from normalize_snapshot import FIELDS, normalize, normalize_id  # noqa: E402


def page(module, text, revision=10):
    return {
        "title": "Module:" + module,
        "pageid": revision + 100,
        "revisions": [
            {
                "revid": revision,
                "timestamp": "2026-01-01T00:00:00Z",
                "slots": {"main": {"content": text}},
            }
        ],
    }


def snapshot(*pages):
    return {
        "fetchedAt": "2026-01-02T00:00:00Z",
        "response": {"query": {"pages": list(pages)}},
    }


def kinds(result):
    return {entry["kind"] for entry in result["diagnostics"]}


# Original synthetic names/NPCs; not copied from a Wiki.
NAMES = 'return {["(O)1"]="样本甲", ["(O)2"]="样本乙"}'
GIFTS = 'return {["样本甲"]={["最爱"]={"角色甲"},["喜欢"]={},["一般"]={},["不喜欢"]={},["讨厌"]={}}}'


class LiteralTests(unittest.TestCase):
    def test_nested_literals_and_comments(self):
        self.assertEqual(
            read_table(
                '--[[note]] return {name="x", rows={true,false,nil,2,-3,1.5}}; -- end'
            ),
            {"name": "x", "rows": [True, False, None, 2, -3, 1.5]},
        )

    def test_empty_table_is_not_assumed_object(self):
        self.assertEqual(read_table("return {}"), [])

    def test_explicit_and_array_keys(self):
        self.assertEqual(
            read_table('return {"a", [3]="c", tag="x"}'), {1: "a", 3: "c", "tag": "x"}
        )

    def test_string_escapes(self):
        self.assertEqual(read_table(r'return {"\x41\065\n"}'), ["AA\n"])

    def test_rejects_duplicate_keys_including_implicit_collision(self):
        for text in ("return {a=1,a=2}", 'return {[1]="a","b"}'):
            with self.subTest(text=text), self.assertRaises(LiteralError):
                read_table(text)

    def test_never_evaluates_expressions_or_code(self):
        for text in (
            'return {os.execute("cmd")}',
            "local a={} return a",
            "return {1+2}",
            'return {require("x")}',
            'return {} print("x")',
            'return {"a" .. "b"}',
        ):
            with self.subTest(text=text), self.assertRaises(LiteralError):
                read_table(text)

    def test_rejects_malformed_or_unsupported_input(self):
        for text in (
            "return {",
            "return {a=1 b=2}",
            "return {1abc}",
            "return {1e}",
            "return true",
            "return {[true]=1}",
            'return {"\n"}',
            "--[[unfinished",
            r'return {"\999"}',
        ):
            with self.subTest(text=text), self.assertRaises(LiteralError):
                read_table(text)

    def test_depth_limit(self):
        with self.assertRaises(LiteralError):
            LuaLiteral("return {{{1}}}", max_depth=1).read()

    def test_size_limit(self):
        with self.assertRaises(LiteralError):
            read_table(" " * 5_000_001)

    def test_rejects_oversized_integer_literal_as_literal_error(self):
        with self.assertRaises(LiteralError):
            read_table("return {" + "9" * 4301 + "}")

    def test_rejects_non_finite_float_literals(self):
        for raw in ("1e999", "-1e999"):
            with self.subTest(raw=raw), self.assertRaises(LiteralError):
                read_table(f"return {{{raw}}}")

    def test_accepts_integer_at_digit_limit(self):
        raw = "9" * 4300
        self.assertEqual(read_table(f"return {{{raw}}}"), [int(raw)])

    def test_single_line_comments_support_lf_crlf_and_cr(self):
        for ending in ("\n", "\r\n", "\r"):
            with self.subTest(ending=repr(ending)):
                self.assertEqual(
                    read_table(
                        f"-- before{ending}return {{1, -- mid{ending}2}} -- end{ending}"
                    ),
                    [1, 2],
                )

    def test_failure_line_numbers_count_all_line_endings(self):
        for ending in ("\n", "\r\n", "\r"):
            with self.subTest(ending=repr(ending)):
                with self.assertRaisesRegex(LiteralError, r"^line 2,"):
                    read_table(f"-- comment{ending}return {{")


class NormalizeTests(unittest.TestCase):
    def test_normalizes_prefix_without_merging_variants(self):
        self.assertEqual(normalize_id("(o)1/variant"), ("(O)1", "/variant"))
        self.assertEqual(normalize_id("(bc)Sample"), ("(BC)Sample", ""))
        for value in ("1", "(UNKNOWN)1", "(O)space name"):
            with self.subTest(value=value), self.assertRaises(ValueError):
                normalize_id(value)

    def test_all_fields_remain_uncovered_and_not_releasable(self):
        result = normalize(snapshot(page("Items/zh/id/name", NAMES)))
        self.assertFalse(result["releaseEligible"])
        self.assertEqual(result["purpose"], "research_only")
        self.assertEqual(result["coverage"]["completeEncyclopediaItems"], 0)
        self.assertEqual(
            result["items"]["(O)1"]["fields"], dict.fromkeys(FIELDS, "not_covered")
        )

    def test_preserves_exact_revision_hash_and_capture_time(self):
        result = normalize(snapshot(page("Items/zh/id/name", NAMES)))
        source = next(iter(result["sources"].values()))
        self.assertEqual(source["revisionId"], 10)
        self.assertEqual(source["sha256"], hashlib.sha256(NAMES.encode()).hexdigest())
        self.assertEqual(source["fetchedAt"], "2026-01-02T00:00:00Z")
        self.assertEqual(source["licenseStatus"], "unresolved")

    def test_raw_response_does_not_invent_capture_time(self):
        result = normalize(snapshot(page("Items/zh/id/name", NAMES))["response"])
        self.assertIn("historical_capture_time_not_recorded", kinds(result))
        self.assertIsNone(next(iter(result["sources"].values()))["fetchedAt"])

    def test_legacy_api_dictionary_and_star_slot(self):
        entry = page("Items/zh/id/name", NAMES)
        entry["revisions"][0]["slots"]["main"] = {"*": NAMES}
        result = normalize({"query": {"pages": {"110": entry}}})
        self.assertEqual(result["coverage"]["catalogItems"], 2)

    def test_three_duplicate_modules_stay_rejected(self):
        result = normalize(
            snapshot(*(page("Items/zh/id/name", NAMES, revision=i) for i in range(3)))
        )
        self.assertEqual(result["items"], {})
        self.assertEqual(
            sum(d["kind"] == "duplicate_module" for d in result["diagnostics"]), 2
        )

    def test_invalid_duplicate_does_not_reenable_module(self):
        broken = {"title": "Module:Items/zh/id/name"}
        result = normalize(snapshot(broken, page("Items/zh/id/name", NAMES)))
        self.assertEqual(result["items"], {})
        self.assertIn("duplicate_module", kinds(result))

    def test_bad_lua_diagnoses_without_claiming_empty_coverage(self):
        result = normalize(
            snapshot(page("Items/zh/id/name", 'return os.execute("bad")'))
        )
        self.assertIn("parse_error", kinds(result))
        self.assertIn("module_not_covered", kinds(result))

    def test_oversized_integer_source_is_parse_error_without_aborting_batch(self):
        result = normalize(
            snapshot(
                page("Items/zh/id/name", NAMES),
                page(
                    "FishPond/data",
                    "return {fish={sample={days=" + "9" * 4301 + "}}}",
                    11,
                ),
            )
        )
        self.assertEqual(result["coverage"]["catalogItems"], 2)
        self.assertIn("(O)1", result["items"])
        self.assertEqual(result["fishPondRecords"], {})
        parse_errors = [
            entry for entry in result["diagnostics"] if entry["kind"] == "parse_error"
        ]
        self.assertEqual(len(parse_errors), 1)
        self.assertEqual(parse_errors[0]["title"], "Module:FishPond/data")

    def test_missing_content_and_revision_are_diagnostic(self):
        entries = [
            {"title": "Module:Items/zh/id/name"},
            {"title": "Module:Items/en/id/name", "revisions": [{"revid": 10}]},
        ]
        self.assertTrue(
            {"missing_revision", "missing_content"}
            <= kinds(normalize(snapshot(*entries)))
        )

    def test_variants_remain_separate_from_base_items(self):
        result = normalize(
            snapshot(
                page(
                    "Items/zh/id/name",
                    'return {["(O)1"]="样本甲",["(O)1/variant"]="样本甲变体"}',
                )
            )
        )
        self.assertIn("(O)1", result["items"])
        self.assertIn("(O)1/variant", result["variants"])
        self.assertNotIn("(O)1/variant", result["items"])

    def test_unambiguous_gifts_join_but_stay_source_only(self):
        result = normalize(
            snapshot(
                page("Items/zh/id/name", NAMES), page("GiftTastes/Data", GIFTS, 11)
            )
        )
        self.assertEqual(
            result["items"]["(O)1"]["giftRecordRefs"], ["GiftTastes/Data|样本甲"]
        )
        self.assertEqual(
            result["giftRecords"]["GiftTastes/Data|样本甲"]["verification"],
            "source_only",
        )
        self.assertEqual(result["items"]["(O)1"]["fields"]["gifts"], "not_covered")

    def test_ambiguous_names_never_arbitrarily_join(self):
        result = normalize(
            snapshot(
                page("Items/zh/id/name", NAMES.replace("样本乙", "样本甲")),
                page("GiftTastes/Data", GIFTS, 11),
            )
        )
        self.assertNotIn("giftRecordRefs", result["items"]["(O)1"])
        self.assertIn("gift_identity_ambiguous_or_missing", kinds(result))

    def test_conflicting_gifts_are_diagnosed(self):
        conflicting = GIFTS.replace('["喜欢"]={}', '["喜欢"]={"角色甲"}')
        result = normalize(snapshot(page("GiftTastes/Data", conflicting)))
        self.assertEqual(result["giftRecords"], {})
        self.assertIn("conflicting_or_invalid_gifts", kinds(result))

    def test_invalid_gift_name_is_diagnosed_not_crashed(self):
        result = normalize(
            snapshot(page("GiftTastes/Data", GIFTS.replace('["样本甲"]', "[1]")))
        )
        self.assertEqual(result["giftRecords"], {})
        self.assertIn("invalid_gift_identity", kinds(result))

    def test_unsupported_gift_schema_not_silently_empty(self):
        result = normalize(snapshot(page("GiftTastes/Data", 'return {["样本甲"]={}}')))
        self.assertIn("unsupported_gift_schema", kinds(result))

    def test_fishpond_raw_literals_are_not_verified_semantics(self):
        result = normalize(
            snapshot(page("FishPond/data", "return {fish={sample={days=3}}}"))
        )
        self.assertEqual(result["fishPondRecords"]["sample"]["state"], "not_covered")
        self.assertEqual(
            result["fishPondRecords"]["sample"]["rawStructuredValue"], {"days": 3}
        )

    def test_cli_blocks_non_work_output_before_opening_input(self):
        with tempfile.TemporaryDirectory(prefix="valley-ledger-") as folder:
            output = Path(folder) / "release-data.json"
            run = subprocess.run(
                [
                    sys.executable,
                    str(ROOT / "scripts/knowledge/normalize_snapshot.py"),
                    str(Path(folder) / "absent.json"),
                    str(output),
                ],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertNotEqual(run.returncode, 0)
            self.assertIn("research-only output", run.stderr)
            self.assertFalse(output.exists())


if __name__ == "__main__":
    unittest.main()
