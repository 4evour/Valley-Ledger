using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ValleyLedger.Core;

internal sealed class KnowledgeDataset
{
    public int SchemaVersion { get; set; }
    public string DataVersion { get; set; } = "";
    public bool DistributionEligible { get; set; }
    public bool ReleaseEligible { get; set; }
    public string License { get; set; } = "";
    public string LicenseReviewId { get; set; } = "";
    public string LicenseUrl { get; set; } = "";
    public string LicensePolicyUrl { get; set; } = "";
    public string LicensePolicyTitle { get; set; } = "";
    public long LicensePolicyRevision { get; set; }
    public string LicensePolicySha256 { get; set; } = "";
    public string Attribution { get; set; } = "";
    public string Modifications { get; set; } = "";
    public Dictionary<string, KnowledgeItem> Items { get; set; } = new();
    public Dictionary<string, KnowledgeSource> Sources { get; set; } = new();
}
internal sealed class KnowledgeItem
{
    public string ItemId { get; set; } = "";
    public string Name { get; set; } = "";
    public Dictionary<string, KnowledgeField> Fields { get; set; } = new();
}
internal sealed class KnowledgeField
{
    public string State { get; set; } = "";
    public string Verification { get; set; } = "";
    public bool Complete { get; set; }
    public List<KnowledgeBlock> Blocks { get; set; } = new();
    public string[] Notes { get; set; } = Array.Empty<string>();
    public string[] SourceRefs { get; set; } = Array.Empty<string>();
}
internal sealed class KnowledgeBlock
{
    public string Heading { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
    public string[] SourceRefs { get; set; } = Array.Empty<string>();
}
internal sealed class KnowledgeSource
{
    public string Site { get; set; } = "";
    public string Title { get; set; } = "";
    public long PageId { get; set; }
    public long RevisionId { get; set; }
    public string Url { get; set; } = "";
    public string HistoryUrl { get; set; } = "";
    public string FetchedAt { get; set; } = "";
    public string TimestampKind { get; set; } = "capture";
    public string LicenseNotice { get; set; } = "";
    public string RenderedSha256 { get; set; } = "";
    public string License { get; set; } = "";
    public string LicenseReviewId { get; set; } = "";
    public string DependencyStatus { get; set; } = "";
    public string[] DependencyTitles { get; set; } = Array.Empty<string>();
}

/// <summary>DATA-01/02: validated offline text only. Never downloads, evaluates markup, or reads quest/save state.</summary>
internal sealed class KnowledgeBook
{
    public const int MaximumBytes = 64 * 1024 * 1024;
    public static readonly IReadOnlyList<string> Fields = Array.AsReadOnly(new[] { "overview", "acquisition", "uses", "processing", "gifts", "requirements", "specific", "sources" });
    public static KnowledgeBook Empty { get; } = new(null);
    private readonly KnowledgeDataset? data;
    public int ItemCount => data?.Items.Count ?? 0;
    public string Version => data?.DataVersion ?? "未导入";
    private KnowledgeBook(KnowledgeDataset? data) => this.data = data;
    public static KnowledgeBook Load(string path)
    {
        if (new FileInfo(path).Length > MaximumBytes) throw new InvalidDataException("Knowledge file exceeds limit.");
        return FromJson(File.ReadAllText(path, Encoding.UTF8));
    }
    public static KnowledgeBook FromJson(string json)
    {
        if (json is null || Encoding.UTF8.GetByteCount(json) > MaximumBytes) throw new InvalidDataException("Invalid knowledge length.");
        try
        {
            using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
            RejectDuplicateKeys(document.RootElement);
            KnowledgeDataset? dataset = JsonSerializer.Deserialize<KnowledgeDataset>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true, MaxDepth = 32 });
            if (dataset is null) throw new InvalidDataException("Empty knowledge document.");
            Validate(dataset); return new(dataset);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or NullReferenceException)
        { throw new InvalidDataException("Malformed knowledge document; no partial book was accepted.", ex); }
    }
    private static void RejectDuplicateKeys(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (!names.Add(property.Name)) throw new InvalidDataException("Duplicate knowledge JSON key.");
                RejectDuplicateKeys(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (JsonElement value in element.EnumerateArray()) RejectDuplicateKeys(value);
    }
    private static bool Text(string? value, int maximum, bool empty = false) => value is not null && value.Length <= maximum
        && (empty || !string.IsNullOrWhiteSpace(value)) && !value.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'));
    private static bool ItemId(string value) => Text(value, 256) && Regex.IsMatch(value, @"^\((O|BC|F|W|T|H|B|P|S|TR|M|WP|FL)\)[^/\s]+$", RegexOptions.CultureInvariant);
    private static bool Hash(string value) => value is not null && Regex.IsMatch(value, "^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
    private static bool SourceUrl(string url, string site) => Text(url, 4096) && url.StartsWith(site + "/", StringComparison.Ordinal)
        && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme == "https" && uri.UserInfo == "";
    private static bool QueryMatches(string url, string title, string key, string expected)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)) return false;
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach (string pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = pair.Split('=', 2);
            string name = Uri.UnescapeDataString(parts[0].Replace('+', ' '));
            string value = parts.Length == 2 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : "";
            if (!values.TryAdd(name, value)) return false;
        }
        return values.GetValueOrDefault("title") == title && values.GetValueOrDefault(key) == expected;
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    private static void Validate(KnowledgeDataset book)
    {
        Require(book.SchemaVersion == 1 && Text(book.DataVersion, 128), "Unsupported knowledge schema/version.");
        bool knownLicense = (book.License == "CC-BY-NC-SA-3.0" && book.LicenseUrl == "https://creativecommons.org/licenses/by-nc-sa/3.0/")
            || (book.License == "CC-BY-SA-3.0" && book.LicenseUrl == "https://creativecommons.org/licenses/by-sa/3.0/");
        Require(book.DistributionEligible && !book.ReleaseEligible && knownLicense
            && Text(book.LicenseReviewId, 256)
            && Text(book.LicensePolicyTitle, 512) && book.LicensePolicyRevision > 0 && Hash(book.LicensePolicySha256)
            && Text(book.Attribution, 4096) && Text(book.Modifications, 4096), "Knowledge license/review or technical-preview gate missing.");
        Require(book.Items is not null && book.Items.Count is > 0 and <= 10000 && book.Sources is not null && book.Sources.Count is > 0 and <= 50000, "Invalid knowledge collection size.");
        foreach (var pair in book.Sources!)
        {
            KnowledgeSource source = pair.Value;
            Require(Text(pair.Key, 512) && source is not null, "Invalid source key/value.");
            Require(source!.Site is "https://wiki.biligame.com/stardewvalley" or "https://stardewvalleywiki.com" or "https://zh.stardewvalleywiki.com", "Unrecognized knowledge source site.");
            Require(source.Site != "https://zh.stardewvalleywiki.com" || (source.License == "CC-BY-SA-3.0" && Text(source.LicenseNotice, 4096)), "Missing Chinese text-specific license notice.");
            Require(SourceUrl(book.LicensePolicyUrl, source.Site) && QueryMatches(book.LicensePolicyUrl, book.LicensePolicyTitle,
                "oldid", book.LicensePolicyRevision.ToString(CultureInfo.InvariantCulture)), "Missing license policy provenance.");
            Require(Text(source.Title, 512) && source.PageId > 0 && source.RevisionId > 0 && Hash(source.RenderedSha256)
                && SourceUrl(source.Url, source.Site) && QueryMatches(source.Url, source.Title, "oldid", source.RevisionId.ToString(CultureInfo.InvariantCulture))
                && SourceUrl(source.HistoryUrl, source.Site) && QueryMatches(source.HistoryUrl, source.Title, "action", "history")
                && Regex.IsMatch(source.FetchedAt ?? "", @"T.*(Z|[+-]\d{2}:\d{2})$", RegexOptions.CultureInvariant) && DateTimeOffset.TryParse(source.FetchedAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                && source.License == book.License && source.LicenseReviewId == book.LicenseReviewId
                && source.TimestampKind is "capture" or "snapshot_published"
                && source.DependencyStatus == "rendered_at_capture_unpinned" && source.DependencyTitles is not null
                && source.DependencyTitles.Length <= 10000 && source.DependencyTitles.All(t => Text(t, 512)), "Missing or inconsistent source provenance.");
        }
        bool Refs(string[]? refs) => refs is { Length: > 0 and <= 128 } && refs.Distinct(StringComparer.Ordinal).Count() == refs.Length
            && refs.All(reference => reference is not null && book.Sources.ContainsKey(reference));
        long textLength = 0;
        foreach (var pair in book.Items!)
        {
            KnowledgeItem item = pair.Value;
            Require(ItemId(pair.Key) && item is not null && pair.Key == item.ItemId && Text(item.Name, 512)
                && item.Fields is not null && item.Fields.Count == Fields.Count && Fields.All(item.Fields.ContainsKey), "Invalid item identity or missing encyclopedia column.");
            foreach (KnowledgeField field in item!.Fields!.Values)
            {
                Require(field is not null && field.State is "value" or "verified_none" or "not_applicable" or "not_covered" or "parse_error" or "conflict", "Invalid field state.");
                Require(field!.Verification is "source_only" or "cross_checked" or "runtime", "Invalid verification label.");
                Require(field.Blocks is not null && field.Blocks.Count <= 2048 && field.Notes is not null && field.Notes.Length <= 128
                    && field.Notes.All(n => Text(n, 4096)) && Refs(field.SourceRefs), "Invalid field content/provenance.");
                Require(field.State != "not_covered" || field.Blocks!.Count == 0, "Uncovered field contains unclassified facts.");
                Require(field.State is not ("value" or "verified_none" or "not_applicable" or "conflict") || field.Blocks!.Count > 0, "Claim without source text.");
                Require(field.State is not ("parse_error" or "conflict") || field.Notes!.Length > 0, "Problem state missing explanation.");
                Require(!field.Complete || field.State is "value" or "verified_none" or "not_applicable", "Incomplete state claims complete coverage.");
                foreach (KnowledgeBlock block in field.Blocks!)
                {
                    Require(block is not null && Text(block.Heading, 1024) && Text(block.Text, 262144) && block.Kind is "text" or "table" or "infobox"
                        && Refs(block.SourceRefs) && block.SourceRefs.All(field.SourceRefs.Contains), "Invalid block or broken source reference.");
                    textLength += block!.Text.Length;
                    Require(textLength <= 48 * 1024 * 1024, "Knowledge text budget exceeded.");
                }
            }
        }
    }
    public string? ItemName(string itemId) => data?.Items.GetValueOrDefault(itemId)?.Name;
    public string Render(string itemId, string column)
    {
        if (!Fields.Contains(column)) return "未知百科栏目。";
        if (data is null || !data.Items.TryGetValue(itemId, out KnowledgeItem? item)) return "暂无资料";
        KnowledgeField field = item.Fields[column];
        StringBuilder output = new();
        if (column == "sources")
        {
            output.AppendLine($"离线百科：{data.DataVersion}\n原版 Wiki 快照；未逐条核验当前游戏/Mod。");
            string[] labels = { "概览", "获取", "用途", "加工", "送礼", "关联需求", "专属", "来源" };
            for (int i = 0; i < Fields.Count; i++)
            {
                KnowledgeField sourceField = item.Fields[Fields[i]];
                string state = sourceField.State switch
                {
                    "conflict" => "来源存在冲突",
                    "parse_error" => "解析缺口",
                    "not_covered" => "暂无资料",
                    "verified_none" => "来源明确记载没有",
                    "not_applicable" => "来源记载不适用",
                    _ => sourceField.Complete ? "来源栏目已覆盖" : "部分来源资料"
                };
                output.AppendLine(labels[i] + "：" + state);
                foreach (string note in sourceField.Notes) output.AppendLine("• " + note);
            }
        }
        string heading = "";
        foreach (KnowledgeBlock block in field.Blocks)
        {
            if (block.Heading != heading) { output.AppendLine("\n" + block.Heading); heading = block.Heading; }
            output.AppendLine(block.Text);
        }
        if (column == "sources")
        {
            output.AppendLine("\n" + data.Attribution + "\n许可：" + data.License + "\n" + data.LicenseUrl
                + "\n许可审查记录：" + data.LicenseReviewId + "\n许可声明来源：" + Uri.UnescapeDataString(data.LicensePolicyUrl)
                + "\n政策内容 SHA-256：" + data.LicensePolicySha256 + "\n修改：" + data.Modifications);
            foreach (string reference in item.Fields.Values.SelectMany(f => f.SourceRefs).Distinct(StringComparer.Ordinal))
            {
                KnowledgeSource source = data.Sources[reference];
                output.AppendLine($"\n{source.Title} · 修订 {source.RevisionId}\n{(source.TimestampKind == "snapshot_published" ? "快照发布" : "采集")}：{source.FetchedAt}\n{Uri.UnescapeDataString(source.Url)}\n贡献历史：{Uri.UnescapeDataString(source.HistoryUrl)}\n文字许可声明：{source.LicenseNotice}\n渲染 SHA-256：{source.RenderedSha256}\n模板依赖 {source.DependencyTitles.Length} 项，未锁定全部修订；不是原子模板快照。");
            }
        }
        string rendered = output.ToString().Trim();
        return rendered.Length > 0 ? rendered : "暂无资料";
    }
}
