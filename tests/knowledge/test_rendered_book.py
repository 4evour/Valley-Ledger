"""Original synthetic HTML/API fixtures only; no third-party Wiki text or images."""

from __future__ import annotations

import sys
import json
import subprocess
import tempfile
import unittest
from io import BytesIO
from pathlib import Path
from unittest.mock import patch
from urllib.error import HTTPError

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "knowledge"))
from capture_mediawiki import (  # noqa: E402
    SITE,
    capture,
    digest,
    request_parameters,
    run,
    valid_cache,
    validate_titles,
)
from compile_book import compile_book, reviewed_policy  # noqa: E402
from normalize_snapshot import FIELDS  # noqa: E402
from wiki_document import DocumentParser, extract_document, plain, table_text  # noqa: E402


def html(body="", identifier="(O)900001"):
    return (
        '<div class="mw-parser-output"><div class="infoboxborder"><table><tr><td class="infoboxdetail" colspan="2">DO_NOT_DISTRIBUTE_GAME_FLAVOR</td></tr><tr><td>来源</td><td class="infoboxdetail">合成来源</td></tr><tr><td>物品编号</td><td class="infoboxdetail">'
        + identifier
        + "</td></tr></table></div><p>原创样本正文。</p>"
        + body
        + "</div>"
    )


def envelope(text=None, title="原创样本", page=101, revision=1001):
    response = {
        "parse": {
            "title": title,
            "pageid": page,
            "revid": revision,
            "text": text if text is not None else html(),
            "templates": [{"title": "模板:原创合成模板"}],
        }
    }
    return {
        "captureFormat": "valleyledger-mediawiki-v1",
        "kind": "parse",
        "sourceSite": SITE,
        "requestedTitles": [title],
        "requestUrl": SITE + "/api.php?page=" + title,
        "fetchedAt": "2026-12-05T10:00:00+00:00",
        "hashFormat": "canonical-json-utf8-v1",
        "responseSha256": digest(response),
        "response": response,
    }


def policy():
    return {
        "reviewId": "synthetic-test-only",
        "sourceSite": SITE,
        "declaredGeneralLicense": "CC-BY-NC-SA-3.0",
        "policyRevision": 10,
        "policyTitle": "Help",
        "policyRenderedSha256": "a" * 64,
        "status": "general_text_policy_reviewed",
        "licenseUrl": "https://creativecommons.org/licenses/by-nc-sa/3.0/",
        "policyUrl": SITE + "/index.php?title=Help&oldid=10",
    }


class Response(BytesIO):
    def __init__(
        self, body, content_type="application/json", url=SITE + "/api.php?action=parse"
    ):
        super().__init__(body)
        self.headers = {"Content-Type": content_type}
        self.url = url

    def geturl(self):
        return self.url


class CaptureTests(unittest.TestCase):
    def test_titles_are_bounded_deduplicated_and_unicode_preserved(self):
        self.assertEqual(
            validate_titles(["样本", "样本", "Example"]), ["样本", "Example"]
        )
        for titles in [[""], ["x|y"], ["x\n"], ["a" * 256], [None], ["a"] * 5001]:
            with self.assertRaises(ValueError):
                validate_titles(titles)

    def test_only_read_only_requests_and_small_batches(self):
        self.assertEqual(request_parameters(["x"], "parse")["action"], "parse")
        self.assertEqual(request_parameters(["x", "y"], "revisions")["titles"], "x|y")
        for titles, kind in [
            ([], "parse"),
            (["x", "y"], "parse"),
            ([str(i) for i in range(21)], "revisions"),
            (["x"], "edit"),
        ]:
            with self.assertRaises(ValueError):
                request_parameters(titles, kind)

    def test_capture_records_checksum_and_original_request(self):
        seen = []

        def opener(request, timeout):
            seen.append((request, timeout))
            return Response(b'{"parse":{"title":"Synthetic"}}')

        result = capture(["Synthetic"], "parse", opener)
        self.assertTrue(valid_cache(result, ["Synthetic"], "parse"))
        self.assertEqual(len(seen), 1)
        self.assertIn("ValleyLedger", seen[0][0].headers["User-agent"])

    def test_checksum_and_identity_fail_closed(self):
        value = envelope()
        self.assertTrue(valid_cache(value, ["原创样本"], "parse"))
        value["response"]["parse"]["title"] = "tampered"
        self.assertFalse(valid_cache(value, ["原创样本"], "parse"))
        self.assertFalse(valid_cache(envelope(), ["another"], "parse"))

    def test_forbidden_rate_limit_and_custom_error_are_not_retried(self):
        for status in [401, 403, 429, 567]:
            calls = []

            def blocked(request, timeout):
                calls.append(request)
                raise HTTPError(request.full_url, status, "blocked", {}, None)

            with self.assertRaises(HTTPError):
                capture(["x"], "parse", blocked)
            self.assertEqual(len(calls), 1)

    def test_html_challenge_and_unexpected_origin_are_not_captured(self):
        for response in [
            Response(b"<html>challenge</html>", "text/html"),
            Response(b"{}", url="https://example.invalid/login"),
        ]:
            with self.assertRaises(ValueError):
                capture(["x"], "parse", lambda *a, **k: response)

    def test_missing_page_is_explicit_but_maxlag_is_not_empty_success(self):
        missing = capture(
            ["x"],
            "parse",
            lambda *a, **k: Response(b'{"error":{"code":"missingtitle"}}'),
        )
        self.assertIn("error", missing["response"])
        with self.assertRaises(ValueError):
            capture(
                ["x"], "parse", lambda *a, **k: Response(b'{"error":{"code":"maxlag"}}')
            )

    def test_raw_output_guard_precedes_network(self):
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaises(ValueError):
                run(["x"], Path(directory) / "tracked-assets", "parse", 2)

    def test_stop_manifest_records_failure_without_retrying_or_erasing_captures(self):
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "work" / "captures"
            with patch(
                "capture_mediawiki.capture",
                side_effect=HTTPError(
                    SITE, 567, "synthetic", {}, BytesIO(b"synthetic refusal")
                ),
            ) as fetch:
                with self.assertRaises(HTTPError):
                    run(["x"], output, "parse", 2)
                self.assertEqual(fetch.call_count, 1)
            report = json.loads(
                (output / "_capture-stop.json").read_text(encoding="utf-8")
            )
            self.assertEqual(report["httpStatus"], 567)
            self.assertEqual(report["automaticRetries"], 0)

    def test_invalid_timing_and_limits_fail_before_network(self):
        with tempfile.TemporaryDirectory() as directory:
            for delay, limit in [
                (float("inf"), 0),
                (float("nan"), 0),
                (-1, 0),
                (2, -1),
            ]:
                with self.assertRaises(ValueError):
                    run(["x"], Path(directory) / "work", "parse", delay, limit)


class HtmlTests(unittest.TestCase):
    def test_flavor_removed_without_losing_normal_infobox_value_cells(self):
        blocks, errors = extract_document(html())
        text = "\n".join(b["text"] for b in blocks)
        self.assertNotIn("DO_NOT_DISTRIBUTE", text)
        self.assertIn("来源：合成来源", text)
        self.assertIn("物品编号：(O)900001", text)
        self.assertEqual(errors, [])

    def test_markup_assets_navigation_and_scripts_do_not_leak(self):
        blocks, _ = extract_document(
            html(
                '<div class="navbox"><p>DROP_NAV</p></div><script>DROP_SCRIPT</script><style>DROP_STYLE</style><blockquote>DROP_DIALOGUE</blockquote><p>保留 <a href="/example" title="样本"><img src="https://invalid/image.png" alt="Example.png"/></a> 数量 3</p>'
            )
        )
        text = str(blocks)
        self.assertNotIn("DROP_", text)
        self.assertNotIn("https://invalid", text)
        self.assertIn("数量 3", text)

    def test_item_and_npc_icon_links_do_not_duplicate_visible_names(self):
        p = DocumentParser()
        p.feed(
            '<span class="no-wrap"><a href="x" title="样本"><img alt="Example.png"/></a> <a href="x">样本</a></span>'
        )
        self.assertEqual(plain(p.root).strip(), "样本")

    def test_quality_and_currency_icons_keep_textual_meaning(self):
        p = DocumentParser()
        p.feed(
            '<span><img alt="Silver Quality Icon.png"/> 50 <img alt="Gold.png"/></span>'
        )
        self.assertIn("银星", plain(p.root))
        self.assertIn("金", plain(p.root))

    def test_rowspan_context_repeated_and_colspan_shape_retained(self):
        p = DocumentParser()
        p.feed(
            '<table><tr><th colspan="2">条件</th><th>数量</th></tr><tr><td rowspan="2">春季</td><td>晴天</td><td>2</td></tr><tr><td>雨天</td><td>4</td></tr></table>'
        )
        table = next(p.root.descendants("table"))
        text = table_text(table)
        self.assertIn("春季 | 晴天 | 2", text)
        self.assertIn("春季 | 雨天 | 4", text)

    def test_nested_table_keeps_occupation_quality_and_exact_numbers(self):
        blocks, _ = extract_document(
            html(
                "<h2>加工</h2><table><tr><th>设备</th><th>售价</th></tr><tr><td>原创机器</td><td><table><tr><th>普通</th><th>银星</th></tr><tr><td>120</td><td>150</td></tr></table></td></tr></table>"
            )
        )
        text = "\n".join(b["text"] for b in blocks if b["field"] == "processing")
        for value in ["设备", "售价", "原创机器", "普通", "银星", "120", "150"]:
            self.assertIn(value, text)

    def test_subheading_inherits_field_and_history_cannot_reenter_as_facts(self):
        blocks, _ = extract_document(
            html(
                "<h2>送礼</h2><h3>特殊条件</h3><p>条件必须保留</p><h2>历史</h2><h3>旧版本</h3><p>DROP_HISTORY</p><h2>任务</h2><p>客观规则</p>"
            )
        )
        gift = next(b for b in blocks if b["text"] == "条件必须保留")
        self.assertEqual(gift["field"], "gifts")
        self.assertIn("送礼 / 特殊条件", gift["heading"])
        self.assertNotIn("DROP_HISTORY", str(blocks))
        self.assertTrue(any(b["field"] == "requirements" for b in blocks))

    def test_unknown_heading_is_preserved_as_specific_not_invented_relation(self):
        blocks, _ = extract_document(
            html("<h2>原创独有规则</h2><p>任意鱼 × 3，仅在夜间。</p>")
        )
        self.assertTrue(
            any(b["field"] == "specific" and "任意鱼 × 3" in b["text"] for b in blocks)
        )

    def test_invalid_span_is_diagnostic_not_silent_empty_table(self):
        blocks, errors = extract_document(
            html('<h2>打造</h2><table><tr><td colspan="99999">bad</td></tr></table>')
        )
        self.assertTrue(any(e["kind"] == "block_parse_error" for e in errors))
        self.assertNotIn("bad", str(blocks))

    def test_script_only_calendar_is_diagnostic_without_fake_results(self):
        blocks, errors = extract_document(
            html(
                "<h2>作物生长日历</h2><p><div>计算器选项</div><script>generate()</script></p><h2>送礼</h2><p>后续必须保留</p>"
            )
        )
        self.assertTrue(any(e["kind"] == "script_dependent_section" for e in errors))
        self.assertNotIn("计算器选项", str(blocks))
        self.assertIn("后续必须保留", str(blocks))

    def test_upstream_lua_error_is_not_published_as_a_fact(self):
        blocks, errors = extract_document(
            html(
                '<h2>送礼</h2><p><span class="scribunto-error">DROP_LUA_ERROR</span></p>'
            )
        )
        self.assertNotIn("DROP_LUA_ERROR", str(blocks))
        self.assertTrue(errors)

    def test_missing_or_multiple_content_roots_fail(self):
        for text in [
            "<p>x</p>",
            '<div class="mw-parser-output"></div><div class="mw-parser-output"></div>',
        ]:
            with self.assertRaises(ValueError):
                extract_document(text)


class BookTests(unittest.TestCase):
    def test_source_identity_revision_and_unpinned_dependency_boundary_are_kept(self):
        book = compile_book([envelope()], policy())
        self.assertTrue(book["distributionEligible"])
        self.assertFalse(book["releaseEligible"])
        source = next(iter(book["sources"].values()))
        self.assertEqual(source["revisionId"], 1001)
        self.assertEqual(source["dependencyStatus"], "rendered_at_capture_unpinned")
        self.assertIn("oldid=1001", source["url"])
        self.assertEqual(len(source["renderedSha256"]), 64)

    def test_all_columns_exist_and_missing_is_not_verified_none(self):
        item = compile_book([envelope()], policy())["items"]["(O)900001"]
        self.assertEqual(set(item["fields"]), set(FIELDS))
        self.assertEqual(item["fields"]["processing"]["state"], "not_covered")
        self.assertFalse(any(f["complete"] for f in item["fields"].values()))

    def test_every_block_has_resolvable_source_refs(self):
        book = compile_book(
            [envelope(html("<h2>食谱</h2><p>材料条件与数量 3。</p>"))], policy()
        )
        for item in book["items"].values():
            for value in item["fields"].values():
                for block in value["blocks"]:
                    self.assertTrue(block["sourceRefs"])
                    self.assertTrue(
                        all(ref in book["sources"] for ref in block["sourceRefs"])
                    )

    def test_unreviewed_policy_cannot_authorize_distribution(self):
        for change in [
            {},
            {"sourceSite": "https://example.invalid"},
            {"policyRenderedSha256": "g" * 64},
            {"status": "unresolved"},
        ]:
            value = policy() if change else {}
            value.update(change)
            self.assertFalse(reviewed_policy(value))
            self.assertFalse(compile_book([envelope()], value)["distributionEligible"])

    def test_tampered_capture_and_missing_ids_do_not_become_facts(self):
        bad = envelope()
        bad["response"]["parse"]["text"] = html()
        bad["responseSha256"] = "0" * 64
        for entry in [
            bad,
            envelope('<div class="mw-parser-output"><p>无明确物品编号。</p></div>'),
        ]:
            book = compile_book([entry], policy())
            self.assertFalse(book["items"])
            self.assertTrue(book["diagnostics"])

    def test_multiple_articles_for_one_item_are_all_excluded(self):
        a = envelope()
        b = envelope(title="另一条目", page=102)
        book = compile_book([a, b], policy())
        self.assertNotIn("(O)900001", book["items"])
        self.assertTrue(
            any(d["kind"] == "ambiguous_item_articles" for d in book["diagnostics"])
        )

    def test_known_conflict_retains_both_claims_and_marks_exact_revision_only(self):
        entry = envelope(html("<p>来源甲数量 2；来源乙数量 3。</p>"))
        review = {
            "title": "原创样本",
            "revisionId": 1001,
            "anchors": ["甲数量 2", "乙数量 3"],
            "fields": ["overview"],
            "note": "已发现冲突，未自动选择。",
        }
        book = compile_book([entry], policy(), [review])
        field = book["items"]["(O)900001"]["fields"]["overview"]
        self.assertEqual(field["state"], "conflict")
        self.assertIn("数量 2", str(field["blocks"]))
        self.assertIn("数量 3", str(field["blocks"]))
        review["revisionId"] = 1000
        self.assertNotEqual(
            compile_book([entry], policy(), [review])["items"]["(O)900001"]["fields"][
                "overview"
            ]["state"],
            "conflict",
        )

    def test_parse_failure_column_keeps_valid_blocks_without_claiming_complete(self):
        book = compile_book(
            [
                envelope(
                    html(
                        '<h2>打造</h2><p>静态有效说明</p><table><tr><td rowspan="0">bad</td></tr></table>'
                    )
                )
            ],
            policy(),
        )
        field = book["items"]["(O)900001"]["fields"]["uses"]
        self.assertEqual(field["state"], "parse_error")
        self.assertIn("静态有效说明", str(field["blocks"]))
        self.assertFalse(field["complete"])

    def test_conflicting_revisions_for_one_page_never_select_the_first_arbitrarily(
        self,
    ):
        first = envelope()
        second = envelope(revision=1002)
        book = compile_book([first, second, first], policy())
        self.assertNotIn("(O)900001", book["items"])
        self.assertTrue(
            any(d["kind"] == "conflicting_page_snapshots" for d in book["diagnostics"])
        )

    def test_template_output_change_with_same_page_revision_is_not_an_atomic_snapshot(
        self,
    ):
        first = envelope()
        second = envelope(html("<p>changed template value 5</p>"))
        book = compile_book([first, second], policy())
        self.assertFalse(book["items"])
        self.assertTrue(
            any(d["kind"] == "conflicting_page_snapshots" for d in book["diagnostics"])
        )

    def test_changed_review_anchor_requires_review_instead_of_resolving_conflict(self):
        review = {
            "title": "原创样本",
            "revisionId": 1001,
            "anchors": ["missing anchor"],
            "fields": ["overview"],
            "note": "original review",
        }
        field = compile_book([envelope()], policy(), [review])["items"]["(O)900001"][
            "fields"
        ]["overview"]
        self.assertEqual(field["state"], "conflict")
        self.assertTrue(field["notes"])

    def test_empty_distributable_build_never_overwrites_last_book(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            captures = root / "captures"
            captures.mkdir()
            review = root / "policy.json"
            review.write_text(json.dumps(policy()), encoding="utf-8")
            output = root / "ledger.json"
            output.write_text("last verified book", encoding="utf-8")
            command = [
                sys.executable,
                str(ROOT / "scripts/knowledge/compile_book.py"),
                str(captures),
                str(output),
                "--license-review",
                str(review),
                "--distributable",
            ]
            result = subprocess.run(command, capture_output=True, text=True)
            self.assertNotEqual(result.returncode, 0)
            self.assertEqual(output.read_text(encoding="utf-8"), "last verified book")


if __name__ == "__main__":
    unittest.main()
