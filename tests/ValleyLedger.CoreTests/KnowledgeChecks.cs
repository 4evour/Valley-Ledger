using System.Text.Json;
using ValleyLedger.Core;

internal static class KnowledgeChecks
{
    private const string Id = "(O)900001", Source = "synthetic-source";
    private static KnowledgeDataset Fixture()
    {
        var fields = KnowledgeBook.Fields.ToDictionary(name => name, _ => new KnowledgeField
        { State = "not_covered", Verification = "source_only", SourceRefs = new[] { Source } });
        foreach (string field in new[] { "overview", "sources" })
        {
            fields[field].State = "value";
            fields[field].Blocks.Add(new() { Kind = "text", Heading = "原创合成标题", Text = "原创夹具，条件为夜间，数量 3。", SourceRefs = new[] { Source } });
        }
        string site = "https://wiki.biligame.com/stardewvalley";
        return new()
        {
            SchemaVersion = 1, DataVersion = "synthetic-fixture-v1", DistributionEligible = true,
            License = "CC-BY-NC-SA-3.0", LicenseReviewId = "synthetic-only-not-a-real-license-review",
            LicenseUrl = "https://creativecommons.org/licenses/by-nc-sa/3.0/", LicensePolicyTitle = "合成许可页面", LicensePolicyRevision = 10,
            LicensePolicySha256 = new('b', 64), LicensePolicyUrl = site + "/index.php?title=" + Uri.EscapeDataString("合成许可页面") + "&oldid=10",
            Attribution = "原创合成夹具，没有第三方正文。", Modifications = "合成测试，不是采集证据。",
            Items = new() { [Id] = new() { ItemId = Id, Name = "合成条目", Fields = fields } },
            Sources = new() { [Source] = new() { Site = site, Title = "合成条目", PageId = 100, RevisionId = 1001,
                Url = site + "/index.php?title=" + Uri.EscapeDataString("合成条目") + "&oldid=1001",
                HistoryUrl = site + "/index.php?title=" + Uri.EscapeDataString("合成条目") + "&action=history",
                FetchedAt = "2026-12-05T10:00:00+00:00", RenderedSha256 = new('a', 64),
                License = "CC-BY-NC-SA-3.0", LicenseReviewId = "synthetic-only-not-a-real-license-review",
                DependencyStatus = "rendered_at_capture_unpinned", DependencyTitles = new[] { "模板:合成" } } }
        };
    }
    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        KnowledgeBook Load(Action<KnowledgeDataset>? change = null)
        { var value = Fixture(); change?.Invoke(value); return KnowledgeBook.FromJson(JsonSerializer.Serialize(value)); }
        void Reject(Action<KnowledgeDataset> change)
        {
            bool rejected = false;
            try { Load(change); } catch (InvalidDataException) { rejected = true; }
            check(rejected, "invalid knowledge accepted");
        }
        test("knowledge validates all columns and renders source text without a game", () =>
        {
            var book = Load(); string text = book.Render(Id, "overview");
            check(book.ItemCount == 1 && text.Contains("数量 3") && text.Contains("夜间") && !text.Contains("部分来源资料") && !text.Contains("离线百科："), "content/condition lost");
        });
        test("knowledge absent data and missing IDs never imply no uses", () =>
        {
            check(KnowledgeBook.Empty.Render(Id, "uses") == "暂无资料", "empty book implies no uses");
            check(Load().Render("(O)900002", "uses") == "暂无资料", "unknown item substituted by name");
            check(Load().Render(Id, "invalid") == "未知百科栏目。", "unknown column aliased");
        });
        test("knowledge license attribution changes and release gates cannot be omitted", () =>
        {
            Reject(d => d.DistributionEligible = false); Reject(d => d.ReleaseEligible = true); Reject(d => d.License = "MIT");
            Reject(d => d.LicensePolicySha256 = ""); Reject(d => d.LicensePolicyUrl = ""); Reject(d => d.LicenseReviewId = ""); Reject(d => d.Attribution = ""); Reject(d => d.Modifications = "");
        });
        test("knowledge unsupported schema empty versions and empty books reject", () =>
        { Reject(d => d.SchemaVersion++); Reject(d => d.DataVersion = ""); Reject(d => d.Items.Clear()); Reject(d => d.Sources.Clear()); });
        test("knowledge duplicate JSON keys including case variants reject", () =>
        {
            foreach (string json in new[] { "{\"schemaVersion\":1,\"schemaVersion\":2}", "{\"SchemaVersion\":1,\"schemaVersion\":1}" })
            {
                bool rejected = false; try { KnowledgeBook.FromJson(json); } catch (InvalidDataException) { rejected = true; }
                check(rejected, "ambiguous duplicate JSON property accepted");
            }
        });
        test("knowledge exact eight-column schema rejects omission and extra unknown fields", () =>
        { Reject(d => d.Items[Id].Fields.Remove("processing")); Reject(d => d.Items[Id].Fields["invented"] = new()); });
        test("knowledge every field and block source reference must resolve", () =>
        {
            Reject(d => d.Items[Id].Fields["overview"].SourceRefs = new[] { "missing" });
            Reject(d => d.Items[Id].Fields["overview"].Blocks[0].SourceRefs = Array.Empty<string>());
            Reject(d => d.Items[Id].Fields["overview"].SourceRefs = new[] { Source, Source });
        });
        test("knowledge source revision query is exact not a substring or duplicate parameter", () =>
        {
            Reject(d => d.Sources[Source].RevisionId = 100);
            Reject(d => d.Sources[Source].Url += "&oldid=1001");
            Reject(d => d.Sources[Source].Url = d.Sources[Source].Url.Replace("1001", "10010"));
            Reject(d => d.Sources[Source].HistoryUrl = d.Sources[Source].HistoryUrl.Replace("history", "edit"));
        });
        test("knowledge source sites timestamps hashes and dependency honesty are validated", () =>
        {
            Reject(d => d.Sources[Source].Site = "https://example.invalid"); Reject(d => d.Sources[Source].RenderedSha256 = new('g', 64));
            Reject(d => d.Sources[Source].FetchedAt = "2026-12-05"); Reject(d => d.Sources[Source].DependencyStatus = "atomic-snapshot");
            Reject(d => d.Sources[Source].License = "unreviewed"); Reject(d => d.Sources[Source].LicenseReviewId = "different-review");
        });
        test("knowledge invalid field state verification and coverage claims reject", () =>
        {
            Reject(d => d.Items[Id].Fields["uses"].State = "none"); Reject(d => d.Items[Id].Fields["uses"].Verification = "guaranteed-correct");
            Reject(d => d.Items[Id].Fields["uses"].Complete = true);
        });
        test("knowledge conflict and parse errors require explanations while retaining known facts", () =>
        {
            Reject(d => d.Items[Id].Fields["overview"].State = "conflict"); Reject(d => d.Items[Id].Fields["overview"].State = "parse_error");
            var book = Load(d => { var f = d.Items[Id].Fields["overview"]; f.State = "conflict"; f.Notes = new[] { "来源数量有冲突。" }; });
            check(book.Render(Id, "sources").Contains("来源存在冲突") && !book.Render(Id, "overview").Contains("来源存在冲突") && book.Render(Id, "overview").Contains("数量 3"), "conflict silently erased source claims");
        });
        test("knowledge unknown is distinct from explicit negative and nonapplicability", () =>
        {
            foreach (string state in new[] { "verified_none", "not_applicable" })
            {
                var book = Load(d => d.Items[Id].Fields["overview"].State = state);
                check(!book.Render(Id, "overview").Contains("【尚未覆盖】"), "negative state rendered as missing");
            }
            Reject(d => d.Items[Id].Fields["uses"].State = "verified_none");
        });
        test("knowledge oversized and empty fact blocks reject without accepting partial data", () =>
        { Reject(d => d.Items[Id].Fields["overview"].Blocks[0].Text = new('x', 262145)); Reject(d => d.Items[Id].Fields["overview"].Blocks[0].Text = ""); });
        test("knowledge exact qualified IDs never merge variants or use display-name fallback", () =>
        {
            Reject(d => d.Items[Id].ItemId = "(O)900002");
            var book = Load(); check(book.Render("(O)900001/color", "overview") == "暂无资料" && book.Render("合成条目", "overview") == "暂无资料", "variant/name received another item's facts");
        });
        test("knowledge source panel retains revision hash license attribution and template caveat", () =>
        {
            string text = Load().Render(Id, "sources");
            foreach (string expected in new[] { "1001", new string('a', 64), "CC-BY-NC-SA-3.0", "原创合成夹具", "不是原子模板快照", "贡献历史" })
                check(text.Contains(expected), "missing provenance component: " + expected);
        });
        test("knowledge null and malformed documents reject rather than becoming an empty success", () =>
        {
            foreach (string json in new[] { "null", "[]", "{", "{\"items\":null}" })
            { bool rejected = false; try { KnowledgeBook.FromJson(json); } catch (InvalidDataException) { rejected = true; } check(rejected, "malformed JSON accepted"); }
        });
        test("knowledge covered state cannot contain unclassified unknown blocks", () =>
        {
            Reject(d => d.Items[Id].Fields["overview"].State = "not_covered");
            check(Load().Render(Id, "processing") == "暂无资料", "unknown state inferred absence");
        });
    }
}
