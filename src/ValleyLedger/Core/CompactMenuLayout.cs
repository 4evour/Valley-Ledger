namespace ValleyLedger.Core;

/// <summary>Pure integer geometry for the native menu's small-window layout.</summary>
internal readonly record struct LayoutRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
    public bool Intersects(LayoutRect other) => Width > 0 && Height > 0 && other.Width > 0 && other.Height > 0
        && X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
}

/// <summary>
/// Geometry-only compact layout for windows that cannot fit the full two-column layout.
/// It uses two mutually exclusive main views: a full-width item list (with the backpack
/// strip) and a full-width detail/transfer view. The standard layout still handles wide,
/// tall windows; this geometry never decides whether input is allowed.
/// </summary>
internal sealed class CompactMenuLayout
{
    // The full layout's non-reading article area is (menuHeight - 610) pixels tall.
    // 680 leaves enough room for at least one line instead of treating 1100x600 as healthy.
    public const int StandardMinimumWidth = 1100;
    public const int StandardMinimumHeight = 680;
    public const int MinimumViewportWidth = 800;
    public const int MinimumViewportHeight = 480;
    public const int Padding = 16;
    public const int MinimumWidth = MinimumViewportWidth - 48;
    public const int MinimumHeight = MinimumViewportHeight - 48;
    public const int MenuMargin = 48;
    public const int MinMenuWidth = 320, MinMenuHeight = 240, MaxMenuWidth = 1320, MaxMenuHeight = 920;

    public bool Usable { get; private init; }
    public bool IsDetail { get; private init; }

    public LayoutRect OptionsButton { get; private init; }
    public LayoutRect ModeButton { get; private init; }
    public LayoutRect BoxesButton { get; private init; }
    public LayoutRect StockButton { get; private init; }
    public LayoutRect QualityButton { get; private init; }
    public LayoutRect RefreshButton { get; private init; }
    public LayoutRect SearchBox { get; private init; }
    public LayoutRect BackButton { get; private init; }

    public LayoutRect ListRect { get; private init; }
    public LayoutRect DetailRect { get; private init; }
    public LayoutRect InfoRect { get; private init; }
    public LayoutRect PackRect { get; private init; }
    public LayoutRect StatusRect { get; private init; }

    public LayoutRect PrevButton { get; private init; }
    public LayoutRect NextButton { get; private init; }
    public LayoutRect ReadButton { get; private init; }
    public LayoutRect QuantityBox { get; private init; }
    public LayoutRect AmountOne { get; private init; }
    public LayoutRect AmountAll { get; private init; }
    public LayoutRect QualityPick { get; private init; }
    public LayoutRect WithdrawButton { get; private init; }
    public LayoutRect DepositButton { get; private init; }
    public LayoutRect GenerateButton { get; private init; }
    public LayoutRect PackPrev { get; private init; }
    public LayoutRect PackNext { get; private init; }

    public LayoutRect CategoryButton { get; private init; }
    public LayoutRect CategoryPanel { get; private init; }
    public LayoutRect CategoryPrev { get; private init; }
    public LayoutRect CategoryNext { get; private init; }

    public LayoutRect[] TabRects { get; private init; } = Array.Empty<LayoutRect>();
    public LayoutRect[] CategoryChoices { get; private init; } = Array.Empty<LayoutRect>();

    public int ListColumns { get; private init; }
    public int ListRows { get; private init; }
    public int PackColumns { get; private init; }
    public int PackSlotsPerPage { get; private init; }
    public int DetailIconSize { get; private init; }

    public static bool IsCompact(int menuWidth, int menuHeight)
        => menuWidth < StandardMinimumWidth || menuHeight < StandardMinimumHeight;

    public static int MenuWidthForViewport(int viewportWidth)
        => Math.Min(MaxMenuWidth, Math.Max(MinMenuWidth, viewportWidth - MenuMargin));

    public static int MenuHeightForViewport(int viewportHeight)
        => Math.Min(MaxMenuHeight, Math.Max(MinMenuHeight, viewportHeight - MenuMargin));

    public static CompactMenuLayout Create(int x, int y, int width, int height, bool detailPage, bool reading)
    {
        if (!IsCompact(width, height) || width < MinimumWidth || height < MinimumHeight)
            return new CompactMenuLayout();

        int innerX = x + Padding;
        int innerWidth = width - Padding * 2;
        int innerRight = innerX + innerWidth;
        int contentTop = y + 108;
        int statusTop = y + height - 32;

        // Leave the same upper-right area free for IClickableMenu's close button.
        var options = new LayoutRect(x + width - Padding - 62 - 152, y + 12, 152, 40);
        var status = new LayoutRect(innerX, statusTop, innerWidth, 26);

        if (!detailPage)
        {
            int toolbarY = y + 58;
            var mode = new LayoutRect(innerX, toolbarY, 96, 40);
            var boxes = new LayoutRect(mode.Right + 6, toolbarY, 96, 40);
            var stock = new LayoutRect(boxes.Right + 6, toolbarY, 96, 40);
            var quality = new LayoutRect(stock.Right + 6, toolbarY, 116, 40);
            var refresh = new LayoutRect(quality.Right + 6, toolbarY, 64, 40);
            var searchBox = new LayoutRect(refresh.Right + 6, toolbarY, Math.Max(1, innerRight - (refresh.Right + 6)), 40);

            int packColumns = Math.Clamp((innerWidth - 236) / 56, 1, 16);
            var pack = new LayoutRect(innerX, statusTop - 8 - 56, packColumns * 56, 56);
            var packPrev = new LayoutRect(pack.Right + 16, pack.Y, 104, 40);
            var packNext = new LayoutRect(packPrev.Right + 12, pack.Y, 104, 40);
            int contentBottom = pack.Y - 32;

            var categoryButton = new LayoutRect(innerX, contentTop, Math.Min(300, innerWidth), 36);
            int listColumns = Math.Clamp(innerWidth / 64, 1, 20);
            int listWidth = listColumns * 64;
            int listTop = categoryButton.Bottom + 8;
            int pagerY = contentBottom - 36;
            int listRows = Math.Max(1, (pagerY - 4 - listTop) / 64);
            var list = new LayoutRect(innerX, listTop, listWidth, listRows * 64);
            var prev = new LayoutRect(list.X, pagerY, 48, 36);
            var next = new LayoutRect(list.Right - 48, pagerY, 48, 36);

            var categoryPanel = CalculateCategoryPanel(x, y, width, height, categoryButton);
            return new CompactMenuLayout
            {
                Usable = true,
                OptionsButton = options,
                ModeButton = mode,
                BoxesButton = boxes,
                StockButton = stock,
                QualityButton = quality,
                RefreshButton = refresh,
                SearchBox = searchBox,
                ListRect = list,
                PackRect = pack,
                StatusRect = status,
                PrevButton = prev,
                NextButton = next,
                PackPrev = packPrev,
                PackNext = packNext,
                CategoryButton = categoryButton,
                CategoryPanel = categoryPanel.Rect,
                CategoryPrev = categoryPanel.Prev,
                CategoryNext = categoryPanel.Next,
                CategoryChoices = categoryPanel.Choices,
                ListColumns = listColumns,
                ListRows = listRows,
                PackColumns = packColumns,
                PackSlotsPerPage = packColumns,
                DetailIconSize = 36
            };
        }

        var detail = new LayoutRect(innerX, contentTop, innerWidth, y + height - 40 - contentTop);
        var back = new LayoutRect(innerX, y + 58, 120, 40);
        var read = new LayoutRect(innerRight - 112, y + 58, 112, 40);

        // The full-width detail view has room for all eight tabs on one row at the minimum width.
        int tabCellWidth = innerWidth / 8;
        int tabTop = detail.Y + 44;
        var tabs = Enumerable.Range(0, 8).Select(index =>
        {
            return new LayoutRect(detail.X + index * tabCellWidth, tabTop, tabCellWidth - 4, 30);
        }).ToArray();
        int tabBottom = tabTop + 30;
        int infoTop = tabBottom + 2;

        if (reading)
        {
            return new CompactMenuLayout
            {
                Usable = true,
                IsDetail = true,
                OptionsButton = options,
                BackButton = back,
                ReadButton = read,
                DetailRect = detail,
                InfoRect = new LayoutRect(detail.X + 12, infoTop, detail.Width - 24, Math.Max(0, detail.Bottom - 10 - infoTop)),
                StatusRect = status,
                TabRects = tabs,
                DetailIconSize = 36
            };
        }

        // Keep text boxes and buttons tall enough for the game's readable font scale;
        // the previous 36-pixel rows clipped numeric and Chinese labels in compact mode.
        const int quantityHeight = 44, actionGap = 6, actionHeight = 44;
        int controlsTop = detail.Bottom - quantityHeight - actionGap - actionHeight;
        var quantity = new LayoutRect(detail.X + 46, controlsTop, 86, quantityHeight);
        var amountOne = new LayoutRect(quantity.Right + 8, controlsTop, 52, quantityHeight);
        var amountAll = new LayoutRect(amountOne.Right + 8, controlsTop, 80, quantityHeight);
        var qualityPick = new LayoutRect(amountAll.Right + 8, controlsTop, 104, quantityHeight);
        int actionY = controlsTop + quantityHeight + actionGap;
        int actionWidth = (detail.Width - 8) / 2;
        var withdraw = new LayoutRect(detail.X, actionY, actionWidth, actionHeight);
        var deposit = new LayoutRect(withdraw.Right + 8, actionY, actionWidth, actionHeight);
        var generate = new LayoutRect(deposit.X, actionY, actionWidth, actionHeight);

        return new CompactMenuLayout
        {
            Usable = true,
            IsDetail = true,
            OptionsButton = options,
            BackButton = back,
            ReadButton = read,
            DetailRect = detail,
            InfoRect = new LayoutRect(detail.X + 12, infoTop, detail.Width - 24, Math.Max(0, controlsTop - 4 - infoTop)),
            StatusRect = status,
            QuantityBox = quantity,
            AmountOne = amountOne,
            AmountAll = amountAll,
            QualityPick = qualityPick,
            WithdrawButton = withdraw,
            DepositButton = deposit,
            GenerateButton = generate,
            TabRects = tabs,
            DetailIconSize = 36
        };
    }

    private static (LayoutRect Rect, LayoutRect Prev, LayoutRect Next, LayoutRect[] Choices) CalculateCategoryPanel(
        int x, int y, int width, int height, LayoutRect categoryButton)
    {
        int panelWidth = Math.Min(840, width - 32);
        int panelHeight = Math.Min(358, height - 16);
        int panelX = x + (width - panelWidth) / 2;
        int panelY = Math.Clamp(categoryButton.Bottom + 8, y + 8, y + height - panelHeight - 8);
        var panel = new LayoutRect(panelX, panelY, panelWidth, panelHeight);
        int cellWidth = (panelWidth - 36) / 3;
        var choices = Enumerable.Range(0, 15).Select(index =>
            new LayoutRect(panelX + 20 + index % 3 * cellWidth, panelY + 20 + index / 3 * 54, cellWidth - 12, 48)).ToArray();
        return (panel, new LayoutRect(panelX + 20, panelY + panelHeight - 62, 112, 48),
            new LayoutRect(panelX + panelWidth - 132, panelY + panelHeight - 62, 112, 48), choices);
    }
}

/// <summary>Integer geometry for the per-box "no box opened" panel and its open button.</summary>
internal readonly record struct BoxEmptyLayout(
    LayoutRect Panel,
    LayoutRect Button,
    bool Horizontal,
    int TitleX,
    int TitleY,
    int TitleMaxWidth,
    int SubtitleX,
    int SubtitleY,
    int SubtitleMaxWidth);

/// <summary>
/// Shared by the menu and the core layout checks. Full layout needs a panel at least 150px high
/// and 300px wide; otherwise the title and the open button share one row and the button shrinks
/// before the title is reduced to an ellipsis. Button and text placement are always derived from
/// the same panel rectangle so no height between 64px and 166px can push the button outside it.
/// </summary>
internal static class BoxEmptyGeometry
{
    public const int PanelInsetX = 8, PanelInsetY = 12, PanelVerticalReserve = 24;
    public const int MinimumPanelHeight = 64, MaximumPanelHeight = 166;
    public const int FullMinimumPanelHeight = 150, FullMinimumPanelWidth = 300;
    public const int FullTitleTop = 16, FullSubtitleTop = 50, FullButtonTop = 96;
    public const int FullButtonWidth = 168, FullButtonHeight = 44;
    public const int CompactButtonWidth = 140, CompactButtonHeight = 38, MinimumCompactButtonWidth = 96;
    public const int ButtonRightInset = 12, TextInset = 12, TitleGap = 8, MinimumTitleWidth = 130;

    public static BoxEmptyLayout Compute(LayoutRect listRect, bool compactWindow)
    {
        int panelWidth = Math.Max(1, listRect.Width - PanelInsetX * 2);
        int panelHeight = Math.Min(MaximumPanelHeight, Math.Max(MinimumPanelHeight, listRect.Height - PanelVerticalReserve));
        // The minimum compact list is only one 64px row tall. Never let the 64px panel minimum
        // push the panel past the list rectangle; normal heights keep the original 12px inset.
        if (panelHeight > listRect.Height) panelHeight = Math.Max(1, listRect.Height);
        int panelY = listRect.Y + Math.Min(PanelInsetY, Math.Max(0, listRect.Height - panelHeight));
        var panel = new LayoutRect(listRect.X + PanelInsetX, panelY, panelWidth, panelHeight);
        bool horizontal = panelHeight < FullMinimumPanelHeight || panelWidth < FullMinimumPanelWidth;
        int buttonWidth = compactWindow ? CompactButtonWidth : FullButtonWidth;
        int buttonHeight = compactWindow ? CompactButtonHeight : FullButtonHeight;
        if (!horizontal)
        {
            int buttonY = Math.Min(panel.Y + FullButtonTop, Math.Max(panel.Y, panel.Bottom - buttonHeight));
            var button = new LayoutRect(panel.X + (panel.Width - buttonWidth) / 2, buttonY, buttonWidth, buttonHeight);
            return new BoxEmptyLayout(panel, button, false,
                panel.X + TextInset, panel.Y + FullTitleTop, Math.Max(1, panel.Width - TextInset * 2),
                panel.X + TextInset, panel.Y + FullSubtitleTop, Math.Max(1, panel.Width - TextInset * 2));
        }

        int maxButtonWidth = panelWidth - (TextInset + TitleGap + ButtonRightInset + MinimumTitleWidth);
        int resolvedWidth = Math.Min(buttonWidth, Math.Max(MinimumCompactButtonWidth, maxButtonWidth));
        resolvedWidth = Math.Max(1, Math.Min(resolvedWidth, Math.Max(1, panelWidth - ButtonRightInset * 2)));
        int horizontalButtonY = Math.Clamp(panel.Y + (panel.Height - buttonHeight) / 2,
            panel.Y, Math.Max(panel.Y, panel.Bottom - buttonHeight));
        var horizontalButton = new LayoutRect(panel.Right - ButtonRightInset - resolvedWidth, horizontalButtonY,
            resolvedWidth, buttonHeight);
        int titleX = panel.X + TextInset;
        int titleMaxWidth = Math.Max(1, horizontalButton.X - titleX - TitleGap);
        return new BoxEmptyLayout(panel, horizontalButton, true, titleX, panel.Y, titleMaxWidth, 0, 0, 0);
    }
}
