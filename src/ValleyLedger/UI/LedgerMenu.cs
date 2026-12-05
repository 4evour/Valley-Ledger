using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using ValleyLedger.Catalog;
using ValleyLedger.Runtime;

namespace ValleyLedger.UI;

/// <summary>Native game sprites/fonts/widgets only. No WebView, downloaded artwork, or held cursor item.</summary>
internal sealed partial class LedgerMenu : IClickableMenu
{
    private static readonly string[] Tabs = { "概览", "获取", "用途", "加工", "送礼", "关联需求", "专属", "来源" };
    private static readonly int[] Qualities = { 0, 1, 2, 4 };
    private static readonly Color Ink = new(88, 49, 28);
    private static readonly Color Muted = new(126, 94, 64);
    private readonly LedgerSession session;
    private readonly TextBox search;
    private readonly TextBox quantity;
    private Rectangle listRect, detailRect, infoRect, packRect, statusRect;
    private Rectangle modeButton, stockButton, qualityButton, refreshButton, prevButton, nextButton;
    private Rectangle readButton, generateButton, qualityPick, withdrawButton, depositButton, packPrev, packNext;
    private Rectangle[] tabRects = Array.Empty<Rectangle>();
    private List<LedgerItem> filtered = new();
    private LedgerItem? selected;
    private Item? selectedBackpackItem;
    private int selectedPackSlot = -1, page, packPage, tab, infoLine, qualityIndex, qualityFilter = -1;
    private int columns, rows, packColumns, packSlotsPerPage, observedRevision = -1;
    private bool catalogMode, onlyStock, reading, compact;
    private string lastSearch = "", notice = "";

    public LedgerMenu(LedgerSession session)
    {
        this.session = session; catalogMode = false;
        Texture2D box = Game1.content.Load<Texture2D>("LooseSprites\\textBox");
        search = new TextBox(box, null, Game1.smallFont, Game1.textColor) { Text = "", textLimit = 80 };
        quantity = new TextBox(box, null, Game1.smallFont, Game1.textColor) { Text = "1", numbersOnly = true, textLimit = 4 };
        Layout(); Refilter();
    }
    private void Layout()
    {
        width = Math.Min(1220, Math.Max(320, Game1.uiViewport.Width - 64));
        height = Math.Min(860, Math.Max(240, Game1.uiViewport.Height - 64));
        xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
        yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;
        initializeUpperRightCloseButton(); compact = width < 980 || height < 600;
        int x = xPositionOnScreen + 24, y = yPositionOnScreen;
        modeButton = new(x, y + 68, 114, 44); stockButton = new(x + 122, y + 68, 124, 44);
        qualityButton = new(x + 254, y + 68, 116, 44); refreshButton = new(x + width - 176, y + 68, 116, 44);
        search.X = x + 386; search.Y = y + 66; search.Width = Math.Max(160, width - 590); search.Height = 44;
        int listWidth = ((int)(width * .41f) - 28) / 64 * 64;
        int packY = y + height - 204;
        listRect = new(x, y + 134, listWidth, packY - (y + 134) - 40);
        columns = Math.Max(1, listRect.Width / 64); rows = Math.Max(1, listRect.Height / 64);
        prevButton = new(listRect.X, packY - 36, 50, 34); nextButton = new(listRect.Right - 50, packY - 36, 50, 34);
        detailRect = reading ? new(x, y + 126, width - 48, packY - (y + 126) - 8)
            : new(listRect.Right + 24, y + 126, width - listRect.Width - 72, packY - (y + 126) - 8);
        readButton = new(detailRect.Right - 92, detailRect.Y, 90, 36);
        int tabColumns = reading ? 8 : 4, tabWidth = detailRect.Width / tabColumns;
        tabRects = Enumerable.Range(0, 8).Select(i => new Rectangle(detailRect.X + i % tabColumns * tabWidth,
            detailRect.Y + 76 + i / tabColumns * 36, tabWidth - 4, 32)).ToArray();
        int contentY = detailRect.Y + (reading ? 118 : 152);
        int controlsY = detailRect.Bottom - 88;
        infoRect = new(detailRect.X + 8, contentY, detailRect.Width - 16, Math.Max(24, controlsY - contentY - 6));
        withdrawButton = new(detailRect.X, controlsY, 114, 38); depositButton = new(detailRect.X + 122, controlsY, 114, 38);
        quantity.X = detailRect.X; quantity.Y = controlsY + 44; quantity.Width = 90; quantity.Height = 40;
        qualityPick = new(detailRect.X + 100, controlsY + 44, 112, 40);
        generateButton = new(detailRect.Right - 188, controlsY + 44, 188, 40);
        packColumns = Math.Clamp((width - 190) / 56, 1, 16); packSlotsPerPage = packColumns * 2;
        packRect = new(x, packY + 28, packColumns * 56, 112);
        packPrev = new(packRect.Right + 12, packRect.Y + 4, 78, 42); packNext = new(packRect.Right + 12, packRect.Y + 58, 78, 42);
        statusRect = new(x, y + height - 42, width - 48, 30);
        LayoutOptions();
    }
    private int PageSize => columns * rows;
    private int Pages => Math.Max(1, (filtered.Count + PageSize - 1) / PageSize);
    private int BackpackCapacity => Math.Max(Game1.player.MaxItems, Game1.player.Items.Count);
    private int PackPages => Math.Max(1, (BackpackCapacity + packSlotsPerPage - 1) / packSlotsPerPage);
    private void Refilter()
    {
        IEnumerable<LedgerItem> source = catalogMode ? session.Catalog.Items : session.Stock;
        string text = search.Text.Trim();
        if (text.Length > 0) source = source.Where(row => row.Matches(text));
        if (!catalogMode && qualityFilter >= 0) source = source.Where(row => row.Quality == qualityFilter);
        if (catalogMode && onlyStock)
        {
            var ids = session.Stock.Select(row => row.ItemId).ToHashSet(StringComparer.Ordinal);
            source = source.Where(row => ids.Contains(row.ItemId));
        }
        filtered = source.ToList(); page = Math.Clamp(page, 0, Pages - 1);
        observedRevision = session.Revision; lastSearch = search.Text;
        if (selectedPackSlot >= 0)
        {
            if (selectedPackSlot >= Game1.player.Items.Count || !ReferenceEquals(Game1.player.Items[selectedPackSlot], selectedBackpackItem))
            { selected = null; selectedPackSlot = -1; selectedBackpackItem = null; }
            else if (selectedBackpackItem is not null)
                selected = new LedgerItem { Key = "backpack:" + selectedPackSlot, ItemId = selectedBackpackItem.QualifiedItemId,
                    Name = selectedBackpackItem.DisplayName, InternalName = selectedBackpackItem.Name, Description = selectedBackpackItem.getDescription(),
                    Quality = selectedBackpackItem.Quality, Count = selectedBackpackItem.Stack, Icon = selectedBackpackItem.getOne() };
        }
        else if (selected is not null) selected = filtered.FirstOrDefault(row => row.Key == selected.Key);
        if (selected is null && filtered.Count > 0) Select(filtered[0]);
    }
    private void Select(LedgerItem item, int packSlot = -1, Item? backpackItem = null)
    { selected = item; selectedPackSlot = packSlot; selectedBackpackItem = backpackItem; qualityIndex = 0; infoLine = 0; notice = ""; }
    public override void update(GameTime time)
    {
        base.update(time);
        if (lastSearch != search.Text) { page = 0; Refilter(); }
        else if (observedRevision != session.Revision) Refilter();
        packPage = Math.Clamp(packPage, 0, PackPages - 1);
    }
    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) { Layout(); Refilter(); }
    public override bool readyToClose() => !session.BlockMenuExit && base.readyToClose();
    protected override void cleanupBeforeExit()
    { search.Selected = false; quantity.Selected = false; session.CancelTransfer(); base.cleanupBeforeExit(); }
    public override void receiveKeyPress(Keys key)
    {
        if (session.BlockMenuExit) { search.Selected = false; quantity.Selected = false; return; }
        if (HandleOptionsKey(key)) return;
        if (key == Keys.Escape)
        {
            if (search.Selected || quantity.Selected) { search.Selected = false; quantity.Selected = false; return; }
            exitThisMenu(); return;
        }
        if (search.Selected || quantity.Selected) return;
        base.receiveKeyPress(key);
    }
    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (session.BlockMenuExit) { search.Selected = false; quantity.Selected = false; return; }
        if (upperRightCloseButton.containsPoint(x, y)) { exitThisMenu(); return; }
        if (HandleOptionsClick(x, y)) return;
        if (compact) return;
        search.Update(); quantity.Update();
        if (modeButton.Contains(x, y)) { catalogMode = !catalogMode; page = 0; Refilter(); return; }
        if (stockButton.Contains(x, y))
        {
            onlyStock = !onlyStock; page = 0; Refilter(); return;
        }
        if (qualityButton.Contains(x, y)) { if (catalogMode) { notice = "品质筛选用于实际箱子库存；目录品质由生成选项设置。"; return; } qualityFilter = qualityFilter switch { -1 => 0, 0 => 1, 1 => 2, 2 => 4, _ => -1 }; page = 0; Refilter(); return; }
        if (refreshButton.Contains(x, y)) { session.Refresh(); Refilter(); return; }
        if (readButton.Contains(x, y)) { reading = !reading; infoLine = 0; Layout(); return; }
        for (int i = 0; i < tabRects.Length; i++) if (tabRects[i].Contains(x, y)) { tab = i; infoLine = 0; return; }
        if (prevButton.Contains(x, y) && !reading) { page = Math.Max(0, page - 1); return; }
        if (nextButton.Contains(x, y) && !reading) { page = Math.Min(Pages - 1, page + 1); return; }
        if (packPrev.Contains(x, y)) { packPage = Math.Max(0, packPage - 1); return; }
        if (packNext.Contains(x, y)) { packPage = Math.Min(PackPages - 1, packPage + 1); return; }
        if (qualityPick.Contains(x, y)) { qualityIndex = (qualityIndex + 1) % Qualities.Length; return; }
        if (generateButton.Contains(x, y))
        {
            if (!int.TryParse(quantity.Text, out int amount)) amount = 0;
            notice = ""; session.Generate(selected, amount, Qualities[qualityIndex]); return;
        }
        if (withdrawButton.Contains(x, y) || depositButton.Contains(x, y))
        {
            if (!int.TryParse(quantity.Text, out int amount)) amount = 0;
            notice = "";
            if (withdrawButton.Contains(x, y)) session.Withdraw(selected, amount);
            else session.Deposit(selectedPackSlot, selectedBackpackItem, amount);
            return;
        }
        if (!reading && listRect.Contains(x, y))
        {
            int col = (x - listRect.X) / 64, row = (y - listRect.Y) / 64;
            int index = page * PageSize + row * columns + col;
            if (row < rows && col < columns && index < filtered.Count) Select(filtered[index]);
        }
        if (packRect.Contains(x, y))
        {
            int slot = packPage * packSlotsPerPage + (y - packRect.Y) / 56 * packColumns + (x - packRect.X) / 56;
            if (slot < Game1.player.Items.Count && Game1.player.Items[slot] is Item item)
                Select(new LedgerItem { Key = "backpack:" + slot, ItemId = item.QualifiedItemId, Name = item.DisplayName,
                    InternalName = item.Name, Description = item.getDescription(), Count = item.Stack, Quality = item.Quality, Icon = item.getOne() }, slot, item);
        }
    }
    public override void receiveScrollWheelAction(int direction)
    {
        int x = Game1.getMouseX(true), y = Game1.getMouseY(true), delta = direction > 0 ? -1 : 1;
        if (optionsOpen) { ScrollOptions(delta); return; }
        if (infoRect.Contains(x, y)) infoLine = Math.Clamp(infoLine + delta * 2, 0, Math.Max(0, InfoLines().Length - InfoLineCount));
        else if (packRect.Contains(x, y)) packPage = Math.Clamp(packPage + delta, 0, PackPages - 1);
        else if (!reading) page = Math.Clamp(page + delta, 0, Pages - 1);
    }
    private string InfoText()
    {
        if (selected is null) return "点击一个物品查看；百科只列资料，不判断当前任务完成情况。";
        string text = session.Knowledge.Render(selected.ItemId, ValleyLedger.Core.KnowledgeBook.Fields[tab]);
        if (session.KnowledgeLoadWarning.Length > 0) text = session.KnowledgeLoadWarning + "\n\n" + text;
        if (tab == 0) return selected.Description + "\n\n当前游戏物品 ID：" + selected.ItemId
            + "\n内部名称：" + selected.InternalName + "\n品质：" + QualityName(selected.Quality)
            + (catalogMode && selectedPackSlot < 0 ? "\n目录项不是实际库存。" : "\n选中快照数量：" + selected.Count)
            + "\n\n" + text;
        if (tab == 7) return "基础信息：当前已生效的游戏注册表。\n库存：房主箱子/本人背包的展示快照，不是预留承诺。\n百科与当前生效游戏内容分层展示。\n\n" + text;
        return text;
    }
    private string[] InfoLines() => Game1.parseText(InfoText(), Game1.smallFont, Math.Max(1, infoRect.Width)).Replace("\r", "").Split('\n');
    private int InfoLineCount => Math.Max(1, infoRect.Height / Game1.smallFont.LineSpacing);
    private static string QualityName(int quality) => quality switch { 1 => "银星", 2 => "金星", 4 => "铱星", _ => "普通" };
    private static void Label(SpriteBatch b, string text, int x, int y, Color? color = null, float scale = 1f)
        => b.DrawString(Game1.smallFont, text, new Vector2(x, y), color ?? Ink, 0f, Vector2.Zero, scale, SpriteEffects.None, .95f);
    private static string Fit(string text, int maxWidth, float scale = 1f)
    {
        if (Game1.smallFont.MeasureString(text).X * scale <= maxWidth) return text;
        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(text); List<string> chars = new();
        while (elements.MoveNext()) chars.Add(elements.GetTextElement());
        while (chars.Count > 0 && Game1.smallFont.MeasureString(string.Concat(chars) + "…").X * scale > maxWidth) chars.RemoveAt(chars.Count - 1);
        return string.Concat(chars) + "…";
    }
    private static void Button(SpriteBatch b, Rectangle rect, string label, bool active = false, bool enabled = true)
    {
        drawTextureBox(b, rect.X, rect.Y, rect.Width, rect.Height, enabled ? (active ? new Color(242, 204, 142) : Color.White) : new Color(185, 177, 163));
        float scale = .85f; Vector2 size = Game1.smallFont.MeasureString(label) * scale;
        Label(b, label, rect.X + (rect.Width - (int)size.X) / 2, rect.Y + (rect.Height - (int)size.Y) / 2, enabled ? Ink : Muted, scale);
    }
    private static void Icon(SpriteBatch b, Item? item, Rectangle rect, bool chosen, string? count = null)
    {
        b.Draw(Game1.staminaRect, rect, chosen ? new Color(232, 185, 102) : new Color(187, 135, 82));
        b.Draw(Game1.staminaRect, new Rectangle(rect.X + 3, rect.Y + 3, rect.Width - 6, rect.Height - 6), new Color(250, 222, 168));
        item?.drawInMenu(b, new Vector2(rect.X, rect.Y), rect.Width / 64f, 1f, .9f, StackDrawType.Hide);
        if (!string.IsNullOrEmpty(count)) Label(b, count, rect.X + 3, rect.Bottom - 19, Color.White, .65f);
    }
    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * .65f);
        drawTextureBox(b, xPositionOnScreen, yPositionOnScreen, width, height, Color.White);
        if (compact)
        {
            Label(b, "星谷万物簿", xPositionOnScreen + 28, yPositionOnScreen + 24);
            Label(b, "请调大窗口或降低游戏 UI 缩放后重开。", xPositionOnScreen + 28, yPositionOnScreen + 80, Muted, .8f);
            base.draw(b); drawMouse(b); return;
        }
        if (optionsOpen) { DrawOptions(b); base.draw(b); drawMouse(b); return; }
        int x = xPositionOnScreen + 24, y = yPositionOnScreen;
        Label(b, "星谷万物簿", x, y + 22); Label(b, "VALLEY LEDGER  /  开发构建", x + 210, y + 28, Muted, .7f);
        Button(b, optionsButton, "设置 / 帮助");
        Button(b, modeButton, catalogMode ? "全部目录" : "箱子库存", catalogMode);
        Button(b, stockButton, onlyStock ? "仅有库存 ✓" : "仅有库存", onlyStock, true);
        Button(b, qualityButton, qualityFilter < 0 ? "全部品质" : QualityName(qualityFilter), false, !catalogMode);
        Button(b, refreshButton, "刷新"); search.Draw(b);
        if (search.Text.Length == 0 && !search.Selected) Label(b, "搜索名称 / ID", search.X + 12, search.Y + 12, Muted, .75f);
        if (!reading)
        {
            for (int i = 0; i < PageSize; i++)
            {
                int index = page * PageSize + i;
                Rectangle cell = new(listRect.X + i % columns * 64, listRect.Y + i / columns * 64, 60, 60);
                LedgerItem? row = index < filtered.Count ? filtered[index] : null;
                Icon(b, row?.Icon, cell, row is not null && selected?.Key == row.Key,
                    row is null || catalogMode ? null : row.Count > 9999 ? $"{row.Count / 1000}k" : row.Count.ToString());
            }
            if (filtered.Count == 0) Label(b, "暂无可显示物品", listRect.X + 12, listRect.Y + 20, Muted, .8f);
            Button(b, prevButton, "<", enabled: page > 0); Button(b, nextButton, ">", enabled: page < Pages - 1);
            Label(b, $"{page + 1}/{Pages} 页 · {filtered.Count} 项", prevButton.Right + 16, prevButton.Y + 7, Muted, .75f);
        }
        if (selected is not null)
        {
            Icon(b, selected.Icon, new Rectangle(detailRect.X, detailRect.Y, 60, 60), false);
            Label(b, Fit(selected.Name, detailRect.Width - 172), detailRect.X + 74, detailRect.Y + 4);
            Label(b, Fit(selected.ItemId, detailRect.Width - 172, .7f), detailRect.X + 74, detailRect.Y + 38, Muted, .7f);
        }
        Button(b, readButton, reading ? "收起" : "展开阅读", reading);
        for (int i = 0; i < Tabs.Length; i++) Button(b, tabRects[i], Tabs[i], tab == i);
        string[] lines = InfoLines(); infoLine = Math.Clamp(infoLine, 0, Math.Max(0, lines.Length - InfoLineCount));
        for (int i = 0; i < InfoLineCount && infoLine + i < lines.Length; i++)
            Label(b, lines[infoLine + i], infoRect.X, infoRect.Y + i * Game1.smallFont.LineSpacing, Ink);
        if (lines.Length > InfoLineCount) Label(b, "滚轮阅读", infoRect.Right - 78, infoRect.Bottom - 14, Muted, .6f);
        Button(b, withdrawButton, "取出到背包", enabled: session.CanTransfer && !catalogMode && selectedPackSlot < 0 && selected is not null); Button(b, depositButton, "存入箱子", enabled: session.CanTransfer && selectedBackpackItem is not null);
        Label(b, session.TransferBusy ? "正在取放…" : StardewModdingAPI.Context.IsMainPlayer ? "真实搬运" : session.CanTransfer ? "联机真实搬运" : "设置中启用联机取放", depositButton.Right + 8, depositButton.Y + 12, Muted, .65f);
        quantity.Draw(b); Button(b, qualityPick, QualityName(Qualities[qualityIndex]));
        Button(b, generateButton, "生成到背包", active: session.CreativeEnabled, enabled: session.CreativeEnabled && !session.TransferBusy && selected is not null);
        Label(b, $"本人背包  {BackpackCapacity} 格 · {packPage + 1}/{PackPages} 页（点击查看，滚轮翻页）", x, packRect.Y - 26, Muted, .8f);
        for (int i = 0; i < packSlotsPerPage; i++)
        {
            int slot = packPage * packSlotsPerPage + i;
            if (slot >= BackpackCapacity) break;
            Item? item = slot < Game1.player.Items.Count ? Game1.player.Items[slot] : null;
            Rectangle cell = new(packRect.X + i % packColumns * 56, packRect.Y + i / packColumns * 56, 52, 52);
            Icon(b, item, cell, selectedPackSlot == slot, item is not null && item.Stack > 1 ? item.Stack.ToString() : null);
        }
        Button(b, packPrev, "上一页", enabled: packPage > 0); Button(b, packNext, "下一页", enabled: packPage < PackPages - 1);
        string status = notice.Length > 0 ? notice : session.Status;
        Label(b, Fit(status, statusRect.Width, .75f), statusRect.X, statusRect.Y, Muted, .75f);
        base.draw(b);
        int mx = Game1.getMouseX(true), my = Game1.getMouseY(true);
        if (statusRect.Contains(mx, my)) drawHoverText(b, Game1.parseText(status, Game1.smallFont, Math.Min(640, width - 100)), Game1.smallFont);
        else if (!reading && listRect.Contains(mx, my))
        {
            int col = (mx - listRect.X) / 64, row = (my - listRect.Y) / 64, index = page * PageSize + row * columns + col;
            if (row < rows && col < columns && index < filtered.Count) drawHoverText(b, filtered[index].Name + "\n" + filtered[index].ItemId, Game1.smallFont);
        }
        drawMouse(b);
    }
}
