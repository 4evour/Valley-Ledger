using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using ValleyLedger.Catalog;
using ValleyLedger.Core;
using ValleyLedger.Runtime;

namespace ValleyLedger.UI;

/// <summary>Native game sprites/fonts/widgets only. No WebView, downloaded artwork, or held cursor item.</summary>
internal sealed partial class LedgerMenu : IClickableMenu
{
    private static readonly string[] Tabs = { "概览", "获取", "用途", "加工", "送礼", "需求", "专属", "来源" };
    private static readonly int[] Qualities = { 0, 1, 2, 4 };
    private const float TextScale = 1.15f;
    private const int TextPadding = 16;
    private static readonly Color Ink = new(88, 49, 28);
    private static readonly Color Muted = new(126, 94, 64);
    private static readonly Color DisabledFill = new(205, 196, 179);
    private static readonly Color DisabledInk = new(101, 86, 68);
    private readonly LedgerSession session;
    private readonly TextBox search;
    private readonly TextBox quantity;
    private Rectangle listRect, detailRect, infoRect, packRect, statusRect;
    private Rectangle modeButton, stockButton, qualityButton, refreshButton, prevButton, nextButton;
    private Rectangle calendarButton;
    private Rectangle amountOne, amountAll;
    private Rectangle readButton, backButton, generateButton, qualityPick, withdrawButton, depositButton, packPrev, packNext;
    private Rectangle[] tabRects = Array.Empty<Rectangle>();
    private List<LedgerItem> filtered = new();
    private LedgerItem? selected;
    private Item? selectedBackpackItem;
    private int selectedPackSlot = -1, page, packPage, tab, infoLine, qualityIndex, qualityFilter = -1;
    private int columns, rows, packColumns, packSlotsPerPage, observedRevision = -1;
    private bool catalogMode, boxesMode, onlyStock, reading, compact, compactDetail, tooSmall;
    private CompactMenuLayout? compactLayout;
    private string lastSearch = "", notice = "";

    public LedgerMenu(LedgerSession session)
    {
        this.session = session; catalogMode = false;
        Texture2D box = Game1.content.Load<Texture2D>("LooseSprites\\textBox");
        search = new LedgerTextBox(box) { Text = "", textLimit = 80 };
        quantity = new LedgerTextBox(box) { Text = "1", numbersOnly = true, textLimit = 4 };
        pickerSearch = new LedgerTextBox(box) { Text = "", textLimit = 80 };
        Layout(); Refilter();
    }
    private void Layout()
    {
        width = CompactMenuLayout.MenuWidthForViewport(Game1.uiViewport.Width);
        height = CompactMenuLayout.MenuHeightForViewport(Game1.uiViewport.Height);
        xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
        yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;
        initializeUpperRightCloseButton();
        bool wasCompact = compact; compact = CompactMenuLayout.IsCompact(width, height);
        compactLayout = null; tooSmall = false;
        if (!compact && wasCompact) { compactDetail = false; reading = false; infoLine = 0; }
        if (compact)
        {
            if (!compactDetail) { reading = false; infoLine = 0; }
            CompactMenuLayout layout = CompactMenuLayout.Create(xPositionOnScreen, yPositionOnScreen, width, height, compactDetail, reading);
            if (!layout.Usable)
            {
                tooSmall = true; columns = rows = packColumns = packSlotsPerPage = 1;
                compactDetail = false; reading = false; infoLine = 0;
                optionsOpen = false; categoryOpen = false; bindingKey = false;
                search.Selected = false; quantity.Selected = false;
                return;
            }
            compactLayout = layout; ApplyCompactLayout(layout); LayoutOptions(); LayoutCalendarButton();
            LayoutBoxTabs(); LayoutSourceStrip();
            if (compactDetail || reading) search.Selected = false;
            if (!compactDetail || reading) quantity.Selected = false;
            return;
        }
        int x = xPositionOnScreen + 32, y = yPositionOnScreen;
        modeButton = new(x, y + 72, 132, 52); boxesButton = new(x + 138, y + 72, 132, 52);
        stockButton = new(x + 276, y + 72, 132, 52); qualityButton = new(x + 420, y + 72, 126, 52);
        refreshButton = new(xPositionOnScreen + width - 138, y + 72, 110, 52);
        search.X = x + 558; search.Y = y + 72; search.Width = Math.Max(120, refreshButton.X - search.X - 16); search.Height = 52;
        int listWidth = ((int)(width * .37f) - 32) / 64 * 64;
        int packRows = height < 760 ? 1 : 2;
        int packY = y + height - (packRows == 1 ? 152 : 208);
        listRect = new(x, y + 224, listWidth, Math.Max(64, packY - (y + 224) - 60));
        columns = Math.Max(1, listRect.Width / 64); rows = Math.Max(1, listRect.Height / 64);
        prevButton = new(listRect.X, packY - 54, 54, 44); nextButton = new(listRect.Right - 54, packY - 54, 54, 44);
        // Per-box mode draws a tab row above the detail header, so its detail, tabs and
        // content start earlier than in summary mode. Keep each group together so a future
        // spacing tweak cannot move only one of the three offsets.
        const int SummaryDetailTop = 144, BoxesDetailTop = 190;
        int detailTop = y + (boxesMode ? BoxesDetailTop : SummaryDetailTop);
        detailRect = reading ? new(x, detailTop, width - 64, height - (detailTop - y) - 32)
            : new(listRect.Right + 24, detailTop, width - listRect.Width - 88, packY - detailTop - 12);
        if (reading) quantity.Selected = false;
        readButton = new(detailRect.Right - 148, detailRect.Y, 148, 48);
        int tabWidth = detailRect.Width / 8;
        const int SummaryTabOffset = 76, BoxesTabOffset = 68, SummaryTabHeight = 48, BoxesTabHeight = 46;
        int tabOffset = boxesMode ? BoxesTabOffset : SummaryTabOffset;
        int tabHeight = boxesMode ? BoxesTabHeight : SummaryTabHeight;
        tabRects = Enumerable.Range(0, 8).Select(i => new Rectangle(detailRect.X + i * tabWidth,
            detailRect.Y + tabOffset, tabWidth - 4, tabHeight)).ToArray();
        const int SummaryContentOffset = 140, BoxesContentOffset = 124;
        int contentY = detailRect.Y + (boxesMode ? BoxesContentOffset : SummaryContentOffset);
        int controlsY = detailRect.Bottom - 146;
        infoRect = new(detailRect.X + TextPadding, contentY, detailRect.Width - TextPadding * 2,
            Math.Max(0, (reading ? detailRect.Bottom - TextPadding : controlsY - 16) - contentY));
        quantity.X = detailRect.X + 66; quantity.Y = controlsY + 34; quantity.Width = 110; quantity.Height = 50;
        amountOne = new(quantity.X + 122, quantity.Y, 74, 50); amountAll = new(amountOne.Right + 12, quantity.Y, 96, 50);
        withdrawButton = new(detailRect.X, controlsY + 98, 220, 48); depositButton = new(withdrawButton.Right + 16, controlsY + 98, 220, 48);
        qualityPick = new(amountAll.Right + 12, quantity.Y, 110, 50);
        generateButton = new(depositButton.X, depositButton.Y, 220, 48);
        packColumns = Math.Clamp((width - 300) / 56, 1, 16); packSlotsPerPage = packColumns * packRows;
        packRect = new(x, packY + 28, packColumns * 56, packRows * 56);
        packPrev = new(packRect.Right + 16, packRect.Y, 104, 48); packNext = new(packPrev.Right + 12, packRect.Y, 104, 48);
        statusRect = new(x, y + height - 40, width - 64, 28);
        LayoutOptions(); LayoutCategories(); LayoutCalendarButton();
        LayoutBoxTabs(); LayoutSourceStrip();
    }
    private static Rectangle ToRectangle(LayoutRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
    private void ApplyCompactLayout(CompactMenuLayout layout)
    {
        optionsButton = ToRectangle(layout.OptionsButton);
        modeButton = ToRectangle(layout.ModeButton); boxesButton = ToRectangle(layout.BoxesButton); stockButton = ToRectangle(layout.StockButton);
        qualityButton = ToRectangle(layout.QualityButton); refreshButton = ToRectangle(layout.RefreshButton);
        search.X = layout.SearchBox.X; search.Y = layout.SearchBox.Y; search.Width = layout.SearchBox.Width; search.Height = layout.SearchBox.Height;
        listRect = ToRectangle(layout.ListRect); detailRect = ToRectangle(layout.DetailRect);
        infoRect = ToRectangle(layout.InfoRect); packRect = ToRectangle(layout.PackRect); statusRect = ToRectangle(layout.StatusRect);
        prevButton = ToRectangle(layout.PrevButton); nextButton = ToRectangle(layout.NextButton);
        readButton = ToRectangle(layout.ReadButton); backButton = ToRectangle(layout.BackButton);
        quantity.X = layout.QuantityBox.X; quantity.Y = layout.QuantityBox.Y;
        quantity.Width = layout.QuantityBox.Width; quantity.Height = layout.QuantityBox.Height;
        amountOne = ToRectangle(layout.AmountOne); amountAll = ToRectangle(layout.AmountAll);
        qualityPick = ToRectangle(layout.QualityPick);
        withdrawButton = ToRectangle(layout.WithdrawButton); depositButton = ToRectangle(layout.DepositButton);
        generateButton = ToRectangle(layout.GenerateButton);
        packPrev = ToRectangle(layout.PackPrev); packNext = ToRectangle(layout.PackNext);
        tabRects = layout.TabRects.Select(ToRectangle).ToArray();
        categoryButton = ToRectangle(layout.CategoryButton); categoryPanel = ToRectangle(layout.CategoryPanel);
        categoryPrev = ToRectangle(layout.CategoryPrev); categoryNext = ToRectangle(layout.CategoryNext);
        categoryChoices = layout.CategoryChoices.Select(ToRectangle).ToArray();
        if (!layout.IsDetail)
        {
            columns = layout.ListColumns; rows = layout.ListRows; packColumns = layout.PackColumns; packSlotsPerPage = layout.PackSlotsPerPage;
        }
        else if (columns <= 0 || rows <= 0 || packColumns <= 0 || packSlotsPerPage <= 0)
        {
            // Hidden grids still feed page-size arithmetic used by refresh and resize paths.
            columns = rows = packColumns = packSlotsPerPage = 1;
        }
    }
    private int PageSize => columns * rows;
    private int Pages => Math.Max(1, (filtered.Count + PageSize - 1) / PageSize);
    private int BackpackCapacity => Math.Max(Game1.player.MaxItems, Game1.player.Items.Count);
    private int PackPages => Math.Max(1, (BackpackCapacity + packSlotsPerPage - 1) / packSlotsPerPage);
    private void Refilter()
    {
        if (boxesMode) PruneBoxes();
        IEnumerable<LedgerItem> source;
        if (catalogMode) source = session.Catalog.Items;
        else if (boxesMode)
        {
            if (categoryIndex != 0) categoryIndex = 0;
            BoxRow? box = ActiveBoxRow();
            source = box is null ? Array.Empty<LedgerItem>() : BoxItems(box);
        }
        else source = session.Stock;
        if (categoryIndex > 0) source = source.Where(row => row.Category == ItemCategories.Names[categoryIndex]);
        string text = search.Text.Trim();
        if (text.Length > 0) source = source.Where(row => row.Matches(text));
        if (!catalogMode && qualityFilter >= 0) source = source.Where(row => row.Quality == qualityFilter);
        if (catalogMode && onlyStock)
        {
            var ids = session.Stock.Select(row => row.ItemId).ToHashSet(StringComparer.Ordinal);
            source = source.Where(row => ids.Contains(row.ItemId));
        }
        filtered = source.ToList(); page = Math.Clamp(page, 0, Pages - 1); packPage = Math.Clamp(packPage, 0, PackPages - 1);
        observedRevision = session.Revision; lastSearch = search.Text;
        bool backpackValid = selectedPackSlot >= 0 && selectedBackpackItem is not null
            && selectedPackSlot < Game1.player.Items.Count
            && ReferenceEquals(Game1.player.Items[selectedPackSlot], selectedBackpackItem);
        if (selectedPackSlot >= 0 && !backpackValid)
        { selected = null; selectedPackSlot = -1; selectedBackpackItem = null; }
        switch (FilteredSelection.Resolve(backpackValid, selected?.Key, filtered.Select(row => row.Key)))
        {
            case FilteredSelectionOutcome.KeepBackpack:
            {
                Item item = selectedBackpackItem!;
                selected = new LedgerItem { Key = "backpack:" + selectedPackSlot, ItemId = item.QualifiedItemId,
                    Name = item.DisplayName, InternalName = item.Name, Description = item.getDescription(),
                    Quality = item.Quality, Category = ItemCategories.For(item.QualifiedItemId, item.Category, ItemRegistry.GetData(item.QualifiedItemId)?.ObjectType), Count = item.Stack, Icon = item.getOne() };
                break;
            }
            case FilteredSelectionOutcome.KeepCurrent:
                selected = filtered.First(row => row.Key == selected!.Key);
                break;
            case FilteredSelectionOutcome.SelectFirst:
                Select(filtered[0]);
                break;
            default:
                selected = null;
                break;
        }
        LayoutSourceStrip();
    }
    private void Select(LedgerItem item, int packSlot = -1, Item? backpackItem = null)
    { selected = item; selectedPackSlot = packSlot; selectedBackpackItem = backpackItem; qualityIndex = 0; infoLine = 0; notice = ""; sourceOffset = 0; }
    public override void update(GameTime time)
    {
        base.update(time);
        bool pruned = PruneBoxes();
        if (pruned || lastSearch != search.Text) { page = 0; Refilter(); }
        else if (observedRevision != session.Revision) Refilter();
        packPage = Math.Clamp(packPage, 0, PackPages - 1);
        if (pickerOpen && pickerSearch.Text != lastPickerSearch)
        {
            lastPickerSearch = pickerSearch.Text; pickerPage = 0; pickerSelected = ""; pickerLocationOffset = 0;
        }
    }
    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) { Layout(); Refilter(); }
    public override bool readyToClose() => !session.BlockMenuExit && base.readyToClose();
    protected override void cleanupBeforeExit()
    { search.Selected = false; quantity.Selected = false; pickerSearch.Selected = false; session.CancelTransfer(); base.cleanupBeforeExit(); }
    public override void receiveKeyPress(Keys key)
    {
        if (session.BlockMenuExit) { search.Selected = false; quantity.Selected = false; return; }
        if (pickerOpen)
        {
            if (key == Keys.Escape) { ClosePicker(); return; }
            if (pickerSearch.Selected) return;
            return;
        }
        if (categoryOpen && key == Keys.Escape) { categoryOpen = false; return; }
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
        if (tooSmall) return;
        if (pickerOpen) { HandlePickerClick(x, y); return; }
        if (upperRightCloseButton.containsPoint(x, y)) { exitThisMenu(); return; }
        if (HandleOptionsClick(x, y)) return;
        if (HandleBoxTabClick(x, y)) return;
        if (HandleCategoryClick(x, y)) return;
        if (calendarButton.Contains(x, y)) { OpenCalendar(); return; }
        if (compact && compactDetail && backButton.Contains(x, y))
        {
            compactDetail = false; reading = false; search.Selected = false; quantity.Selected = false;
            Layout(); Refilter(); return;
        }
        if (!compactDetail) search.Update();
        if (!reading && (!compact || compactDetail)) quantity.Update();
        if (modeButton.Contains(x, y)) { SwitchMode(0); return; }
        if (boxesButton.Contains(x, y)) { SwitchMode(1); return; }
        if (stockButton.Contains(x, y)) { SwitchMode(2); return; }
        if (qualityButton.Contains(x, y))
        {
            if (catalogMode) onlyStock = !onlyStock;
            else qualityFilter = qualityFilter switch { -1 => 0, 0 => 1, 1 => 2, 2 => 4, _ => -1 };
            page = 0; Refilter(); return;
        }
        if (refreshButton.Contains(x, y)) { session.Refresh(); Refilter(); return; }
        if (readButton.Contains(x, y)) { search.Selected = false; quantity.Selected = false; reading = !reading; infoLine = 0; Layout(); return; }
        for (int i = 0; i < tabRects.Length; i++) if (tabRects[i].Contains(x, y)) { tab = i; infoLine = 0; return; }
        if (reading) return;
        if (HandleSourceClick(x, y)) return;
        if (amountOne.Contains(x, y)) { quantity.Text = "1"; return; }
        if (amountAll.Contains(x, y)) { quantity.Text = Math.Clamp(selected?.Count ?? 1, 1, 9999).ToString(); return; }
        if (prevButton.Contains(x, y) && !reading) { page = Math.Max(0, page - 1); return; }
        if (nextButton.Contains(x, y) && !reading) { page = Math.Min(Pages - 1, page + 1); return; }
        if (packPrev.Contains(x, y)) { packPage = Math.Max(0, packPage - 1); return; }
        if (packNext.Contains(x, y)) { packPage = Math.Min(PackPages - 1, packPage + 1); return; }
        if (catalogMode && session.CreativeEnabled && qualityPick.Contains(x, y)) { qualityIndex = (qualityIndex + 1) % Qualities.Length; return; }
        if (catalogMode && session.CreativeEnabled && generateButton.Contains(x, y))
        {
            if (!int.TryParse(quantity.Text, out int amount)) amount = 0;
            notice = ""; session.Generate(selected, amount, Qualities[qualityIndex]); return;
        }
        if (withdrawButton.Contains(x, y) || depositButton.Contains(x, y))
        {
            if (!int.TryParse(quantity.Text, out int amount)) amount = 0;
            notice = "";
            if (withdrawButton.Contains(x, y))
            {
                if (catalogMode) { ShowSelectedStock(); return; }
                if (boxesMode)
                {
                    if (ActiveBoxRow() is null) { notice = "先打开一个箱子，再在箱内取出。"; return; }
                    if (selectedPackSlot >= 0) { notice = "先点击当前箱内物品，再取出到背包。"; return; }
                    if (selected is null) { notice = "先点击当前箱内物品。"; return; }
                    session.WithdrawFromBox(activeBox, selected, amount);
                }
                else
                {
                    if (selectedPackSlot >= 0) { notice = "先点击左侧箱内物品，再取出到背包。"; return; }
                    session.Withdraw(selected, amount);
                }
            }
            else if (!catalogMode)
            {
                if (boxesMode)
                {
                    if (ActiveBoxRow() is null) { notice = "先打开一个箱子，再存入物品。"; return; }
                    if (selectedBackpackItem is null) { notice = "先点击背包里的物品，再存入此箱。"; return; }
                    session.DepositToBox(activeBox, selectedPackSlot, selectedBackpackItem, amount);
                }
                else session.Deposit(selectedPackSlot, selectedBackpackItem, amount);
            }
            return;
        }
        if (!reading && listRect.Contains(x, y))
        {
            int col = (x - listRect.X) / 64, row = (y - listRect.Y) / 64;
            int index = page * PageSize + row * columns + col;
            if (row < rows && col < columns && index < filtered.Count)
            {
                Select(filtered[index]);
                if (compact) { categoryOpen = false; compactDetail = true; reading = false; search.Selected = false; quantity.Selected = false; Layout(); return; }
            }
        }
        if (packRect.Contains(x, y))
        {
            int slot = packPage * packSlotsPerPage + (y - packRect.Y) / 56 * packColumns + (x - packRect.X) / 56;
            if (slot < Game1.player.Items.Count && Game1.player.Items[slot] is Item item)
            {
                Select(new LedgerItem { Key = "backpack:" + slot, ItemId = item.QualifiedItemId, Name = item.DisplayName,
                    InternalName = item.Name, Description = item.getDescription(), Count = item.Stack, Quality = item.Quality, Category = ItemCategories.For(item.QualifiedItemId, item.Category, ItemRegistry.GetData(item.QualifiedItemId)?.ObjectType), Icon = item.getOne() }, slot, item);
                if (compact) { categoryOpen = false; compactDetail = true; reading = false; search.Selected = false; quantity.Selected = false; Layout(); return; }
            }
        }
    }
    public override void receiveScrollWheelAction(int direction)
    {
        if (tooSmall) return;
        if (pickerOpen) { HandlePickerScroll(direction); return; }
        int x = Game1.getMouseX(true), y = Game1.getMouseY(true), delta = direction > 0 ? -1 : 1;
        if (optionsOpen) { ScrollOptions(delta); return; }
        if (categoryOpen) return;
        if (compact)
        {
            if (compactDetail)
            {
                if (infoRect.Contains(x, y)) infoLine = Math.Clamp(infoLine + delta * 2, 0, Math.Max(0, InfoLines().Length - InfoLineCount));
            }
            else if (packRect.Contains(x, y)) packPage = Math.Clamp(packPage + delta, 0, PackPages - 1);
            else page = Math.Clamp(page + delta, 0, Pages - 1);
            return;
        }
        if (infoRect.Contains(x, y)) infoLine = Math.Clamp(infoLine + delta * 2, 0, Math.Max(0, InfoLines().Length - InfoLineCount));
        else if (packRect.Contains(x, y)) packPage = Math.Clamp(packPage + delta, 0, PackPages - 1);
        else if (!reading) page = Math.Clamp(page + delta, 0, Pages - 1);
    }
    private string InfoText()
    {
        if (selected is null)
        {
            if (!boxesMode) return "点击物品查看详情。";
            BoxRow? box = ActiveBoxRow();
            return box is null ? "还没有打开箱子。点“打开箱子”，选择要单独查看的箱子；这里只显示当前箱内的物品。"
                : $"当前箱子 {BoxTabTitle(box)} 是空的。可从背包存入物品，或点“打开箱子”换一个。";
        }
        string text = session.Knowledge.Render(selected.ItemId, ValleyLedger.Core.KnowledgeBook.Fields[tab]);
        if (tab == 0) return selected.Description + (text == "暂无资料" ? "" : "\n\n" + text);
        if (tab == 7) return "物品 ID：" + selected.ItemId + "\n内部名称：" + selected.InternalName
            + "\n基础信息：当前已生效的游戏注册表。\n库存：房主箱子/本人背包的展示快照，不是预留承诺。\n百科与当前生效游戏内容分层展示。\n\n"
            + (session.KnowledgeLoadWarning.Length > 0 ? session.KnowledgeLoadWarning + "\n\n" : "") + text;
        return text;
    }
    private static int TextLineHeight => (int)Math.Ceiling(Game1.smallFont.LineSpacing * TextScale) + 6;
    private static string[] WrapText(string text, int maxWidth) => Game1.parseText(text, Game1.smallFont,
        Math.Max(1, (int)(maxWidth / TextScale))).Replace("\r", "").Split('\n');
    private string[] InfoLines() => WrapText(InfoText(), infoRect.Width);
    private int SourceStripReserve => ShowSourceStrip ? (compact ? 34 : 30) : 0;
    private int SourceStripY => infoRect.Bottom - (compact ? 34 : 30);
    private int InfoLineCount => Math.Max(0, (infoRect.Height - SourceStripReserve) / TextLineHeight);
    private string EmptyListMessage()
    {
        if (boxesMode)
        {
            BoxRow? box = ActiveBoxRow();
            if (box is null) return "还没有打开箱子";
            if (box.Items.Length == 0) return "这个箱子是空的";
        }
        if (search.Text.Trim().Length > 0 || qualityFilter >= 0 || categoryIndex > 0 || (catalogMode && onlyStock))
            return "没有找到符合条件的物品";
        return "暂无可显示物品";
    }
    private static string QualityName(int quality) => quality switch { 1 => "银星", 2 => "金星", 4 => "铱星", _ => "普通" };
    private static void Label(SpriteBatch b, string text, int x, int y, Color? color = null, float scale = 1f)
        => b.DrawString(Game1.smallFont, text, new Vector2(x, y), color ?? Ink, 0f, Vector2.Zero, scale * TextScale, SpriteEffects.None, .95f);
    private static string Fit(string text, int maxWidth, float scale = 1f)
    {
        if (Game1.smallFont.MeasureString(text).X * scale * TextScale <= maxWidth) return text;
        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(text); List<string> chars = new();
        while (elements.MoveNext()) chars.Add(elements.GetTextElement());
        while (chars.Count > 0 && Game1.smallFont.MeasureString(string.Concat(chars) + "…").X * scale * TextScale > maxWidth) chars.RemoveAt(chars.Count - 1);
        return string.Concat(chars) + "…";
    }
    private static void Button(SpriteBatch b, Rectangle rect, string label, bool active = false, bool enabled = true)
    {
        drawTextureBox(b, rect.X, rect.Y, rect.Width, rect.Height, enabled ? (active ? new Color(242, 204, 142) : Color.White) : DisabledFill);
        const float scale = .85f;
        string fitted = Fit(label, rect.Width - TextPadding * 2, scale);
        Vector2 size = Game1.smallFont.MeasureString(fitted) * (scale * TextScale);
        Label(b, fitted, rect.X + (rect.Width - (int)size.X) / 2, rect.Y + (rect.Height - (int)size.Y) / 2, enabled ? Ink : DisabledInk, scale);
    }
    private static void Icon(SpriteBatch b, Item? item, Rectangle rect, bool chosen, string? count = null)
    {
        b.Draw(Game1.staminaRect, rect, chosen ? new Color(232, 185, 102) : new Color(187, 135, 82));
        b.Draw(Game1.staminaRect, new Rectangle(rect.X + 3, rect.Y + 3, rect.Width - 6, rect.Height - 6), new Color(250, 222, 168));
        item?.drawInMenu(b, new Vector2(rect.X, rect.Y), rect.Width / 64f, 1f, .9f, StackDrawType.Hide);
        if (!string.IsNullOrEmpty(count))
        {
            const float scale = .7f;
            Vector2 size = Game1.smallFont.MeasureString(count) * (scale * TextScale);
            Rectangle badge = new(rect.Right - (int)Math.Ceiling(size.X) - 10, rect.Bottom - (int)Math.Ceiling(size.Y) - 6,
                (int)Math.Ceiling(size.X) + 8, (int)Math.Ceiling(size.Y) + 4);
            b.Draw(Game1.staminaRect, badge, new Color(76, 43, 25));
            Label(b, count, badge.X + 4, badge.Y + 2, Color.White, scale);
        }
    }
    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * .65f);
        drawTextureBox(b, xPositionOnScreen, yPositionOnScreen, width, height, Color.White);
        if (tooSmall)
        {
            Label(b, "星谷万物簿", xPositionOnScreen + 28, yPositionOnScreen + 24);
            Label(b, Fit("窗口过小，暂无法显示。", width - 56, .8f), xPositionOnScreen + 28, yPositionOnScreen + 72, Muted, .8f);
            Label(b, Fit($"请将逻辑视口调至至少 {CompactMenuLayout.MinimumViewportWidth} × {CompactMenuLayout.MinimumViewportHeight}，或降低 UI 缩放后重开。", width - 56, .75f), xPositionOnScreen + 28, yPositionOnScreen + 108, Muted, .75f);
            base.draw(b); drawMouse(b); return;
        }
        if (pickerOpen) { DrawPicker(b); drawMouse(b); return; }
        if (optionsOpen) { DrawOptions(b); base.draw(b); drawMouse(b); return; }
        if (compact) { DrawCompact(b); return; }
        DrawStandard(b);
    }
    private void DrawStandard(SpriteBatch b)
    {
        int x = xPositionOnScreen + 24, y = yPositionOnScreen;
        Label(b, "星谷万物簿", x, y + 22); Label(b, "VALLEY LEDGER", x + 240, y + 28, Muted, .7f);
        Button(b, optionsButton, "设置 / 帮助");
        Button(b, calendarButton, "日历");
        Button(b, modeButton, "跨箱汇总", !catalogMode && !boxesMode);
        Button(b, boxesButton, "逐个箱子", boxesMode);
        Button(b, stockButton, "物品百科", catalogMode);
        Button(b, qualityButton, catalogMode ? (onlyStock ? "仅看箱内" : "全部物品") : qualityFilter < 0 ? "全部品质" : QualityName(qualityFilter), catalogMode && onlyStock);
        Button(b, refreshButton, "刷新"); search.Draw(b);
        if (search.Text.Length == 0 && !search.Selected) Label(b, "搜索名称 / ID", search.X + TextPadding, search.Y + 12, Muted, .75f);
        if (!reading)
        {
            string heading = catalogMode ? "物品百科 · 数字为箱内总量"
                : boxesMode ? (ActiveBoxRow() is BoxRow active ? $"{BoxTabTitle(active)} · 仅本箱" : "逐个箱子 · 还没有打开箱子")
                : $"跨箱汇总 · {session.ChestCount} 个受支持箱子";
            Label(b, Fit(heading, listRect.Width, .75f), listRect.X + 4, listRect.Y - 34, Muted, .75f);
            for (int i = 0; i < PageSize; i++)
            {
                int index = page * PageSize + i;
                Rectangle cell = new(listRect.X + i % columns * 64, listRect.Y + i / columns * 64, 60, 60);
                LedgerItem? row = index < filtered.Count ? filtered[index] : null;
                Icon(b, row?.Icon, cell, row is not null && selected?.Key == row.Key,
                    row is null ? null : (catalogMode ? StockCount(row) : row.Count).ToString());
            }
            if (filtered.Count == 0 && !(boxesMode && openBoxes.Count == 0))
                Label(b, Fit(EmptyListMessage(), listRect.Width - 24, .8f), listRect.X + 12, listRect.Y + 20, Muted, .8f);
            Button(b, prevButton, "<", enabled: page > 0); Button(b, nextButton, ">", enabled: page < Pages - 1);
            Label(b, $"{page + 1}/{Pages} 页 · {filtered.Count} 项", prevButton.Right + 16, prevButton.Y + 7, Muted, .75f);
            DrawBoxEmpty(b);
        }
        if (selected is not null)
        {
            Icon(b, selected.Icon, new Rectangle(detailRect.X, detailRect.Y, 60, 60), false);
            Label(b, Fit(selected.Name, detailRect.Width - 242), detailRect.X + 74, detailRect.Y + 4);
            Label(b, Fit(SelectionSummary(), detailRect.Width - 242, .75f), detailRect.X + 74, detailRect.Y + 40, Muted, .75f);
        }
        Button(b, readButton, reading ? "收起" : "展开阅读", reading);
        for (int i = 0; i < Tabs.Length; i++) Button(b, tabRects[i], Tabs[i], tab == i);
        string[] lines = InfoLines(); infoLine = Math.Clamp(infoLine, 0, Math.Max(0, lines.Length - InfoLineCount));
        for (int i = 0; i < InfoLineCount && infoLine + i < lines.Length; i++)
            Label(b, lines[infoLine + i], infoRect.X, infoRect.Y + i * TextLineHeight, Ink);
        if (!reading) DrawSourceStrip(b);
        if (reading) { base.draw(b); drawMouse(b); return; }
        DrawTransferControls(b);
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
        string status = DisplayStatus;
        Label(b, Fit(status, statusRect.Width, .75f), statusRect.X, statusRect.Y, Muted, .75f);
        DrawCategories(b);
        base.draw(b);
        int mx = Game1.getMouseX(true), my = Game1.getMouseY(true);
        if (categoryOpen) { drawMouse(b); return; }
        if (statusRect.Contains(mx, my)) DrawTooltip(b, status);
        else if (!reading && listRect.Contains(mx, my))
        {
            int col = (mx - listRect.X) / 64, row = (my - listRect.Y) / 64, index = page * PageSize + row * columns + col;
            if (row < rows && col < columns && index < filtered.Count) DrawTooltip(b, filtered[index].Name + "\n箱内数量：" + (catalogMode ? StockCount(filtered[index]) : filtered[index].Count) + "\n品质：" + QualityName(filtered[index].Quality));
        }
        drawMouse(b);
    }
    private void DrawCompact(SpriteBatch b)
    {
        CompactMenuLayout layout = compactLayout ?? throw new InvalidOperationException("Compact layout was not initialized.");
        if (layout.IsDetail) DrawCompactDetail(b, layout);
        else DrawCompactList(b);
    }
    private void DrawCompactList(SpriteBatch b)
    {
        int x = xPositionOnScreen + CompactMenuLayout.Padding, y = yPositionOnScreen;
        Label(b, "星谷万物簿", x, y + 14);
        Button(b, optionsButton, "设置/帮助");
        Button(b, calendarButton, "日历");
        DrawMiniButton(b, modeButton, "跨箱", !catalogMode && !boxesMode);
        DrawMiniButton(b, boxesButton, "逐箱", boxesMode);
        DrawMiniButton(b, stockButton, "百科", catalogMode);
        DrawMiniButton(b, qualityButton, catalogMode ? (onlyStock ? "仅箱内" : "全部") : qualityFilter < 0 ? "全部品质" : QualityName(qualityFilter), catalogMode && onlyStock);
        DrawMiniButton(b, refreshButton, "刷新"); search.Draw(b);
        if (search.Text.Length == 0 && !search.Selected)
            Label(b, Fit("搜索名称 / ID", search.Width - TextPadding * 2, .75f), search.X + TextPadding, search.Y + 9, Muted, .75f);
        string compactHeading = catalogMode ? "物品百科 · 数字为箱内总量"
            : boxesMode ? (ActiveBoxRow() is BoxRow activeBoxRow ? $"{BoxTabTitle(activeBoxRow)} · 仅本箱" : "逐个箱子 · 还没有打开箱子")
            : $"跨箱汇总 · {session.ChestCount} 个受支持箱子";
        Label(b, Fit(compactHeading, Math.Max(1, statusRect.Right - categoryButton.Right - 10), .75f),
            categoryButton.Right + 10, categoryButton.Y + 7, Muted, .75f);
        for (int i = 0; i < PageSize; i++)
        {
            int index = page * PageSize + i;
            Rectangle cell = new(listRect.X + i % columns * 64, listRect.Y + i / columns * 64, 60, 60);
            LedgerItem? row = index < filtered.Count ? filtered[index] : null;
            Icon(b, row?.Icon, cell, row is not null && selected?.Key == row.Key,
                row is null ? null : (catalogMode ? StockCount(row) : row.Count).ToString());
        }
        if (filtered.Count == 0 && !(boxesMode && openBoxes.Count == 0))
            Label(b, Fit(EmptyListMessage(), listRect.Width - 24, .8f), listRect.X + 12, listRect.Y + 20, Muted, .8f);
        Button(b, prevButton, "<", enabled: page > 0); Button(b, nextButton, ">", enabled: page < Pages - 1);
        Label(b, Fit($"{page + 1}/{Pages} 页 · {filtered.Count} 项", nextButton.X - prevButton.Right - 8, .7f),
            prevButton.Right + 4, prevButton.Y + 8, Muted, .7f);
        Label(b, Fit($"本人背包 {BackpackCapacity} 格 · {packPage + 1}/{PackPages} 页（点击查看，滚轮翻页）", statusRect.Width, .8f),
            x, packRect.Y - 26, Muted, .8f);
        for (int i = 0; i < packSlotsPerPage; i++)
        {
            int slot = packPage * packSlotsPerPage + i;
            if (slot >= BackpackCapacity) break;
            Item? item = slot < Game1.player.Items.Count ? Game1.player.Items[slot] : null;
            Rectangle cell = new(packRect.X + i % packColumns * 56, packRect.Y + i / packColumns * 56, 52, 52);
            Icon(b, item, cell, selectedPackSlot == slot, item is not null && item.Stack > 1 ? item.Stack.ToString() : null);
        }
        Button(b, packPrev, "上一页", enabled: packPage > 0); Button(b, packNext, "下一页", enabled: packPage < PackPages - 1);
        DrawBoxEmpty(b);
        string status = DisplayStatus;
        Label(b, Fit(status, statusRect.Width, .75f), statusRect.X, statusRect.Y, Muted, .75f);
        DrawCategories(b);
        base.draw(b);
        int mx = Game1.getMouseX(true), my = Game1.getMouseY(true);
        if (categoryOpen) { drawMouse(b); return; }
        if (statusRect.Contains(mx, my)) DrawTooltip(b, status);
        else if (listRect.Contains(mx, my))
        {
            int col = (mx - listRect.X) / 64, row = (my - listRect.Y) / 64, index = page * PageSize + row * columns + col;
            if (row < rows && col < columns && index < filtered.Count) DrawTooltip(b, filtered[index].Name + "\n箱内数量：" + (catalogMode ? StockCount(filtered[index]) : filtered[index].Count) + "\n品质：" + QualityName(filtered[index].Quality));
        }
        drawMouse(b);
    }
    private void DrawCompactDetail(SpriteBatch b, CompactMenuLayout layout)
    {
        int x = xPositionOnScreen + CompactMenuLayout.Padding, y = yPositionOnScreen;
        Label(b, "星谷万物簿", x, y + 14);
        Button(b, optionsButton, "设置/帮助");
        Button(b, calendarButton, "日历");
        Button(b, backButton, "返回列表");
        Button(b, readButton, reading ? "收起" : "展开阅读", reading);
        int iconSize = layout.DetailIconSize;
        if (selected is not null)
        {
            Icon(b, selected.Icon, new Rectangle(detailRect.X, detailRect.Y, iconSize, iconSize), false);
            int textX = detailRect.X + iconSize + 8, textWidth = Math.Max(1, detailRect.Right - textX - 4);
            Label(b, Fit(selected.Name, textWidth), textX, detailRect.Y + 1);
            Label(b, Fit(SelectionSummary(), textWidth, .75f), textX, detailRect.Y + 21, Muted, .75f);
        }
        for (int i = 0; i < Tabs.Length; i++) Button(b, tabRects[i], Tabs[i], tab == i);
        string[] lines = InfoLines(); infoLine = Math.Clamp(infoLine, 0, Math.Max(0, lines.Length - InfoLineCount));
        for (int i = 0; i < InfoLineCount && infoLine + i < lines.Length; i++)
            Label(b, lines[infoLine + i], infoRect.X, infoRect.Y + i * TextLineHeight, Ink);
        if (!reading) DrawSourceStrip(b);
        if (!reading) DrawTransferControls(b);
        string status = DisplayStatus;
        Label(b, Fit(status, statusRect.Width, .75f), statusRect.X, statusRect.Y, Muted, .75f);
        base.draw(b);
        int mx = Game1.getMouseX(true), my = Game1.getMouseY(true);
        if (statusRect.Contains(mx, my)) DrawTooltip(b, status);
        drawMouse(b);
    }
}
