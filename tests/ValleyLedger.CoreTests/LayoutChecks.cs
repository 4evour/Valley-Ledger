using System.Text.RegularExpressions;
using ValleyLedger.Core;

internal static class LayoutChecks
{
    private static (int Width, int Height) MenuForViewport(int viewportWidth, int viewportHeight)
        => (CompactMenuLayout.MenuWidthForViewport(viewportWidth), CompactMenuLayout.MenuHeightForViewport(viewportHeight));

    private static readonly int[] CompactWidths = { CompactMenuLayout.MinimumWidth, CompactMenuLayout.MinimumWidth + 1, 768, 800, 805, 900, 976, 1072, 1099, 1100, 1200, 1320 };
    private static readonly int[] CompactHeights = { CompactMenuLayout.MinimumHeight, CompactMenuLayout.MinimumHeight + 1, 448, 480, 540, 552, 600, 672, 679, 720 };

    private static IEnumerable<(int Width, int Height)> CompactMenuSizes()
    {
        foreach (int width in CompactWidths)
            foreach (int height in CompactHeights)
                if (CompactMenuLayout.IsCompact(width, height) && width >= CompactMenuLayout.MinimumWidth && height >= CompactMenuLayout.MinimumHeight)
                    yield return (width, height);
    }

    private static void RequireInside(LayoutRect rect, int x, int y, int width, int height, Action<bool, string> check, string name)
    {
        check(rect.Width > 0 && rect.Height > 0, $"{name} is empty");
        check(rect.X >= x && rect.Y >= y && rect.Right <= x + width && rect.Bottom <= y + height, $"{name} is outside the menu");
    }

    private static void RequireEmpty(LayoutRect rect, Action<bool, string> check, string name)
        => check(rect.Width == 0 && rect.Height == 0, $"{name} should not be hit outside its compact view");

    private static void RequireSeparate(IEnumerable<(string Name, LayoutRect Rect)> rects, Action<bool, string> check, string context)
    {
        var items = rects.ToArray();
        for (int i = 0; i < items.Length; i++)
            for (int j = i + 1; j < items.Length; j++)
                check(!items[i].Rect.Intersects(items[j].Rect), $"{context}: {items[i].Name} overlaps {items[j].Name}");
    }

    private static string? FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            if (File.Exists(Path.Combine(directory, "src", "ValleyLedger", "UI", "LedgerMenu.cs"))) return directory;
            directory = Directory.GetParent(directory)?.FullName;
        }
        return null;
    }

    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("compact threshold protects short standard layouts and keeps minimum sizes usable", () =>
        {
            check(CompactMenuLayout.IsCompact(1099, 680), "1099x680 should be compact");
            check(CompactMenuLayout.IsCompact(1100, 679), "1100x679 should be compact because the standard article area is too short");
            check(CompactMenuLayout.IsCompact(1100, 600), "1100x600 previously had zero article height and must be compact");
            check(!CompactMenuLayout.IsCompact(1100, 680), "1100x680 should keep the full layout");
            check(!CompactMenuLayout.Create(0, 0, 1100, 680, false, false).Usable, "a non-compact size should not use the compact layout");
            check(!CompactMenuLayout.Create(0, 0, CompactMenuLayout.MinimumWidth - 1, CompactMenuLayout.MinimumHeight, false, false).Usable, "width below the minimum should not be usable");
            check(!CompactMenuLayout.Create(0, 0, CompactMenuLayout.MinimumWidth, CompactMenuLayout.MinimumHeight - 1, false, false).Usable, "height below the minimum should not be usable");
            check(CompactMenuLayout.MinimumViewportWidth == 800 && CompactMenuLayout.MinimumViewportHeight == 480, "documented minimum logical viewport changed");
            foreach (bool detail in new[] { false, true })
                foreach (bool reading in new[] { false, true })
                {
                    if (!detail && reading) continue;
                    var minimum = CompactMenuLayout.Create(0, 0, CompactMenuLayout.MinimumWidth, CompactMenuLayout.MinimumHeight, detail, reading);
                    check(minimum.Usable, $"minimum list/detail geometry should be usable (detail={detail}, reading={reading})");
                    check(minimum.IsDetail == detail, "compact geometry lost its active view");
                }
            check(CompactMenuLayout.Create(0, 0, CompactMenuLayout.MinimumWidth, CompactMenuLayout.MinimumHeight, false, true).ListRect
                == CompactMenuLayout.Create(0, 0, CompactMenuLayout.MinimumWidth, CompactMenuLayout.MinimumHeight, false, false).ListRect,
                "a stale reading flag must not change the compact list geometry");
        });

        test("previously blocked logical viewports now produce usable compact geometry", () =>
        {
            foreach (var viewport in new[] { (800, 480), (853, 480), (960, 540), (1024, 768), (1120, 720), (1147, 864), (1920, 647), (1280, 720), (1148, 648) })
            {
                var menu = MenuForViewport(viewport.Item1, viewport.Item2);
                check(CompactMenuLayout.IsCompact(menu.Width, menu.Height), $"viewport {viewport.Item1}x{viewport.Item2} should use compact geometry");
                check(CompactMenuLayout.Create(0, 0, menu.Width, menu.Height, false, false).Usable, $"viewport {viewport.Item1}x{viewport.Item2} list view is unusable");
                check(CompactMenuLayout.Create(0, 0, menu.Width, menu.Height, true, false).Usable, $"viewport {viewport.Item1}x{viewport.Item2} detail view is unusable");
                check(CompactMenuLayout.Create(0, 0, menu.Width, menu.Height, true, true).Usable, $"viewport {viewport.Item1}x{viewport.Item2} reading view is unusable");
            }
            check(!CompactMenuLayout.Create(0, 0, MenuForViewport(799, 480).Width, MenuForViewport(799, 480).Height, false, false).Usable, "logical width below 800 should show the size guidance");
            check(!CompactMenuLayout.Create(0, 0, MenuForViewport(800, 479).Width, MenuForViewport(800, 479).Height, false, false).Usable, "logical height below 480 should show the size guidance");
            var healthy = MenuForViewport(1366, 768);
            check(!CompactMenuLayout.IsCompact(healthy.Width, healthy.Height), "1366x768 should stay on the established full layout");
        });

        test("compact list view stays inside the menu and keeps active controls separate", () =>
        {
            var sizes = CompactMenuSizes().ToArray();
            check(sizes.Length >= 20, "compact size matrix unexpectedly collapsed");
            foreach (var size in sizes)
            {
                int width = size.Width, height = size.Height;
                const int x = 7, y = 11;
                string label = $"{width}x{height}";
                CompactMenuLayout layout = CompactMenuLayout.Create(x, y, width, height, false, false);
                check(layout.Usable && !layout.IsDetail, $"{label}: usable list layout expected");
                if (!layout.Usable) continue;

                var header = new List<(string Name, LayoutRect Rect)>
                {
                    ("options", layout.OptionsButton), ("mode", layout.ModeButton), ("boxes", layout.BoxesButton), ("stock", layout.StockButton),
                    ("quality", layout.QualityButton), ("refresh", layout.RefreshButton), ("search", layout.SearchBox)
                };
                foreach (var item in header) RequireInside(item.Rect, x, y, width, height, check, $"{label} {item.Name}");
                RequireSeparate(header, check, label);
                check(layout.SearchBox.Width >= 180, $"{label}: search field should stay readable (width={layout.SearchBox.Width})");

                var controls = new List<(string Name, LayoutRect Rect)>
                {
                    ("category", layout.CategoryButton), ("list", layout.ListRect), ("prev", layout.PrevButton), ("next", layout.NextButton),
                    ("pack", layout.PackRect), ("packPrev", layout.PackPrev), ("packNext", layout.PackNext), ("status", layout.StatusRect)
                };
                foreach (var item in controls) RequireInside(item.Rect, x, y, width, height, check, $"{label} {item.Name}");
                RequireSeparate(controls, check, label);
                check(layout.PrevButton.Y >= layout.ListRect.Bottom && layout.NextButton.Y == layout.PrevButton.Y, $"{label}: list pager overlaps the grid");
                check(layout.ListRect.Width == layout.ListColumns * 64 && layout.ListRect.Height == layout.ListRows * 64, $"{label}: list cell geometry is inconsistent");
                check(layout.ListColumns > 0 && layout.ListRows > 0 && layout.PackColumns > 0, $"{label}: empty compact grids are not allowed");
                check(layout.PackRect.Width == layout.PackColumns * 56 && layout.PackRect.Height == 56 && layout.PackSlotsPerPage == layout.PackColumns, $"{label}: backpack row geometry is inconsistent");
                check(layout.PackPrev.X > layout.PackRect.Right && layout.PackNext.X > layout.PackPrev.Right, $"{label}: backpack pager should follow the grid");
                check(layout.ListRect.Bottom <= layout.PrevButton.Y - 4, $"{label}: list grid overlaps its pager");
                check(layout.CategoryButton.Y < layout.ListRect.Y, $"{label}: category button should sit above the grid");
                check(layout.PackRect.Bottom <= layout.StatusRect.Y - 8, $"{label}: backpack overlaps the status line");
                check(layout.StatusRect.Right - layout.CategoryButton.Right - 10 >= 120, $"{label}: list heading should have room beside the category button");

                CheckCategoryPanel(layout, x, y, width, height, check, label);
                RequireEmpty(layout.DetailRect, check, $"{label} detailRect in list view");
                RequireEmpty(layout.InfoRect, check, $"{label} infoRect in list view");
                RequireEmpty(layout.BackButton, check, $"{label} backButton in list view");
                RequireEmpty(layout.ReadButton, check, $"{label} readButton in list view");
                RequireEmpty(layout.WithdrawButton, check, $"{label} withdraw in list view");
                RequireEmpty(layout.QuantityBox, check, $"{label} quantity in list view");
                check(layout.TabRects.Length == 0, $"{label}: list view should not expose detail tabs");
            }
        });

        test("compact detail view keeps tabs controls and readable text independent", () =>
        {
            var sizes = CompactMenuSizes().ToArray();
            check(sizes.Length >= 20, "compact size matrix unexpectedly collapsed");
            foreach (var size in sizes)
            {
                int width = size.Width, height = size.Height;
                const int x = 7, y = 11;
                string label = $"{width}x{height}";
                CompactMenuLayout layout = CompactMenuLayout.Create(x, y, width, height, true, false);
                check(layout.Usable && layout.IsDetail, $"{label}: usable detail layout expected");
                if (!layout.Usable) continue;

                var header = new List<(string Name, LayoutRect Rect)> { ("options", layout.OptionsButton), ("back", layout.BackButton), ("read", layout.ReadButton) };
                foreach (var item in header) RequireInside(item.Rect, x, y, width, height, check, $"{label} {item.Name}");
                RequireSeparate(header, check, label);

                var detailItems = new List<(string Name, LayoutRect Rect)>
                {
                    ("detail", layout.DetailRect), ("info", layout.InfoRect), ("quantity", layout.QuantityBox),
                    ("one", layout.AmountOne), ("all", layout.AmountAll), ("qualityPick", layout.QualityPick),
                    ("withdraw", layout.WithdrawButton), ("deposit", layout.DepositButton), ("status", layout.StatusRect)
                };
                detailItems.AddRange(layout.TabRects.Select((rect, index) => ($"tab{index}", rect)));
                foreach (var item in detailItems) RequireInside(item.Rect, x, y, width, height, check, $"{label} {item.Name}");
                RequireSeparate(detailItems.Where(item => item.Name != "detail"), check, label);
                check(layout.TabRects.Length == 8, $"{label}: eight tabs expected");
                check(layout.DetailRect.X == x + CompactMenuLayout.Padding && layout.DetailRect.Right == x + width - CompactMenuLayout.Padding, $"{label}: detail should use the full inner width");
                check(layout.InfoRect.X >= layout.DetailRect.X && layout.InfoRect.Right <= layout.DetailRect.Right, $"{label}: info area leaves the detail rect");
                check(layout.InfoRect.Y >= layout.TabRects.Max(tab => tab.Bottom), $"{label}: info area overlaps tabs");
                check(layout.InfoRect.Height >= 96, $"{label}: compact detail should always expose several lines of article text");
                check(layout.QuantityBox.Y >= layout.TabRects.Max(tab => tab.Bottom), $"{label}: quantity row overlaps the tabs");
                check(layout.QuantityBox.X >= layout.DetailRect.X && layout.QualityPick.Right <= layout.DetailRect.Right, $"{label}: quantity row leaves the detail rect");
                RequireSeparate(new[]
                {
                    ("quantity", layout.QuantityBox), ("one", layout.AmountOne), ("all", layout.AmountAll), ("qualityPick", layout.QualityPick),
                    ("withdraw", layout.WithdrawButton), ("deposit", layout.DepositButton)
                }, check, $"{label} detail controls");
                check(layout.WithdrawButton.Y >= layout.QuantityBox.Bottom && layout.DepositButton.Y == layout.WithdrawButton.Y, $"{label}: action row overlaps the quantity row");
                check(layout.QuantityBox.Height >= 44 && layout.AmountOne.Height >= 44 && layout.WithdrawButton.Height >= 44,
                    $"{label}: compact transfer controls should be tall enough for readable text");
                check(layout.QuantityBox.Width >= 80 && layout.AmountAll.Width >= 76 && layout.QualityPick.Width >= 96,
                    $"{label}: compact amount controls should be wide enough for their labels");
                check(layout.DepositButton == layout.GenerateButton, $"{label}: generate should share the alternate action slot");
                check(layout.DetailRect.Bottom == layout.WithdrawButton.Bottom, $"{label}: action row does not end at the detail bottom");
                check(layout.DetailRect.Bottom <= layout.StatusRect.Y - 8, $"{label}: detail overlaps the status line");

                RequireEmpty(layout.ListRect, check, $"{label} listRect in detail view");
                RequireEmpty(layout.PackRect, check, $"{label} packRect in detail view");
                RequireEmpty(layout.ModeButton, check, $"{label} mode button in detail view");
                RequireEmpty(layout.SearchBox, check, $"{label} search in detail view");
                RequireEmpty(layout.CategoryButton, check, $"{label} category button in detail view");
                check(layout.CategoryChoices.Length == 0, $"{label}: detail view should not expose category choices");
            }
        });

        test("compact reading expands the article area and hides transfer controls", () =>
        {
            var sizes = CompactMenuSizes().ToArray();
            check(sizes.Length >= 20, "compact size matrix unexpectedly collapsed");
            foreach (var size in sizes)
            {
                int width = size.Width, height = size.Height;
                const int x = 9, y = 13;
                string label = $"{width}x{height}";
                CompactMenuLayout normal = CompactMenuLayout.Create(x, y, width, height, true, false);
                CompactMenuLayout reading = CompactMenuLayout.Create(x, y, width, height, true, true);
                check(reading.Usable && reading.IsDetail, $"{label}: reading geometry is unusable");
                if (!reading.Usable) continue;
                var items = new List<(string Name, LayoutRect Rect)>
                {
                    ("options", reading.OptionsButton), ("back", reading.BackButton), ("read", reading.ReadButton),
                    ("detail", reading.DetailRect), ("info", reading.InfoRect), ("status", reading.StatusRect)
                };
                items.AddRange(reading.TabRects.Select((rect, index) => ($"tab{index}", rect)));
                foreach (var item in items) RequireInside(item.Rect, x, y, width, height, check, $"{label} reading {item.Name}");
                RequireSeparate(items.Where(item => item.Name != "detail"), check, $"{label} reading");
                check(reading.TabRects.Length == 8, $"{label}: reading should expose eight tabs");
                check(reading.InfoRect.Height > normal.InfoRect.Height, $"{label}: reading should give the text more height");
                check(reading.InfoRect.Y >= reading.TabRects.Max(tab => tab.Bottom), $"{label}: reading info overlaps tabs");
                check(reading.InfoRect.Bottom <= reading.StatusRect.Y - 8, $"{label}: reading text overlaps status");
                RequireEmpty(reading.QuantityBox, check, $"{label} quantity in reading view");
                RequireEmpty(reading.WithdrawButton, check, $"{label} withdraw in reading view");
                RequireEmpty(reading.AmountOne, check, $"{label} amount one in reading view");
                RequireEmpty(reading.AmountAll, check, $"{label} amount all in reading view");
                RequireEmpty(reading.QualityPick, check, $"{label} quality pick in reading view");
                RequireEmpty(reading.DepositButton, check, $"{label} deposit in reading view");
                RequireEmpty(reading.GenerateButton, check, $"{label} generate in reading view");
                RequireEmpty(reading.PackRect, check, $"{label} pack in reading view");
                RequireEmpty(reading.ListRect, check, $"{label} list in reading view");
            }
        });

        test("empty box panel keeps its button and text inside the panel across height and width thresholds", () =>
        {
            LayoutRect TitleBand(BoxEmptyLayout item) => item.Horizontal
                ? new LayoutRect(item.TitleX, item.Panel.Y, item.TitleMaxWidth, item.Panel.Height)
                : new LayoutRect(item.TitleX, item.TitleY, item.TitleMaxWidth, Math.Max(0, item.Button.Y - item.TitleY));

            for (int panelHeight = BoxEmptyGeometry.MinimumPanelHeight; panelHeight <= BoxEmptyGeometry.MaximumPanelHeight; panelHeight++)
            {
                var listRect = new LayoutRect(40, 60, 320, panelHeight + 24);
                BoxEmptyLayout empty = BoxEmptyGeometry.Compute(listRect, compactWindow: false);
                check(empty.Panel.Height == panelHeight, $"height {panelHeight}: panel height mismatch");
                check(empty.Horizontal == (panelHeight < BoxEmptyGeometry.FullMinimumPanelHeight),
                    $"height {panelHeight}: wrong layout branch");
                RequireInside(empty.Button, empty.Panel.X, empty.Panel.Y, empty.Panel.Width, empty.Panel.Height, check,
                    $"height {panelHeight} button");
                check(empty.TitleMaxWidth > 0, $"height {panelHeight}: title lost its width");
                if (empty.Horizontal)
                {
                    check(!TitleBand(empty).Intersects(empty.Button), $"height {panelHeight}: title overlaps the open button");
                    check(empty.Button.Width >= BoxEmptyGeometry.MinimumCompactButtonWidth,
                        $"height {panelHeight}: compact button shrank below its minimum");
                }
                else
                {
                    check(empty.Button.Bottom <= empty.Panel.Bottom - 10,
                        $"height {panelHeight}: full button is too close to or outside the panel bottom");
                    check(empty.Button.Y == empty.Panel.Y + BoxEmptyGeometry.FullButtonTop,
                        $"height {panelHeight}: full button moved from its fixed row");
                    check(empty.SubtitleY > empty.TitleY && empty.SubtitleY + 24 <= empty.Button.Y,
                        $"height {panelHeight}: subtitle overlaps the button");
                }
            }
            check(!BoxEmptyGeometry.Compute(new LayoutRect(0, 0, 320, 150 + 24), false).Horizontal,
                "150px panel should fit the full layout");
            check(BoxEmptyGeometry.Compute(new LayoutRect(0, 0, 320, 149 + 24), false).Horizontal,
                "149px panel should use the horizontal layout");

            foreach (int panelWidth in new[] { 140, 180, 220, 260, 299, 300, 304, 400 })
            {
                var listRect = new LayoutRect(10, 20, panelWidth + 16, 190);
                BoxEmptyLayout empty = BoxEmptyGeometry.Compute(listRect, compactWindow: true);
                string label = $"width {panelWidth}";
                check(empty.Panel.Width == panelWidth, $"{label}: panel width mismatch");
                check(empty.Horizontal == (panelWidth < BoxEmptyGeometry.FullMinimumPanelWidth), $"{label}: wrong layout branch");
                RequireInside(empty.Button, empty.Panel.X, empty.Panel.Y, empty.Panel.Width, empty.Panel.Height, check,
                    $"{label} button");
                check(empty.TitleMaxWidth > 0, $"{label}: title width collapsed");
                check(!TitleBand(empty).Intersects(empty.Button), $"{label}: title overlaps the open button");
                if (empty.Horizontal && panelWidth >= 258)
                {
                    check(empty.Horizontal && empty.Button.Width >= BoxEmptyGeometry.MinimumCompactButtonWidth,
                        $"{label}: compact button should keep its readable minimum");
                    check(empty.TitleMaxWidth >= BoxEmptyGeometry.MinimumTitleWidth,
                        $"{label}: title should keep its readable width");
                }
                else if (!empty.Horizontal)
                {
                    check(empty.Button.Width == BoxEmptyGeometry.CompactButtonWidth,
                        $"{label}: full layout in a compact window should keep the 140px button");
                    check(empty.TitleMaxWidth == panelWidth - BoxEmptyGeometry.TextInset * 2,
                        $"{label}: full layout should use the whole inner text width");
                }
            }

            foreach (var viewport in new[] { (800, 480), (853, 480), (960, 540), (1024, 768), (1280, 720) })
            {
                var menu = MenuForViewport(viewport.Item1, viewport.Item2);
                CompactMenuLayout layout = CompactMenuLayout.Create(0, 0, menu.Width, menu.Height, false, false);
                check(layout.Usable, $"viewport {viewport.Item1}x{viewport.Item2}: compact list should be usable");
                if (!layout.Usable) continue;
                BoxEmptyLayout empty = BoxEmptyGeometry.Compute(layout.ListRect, compactWindow: true);
                RequireInside(empty.Panel, layout.ListRect.X, layout.ListRect.Y, layout.ListRect.Width, layout.ListRect.Height, check,
                    $"viewport {viewport.Item1}x{viewport.Item2} empty panel");
                RequireInside(empty.Button, empty.Panel.X, empty.Panel.Y, empty.Panel.Width, empty.Panel.Height, check,
                    $"viewport {viewport.Item1}x{viewport.Item2} empty button");
                check(!TitleBand(empty).Intersects(empty.Button), $"viewport {viewport.Item1}x{viewport.Item2}: title overlaps empty button");
                check(empty.TitleMaxWidth >= BoxEmptyGeometry.MinimumTitleWidth,
                    $"viewport {viewport.Item1}x{viewport.Item2}: empty title column is too narrow");
            }

            foreach (var (width, height) in new[] { (1100, 680), (1100, 759), (1100, 760), (1280, 720), (1320, 920) })
            {
                int listWidth = ((int)(width * .37f) - 32) / 64 * 64;
                int packRows = height < 760 ? 1 : 2;
                int packY = height - (packRows == 1 ? 152 : 208);
                var listRect = new LayoutRect(32, 224, listWidth, Math.Max(64, packY - 224 - 60));
                BoxEmptyLayout empty = BoxEmptyGeometry.Compute(listRect, compactWindow: false);
                string label = $"{width}x{height}";
                check(!empty.Horizontal, $"{label}: minimum standard window should keep the full empty layout");
                RequireInside(empty.Button, empty.Panel.X, empty.Panel.Y, empty.Panel.Width, empty.Panel.Height, check,
                    $"{label} empty button");
                check(empty.Button.Bottom <= empty.Panel.Bottom - 10, $"{label}: standard empty button is too close to the panel bottom");
                check(empty.TitleMaxWidth >= 200 && empty.SubtitleMaxWidth >= 200, $"{label}: standard empty text should keep a wide column");
            }
        });

        test("menu wiring keeps compact input enabled and routes both compact views", () =>
        {
            string root = FindRepositoryRoot() ?? throw new InvalidOperationException("repository root containing LedgerMenu.cs was not found");
            string source = File.ReadAllText(Path.Combine(root, "src", "ValleyLedger", "UI", "LedgerMenu.cs"));
            check(!Regex.IsMatch(source, @"if\s*\(\s*compact\s*\)\s*return\s*;"), "compact input block reappeared in LedgerMenu");
            check(Regex.IsMatch(source, @"if\s*\(\s*tooSmall\s*\)\s*return\s*;"), "too-small input fallback is missing");
            check(Regex.IsMatch(source, @"if\s*\(\s*compact\s*\)\s*\{\s*DrawCompact\s*\(\s*b\s*\)\s*;\s*return\s*;\s*\}"), "compact draw branch is missing");
            check(Regex.IsMatch(source, @"CompactMenuLayout\.Create\s*\([^;]*compactDetail\s*,\s*reading\s*\)"), "compact layout no longer receives active view state");
            check(Regex.IsMatch(source, @"if\s*\(\s*compact\s*\)\s*\{[^}]*compactDetail\s*=\s*true[^}]*Layout\s*\(\s*\)[^}]*\}"), "selecting a compact item should open details");
            check(Regex.IsMatch(source, @"if\s*\(\s*compact\s*&&\s*compactDetail\s*&&\s*backButton\.Contains\s*\(\s*x\s*,\s*y\s*\)\s*\)\s*\{[^}]*compactDetail\s*=\s*false\s*;\s*reading\s*=\s*false\s*;[^}]*Layout\s*\(\s*\)\s*;\s*Refilter\s*\(\s*\)\s*;\s*return\s*;"), "returning from details should restore and refilter the compact list");
            check(Regex.IsMatch(source, @"if\s*\(\s*!compact\s*&&\s*wasCompact\s*\)\s*\{[^}]*reading\s*=\s*false"), "standard layout must only reset reading when leaving compact mode");
        });
    }

    private static void CheckCategoryPanel(CompactMenuLayout layout, int x, int y, int width, int height, Action<bool, string> check, string size)
    {
        RequireInside(layout.CategoryPanel, x, y, width, height, check, $"{size} categoryPanel");
        check(layout.CategoryChoices.Length == 15, $"{size}: fifteen category choices expected");
        var items = new List<(string Name, LayoutRect Rect)>();
        for (int i = 0; i < layout.CategoryChoices.Length; i++)
        {
            LayoutRect choice = layout.CategoryChoices[i];
            check(choice.Width > 0 && choice.Height > 0, $"{size}: category choice {i} is empty");
            check(choice.X >= layout.CategoryPanel.X && choice.Y >= layout.CategoryPanel.Y
                && choice.Right <= layout.CategoryPanel.Right && choice.Bottom <= layout.CategoryPanel.Bottom,
                $"{size}: category choice {i} leaves the panel");
            items.Add(($"choice{i}", choice));
        }
        items.Add(("categoryPrev", layout.CategoryPrev));
        items.Add(("categoryNext", layout.CategoryNext));
        RequireInside(layout.CategoryPrev, x, y, width, height, check, $"{size} categoryPrev");
        RequireInside(layout.CategoryNext, x, y, width, height, check, $"{size} categoryNext");
        check(layout.CategoryPrev.Y >= layout.CategoryChoices.Max(choice => choice.Bottom), $"{size}: category pager overlaps the last row of choices");
        RequireSeparate(items, check, $"{size} category panel");
    }
}
