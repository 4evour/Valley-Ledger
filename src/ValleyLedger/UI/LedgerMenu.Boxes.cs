using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using ValleyLedger.Catalog;
using ValleyLedger.Core;
using ValleyLedger.Runtime;
using ValleyLedger.Storage;

namespace ValleyLedger.UI;

internal sealed partial class LedgerMenu
{
    private Rectangle boxesButton, boxTabRow, boxTabOpen, boxTabPrev, boxTabNext, boxEmptyOpen;
    private readonly List<(Rectangle Rect, Rectangle Close, string Token)> boxTabHits = new();
    private readonly List<string> openBoxes = new();
    private string activeBox = "";
    private int boxTabOffset;

    private readonly TextBox pickerSearch;
    private bool pickerOpen, pickerOnlyFit;
    private string pickerSelected = "", pickerLocation = "", lastPickerSearch = "";
    private int pickerPage, pickerLocationOffset, pickerPageCount, pickerLocationPageSize;
    private Rectangle pickerPanel, pickerClose, pickerSearchRect, pickerFit, pickerPrev, pickerNext;
    private Rectangle pickerConfirm, pickerCancel, pickerLocPanel, pickerMapRect, pickerCardsRect;
    private Rectangle pickerLocPrev, pickerLocNext;
    private readonly List<(Rectangle Rect, string LocationKey, string Name, int Count)> pickerLocationHits = new();
    private readonly List<(Rectangle Rect, string Token)> pickerCardHits = new();
    private Texture2D? worldMap;
    private bool worldMapUnavailable;

    private readonly List<(Rectangle Rect, string Token, string Name, string Count)> sourceHitRects = new();
    private Rectangle sourcePrev, sourceNext;
    private int sourceOffset;
    private readonly Dictionary<string, int> boxDescriptorCounts = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Descriptor, string Location), int> boxLookCounts = new();
    private readonly Dictionary<string, BoxRow> boxByToken = new(StringComparer.Ordinal);
    private int boxTitleRevision = -1, boxTitleCount = -1;
    private IReadOnlyList<BoxSource> boxSources = Array.Empty<BoxSource>();
    private readonly List<(BoxSource Source, string Name)> sourceEntries = new();
    private string boxSourcesKey = "";
    private int boxSourcesRevision = -1;

    private string DisplayStatus => notice.Length > 0 ? notice : session.Outcome.Length > 0 ? session.Outcome : session.Status;
    private int PickerRequested => int.TryParse(quantity.Text, out int amount) && amount is >= 1 and <= 9999 ? amount : 0;

    private BoxRow? ActiveBoxRow()
    {
        if (activeBox.Length == 0) return null;
        return BoxByToken(activeBox);
    }

    private BoxRow? BoxByToken(string token)
    {
        if (token.Length == 0) return null;
        EnsureBoxTitleCache();
        return boxByToken.TryGetValue(token, out BoxRow? box) ? box : null;
    }

    private void EnsureBoxTitleCache()
    {
        if (boxTitleRevision == session.Revision && boxTitleCount == session.Boxes.Count) return;
        boxDescriptorCounts.Clear();
        boxLookCounts.Clear();
        boxByToken.Clear();
        foreach (BoxRow box in session.Boxes)
        {
            string descriptor = BoxNaming.Descriptor(box.Kind, box.Color);
            boxDescriptorCounts[descriptor] = boxDescriptorCounts.GetValueOrDefault(descriptor) + 1;
            (string, string) key = (descriptor, box.Location);
            boxLookCounts[key] = boxLookCounts.GetValueOrDefault(key) + 1;
            boxByToken[box.Token] = box;
        }
        boxTitleRevision = session.Revision;
        boxTitleCount = session.Boxes.Count;
    }
    private string BoxTabTitle(BoxRow box)
    {
        EnsureBoxTitleCache();
        string descriptor = BoxNaming.Descriptor(box.Kind, box.Color);
        if (boxDescriptorCounts.GetValueOrDefault(descriptor) <= 1) return descriptor;
        if (boxLookCounts.GetValueOrDefault((descriptor, box.Location)) == 1) return box.Location + "·" + descriptor;
        return $"{box.Location}·{descriptor} ({box.X},{box.Y})";
    }

    private bool PruneBoxes()
    {
        if (openBoxes.Count == 0) return false;
        EnsureBoxTitleCache();
        bool changed = false;
        for (int i = openBoxes.Count - 1; i >= 0; i--)
        {
            if (boxByToken.ContainsKey(openBoxes[i])) continue;
            if (activeBox == openBoxes[i]) activeBox = "";
            openBoxes.RemoveAt(i);
            changed = true;
        }
        if (activeBox.Length == 0 && openBoxes.Count > 0) { activeBox = openBoxes[0]; changed = true; }
        if (changed)
        {
            if (selectedPackSlot < 0) selected = null;
            page = 0;
            infoLine = 0;
            notice = "";
            boxTabOffset = Math.Min(boxTabOffset, Math.Max(0, openBoxes.Count - 1));
        }
        return changed;
    }

    private void SwitchMode(int mode)
    {
        bool wantBoxes = mode == 1, wantCatalog = mode == 2;
        boxesMode = wantBoxes; catalogMode = wantCatalog;
        search.Text = ""; qualityFilter = -1; categoryIndex = 0; categoryOpen = false;
        page = 0; infoLine = 0; reading = false; notice = "";
        selected = null; selectedPackSlot = -1; selectedBackpackItem = null; sourceOffset = 0;
        search.Selected = false; quantity.Selected = false; pickerSearch.Selected = false;
        if (boxesMode)
        {
            PruneBoxes();
            activeBox = activeBox.Length > 0 && openBoxes.Contains(activeBox) ? activeBox : openBoxes.Count > 0 ? openBoxes[0] : "";
        }
        Layout();
        Refilter();
    }

    private void ActivateBox(string token)
    {
        if (!openBoxes.Contains(token) || activeBox == token) return;
        activeBox = token; page = 0; infoLine = 0; notice = "";
        if (selectedPackSlot < 0) selected = null;
        Refilter();
        LayoutSourceStrip();
    }

    private void CloseBox(string token)
    {
        int index = openBoxes.IndexOf(token);
        if (index < 0) return;
        bool wasActive = activeBox == token;
        openBoxes.RemoveAt(index);
        if (wasActive)
        {
            activeBox = openBoxes.Count > 0 ? openBoxes[Math.Min(index, openBoxes.Count - 1)] : "";
            if (selectedPackSlot < 0) selected = null;
            page = 0; infoLine = 0;
        }
        if (openBoxes.Count == 0) activeBox = "";
        boxTabOffset = Math.Min(boxTabOffset, Math.Max(0, openBoxes.Count - 1));
        notice = "";
        Refilter();
        LayoutSourceStrip();
    }

    private void LayoutBoxTabs()
    {
        boxTabHits.Clear();
        boxTabRow = boxTabOpen = boxTabPrev = boxTabNext = boxEmptyOpen = default;
        if (!boxesMode || reading || (compact && compactDetail)) return;
        int x, y, w, h;
        if (compact) { x = xPositionOnScreen + CompactMenuLayout.Padding; y = categoryButton.Y; w = width - CompactMenuLayout.Padding * 2; h = 40; }
        else { x = xPositionOnScreen + 32; y = yPositionOnScreen + 138; w = width - 64; h = 48; }
        boxTabRow = new(x, y, w, h);
        int openW = compact ? 96 : 128;
        boxTabOpen = new(x + w - openW, y, openW, h);
        if (openBoxes.Count == 0)
        {
            boxEmptyOpen = ToRectangle(EmptyBoxLayout().Button);
            return;
        }
        int maxVisible = 4;
        int visible = Math.Min(maxVisible, openBoxes.Count);
        boxTabOffset = Math.Clamp(boxTabOffset, 0, Math.Max(0, openBoxes.Count - visible));
        int gap = 6, navW = compact ? 32 : 38;
        bool arrows = openBoxes.Count > visible;
        int reservedArrows = arrows ? navW * 2 + gap : 0;
        int available = boxTabOpen.X - 8 - x - reservedArrows;
        int tabW = Math.Max(64, Math.Min(compact ? 190 : 232, (available - (visible - 1) * gap) / Math.Max(1, visible)));
        int tx = x;
        for (int i = 0; i < visible; i++)
        {
            string token = openBoxes[boxTabOffset + i];
            Rectangle tab = new(tx, y, tabW, h);
            int closeSize = compact ? 22 : 26;
            Rectangle close = new(tab.Right - closeSize - 4, y + (h - closeSize) / 2, closeSize, closeSize);
            boxTabHits.Add((tab, close, token));
            tx += tabW + gap;
        }
        if (arrows)
        {
            int arrowX = x + visible * tabW + (visible - 1) * gap + gap;
            boxTabPrev = new(arrowX, y, navW, h);
            boxTabNext = new(arrowX + navW + gap, y, navW, h);
        }
    }

    private bool HandleBoxTabClick(int x, int y)
    {
        if (!boxesMode || reading || (compact && compactDetail)) return false;
        LayoutBoxTabs();
        if (boxTabOpen.Contains(x, y)) { OpenPicker(); return true; }
        if (openBoxes.Count == 0)
        {
            if (boxEmptyOpen.Contains(x, y)) { OpenPicker(); return true; }
            return false;
        }
        if (boxTabPrev.Contains(x, y))
        {
            boxTabOffset = Math.Max(0, boxTabOffset - 1); return true;
        }
        if (boxTabNext.Contains(x, y))
        {
            boxTabOffset = Math.Min(Math.Max(0, openBoxes.Count - Math.Min(4, openBoxes.Count)), boxTabOffset + 1); return true;
        }
        foreach (var hit in boxTabHits)
        {
            if (hit.Close.Contains(x, y)) { CloseBox(hit.Token); return true; }
            if (hit.Rect.Contains(x, y)) { ActivateBox(hit.Token); return true; }
        }
        return false;
    }

    private void DrawMiniButton(SpriteBatch b, Rectangle rect, string label, bool active = false, bool enabled = true)
    {
        drawTextureBox(b, rect.X, rect.Y, rect.Width, rect.Height,
            enabled ? (active ? new Color(242, 204, 142) : Color.White) : DisabledFill);
        string fitted = Fit(label, rect.Width - 8, .8f);
        Vector2 size = Game1.smallFont.MeasureString(fitted) * (.8f * TextScale);
        Label(b, fitted, rect.X + (rect.Width - (int)size.X) / 2, rect.Y + (rect.Height - (int)size.Y) / 2, enabled ? Ink : DisabledInk, .8f);
    }

    private void Panel(SpriteBatch b, Rectangle rect, Color? fill = null)
    {
        b.Draw(Game1.staminaRect, rect, fill ?? new Color(246, 219, 178));
        Color border = new(167, 111, 63);
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, rect.Width, 2), border);
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Bottom - 2, rect.Width, 2), border);
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, 2, rect.Height), border);
        b.Draw(Game1.staminaRect, new Rectangle(rect.Right - 2, rect.Y, 2, rect.Height), border);
    }

    private void DrawBoxTabs(SpriteBatch b)
    {
        if (!boxesMode || reading || (compact && compactDetail)) return;
        LayoutBoxTabs();
        Panel(b, boxTabRow, new Color(244, 214, 168));
        foreach (var hit in boxTabHits)
        {
            BoxRow? box = BoxByToken(hit.Token);
            if (box is null) continue;
            bool active = hit.Token == activeBox;
            Rectangle tab = new(hit.Rect.X, hit.Rect.Y + 4, hit.Rect.Width, hit.Rect.Height - 8);
            int closeSize = hit.Close.Width;
            int labelWidth = Math.Max(12, tab.Width - closeSize - 20);
            drawTextureBox(b, tab.X, tab.Y, tab.Width, tab.Height, active ? new Color(242, 204, 142) : Color.White);
            string label = Fit(BoxTabTitle(box), labelWidth, .78f);
            Vector2 labelSize = Game1.smallFont.MeasureString(label) * (.78f * TextScale);
            Label(b, label, tab.X + 8 + Math.Max(0, (labelWidth - (int)labelSize.X) / 2),
                tab.Y + (tab.Height - (int)labelSize.Y) / 2, Ink, .78f);
            b.Draw(Game1.staminaRect, new Rectangle(tab.X + 8, tab.Y + tab.Height - 4, labelWidth, 3),
                active ? new Color(122, 64, 27) : new Color(180, 130, 83));
            DrawMiniButton(b, hit.Close, "×", active: true);
        }
        DrawMiniButton(b, boxTabOpen, "＋ 打开箱子", active: false);
        if (boxTabPrev != default) DrawMiniButton(b, boxTabPrev, "<", enabled: boxTabOffset > 0);
        if (boxTabNext != default) DrawMiniButton(b, boxTabNext, ">", enabled: boxTabOffset + Math.Min(4, openBoxes.Count) < openBoxes.Count);
    }

    private BoxEmptyLayout EmptyBoxLayout()
        => BoxEmptyGeometry.Compute(new LayoutRect(listRect.X, listRect.Y, listRect.Width, listRect.Height), compact);

    private void DrawBoxEmpty(SpriteBatch b)
    {
        if (!boxesMode || reading || openBoxes.Count > 0) return;
        if (compact && compactDetail) return;
        LayoutBoxTabs();
        if (boxEmptyOpen == default) return;
        BoxEmptyLayout empty = EmptyBoxLayout();
        Rectangle panel = ToRectangle(empty.Panel);
        Panel(b, panel, new Color(248, 224, 187));
        string title = "还没有打开箱子";
        if (empty.Horizontal)
        {
            int textHeight = (int)(Game1.smallFont.MeasureString("测").Y * .85f * TextScale);
            Label(b, Fit(title, empty.TitleMaxWidth, .85f), empty.TitleX,
                panel.Y + (panel.Height - textHeight) / 2, Ink, .85f);
            Button(b, boxEmptyOpen, "打开箱子", active: true);
        }
        else
        {
            Vector2 size = Game1.smallFont.MeasureString(title) * TextScale;
            Label(b, Fit(title, empty.TitleMaxWidth), empty.TitleX + Math.Max(0, (empty.TitleMaxWidth - (int)size.X) / 2), empty.TitleY);
            Label(b, Fit("点下方按钮，按地点、颜色或箱内物品选一个。", empty.SubtitleMaxWidth, .75f), empty.SubtitleX, empty.SubtitleY, Muted, .75f);
            Button(b, boxEmptyOpen, "打开箱子", active: true);
        }
    }

    private List<LedgerItem> BoxItems(BoxRow box)
    {
        Dictionary<string, LedgerItem> catalog = session.Catalog.Items.ToDictionary(row => row.ItemId, StringComparer.Ordinal);
        List<LedgerItem> rows = new();
        foreach (var group in box.Items.GroupBy(item => item.GroupToken, StringComparer.Ordinal))
        {
            BoxItemRow first = group.First();
            int count = group.Sum(item => item.Count);
            catalog.TryGetValue(first.ItemId, out LedgerItem? info);
            rows.Add(new LedgerItem
            {
                Key = first.GroupToken, ItemId = first.ItemId, Name = first.Name, InternalName = first.InternalName,
                Description = info?.Description ?? "本机没有此物品的有效说明，可能需要安装与房主相同的内容 Mod。",
                Quality = first.Quality, Count = count, Category = info?.Category ?? ItemCategories.Other
            });
        }
        return rows.OrderBy(row => row.Name, StringComparer.CurrentCulture).ThenBy(row => row.ItemId, StringComparer.Ordinal).ToList();
    }

    private bool ShowSourceStrip => !reading && selected is not null && selectedPackSlot < 0 && !catalogMode && !boxesMode
        && selected.Key.Length > 0;

    private IReadOnlyList<BoxSource> CurrentBoxSources()
    {
        if (selected is null) return Array.Empty<BoxSource>();
        if (boxSourcesRevision == session.Revision && boxSourcesKey == selected.Key) return boxSources;
        boxSources = session.BoxSources(selected.Key);
        boxSourcesKey = selected.Key;
        boxSourcesRevision = session.Revision;
        EnsureBoxTitleCache();
        Dictionary<string, int> descriptorCounts = new(StringComparer.Ordinal);
        List<(BoxSource Source, BoxRow? Row, string Descriptor)> resolved = new(boxSources.Count);
        foreach (BoxSource source in boxSources)
        {
            BoxRow? row = BoxByToken(source.BoxToken);
            string descriptor = row is null ? source.Label : BoxNaming.Descriptor(row.Kind, row.Color);
            descriptorCounts[descriptor] = descriptorCounts.GetValueOrDefault(descriptor) + 1;
            resolved.Add((source, row, descriptor));
        }
        sourceEntries.Clear();
        foreach (var item in resolved)
        {
            bool duplicate = item.Row is not null && descriptorCounts.GetValueOrDefault(item.Descriptor) > 1;
            string name = (duplicate ? item.Row!.Location + "·" : "") + item.Descriptor;
            sourceEntries.Add((item.Source, name));
        }
        return boxSources;
    }

    private void LayoutSourceStrip()
    {
        sourceHitRects.Clear();
        sourcePrev = sourceNext = default;
        if (!ShowSourceStrip || selected is null) return;
        IReadOnlyList<BoxSource> sources = CurrentBoxSources();
        if (sources.Count == 0 || sourceEntries.Count != sources.Count) return;
        int x0 = infoRect.X + 78;
        int total = infoRect.Right - x0;
        if (total < 140) return;
        int gap = 6;
        int navW = 40;
        const int desiredChip = 128;
        bool overflow = sources.Count * desiredChip + (sources.Count - 1) * gap > total;
        int avail = total - (overflow ? navW * 2 + gap * 2 : 0);
        int maxChips = Math.Max(1, (avail + gap) / (desiredChip + gap));
        int shown = Math.Min(sources.Count, maxChips);
        sourceOffset = Math.Clamp(sourceOffset, 0, Math.Max(0, sources.Count - shown));
        int rawChipW = (avail - (shown - 1) * gap) / Math.Max(1, shown);
        int chipW = Math.Min(150, Math.Max(96, rawChipW));
        if (overflow) chipW = Math.Min(chipW, Math.Max(32, rawChipW));
        int tx = x0;
        for (int i = 0; i < shown; i++)
        {
            var entry = sourceEntries[sourceOffset + i];
            BoxSource source = entry.Source;
            string name = entry.Name;
            sourceHitRects.Add((new Rectangle(tx, SourceStripY, chipW, 30), source.BoxToken, name, "×" + source.Count));
            tx += chipW + gap;
        }
        if (overflow)
        {
            int ax = x0 + shown * chipW + (shown - 1) * gap + gap;
            sourcePrev = new(ax, SourceStripY, navW, 30);
            sourceNext = new(ax + navW + gap, SourceStripY, navW, 30);
        }
    }

    private void DrawSourceStrip(SpriteBatch b)
    {
        if (!ShowSourceStrip) return;
        LayoutSourceStrip();
        if (sourceHitRects.Count == 0) return;
        int y = SourceStripY;
        Label(b, "所在箱子：", infoRect.X, y + 5, Muted, .75f);
        foreach (var hit in sourceHitRects)
        {
            b.Draw(Game1.staminaRect, hit.Rect, new Color(246, 219, 178));
            Color border = new(167, 111, 63);
            b.Draw(Game1.staminaRect, new Rectangle(hit.Rect.X, hit.Rect.Y, hit.Rect.Width, 2), border);
            b.Draw(Game1.staminaRect, new Rectangle(hit.Rect.X, hit.Rect.Bottom - 2, hit.Rect.Width, 2), border);
            b.Draw(Game1.staminaRect, new Rectangle(hit.Rect.X, hit.Rect.Y, 2, hit.Rect.Height), border);
            b.Draw(Game1.staminaRect, new Rectangle(hit.Rect.Right - 2, hit.Rect.Y, 2, hit.Rect.Height), border);
            int countWidth = (int)Math.Ceiling(Game1.smallFont.MeasureString(hit.Count).X * .75f * TextScale);
            int nameWidth = Math.Max(12, hit.Rect.Width - 12 - countWidth);
            Label(b, Fit(hit.Name, nameWidth, .75f), hit.Rect.X + 4, hit.Rect.Y + 5, Ink, .75f);
            Label(b, hit.Count, hit.Rect.Right - 4 - countWidth, hit.Rect.Y + 5, Ink, .75f);
        }
        if (sourcePrev != default)
        {
            DrawMiniButton(b, sourcePrev, "<", enabled: sourceOffset > 0);
            DrawMiniButton(b, sourceNext, ">", enabled: sourceOffset + sourceHitRects.Count < CurrentBoxSources().Count);
        }
    }

    private bool HandleSourceClick(int x, int y)
    {
        if (!ShowSourceStrip) return false;
        LayoutSourceStrip();
        if (sourcePrev.Contains(x, y))
        {
            sourceOffset = Math.Max(0, sourceOffset - 1); return true;
        }
        if (sourceNext.Contains(x, y))
        {
            sourceOffset++; LayoutSourceStrip(); return true;
        }
        foreach (var hit in sourceHitRects)
            if (hit.Rect.Contains(x, y)) { OpenBoxFromSource(hit.Token); return true; }
        return false;
    }

    private void OpenBoxFromSource(string token)
    {
        string? groupKey = selected?.Key;
        boxesMode = true; catalogMode = false; reading = false; categoryIndex = 0; categoryOpen = false;
        search.Text = ""; qualityFilter = -1; page = 0; infoLine = 0; notice = ""; sourceOffset = 0;
        search.Selected = false; quantity.Selected = false;
        if (!openBoxes.Contains(token)) openBoxes.Add(token);
        activeBox = token;
        selected = null; selectedPackSlot = -1; selectedBackpackItem = null;
        Layout();
        Refilter();
        if (groupKey is not null)
        {
            int index = filtered.FindIndex(row => row.Key == groupKey);
            if (index >= 0) { page = index / PageSize; Select(filtered[index]); }
        }
    }

    private void OpenBoxFromPicker(string token)
    {
        if (!session.Boxes.Any(box => box.Token == token)) return;
        if (!openBoxes.Contains(token)) openBoxes.Add(token);
        activeBox = token; boxesMode = true; catalogMode = false; reading = false;
        categoryIndex = 0; categoryOpen = false; search.Text = ""; qualityFilter = -1; page = 0; infoLine = 0; notice = "";
        search.Selected = false; quantity.Selected = false;
        ClosePicker();
        Layout();
        Refilter();
    }

    private void OpenPicker()
    {
        pickerOpen = true; pickerSelected = ""; pickerLocation = ""; pickerPage = 0; pickerLocationOffset = 0;
        pickerOnlyFit = false; pickerSearch.Text = ""; lastPickerSearch = ""; pickerSearch.Selected = false;
        search.Selected = false; quantity.Selected = false; categoryOpen = false;
        notice = "";
        LayoutPicker();
    }

    private void ClosePicker()
    {
        pickerOpen = false; pickerSearch.Selected = false; lastPickerSearch = pickerSearch.Text;
        search.Selected = false; quantity.Selected = false;
    }

    private bool PickerBagReady => selectedBackpackItem is not null && selectedPackSlot >= 0 && PickerRequested > 0;

    private bool BoxMatches(BoxRow box, string query)
    {
        if (query.Length == 0) return true;
        string text = $"{box.Location} {box.LocationKey} {box.Kind} {box.Color} ({box.X},{box.Y}) "
            + string.Join(" ", box.Items.Select(item => item.Name + " " + item.InternalName));
        return text.Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }

    private int BoxFit(BoxRow box, out int requested)
    {
        requested = PickerRequested;
        Item? item = selectedBackpackItem;
        if (!PickerBagReady || item is null) return 0;
        int maxStack = item.maximumStackSize();
        if (maxStack <= 0) return 0;
        int fit = 0;
        foreach (BoxItemRow row in box.Items)
        {
            Item? stack = null;
            try { stack = ItemRegistry.Create(row.ItemId, Math.Max(1, row.Count), row.Quality, allowNull: true); }
            catch { stack = null; }
            bool compatible = stack is not null ? GameStacks.Instance.Compatible(item, stack)
                : row.ItemId == item.QualifiedItemId && row.Quality == item.Quality;
            if (!compatible) continue;
            int stackMax = stack?.maximumStackSize() ?? maxStack;
            fit += Math.Max(0, Math.Min(maxStack, stackMax) - row.Count);
        }
        fit += Math.Max(0, box.Capacity - box.Used) * maxStack;
        return Math.Min(requested, fit);
    }

    private List<BoxRow> PickerCandidates()
    {
        string query = pickerSearch.Text.Trim();
        IEnumerable<BoxRow> source = session.Boxes;
        if (pickerLocation.Length > 0) source = source.Where(box => box.LocationKey == pickerLocation);
        if (query.Length > 0) source = source.Where(box => BoxMatches(box, query));
        if (pickerOnlyFit && PickerBagReady) source = source.Where(box => BoxFit(box, out _) > 0);
        return source.ToList();
    }

    private List<(string Key, string Name, int Count)> PickerLocations()
    {
        List<(string Key, string Name, int Count)> rows = new();
        foreach (BoxRow box in session.Boxes)
        {
            int index = rows.FindIndex(row => row.Key == box.LocationKey);
            if (index < 0) rows.Add((box.LocationKey, box.Location, 1));
            else rows[index] = (rows[index].Key, rows[index].Name, rows[index].Count + 1);
        }
        return rows;
    }

    private void LayoutPicker()
    {
        pickerLocationHits.Clear();
        pickerCardHits.Clear();
        pickerPrev = pickerNext = default;
        if (!pickerOpen) return;
        int pw = Math.Min(1120, Math.Max(360, width - 24));
        int ph = Math.Min(690, Math.Max(320, height - 24));
        pickerPanel = new(xPositionOnScreen + (width - pw) / 2, yPositionOnScreen + (height - ph) / 2, pw, ph);
        int pad = 16;
        int headerH = 114;
        int footerH = 56;
        pickerClose = new(pickerPanel.Right - pad - 86, pickerPanel.Y + 12, 86, 38);
        int searchW = Math.Min(390, Math.Max(150, (int)(pw * 0.38)));
        pickerSearch.X = pickerPanel.X + pad; pickerSearch.Y = pickerPanel.Y + 66;
        pickerSearch.Width = searchW; pickerSearch.Height = 38;
        pickerSearchRect = new(pickerSearch.X, pickerSearch.Y, pickerSearch.Width, pickerSearch.Height);
        pickerFit = new(pickerSearchRect.Right + 10, pickerSearchRect.Y, 158, 38);
        pickerCancel = new(pickerPanel.Right - pad - 108, pickerPanel.Bottom - footerH + 6, 108, 38);
        pickerConfirm = new(pickerCancel.X - 8 - 172, pickerCancel.Y, 172, 38);
        int bodyTop = pickerPanel.Y + headerH;
        int bodyBottom = pickerPanel.Bottom - footerH;
        int bodyH = Math.Max(80, bodyBottom - bodyTop);
        int leftW = Math.Clamp((int)(pw * 0.22), 132, 224);
        int mapW = Math.Clamp((int)(pw * 0.26), 150, 284);
        int gap = 8;
        pickerLocPanel = new(pickerPanel.X + pad, bodyTop, leftW, bodyH);
        pickerMapRect = new(pickerLocPanel.Right + gap, bodyTop, mapW, bodyH);
        pickerCardsRect = new(pickerMapRect.Right + gap, bodyTop, Math.Max(80, pickerPanel.Right - pad - (pickerMapRect.Right + gap)), bodyH);
        pickerLocationPageSize = Math.Max(1, (Math.Max(1, bodyH - 68)) / 32);
        List<(string Key, string Name, int Count)> locations = PickerLocations();
        List<(string Key, string Name, int Count)> all = new() { ("", "全部地点", session.Boxes.Count) };
        all.AddRange(locations);
        pickerLocationOffset = Math.Clamp(pickerLocationOffset, 0, Math.Max(0, all.Count - pickerLocationPageSize));
        int locTop = pickerLocPanel.Y + 32;
        int shownLoc = Math.Min(pickerLocationPageSize, all.Count - pickerLocationOffset);
        for (int i = 0; i < shownLoc; i++)
        {
            var entry = all[pickerLocationOffset + i];
            Rectangle rect = new(pickerLocPanel.X + 4, locTop + i * 32, pickerLocPanel.Width - 8, 28);
            pickerLocationHits.Add((rect, entry.Key, entry.Name, entry.Count));
        }
        if (all.Count > pickerLocationPageSize)
        {
            pickerLocPrev = new(pickerLocPanel.X + 6, pickerLocPanel.Bottom - 30, 32, 24);
            pickerLocNext = new(pickerLocPanel.Right - 38, pickerLocPanel.Bottom - 30, 32, 24);
        }
        else pickerLocPrev = pickerLocNext = default;
        List<BoxRow> candidates = PickerCandidates();
        if (pickerSelected.Length > 0 && !candidates.Any(box => box.Token == pickerSelected)) pickerSelected = "";
        if (pickerOnlyFit && !PickerBagReady) pickerOnlyFit = false;
        int cardH = 84;
        int perPage = Math.Max(2, (Math.Max(1, pickerCardsRect.Height - 42) + 6) / (cardH + 6));
        pickerPageCount = Math.Max(1, (candidates.Count + perPage - 1) / perPage);
        pickerPage = Math.Clamp(pickerPage, 0, pickerPageCount - 1);
        if (candidates.Count > 0 && pickerPageCount > 1)
        {
            pickerPrev = new(pickerCardsRect.X + 10, pickerCardsRect.Bottom - 40, 48, 30);
            pickerNext = new(pickerCardsRect.Right - 58, pickerCardsRect.Bottom - 40, 48, 30);
        }
        for (int i = 0; i < perPage; i++)
        {
            int index = pickerPage * perPage + i;
            if (index >= candidates.Count) break;
            Rectangle card = new(pickerCardsRect.X, pickerCardsRect.Y + i * (cardH + 6), pickerCardsRect.Width, cardH);
            pickerCardHits.Add((card, candidates[index].Token));
        }
    }

    private bool HandlePickerClick(int x, int y)
    {
        LayoutPicker();
        if (!pickerPanel.Contains(x, y)) { ClosePicker(); return true; }
        if (pickerClose.Contains(x, y) || pickerCancel.Contains(x, y)) { ClosePicker(); return true; }
        if (pickerSearchRect.Contains(x, y)) { pickerSearch.Update(); return true; }
        pickerSearch.Selected = false;
        if (pickerFit.Contains(x, y))
        {
            if (PickerBagReady) { pickerOnlyFit = !pickerOnlyFit; pickerPage = 0; pickerSelected = ""; }
            return true;
        }
        if (pickerLocPrev.Contains(x, y)) { pickerLocationOffset = Math.Max(0, pickerLocationOffset - 1); return true; }
        if (pickerLocNext.Contains(x, y)) { pickerLocationOffset++; return true; }
        foreach (var loc in pickerLocationHits)
        {
            if (!loc.Rect.Contains(x, y)) continue;
            pickerLocation = loc.LocationKey; pickerPage = 0; pickerSelected = "";
            pickerLocationOffset = 0;
            return true;
        }
        if (pickerPrev.Contains(x, y)) { pickerPage = Math.Max(0, pickerPage - 1); return true; }
        if (pickerNext.Contains(x, y)) { pickerPage = Math.Min(pickerPageCount - 1, pickerPage + 1); return true; }
        foreach (var card in pickerCardHits)
        {
            if (!card.Rect.Contains(x, y)) continue;
            pickerSelected = card.Token;
            return true;
        }
        if (pickerConfirm.Contains(x, y))
        {
            BoxRow? selectedBox = BoxByToken(pickerSelected);
            if (selectedBox is not null && PickerCandidates().Any(box => box.Token == selectedBox.Token))
                OpenBoxFromPicker(selectedBox.Token);
            return true;
        }
        return true;
    }

    private void HandlePickerScroll(int direction)
    {
        LayoutPicker();
        int x = Game1.getMouseX(true), y = Game1.getMouseY(true), delta = direction > 0 ? -1 : 1;
        if (pickerCardsRect.Contains(x, y)) pickerPage = Math.Clamp(pickerPage + delta, 0, pickerPageCount - 1);
        else if (pickerLocPanel.Contains(x, y)) pickerLocationOffset = Math.Max(0, pickerLocationOffset + delta);
    }

    private void DrawPicker(SpriteBatch b)
    {
        LayoutPicker();
        drawTextureBox(b, pickerPanel.X, pickerPanel.Y, pickerPanel.Width, pickerPanel.Height, Color.White);
        Label(b, "打开箱子", pickerPanel.X + 20, pickerPanel.Y + 12);
        Label(b, "只打开标签页，不移动物品；每箱只能操作自己的内容", pickerPanel.X + 20, pickerPanel.Y + 42, Muted, .75f);
        Button(b, pickerClose, "关闭");
        pickerSearch.Draw(b);
        if (pickerSearch.Text.Length == 0 && !pickerSearch.Selected)
        {
            int searchTextY = pickerSearchRect.Y + (pickerSearchRect.Height - (int)(Game1.smallFont.MeasureString("测").Y * .75f * TextScale)) / 2 + 9;
            Label(b, Fit("搜索地点 / 颜色 / 箱内物品", pickerSearchRect.Width - 32, .75f), pickerSearchRect.X + TextPadding, searchTextY, Muted, .75f);
        }
        Button(b, pickerFit, pickerOnlyFit ? "只看放得下：开" : "只看放得下", pickerOnlyFit, PickerBagReady);
        Label(b, PickerBagReady ? $"按背包所选 {selectedBackpackItem!.DisplayName} ×{PickerRequested} 判断" : "先选中背包物品，才能判断放不放得下",
            pickerFit.Right + 10, pickerFit.Y + 10, Muted, .7f);

        Panel(b, pickerLocPanel, new Color(248, 225, 190));
        Label(b, "地点", pickerLocPanel.X + 10, pickerLocPanel.Y + 6, Muted, .75f);
        foreach (var loc in pickerLocationHits)
        {
            bool active = loc.LocationKey.Length == 0 ? pickerLocation.Length == 0 : pickerLocation == loc.LocationKey;
            Button(b, loc.Rect, Fit($"{loc.Name} · {loc.Count}", loc.Rect.Width - 20, .78f), active);
        }
        if (pickerLocPrev != default)
        {
            DrawMiniButton(b, pickerLocPrev, "<", enabled: pickerLocationOffset > 0);
            DrawMiniButton(b, pickerLocNext, ">", enabled: pickerLocationOffset + pickerLocationPageSize < PickerLocations().Count + 1);
        }

        Panel(b, pickerMapRect, new Color(248, 225, 190));
        DrawPickerMap(b);

        Panel(b, pickerCardsRect, new Color(247, 222, 184));
        List<BoxRow> candidates = PickerCandidates();
        if (candidates.Count == 0)
        {
            Label(b, Fit(session.Boxes.Count == 0 ? "没有找到受支持箱子。" : "没有符合条件的箱子；可清除搜索或地点。", pickerCardsRect.Width - 24, .8f),
                pickerCardsRect.X + 12, pickerCardsRect.Y + 16, Muted, .8f);
        }
        foreach (var hit in pickerCardHits) DrawPickerCard(b, hit.Rect, BoxByToken(hit.Token), hit.Token == pickerSelected);
        if (candidates.Count > 0 && pickerPageCount > 1)
        {
            DrawMiniButton(b, pickerPrev, "<", enabled: pickerPage > 0);
            DrawMiniButton(b, pickerNext, ">", enabled: pickerPage + 1 < pickerPageCount);
            Label(b, $"{pickerPage + 1}/{pickerPageCount} 页 · {candidates.Count} 个", pickerPrev.Right + 12, pickerPrev.Y + 4, Muted, .75f);
        }

        BoxRow? chosen = BoxByToken(pickerSelected);
        string footer = chosen is null ? "请选择一个箱子，再点“打开这个箱子”。" : $"已选：{BoxTabTitle(chosen)} · 已用 {chosen.Used}/{chosen.Capacity} 格";
        Label(b, Fit(footer, Math.Max(80, pickerConfirm.X - (pickerPanel.X + 20) - 12), .8f), pickerPanel.X + 20, pickerCancel.Y + 10, chosen is null ? Muted : Ink, .8f);
        Button(b, pickerCancel, "取消");
        Button(b, pickerConfirm, "打开这个箱子", active: true, enabled: chosen is not null && PickerCandidates().Any(box => box.Token == chosen.Token));
    }

    private void DrawPickerCard(SpriteBatch b, Rectangle rect, BoxRow? box, bool chosen)
    {
        if (box is null) return;
        bool selected = chosen;
        drawTextureBox(b, rect.X, rect.Y, rect.Width, rect.Height, selected ? new Color(242, 204, 142) : Color.White);
        int x = rect.X + 12, w = rect.Width - 24;
        string opened = (openBoxes.Contains(box.Token) ? " · 已打开" : "") + (selected ? " · 已选" : "");
        Label(b, Fit($"{BoxTabTitle(box)}{opened}", w, .82f), x, rect.Y + 8, Ink, .82f);
        string preview;
        if (box.Items.Length == 0) preview = "空箱，没有物品线索";
        else
        {
            List<(string Name, int Count)> contents = PreviewContents(box);
            preview = "种类：" + string.Join("、", contents.Take(4).Select(item => $"{item.Name}×{item.Count}"))
                + (contents.Count > 4 ? $" 等 {contents.Count} 种" : "");
        }
        int fit = BoxFit(box, out int requested);
        string fitText = PickerBagReady
            ? fit >= requested ? "可全部放下" : fit > 0 ? $"可放 {fit} 件" : "放不下"
            : box.Used >= box.Capacity ? "已满" : $"空余 {box.Capacity - box.Used} 格";
        const float metaScale = .7f;
        const int metaGap = 10;
        // Measure what will actually be drawn instead of clamping the fit label to 96px;
        // the decision text stays complete while long location metadata yields first.
        string fitShown = Fit(fitText, Math.Max(48, w - metaGap - 40), metaScale);
        int fitWidth = (int)Math.Ceiling(Game1.smallFont.MeasureString(fitShown).X * metaScale * TextScale);
        string meta = $"{box.Location} · ({box.X},{box.Y}) · 已用 {box.Used}/{box.Capacity} 格";
        int metaWidth = w - fitWidth - metaGap;
        if (metaWidth > 0) Label(b, Fit(meta, metaWidth, metaScale), x, rect.Y + 31, Muted, metaScale);
        Label(b, fitShown, rect.Right - 12 - fitWidth, rect.Y + 31,
            PickerBagReady && fit == 0 ? new Color(150, 55, 35) : Muted, metaScale);
        Label(b, Fit(preview, w, .7f), x, rect.Y + 54, Muted, .7f);
    }

    private void DrawPickerMap(SpriteBatch b)
    {
        BoxRow? chosen = BoxByToken(pickerSelected);
        BoxRow? context = chosen
            ?? (pickerLocation.Length > 0 ? session.Boxes.FirstOrDefault(box => box.LocationKey == pickerLocation) : null)
            ?? session.Boxes.FirstOrDefault();
        int mapSizeW = pickerMapRect.Width - 16;
        int mapH = Math.Min((int)(mapSizeW * 0.82f), Math.Max(80, pickerMapRect.Height / 2));
        Rectangle mapRect = new(pickerMapRect.X + 8, pickerMapRect.Y + 8, mapSizeW, mapH);
        Panel(b, mapRect, new Color(35, 52, 45));
        if (worldMap is null && !worldMapUnavailable)
        {
            try { worldMap = Game1.content.Load<Texture2D>("LooseSprites\\map"); }
            catch { worldMapUnavailable = true; }
        }
        string caption = context is null ? "原版世界地图参考" : "原版世界地图参考 · 区域示意";
        if (worldMap is not null && context is not null)
        {
            (Rectangle source, Vector2? marker) = MapPoint(context.LocationKey);
            float scale = Math.Min((mapRect.Width - 8) / (float)source.Width, (mapRect.Height - 8) / (float)source.Height);
            int dw = Math.Max(1, (int)(source.Width * scale)), dh = Math.Max(1, (int)(source.Height * scale));
            Rectangle dest = new(mapRect.X + (mapRect.Width - dw) / 2, mapRect.Y + (mapRect.Height - dh) / 2, dw, dh);
            b.Draw(worldMap, dest, source, Color.White);
            if (marker is Vector2 point)
            {
                int mx = dest.X + (int)(point.X * dw), my = dest.Y + (int)(point.Y * dh);
                b.Draw(Game1.staminaRect, new Rectangle(mx - 5, my - 5, 10, 10), new Color(255, 250, 220));
                b.Draw(Game1.staminaRect, new Rectangle(mx - 3, my - 3, 6, 6), new Color(185, 45, 32));
            }
        }
        else
        {
            Label(b, Fit("地图素材未载入；地点仍可从列表选择。", mapRect.Width - 16, .75f), mapRect.X + 8, mapRect.Y + mapRect.Height / 2 - 8,
                new Color(245, 228, 200), .75f);
        }
        int ty = mapRect.Bottom + 6;
        Label(b, Fit(caption, pickerMapRect.Width - 16, .68f), pickerMapRect.X + 8, ty, Muted, .68f);
        ty += 22;
        if (chosen is null)
        {
            Label(b, Fit("还没选箱子", pickerMapRect.Width - 16, .85f), pickerMapRect.X + 8, ty, Ink, .85f);
            ty += 26;
            string[] hints = { "在右侧点一个箱子，", "查看它的物品与容量。", "没有名称时，可按地点、", "颜色、坐标和箱内物品分辨。" };
            foreach (string hint in hints)
            {
                if (ty + 22 > pickerMapRect.Bottom) break;
                Label(b, Fit(hint, pickerMapRect.Width - 16, .72f), pickerMapRect.X + 8, ty, Muted, .72f);
                ty += 22;
            }
            return;
        }
        Label(b, Fit(BoxTabTitle(chosen), pickerMapRect.Width - 16, .82f), pickerMapRect.X + 8, ty, Ink, .82f);
        ty += 24;
        Label(b, Fit($"{chosen.Location} · ({chosen.X},{chosen.Y})", pickerMapRect.Width - 16, .72f), pickerMapRect.X + 8, ty, Muted, .72f);
        ty += 22;
        Label(b, Fit($"已用 {chosen.Used}/{chosen.Capacity} 格 · 空余 {Math.Max(0, chosen.Capacity - chosen.Used)} 格", pickerMapRect.Width - 16, .72f), pickerMapRect.X + 8, ty, Muted, .72f);
        ty += 22;
        int fit = BoxFit(chosen, out int requested);
        string fitText = PickerBagReady
            ? fit >= requested ? $"可全部放下背包所选 {requested} 件" : fit > 0 ? $"可放 {fit}/{requested} 件，其余留在背包" : "放不下背包所选物品"
            : "选一个背包物品可预览能否放下";
        Label(b, Fit(fitText, pickerMapRect.Width - 16, .72f), pickerMapRect.X + 8, ty, Muted, .72f);
        ty += 26;
        if (chosen.Items.Length > 0)
        {
            List<(string Name, int Count)> contents = PreviewContents(chosen);
            Label(b, Fit($"箱内 {contents.Count} 种 · 占 {chosen.Used} 格（品质合并预览）", pickerMapRect.Width - 16, .72f), pickerMapRect.X + 8, ty, Muted, .72f);
            ty += 22;
            int maxLines = Math.Max(0, (pickerMapRect.Bottom - ty - 4) / 22);
            string[] names = contents.Take(maxLines).Select(item => $"{item.Name}×{item.Count}").ToArray();
            for (int i = 0; i < names.Length; i++) Label(b, Fit(names[i], pickerMapRect.Width - 16, .72f), pickerMapRect.X + 8, ty + i * 22, Ink, .72f);
        }
    }

    private static List<(string Name, int Count)> PreviewContents(BoxRow box)
        => box.Items.GroupBy(item => item.ItemId, StringComparer.Ordinal)
            .Select(group => (Name: group.First().Name, Count: group.Sum(item => item.Count)))
            .OrderByDescending(item => item.Count).ThenBy(item => item.Name, StringComparer.CurrentCulture).ToList();

    private static (Rectangle Source, Vector2? Marker) MapPoint(string locationKey)
    {
        Rectangle farm = new(35, 35, 185, 140);
        Rectangle world = new(0, 0, 300, 225);
        (Vector2? farmPoint, Vector2? worldPoint) points = locationKey switch
        {
            "FarmHouse" => (new Vector2(.55f, .36f), new Vector2(.34f, .30f)),
            "Farm" => (new Vector2(.52f, .62f), new Vector2(.34f, .34f)),
            "Greenhouse" => (new Vector2(.72f, .39f), new Vector2(.36f, .28f)),
            "Shed" or "BigShed" => (new Vector2(.38f, .55f), new Vector2(.30f, .33f)),
            "Barn" or "BigBarn" or "Coop" or "BigCoop" or "Sheep" => (new Vector2(.30f, .46f), new Vector2(.29f, .29f)),
            "SlimeHutch" => (new Vector2(.16f, .72f), new Vector2(.24f, .37f)),
            "FarmCave" => (new Vector2(.18f, .55f), new Vector2(.25f, .31f)),
            "Cellar" => (new Vector2(.55f, .42f), new Vector2(.34f, .30f)),
            "Town" => (null, new Vector2(.56f, .38f)),
            "Beach" or "BeachNightMarket" or "FishShop" => (null, new Vector2(.67f, .61f)),
            "Forest" or "Woods" or "SecretWoods" => (null, new Vector2(.36f, .54f)),
            "Mountain" or "Mine" or "AdventureGuild" or "SebastianRoom" or "ScienceHouse" => (null, new Vector2(.62f, .20f)),
            "Desert" or "SkullCave" or "Club" => (null, new Vector2(.80f, .13f)),
            "Railroad" or "BathHouse" or "BathHouse_Pool" => (null, new Vector2(.42f, .13f)),
            "BusStop" => (null, new Vector2(.46f, .34f)),
            "Backwoods" => (null, new Vector2(.38f, .23f)),
            "WizardHouse" or "WitchHut" or "WitchSwamp" => (null, new Vector2(.37f, .40f)),
            _ => (null, null)
        };
        if (points.farmPoint is Vector2 farmMark) return (farm, farmMark);
        return (world, points.worldPoint);
    }
}
