using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using ValleyLedger.Catalog;

namespace ValleyLedger.UI;

internal sealed partial class LedgerMenu
{
    private const int CategoryPageSize = 15;
    private Rectangle categoryButton, categoryPanel, categoryPrev, categoryNext;
    private Rectangle[] categoryChoices = Array.Empty<Rectangle>();
    private int categoryIndex, categoryPage;
    private bool categoryOpen;
    private int CategoryPages => (ItemCategories.Names.Length + CategoryPageSize - 1) / CategoryPageSize;
    private void LayoutCategories()
    {
        categoryButton = new(listRect.X, yPositionOnScreen + 138, listRect.Width, 48);
        categoryPanel = new(listRect.X, categoryButton.Bottom + 10, Math.Min(840, width - 64), 358);
        int cellWidth = (categoryPanel.Width - 36) / 3;
        categoryChoices = Enumerable.Range(0, CategoryPageSize).Select(i =>
            new Rectangle(categoryPanel.X + 20 + i % 3 * cellWidth, categoryPanel.Y + 20 + i / 3 * 54, cellWidth - 12, 48)).ToArray();
        categoryPrev = new(categoryPanel.X + 20, categoryPanel.Bottom - 62, 112, 48);
        categoryNext = new(categoryPanel.Right - 132, categoryPanel.Bottom - 62, 112, 48);
    }
    private bool HandleCategoryClick(int x, int y)
    {
        if (reading || boxesMode) return false;
        if (!categoryOpen)
        {
            if (!categoryButton.Contains(x, y)) return false;
            categoryOpen = true; categoryPage = Math.Clamp(categoryIndex / CategoryPageSize, 0, CategoryPages - 1); search.Selected = false; quantity.Selected = false; return true;
        }
        if (categoryPrev.Contains(x, y)) { categoryPage = Math.Max(0, categoryPage - 1); return true; }
        if (categoryNext.Contains(x, y)) { categoryPage = Math.Min(CategoryPages - 1, categoryPage + 1); return true; }
        for (int i = 0; i < categoryChoices.Length; i++)
        {
            int index = categoryPage * CategoryPageSize + i;
            if (index < ItemCategories.Names.Length && categoryChoices[i].Contains(x, y))
            { categoryIndex = index; page = 0; selected = null; selectedPackSlot = -1; selectedBackpackItem = null; categoryOpen = false; Refilter(); return true; }
        }
        // The open panel is modal: a click outside its controls closes it without activating the control underneath.
        categoryOpen = false; return true;
    }
    private void DrawCategories(SpriteBatch b)
    {
        if (boxesMode) { DrawBoxTabs(b); return; }
        Button(b, categoryButton, "分类：" + ItemCategories.Names[categoryIndex], categoryIndex > 0);
        if (!categoryOpen) return;
        drawTextureBox(b, categoryPanel.X, categoryPanel.Y, categoryPanel.Width, categoryPanel.Height, Color.White);
        var source = catalogMode ? session.Catalog.Items : session.Stock;
        for (int i = 0; i < categoryChoices.Length; i++)
        {
            int index = categoryPage * CategoryPageSize + i;
            if (index >= ItemCategories.Names.Length) break;
            int count = index == 0 ? source.Count : source.Count(row => row.Category == ItemCategories.Names[index]);
            Button(b, categoryChoices[i], ItemCategories.Names[index] + " · " + count, index == categoryIndex);
        }
        Button(b, categoryPrev, "上一页", enabled: categoryPage > 0);
        Button(b, categoryNext, "下一页", enabled: categoryPage + 1 < CategoryPages);
        Label(b, $"{categoryPage + 1} / {CategoryPages}", categoryPanel.X + categoryPanel.Width / 2 - 30, categoryPrev.Y + 12);
    }
    private long StockCount(LedgerItem item) => session.Stock.Where(row => row.ItemId == item.ItemId).Sum(row => (long)row.Count);
    private string SelectionSummary() => selected is null ? "" : selectedPackSlot >= 0
        ? $"背包 · {QualityName(selected.Quality)} · {selected.Count} 件"
        : catalogMode ? $"{selected.Category} · 箱内 {StockCount(selected)} 件"
        : boxesMode ? $"当前箱 · {QualityName(selected.Quality)} · {selected.Count} 件"
        : $"跨箱汇总 · {QualityName(selected.Quality)} · {selected.Count} 件";
    private void ShowSelectedStock()
    {
        if (selected is null || StockCount(selected) == 0) { notice = "箱子里暂无此物品。"; return; }
        string id = selected.ItemId;
        catalogMode = false; boxesMode = false; qualityFilter = -1; categoryIndex = 0; search.Text = ""; page = 0;
        selected = null; selectedPackSlot = -1; selectedBackpackItem = null; Refilter();
        int index = filtered.FindIndex(row => row.ItemId == id);
        if (index >= 0) { page = index / PageSize; Select(filtered[index]); }
        notice = "已选中箱内物品，输入数量后取出。";
    }
    private void DrawTransferControls(SpriteBatch b)
    {
        int y = quantity.Y - 34;
        string hint = selected is null
            ? (boxesMode ? "选择当前箱内物品取出，或点击背包物品存入此箱。" : "选择左侧物品取出，或点击背包物品存入。")
            : catalogMode ? "百科目录 · 查看箱内实物后取出"
            : boxesMode
                ? selectedPackSlot >= 0 ? "已选背包物品 → 只存入当前箱子；放不下的留在背包。" : "已选当前箱物品 → 只从当前箱取出，不向其他箱凑数。"
            : selectedPackSlot >= 0 ? "已选背包物品 → 跨箱自动存入，可能分散到多个箱子。" : "已选汇总物品 → 跨箱自动取出，可能涉及多个箱子。";
        if (!compact) Label(b, Fit(hint, detailRect.Width, .75f), detailRect.X + 4, y, Muted, .75f);
        Label(b, "数量", detailRect.X + 4, compact ? quantity.Y + 7 : quantity.Y + 12, Ink, compact ? .8f : .85f);
        quantity.Draw(b); Button(b, amountOne, "1"); Button(b, amountAll, "全部", enabled: selected is not null && !catalogMode);
        Button(b, withdrawButton, catalogMode ? "查看箱内物品" : boxesMode ? "取出到背包" : "跨箱取出",
            active: !catalogMode && selectedPackSlot < 0 && selected is not null,
            enabled: catalogMode ? selected is not null && StockCount(selected) > 0
                : session.CanTransfer && selectedPackSlot < 0 && selected is not null && (!boxesMode || ActiveBoxRow() is not null));
        if (!catalogMode)
            Button(b, depositButton, boxesMode ? "存入此箱" : "跨箱存入", active: selectedPackSlot >= 0,
                enabled: session.CanTransfer && selectedBackpackItem is not null && (!boxesMode || ActiveBoxRow() is not null));
        else if (session.CreativeEnabled)
        {
            Button(b, qualityPick, QualityName(Qualities[qualityIndex]));
            Button(b, generateButton, "生成到背包", true, !session.TransferBusy && selected is not null);
        }
    }
    private static void DrawTooltip(SpriteBatch b, string text)
    {
        string[] lines = WrapText(text, 560);
        int w = Math.Min(600, (int)Math.Ceiling(lines.Max(line => Game1.smallFont.MeasureString(line).X) * TextScale) + 40);
        int h = lines.Length * TextLineHeight + 40;
        int x = Math.Clamp(Game1.getMouseX(true) + 24, 16, Math.Max(16, Game1.uiViewport.Width - w - 16));
        int y = Math.Clamp(Game1.getMouseY(true) + 24, 16, Math.Max(16, Game1.uiViewport.Height - h - 16));
        drawTextureBox(b, x, y, w, h, Color.White);
        for (int i = 0; i < lines.Length; i++) Label(b, lines[i], x + 20, y + 20 + i * TextLineHeight);
    }
    private sealed class LedgerTextBox : TextBox
    {
        public LedgerTextBox(Texture2D texture) : base(texture, null, Game1.smallFont, Game1.textColor) { }
        public override void Draw(SpriteBatch b, bool drawShadow = true)
        {
            drawTextureBox(b, X, Y, Width, Height, Selected ? new Color(255, 239, 201) : Color.White);
            string visible = Text;
            while (visible.Length > 0 && Game1.smallFont.MeasureString(visible).X * TextScale > Width - 40)
                visible = visible[System.Globalization.StringInfo.GetNextTextElement(visible).Length..];
            int textY = Y + (Height - (int)(Game1.smallFont.MeasureString("测").Y * TextScale)) / 2;
            Label(b, visible, X + TextPadding, textY);
            if (Selected && Game1.currentGameTime.TotalGameTime.TotalMilliseconds % 1000 >= 500)
                b.Draw(Game1.staminaRect, new Rectangle(X + TextPadding + (int)(Game1.smallFont.MeasureString(visible).X * TextScale) + 2,
                    Y + 12, 2, Height - 24), Ink);
        }
    }
}
