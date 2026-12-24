using System;
using System.Collections.Generic;
using System.Numerics;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using LootView.Models;
using LootView.UI;

namespace LootView.Windows;

public class StatisticsWindow : Window
{
    private readonly Plugin plugin;

    private int tab;

    /// <summary>History size this frame; every cache key includes it.</summary>
    private int itemCount;

    // Everything expensive is computed on the thread pool. The window keeps drawing the
    // previous result while a new one is in flight, so opening this window - or changing a
    // filter - never blocks the game.
    private readonly AsyncValue<LootStatistics> statsAsync = new("overview statistics");
    private readonly AsyncValue<List<LootItem>> historyAsync = new("history filter");
    private readonly AsyncValue<LootStatistics> currentPeriodAsync = new("current period");
    private readonly AsyncValue<LootStatistics> previousPeriodAsync = new("previous period");
    private readonly AsyncValue<Dictionary<uint, DutyStatistics>> dutyStatsAsync = new("duty statistics");
    private readonly AsyncValue<List<DutyRun>> recentRunsAsync = new("recent duty runs");
    private readonly AsyncValue<List<DutyRun>> bestRunsAsync = new("best runs");
    private readonly AsyncValue<List<DutyRun>> fastestRunsAsync = new("fastest runs");

    private DateTime statsStartDate = DateTime.Now.AddDays(-30);
    private DateTime statsEndDate = DateTime.Now;
    private int dateRangeOption = 3; // 0=Today, 1=Week, 2=Month, 3=All Time

    // For history browser
    private string searchQuery = "";
    private uint filterRarity = 999; // 999 = all
    private string filterZone = "";
    private bool filterOwnLootOnly = false;
    private bool filterHQOnly = false;
    private int historyPage = 0;
    private const int ItemsPerPage = 50;
    private readonly string sortColumn = "Timestamp";
    private readonly bool sortDescending = true;

    // Icon texture cache to prevent loading the same icon multiple times
    private readonly Dictionary<uint, Dalamud.Interface.Textures.ISharedImmediateTexture> iconCache = new();

    // For analytics
    private int comparisonDays = 7;

    // For duty tracker
    private int dutyTypeFilter;
    private int dutyView; // 0 = leaderboard, 1 = recent runs, 2 = best runs
    private uint selectedDutyId = 0;

    private static readonly string[] DutyTypes = ["全部", "地下城", "讨伐战", "大型任务", "团队任务"];

    // For zone finder
    private string zoneSearchQuery = "";
    private List<ZoneSearchResult> zoneSearchResults = new();
    private bool zoneSearchPerformed = false;

    private static readonly (FontAwesomeIcon, string)[] Tabs =
    [
        (FontAwesomeIcon.ChartPie, "总览"),
        (FontAwesomeIcon.Book, "历史"),
        (FontAwesomeIcon.ChartLine, "趋势"),
        (FontAwesomeIcon.Calculator, "分析"),
        (FontAwesomeIcon.Flag, "副本"),
        (FontAwesomeIcon.Search, "区域查找"),
        (FontAwesomeIcon.Ban, "黑名单"),
        (FontAwesomeIcon.Download, "导出"),
    ];

    public StatisticsWindow(Plugin plugin) : base("Loot Statistics###LootView_Statistics")
    {
        this.plugin = plugin;

        Size = new Vector2(940, 660);
        SizeConstraintMin = new Vector2(760, 520);
        SizeConstraintMax = new Vector2(1900, 1300);
        WindowFlags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
    }

    protected override void DrawContents()
    {
        BgAlpha = Math.Max(plugin.Configuration.BackgroundAlpha, 0.85f);

        // Read once per frame: every cache key below is keyed on it, so a new drop
        // invalidates exactly the views that depend on the history.
        itemCount = plugin.HistoryService.ItemCount;

        RequestOverviewStatistics();

        var history = plugin.HistoryService.GetHistory();

        Theme.WindowHeader(FontAwesomeIcon.ChartPie, "统计与历史",
            $"已记录 {history.TotalItemsObtained:N0} 件物品，共 {history.DailyStatistics.Count:N0} 天",
            () =>
            {
                var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
                ImGui.SetCursorPosX(right - Theme.Px(30f));
                if (Theme.IconButton("##RefreshStats", FontAwesomeIcon.Sync, "Recalculate statistics", Theme.Crystal))
                {
                    InvalidateAll();
                }
            });

        Theme.TabStrip("##StatsTabs", ref tab, Tabs);
        ImGui.Dummy(new Vector2(0, Theme.Px(6)));

        using var content = Theme.Region("##StatsContent", ImGui.GetContentRegionAvail());
        if (!content) return;

        switch (tab)
        {
            case 0: DrawOverviewTab(); break;
            case 1: DrawHistoryTab(); break;
            case 2: DrawTrendsTab(); break;
            case 3: DrawAnalyticsTab(); break;
            case 4: DrawDutyTrackerTab(); break;
            case 5: DrawZoneFinderTab(); break;
            case 6: DrawBlacklistTab(); break;
            case 7: DrawExportTab(); break;
        }
    }

    // ==================================================================
    // OVERVIEW
    // ==================================================================

    private void DrawOverviewTab()
    {
        if (statsAsync.IsFirstLoad)
        {
            DrawLoading("Crunching your loot history...");
            return;
        }

        var cachedStats = statsAsync.Value;
        if (cachedStats == null) return;

        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, "范围");
        ImGui.SameLine(0, Theme.Px(10));
        if (Theme.SegmentedControl("##DateRange", ref dateRangeOption, "今天", "本周", "本月", "全部时间"))
        {
            UpdateDateRange();
        }

        if (statsAsync.IsLoading)
        {
            ImGui.SameLine(0, Theme.Px(12));
            DrawWorkingBadge();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));

        // --- Headline metrics -----------------------------------------
        var cardWidth = (ImGui.GetContentRegionAvail().X - Theme.Px(30)) / 4f;
        Theme.StatCard(FontAwesomeIcon.Gem, "物品总数", cachedStats.TotalItems.ToString("N0"), Theme.Gold, cardWidth);
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.Fingerprint, "不重复物品", cachedStats.TotalUnique.ToString("N0"), Theme.Crystal, cardWidth);
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.Star, "高品质 (HQ)", $"{cachedStats.TotalHQ:N0}", Theme.Warn, cardWidth,
            $"{cachedStats.HQPercentage:F1}% of everything in this range");
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.TachometerAlt, "日均物品", cachedStats.ItemsPerDay.ToString("F1"), Theme.Good, cardWidth);

        ImGui.Dummy(new Vector2(0, Theme.Px(14)));

        // --- Rarity split + streaks -----------------------------------
        var half = (ImGui.GetContentRegionAvail().X - Theme.Px(12)) / 2f;

        using (Theme.Card("##RarityPanel", new Vector2(half, Theme.Px(210)), true, Theme.Crystal))
        {
            Theme.SectionHeader("稀有度分布", FontAwesomeIcon.Gem);

            if (cachedStats.ByRarity.Any())
            {
                var slices = cachedStats.ByRarity
                    .OrderByDescending(kv => kv.Key)
                    .Select(kv => (Theme.RarityName(kv.Key), (double)kv.Value.Count, Theme.RarityColor(kv.Key)))
                    .ToList();

                Charts.Donut(slices, 55f, "items", cachedStats.TotalItems.ToString("N0"));

                ImGui.SameLine(0, Theme.Px(16));
                ImGui.BeginGroup();
                foreach (var kv in cachedStats.ByRarity.OrderByDescending(k => k.Key))
                {
                    Theme.RarityGem(kv.Key, 9f);
                    ImGui.SameLine(0, Theme.Px(6));
                    ImGui.TextColored(Theme.RarityColor(kv.Key), Theme.RarityName(kv.Key));
                    ImGui.SameLine(Theme.Px(112));
                    ImGui.TextColored(Theme.Text, $"{kv.Value.Count:N0}");
                    ImGui.SameLine(Theme.Px(168));
                    ImGui.TextColored(Theme.TextFaint, $"{kv.Value.Percentage:F1}%");
                }
                ImGui.EndGroup();
            }
            else
            {
                ImGui.TextColored(Theme.TextFaint, "此范围内无物品");
            }

        }

        ImGui.SameLine(0, Theme.Px(12));

        using (Theme.Card("##StreakPanel", new Vector2(half, Theme.Px(210)), true, Theme.Gold))
        {
            Theme.SectionHeader("连续记录", FontAwesomeIcon.Fire);

            MetricLine(FontAwesomeIcon.Fire, "当前连续", Days(cachedStats.CurrentStreak), Theme.Gold);
            MetricLine(FontAwesomeIcon.Trophy, "最长连续", Days(cachedStats.LongestStreak), Theme.Warn);
            MetricLine(FontAwesomeIcon.CalendarCheck, "游玩天数", $"{cachedStats.DaysPlayed}", Theme.Crystal);

            if (cachedStats.LongestStreak > 0)
            {
                ImGui.Dummy(new Vector2(0, Theme.Px(8)));
                Theme.Meter(cachedStats.CurrentStreak / (float)Math.Max(cachedStats.LongestStreak, 1),
                    ImGui.GetContentRegionAvail().X, 8f, Theme.Gold);
            }

            if (cachedStats.FirstItemDate.HasValue && cachedStats.LastItemDate.HasValue)
            {
                ImGui.Dummy(new Vector2(0, Theme.Px(10)));
                Theme.HairLine();
                ImGui.Dummy(new Vector2(0, Theme.Px(6)));
                ImGui.TextColored(Theme.TextFaint, $"首个物品   {cachedStats.FirstItemDate.Value:yyyy-MM-dd}");
                ImGui.TextColored(Theme.TextFaint, $"最新物品  {cachedStats.LastItemDate.Value:yyyy-MM-dd HH:mm}");
            }

        }

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));

        // --- Top zones -------------------------------------------------
        Theme.SectionHeader("热门区域", FontAwesomeIcon.MapMarkedAlt);

        var topZones = cachedStats.ByZone.OrderByDescending(z => z.Value.TotalItems).Take(8).ToList();
        if (topZones.Count > 0)
        {
            var maxZone = topZones.Max(z => z.Value.TotalItems);
            foreach (var zone in topZones)
            {
                Charts.RankedBar(zone.Value.ZoneName, zone.Value.TotalItems, maxZone, Theme.Crystal, 220f,
                    $"{zone.Value.TotalItems:N0}");
            }
        }
        else
        {
            ImGui.TextColored(Theme.TextFaint, "无可用区域数据");
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));

        // --- Most common items ----------------------------------------
        Theme.SectionHeader("最常见物品", FontAwesomeIcon.ListOl);

        if (cachedStats.MostCommonItems.Any())
        {
            using var table = ImRaii.Table("CommonItems", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV);
            if (table)
            {
                ImGui.TableSetupColumn("物品", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn("数量", ImGuiTableColumnFlags.WidthFixed, Theme.Px(80));
                ImGui.TableSetupColumn("HQ", ImGuiTableColumnFlags.WidthFixed, Theme.Px(60));
                ImGui.TableSetupColumn("最近获得", ImGuiTableColumnFlags.WidthFixed, Theme.Px(150));
                ImGui.TableHeadersRow();

                foreach (var item in cachedStats.MostCommonItems.Take(10))
                {
                    ImGui.TableNextRow(ImGuiTableRowFlags.None, Theme.Px(32f));
                    ImGui.TableNextColumn();

                    DrawItemIcon(item.IconId);
                    ImGui.SameLine(0, Theme.Px(8));
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(Theme.RarityColor(item.Rarity), item.ItemName);

                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(Theme.Text, item.Count.ToString("N0"));

                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    if (item.HQCount > 0)
                        ImGui.TextColored(Theme.Warn, item.HQCount.ToString());
                    else
                        ImGui.TextColored(Theme.TextFaint, "-");

                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(Theme.TextMuted, item.LastObtained.ToString("MM/dd HH:mm"));
                }
            }
        }
        else
        {
            ImGui.TextColored(Theme.TextFaint, "无物品可显示");
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
    }

    /// <summary>"1 day" rather than "1 days".</summary>
    private static string Days(int count) => count == 1 ? "1 day" : $"{count} days";

    private static void MetricLine(FontAwesomeIcon icon, string label, string value, Vector4 accent)
    {
        Theme.Icon(icon, accent);
        ImGui.SameLine(0, Theme.Px(9));
        ImGui.TextColored(Theme.TextMuted, label);
        ImGui.SameLine(Theme.Px(150));
        ImGui.TextColored(Theme.Text, value);
    }

    // ==================================================================
    // HISTORY
    // ==================================================================

    private void DrawHistoryTab()
    {
        DrawHistoryFilters();

        RequestFilteredHistory();

        if (historyAsync.IsFirstLoad)
        {
            DrawLoading("Searching your history...");
            return;
        }

        var filteredItems = historyAsync.Value ?? new List<LootItem>();
        var totalPages = Math.Max((int)Math.Ceiling(filteredItems.Count / (double)ItemsPerPage), 1);
        historyPage = Math.Clamp(historyPage, 0, totalPages - 1);

        // --- Result bar + pagination ----------------------------------
        ImGui.AlignTextToFramePadding();
        Theme.Badge($"{filteredItems.Count:N0} 条结果", Theme.Crystal);

        if (historyAsync.IsLoading)
        {
            ImGui.SameLine(0, Theme.Px(10));
            DrawWorkingBadge();
        }

        if (totalPages > 1)
        {
            var navWidth = Theme.Px(214f);
            ImGui.SameLine();
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(ImGui.GetContentRegionAvail().X - navWidth, 0));

            if (Theme.IconButton("##FirstPage", FontAwesomeIcon.AngleDoubleLeft, "First page", Theme.Crystal, false, 26f))
                historyPage = 0;
            ImGui.SameLine(0, Theme.Px(4));
            if (Theme.IconButton("##PrevPage", FontAwesomeIcon.AngleLeft, "Previous page", Theme.Crystal, false, 26f) && historyPage > 0)
                historyPage--;

            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, $"{historyPage + 1} / {totalPages}");

            ImGui.SameLine(0, Theme.Px(8));
            if (Theme.IconButton("##NextPage", FontAwesomeIcon.AngleRight, "Next page", Theme.Crystal, false, 26f) && historyPage < totalPages - 1)
                historyPage++;
            ImGui.SameLine(0, Theme.Px(4));
            if (Theme.IconButton("##LastPage", FontAwesomeIcon.AngleDoubleRight, "Last page", Theme.Crystal, false, 26f))
                historyPage = totalPages - 1;
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(6)));

        if (filteredItems.Count == 0)
        {
            Theme.EmptyState(FontAwesomeIcon.Search, "没有符合筛选条件的内容",
                "Widen your search or clear the filters above.");
            return;
        }

        var tableHeight = ImGui.GetContentRegionAvail().Y - Theme.Px(4);
        using var table = ImRaii.Table("HistoryTable", 6,
            ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.Resizable,
            new Vector2(0, tableHeight));
        if (!table) return;

        ImGui.TableSetupColumn("物品", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("数量", ImGuiTableColumnFlags.WidthFixed, Theme.Px(50));
        ImGui.TableSetupColumn("玩家", ImGuiTableColumnFlags.WidthFixed, Theme.Px(130));
        ImGui.TableSetupColumn("区域", ImGuiTableColumnFlags.WidthFixed, Theme.Px(190));
        ImGui.TableSetupColumn("来源", ImGuiTableColumnFlags.WidthFixed, Theme.Px(100));
        ImGui.TableSetupColumn("时间", ImGuiTableColumnFlags.WidthFixed, Theme.Px(150));
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();

        foreach (var item in filteredItems.Skip(historyPage * ItemsPerPage).Take(ItemsPerPage))
        {
            ImGui.TableNextRow(ImGuiTableRowFlags.None, Theme.Px(32f));
            ImGui.TableNextColumn();

            DrawItemIcon(item.IconId);
            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.RarityColor(item.Rarity), item.ItemName);
            if (item.IsHQ)
            {
                ImGui.SameLine(0, Theme.Px(6));
                Theme.Badge("HQ", Theme.Warn);
            }

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(item.Quantity > 1 ? Theme.CrystalBright : Theme.TextMuted, $"x{item.Quantity}");

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(item.IsOwnLoot ? Theme.Good : Theme.Text, item.PlayerName);

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, item.ZoneName);

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextFaint, item.Source.ToString());

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, item.Timestamp.ToString("MM/dd HH:mm:ss"));
        }
    }

    private void DrawHistoryFilters()
    {
        ImGui.AlignTextToFramePadding();
        Theme.Icon(FontAwesomeIcon.Search, Theme.TextFaint);
        ImGui.SameLine(0, Theme.Px(8));
        ImGui.SetNextItemWidth(Theme.Px(230));
        if (ImGui.InputTextWithHint("##search", "搜索物品名称", ref searchQuery, 100))
            historyPage = 0;

        ImGui.SameLine(0, Theme.Px(8));
        ImGui.SetNextItemWidth(Theme.Px(170));
        if (ImGui.BeginCombo("##rarityFilter", filterRarity == 999 ? "全部稀有度" : Theme.RarityName(filterRarity)))
        {
            if (ImGui.Selectable("全部稀有度", filterRarity == 999)) { filterRarity = 999; historyPage = 0; }
            ImGui.Separator();
            foreach (uint r in (uint[])[1, 2, 3, 4, 7])
            {
                Theme.RarityGem(r, 9f);
                ImGui.SameLine(0, Theme.Px(6));
                if (ImGui.Selectable(Theme.RarityName(r), filterRarity == r)) { filterRarity = r; historyPage = 0; }
            }
            ImGui.EndCombo();
        }

        ImGui.SameLine(0, Theme.Px(8));
        ImGui.SetNextItemWidth(Theme.Px(180));
        if (ImGui.InputTextWithHint("##zoneFilter", "按区域筛选", ref filterZone, 100))
            historyPage = 0;

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        var hq = filterHQOnly;
        if (Theme.Toggle("##HQOnly", ref hq)) { filterHQOnly = hq; historyPage = 0; }
        ImGui.SameLine(0, Theme.Px(8));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(filterHQOnly ? Theme.Warn : Theme.TextMuted, "仅 HQ");

        ImGui.SameLine(0, Theme.Px(22));
        var own = filterOwnLootOnly;
        if (Theme.Toggle("##OwnOnly", ref own)) { filterOwnLootOnly = own; historyPage = 0; }
        ImGui.SameLine(0, Theme.Px(8));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(filterOwnLootOnly ? Theme.Good : Theme.TextMuted, "仅我的战利品");

        ImGui.SameLine(0, Theme.Px(22));
        if (Theme.GhostButton("重置筛选", Theme.Px(new Vector2(120, 0)), Theme.Bad))
        {
            searchQuery = "";
            filterZone = "";
            filterRarity = 999;
            filterHQOnly = false;
            filterOwnLootOnly = false;
            historyPage = 0;
        }

        Theme.Rule(6f);
    }

    // ==================================================================
    // TRENDS
    // ==================================================================

    private void DrawTrendsTab()
    {
        if (statsAsync.IsFirstLoad)
        {
            DrawLoading("Crunching your loot history...");
            return;
        }

        var cachedStats = statsAsync.Value;
        if (cachedStats == null) return;

        Theme.SectionHeader("每日活动", FontAwesomeIcon.CalendarAlt);
        ImGui.TextColored(Theme.TextFaint, "过去两周获得的物品");
        ImGui.Dummy(new Vector2(0, Theme.Px(8)));

        var recentDays = cachedStats.DailyItems
            .OrderByDescending(d => d.Key)
            .Take(14)
            .Reverse()
            .Select(d => new Charts.Bar(d.Key.ToString("MM/dd"), d.Value, $"{d.Key:dddd, dd MMM}\n{d.Value:N0} items"))
            .ToList();

        Charts.Columns("##DailyChart", recentDays, 150f, Theme.Gold);

        ImGui.Dummy(new Vector2(0, Theme.Px(16)));
        Theme.SectionHeader("时段规律", FontAwesomeIcon.Clock);
        ImGui.TextColored(Theme.TextFaint, "你通常在一天中什么时间拾取物品");
        ImGui.Dummy(new Vector2(0, Theme.Px(8)));

        var hourly = Enumerable.Range(0, 24)
            .Select(h => new Charts.Bar(
                h % 3 == 0 ? $"{h:D2}" : " ",
                cachedStats.HourlyItems.TryGetValue(h, out var v) ? v : 0,
                $"{h:D2}:00 - {h:D2}:59\n{(cachedStats.HourlyItems.TryGetValue(h, out var c) ? c : 0):N0} items"))
            .ToList();

        Charts.Columns("##HourlyChart", hourly, 130f, Theme.Crystal);

        ImGui.Dummy(new Vector2(0, Theme.Px(16)));
        Theme.SectionHeader("最稀有发现", FontAwesomeIcon.Award);
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        if (cachedStats.RarestItems.Any())
        {
            using var table = ImRaii.Table("RarestItems", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV);
            if (table)
            {
                ImGui.TableSetupColumn("物品", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn("稀有度", ImGuiTableColumnFlags.WidthFixed, Theme.Px(110));
                ImGui.TableSetupColumn("区域", ImGuiTableColumnFlags.WidthFixed, Theme.Px(190));
                ImGui.TableSetupColumn("获得时间", ImGuiTableColumnFlags.WidthFixed, Theme.Px(140));
                ImGui.TableHeadersRow();

                foreach (var item in cachedStats.RarestItems.Take(15))
                {
                    ImGui.TableNextRow(ImGuiTableRowFlags.None, Theme.Px(32f));
                    ImGui.TableNextColumn();

                    DrawItemIcon(item.IconId);
                    ImGui.SameLine(0, Theme.Px(8));
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(Theme.RarityColor(item.Rarity), item.ItemName);
                    if (item.IsHQ)
                    {
                        ImGui.SameLine(0, Theme.Px(6));
                        Theme.Badge("HQ", Theme.Warn);
                    }

                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    Theme.Badge(Theme.RarityName(item.Rarity), Theme.RarityColor(item.Rarity));

                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(Theme.TextMuted, item.ZoneName);

                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(Theme.TextFaint, item.Timestamp.ToString("MM/dd HH:mm"));
                }
            }
        }
        else
        {
            ImGui.TextColored(Theme.TextFaint, "暂无明显记录");
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
    }

    // ==================================================================
    // ANALYTICS
    // ==================================================================

    private void DrawAnalyticsTab()
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, "对比最近");
        ImGui.SameLine(0, Theme.Px(10));
        Theme.SliderInt("##comparisonDays", ref comparisonDays, 1, 30, 170f);
        ImGui.SameLine(0, Theme.Px(10));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, "天与之前周期的数据");

        if (currentPeriodAsync.IsLoading || previousPeriodAsync.IsLoading)
        {
            ImGui.SameLine(0, Theme.Px(12));
            DrawWorkingBadge();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));

        RequestComparisonStatistics();

        if (currentPeriodAsync.IsFirstLoad || previousPeriodAsync.IsFirstLoad)
        {
            DrawLoading("Comparing the two periods...");
            return;
        }

        var current = currentPeriodAsync.Value;
        var previous = previousPeriodAsync.Value;
        if (current == null || previous == null) return;

        Theme.SectionHeader("获得物品数", FontAwesomeIcon.ExchangeAlt);
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        ComparisonRow("物品总数", current.TotalItems, previous.TotalItems);
        ComparisonRow("不重复物品", current.TotalUnique, previous.TotalUnique);
        ComparisonRow("HQ items", current.TotalHQ, previous.TotalHQ);
        ComparisonRow("Items per day", (int)current.ItemsPerDay, (int)previous.ItemsPerDay);

        ImGui.Dummy(new Vector2(0, Theme.Px(14)));
        Theme.SectionHeader("稀有度分布", FontAwesomeIcon.Gem);
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        using (var table = ImRaii.Table("RarityComparison", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV))
        {
            if (table)
            {
                ImGui.TableSetupColumn("稀有度", ImGuiTableColumnFlags.WidthFixed, Theme.Px(140));
                ImGui.TableSetupColumn("当前", ImGuiTableColumnFlags.WidthFixed, Theme.Px(100));
                ImGui.TableSetupColumn("之前", ImGuiTableColumnFlags.WidthFixed, Theme.Px(100));
                ImGui.TableSetupColumn("变化", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableHeadersRow();

                var allRarities = current.ByRarity.Keys.Union(previous.ByRarity.Keys).OrderByDescending(r => r);
                foreach (var rarity in allRarities)
                {
                    ImGui.TableNextRow(ImGuiTableRowFlags.None, Theme.Px(28f));
                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    Theme.RarityGem(rarity, 9f);
                    ImGui.SameLine(0, Theme.Px(6));
                    ImGui.TextColored(Theme.RarityColor(rarity), Theme.RarityName(rarity));

                    var currentCount = current.ByRarity.TryGetValue(rarity, out var cv) ? cv.Count : 0;
                    var previousCount = previous.ByRarity.TryGetValue(rarity, out var pv) ? pv.Count : 0;

                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(Theme.Text, currentCount.ToString("N0"));

                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(Theme.TextMuted, previousCount.ToString("N0"));

                    ImGui.TableNextColumn();
                    ImGui.AlignTextToFramePadding();
                    DrawDelta(currentCount, previousCount);
                }
            }
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(14)));
        Theme.SectionHeader("最活跃区域", FontAwesomeIcon.MapMarkedAlt);
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        var half = (ImGui.GetContentRegionAvail().X - Theme.Px(12)) / 2f;

        using (Theme.Card("##ZonesNow", new Vector2(half, Theme.Px(170)), true, Theme.Good))
        {
            ImGui.TextColored(Theme.Good, $"最近 {comparisonDays} 天");
            ImGui.Dummy(new Vector2(0, Theme.Px(6)));
            var top = current.ByZone.OrderByDescending(z => z.Value.TotalItems).Take(5).ToList();
            if (top.Count > 0)
            {
                var max = top.Max(z => z.Value.TotalItems);
                foreach (var zone in top)
                    Charts.RankedBar(zone.Value.ZoneName, zone.Value.TotalItems, max, Theme.Good, 150f);
            }
            else ImGui.TextColored(Theme.TextFaint, "无活动");
        }

        ImGui.SameLine(0, Theme.Px(12));

        using (Theme.Card("##ZonesBefore", new Vector2(half, Theme.Px(170)), true, Theme.TextFaint))
        {
            ImGui.TextColored(Theme.TextMuted, $"之前 {comparisonDays} 天");
            ImGui.Dummy(new Vector2(0, Theme.Px(6)));
            var top = previous.ByZone.OrderByDescending(z => z.Value.TotalItems).Take(5).ToList();
            if (top.Count > 0)
            {
                var max = top.Max(z => z.Value.TotalItems);
                foreach (var zone in top)
                    Charts.RankedBar(zone.Value.ZoneName, zone.Value.TotalItems, max, Theme.TextMuted, 150f);
            }
            else ImGui.TextColored(Theme.TextFaint, "无活动");
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(14)));
        Theme.SectionHeader("活动高峰", FontAwesomeIcon.Clock);
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        if (current.HourlyItems.Any())
        {
            var peakHour = current.HourlyItems.OrderByDescending(h => h.Value).First();
            var avgPerHour = current.HourlyItems.Values.Average();

            MetricLine(FontAwesomeIcon.ArrowUp, "高峰时段", $"{peakHour.Key:D2}:00  ·  {peakHour.Value:N0} 件物品", Theme.Gold);
            MetricLine(FontAwesomeIcon.Equals, "每小时平均", $"{avgPerHour:F1} 件物品", Theme.Crystal);

            ImGui.Dummy(new Vector2(0, Theme.Px(10)));

            var blocks = Enumerable.Range(0, 6).Select(block =>
            {
                var startHour = block * 4;
                var total = 0;
                for (var h = startHour; h <= startHour + 3; h++)
                    total += current.HourlyItems.TryGetValue(h, out var v) ? v : 0;
                return ($"{startHour:D2}-{startHour + 3:D2}", (double)total);
            }).ToList();

            Charts.HeatStrip(blocks, 62f, Theme.Gold);
        }
        else
        {
            ImGui.TextColored(Theme.TextFaint, "此时间窗口内数据不足");
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
    }

    private static void ComparisonRow(string label, int currentValue, int previousValue)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, label);
        ImGui.SameLine(Theme.Px(190));
        ImGui.TextColored(Theme.Text, currentValue.ToString("N0"));
        ImGui.SameLine(Theme.Px(290));
        DrawDelta(currentValue, previousValue);
    }

    private static void DrawDelta(int currentValue, int previousValue)
    {
        if (previousValue <= 0)
        {
            ImGui.TextColored(Theme.TextFaint, currentValue > 0 ? "新增" : "无数据");
            return;
        }

        var change = currentValue - previousValue;
        var percent = change * 100.0 / previousValue;

        if (change > 0)
            Theme.IconText(FontAwesomeIcon.CaretUp, $"+{change:N0}  ({percent:F1}%)", Theme.Good);
        else if (change < 0)
            Theme.IconText(FontAwesomeIcon.CaretDown, $"{change:N0}  ({percent:F1}%)", Theme.Bad);
        else
            Theme.IconText(FontAwesomeIcon.Minus, "无变化", Theme.TextFaint);
    }

    // ==================================================================
    // DUTY TRACKER
    // ==================================================================

    private void DrawDutyTrackerTab()
    {
        RequestDutyStatistics();

        if (dutyStatsAsync.IsFirstLoad || recentRunsAsync.IsFirstLoad)
        {
            DrawLoading("Reviewing your duty runs...");
            return;
        }

        var dutyStats = dutyStatsAsync.Value;
        var recentRuns = recentRunsAsync.Value;
        if (dutyStats == null || recentRuns == null) return;

        if (!dutyStats.Any())
        {
            Theme.EmptyState(FontAwesomeIcon.Flag, "暂无副本次数记录",
                "Run a dungeon, trial or raid and LootView will start keeping score.");
            return;
        }

        // --- Summary cards ---------------------------------------------
        var cardWidth = (ImGui.GetContentRegionAvail().X - Theme.Px(30)) / 4f;
        Theme.StatCard(FontAwesomeIcon.Flag, "追踪副本数", dutyStats.Count.ToString("N0"), Theme.Crystal, cardWidth);
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.Redo, "总运行次数", dutyStats.Sum(d => d.Value.TotalAttempts).ToString("N0"), Theme.Gold, cardWidth);
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.CheckCircle, "通关次数", dutyStats.Sum(d => d.Value.Completions).ToString("N0"), Theme.Good, cardWidth);
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.Gem, "拾取物品数", dutyStats.Sum(d => d.Value.TotalItemsObtained).ToString("N0"), Theme.Warn, cardWidth);

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));

        // --- View + type filter -----------------------------------------
        Theme.SegmentedControl("##DutyView", ref dutyView, "排行榜", "最近记录", "最佳记录");
        ImGui.SameLine(0, Theme.Px(14));
        Theme.SegmentedControl("##DutyType", ref dutyTypeFilter, DutyTypes);

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));

        switch (dutyView)
        {
            case 0: DrawDutyLeaderboard(dutyStats); break;
            case 1: DrawRecentRuns(recentRuns); break;
            case 2: DrawBestRuns(dutyStats); break;
        }
    }

    private void DrawDutyLeaderboard(Dictionary<uint, DutyStatistics> dutyStats)
    {
        var selectedType = DutyTypes[Math.Clamp(dutyTypeFilter, 0, DutyTypes.Length - 1)];
        var filtered = selectedType == "全部"
            ? dutyStats
            : dutyStats.Where(d => d.Value.ContentType == selectedType).ToDictionary(k => k.Key, v => v.Value);

        if (filtered.Count == 0)
        {
            Theme.EmptyState(FontAwesomeIcon.Filter, $"暂无 {selectedType.ToLower()} 记录",
                "Pick a different content type above.");
            return;
        }

        ImGui.TextColored(Theme.TextFaint, "点击副本查看其最佳记录");
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        var tableHeight = ImGui.GetContentRegionAvail().Y - Theme.Px(6);
        using var table = ImRaii.Table("DutyStatsTable", 8,
            ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.Resizable,
            new Vector2(0, tableHeight));
        if (!table) return;

        ImGui.TableSetupColumn("副本", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("类型", ImGuiTableColumnFlags.WidthFixed, Theme.Px(120));
        ImGui.TableSetupColumn("次数", ImGuiTableColumnFlags.WidthFixed, Theme.Px(60));
        ImGui.TableSetupColumn("物品", ImGuiTableColumnFlags.WidthFixed, Theme.Px(70));
        ImGui.TableSetupColumn("每场", ImGuiTableColumnFlags.WidthFixed, Theme.Px(80));
        ImGui.TableSetupColumn("平均时间", ImGuiTableColumnFlags.WidthFixed, Theme.Px(85));
        ImGui.TableSetupColumn("最佳时间", ImGuiTableColumnFlags.WidthFixed, Theme.Px(85));
        ImGui.TableSetupColumn("最近一次", ImGuiTableColumnFlags.WidthFixed, Theme.Px(140));
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();

        foreach (var stat in dutyStats.Where(s => selectedType == "全部" || s.Value.ContentType == selectedType)
                     .OrderByDescending(s => s.Value.TotalAttempts))
        {
            ImGui.TableNextRow(ImGuiTableRowFlags.None, Theme.Px(30f));
            ImGui.TableNextColumn();

            var isSelected = selectedDutyId == stat.Key;
            ImGui.AlignTextToFramePadding();
            if (ImGui.Selectable($"##duty_{stat.Key}", isSelected, ImGuiSelectableFlags.SpanAllColumns))
            {
                selectedDutyId = stat.Key;
                dutyView = 2;
            }
            ImGui.SameLine(0, 0);
            ImGui.TextColored(isSelected ? Theme.GoldBright : Theme.Text, stat.Value.DutyName);

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, stat.Value.ContentType);

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, stat.Value.TotalAttempts.ToString("N0"));

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Good, stat.Value.TotalItemsObtained.ToString("N0"));

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, $"{stat.Value.AverageItemsPerRun:F1}");

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, $"{stat.Value.AverageTimeMinutes:F1}分");

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            if (stat.Value.FastestTimeMinutes < double.MaxValue)
                ImGui.TextColored(Theme.Crystal, $"{stat.Value.FastestTimeMinutes:F1}分");
            else
                ImGui.TextColored(Theme.TextFaint, "-");

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextFaint, stat.Value.LastAttempt.ToString("MM/dd HH:mm"));
        }
    }

    private void DrawRecentRuns(List<DutyRun> recentRuns)
    {
        var selectedType = DutyTypes[Math.Clamp(dutyTypeFilter, 0, DutyTypes.Length - 1)];
        var runs = selectedType == "全部" ? recentRuns : recentRuns.Where(r => r.ContentType == selectedType).ToList();

        if (runs.Count == 0)
        {
            Theme.EmptyState(FontAwesomeIcon.History, "暂无最近记录", "尚无符合此内容类型的记录。");
            return;
        }

        var tableHeight = ImGui.GetContentRegionAvail().Y - Theme.Px(6);
        using var table = ImRaii.Table("RecentRunsTable", 6,
            ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.Resizable,
            new Vector2(0, tableHeight));
        if (!table) return;

        ImGui.TableSetupColumn("时间", ImGuiTableColumnFlags.WidthFixed, Theme.Px(150));
        ImGui.TableSetupColumn("副本", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("类型", ImGuiTableColumnFlags.WidthFixed, Theme.Px(120));
        ImGui.TableSetupColumn("耗时", ImGuiTableColumnFlags.WidthFixed, Theme.Px(90));
        ImGui.TableSetupColumn("物品", ImGuiTableColumnFlags.WidthFixed, Theme.Px(70));
        ImGui.TableSetupColumn("HQ", ImGuiTableColumnFlags.WidthFixed, Theme.Px(60));
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();

        foreach (var run in runs)
        {
            ImGui.TableNextRow(ImGuiTableRowFlags.None, Theme.Px(30f));
            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, run.StartedAt.ToString("MM/dd HH:mm:ss"));

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, run.DutyName);

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, run.ContentType);

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            if (run.CompletedAt.HasValue)
                ImGui.TextColored(Theme.Crystal, $"{run.DurationMinutes:F1}分");
            else
                ImGui.TextColored(Theme.TextFaint, "已放弃");

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, run.ItemsObtained.ToString("N0"));

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            if (run.HQItemsObtained > 0)
                ImGui.TextColored(Theme.Warn, run.HQItemsObtained.ToString());
            else
                ImGui.TextColored(Theme.TextFaint, "-");
        }
    }

    private void DrawBestRuns(Dictionary<uint, DutyStatistics> dutyStats)
    {
        if (selectedDutyId == 0 || !dutyStats.TryGetValue(selectedDutyId, out var selectedStats))
        {
            Theme.EmptyState(FontAwesomeIcon.HandPointUp, "请先选择一个副本",
                "Choose one from the leaderboard to see its records.");
            return;
        }

        Theme.SectionHeader(selectedStats.DutyName, FontAwesomeIcon.Trophy);

        // Previously re-queried on every frame; now computed once per duty, off-thread.
        var runsKey = (selectedDutyId, itemCount);
        var dutyId = selectedDutyId;
        bestRunsAsync.Ensure(runsKey, () => plugin.HistoryService.GetBestRuns(dutyId, 20));
        fastestRunsAsync.Ensure(runsKey, () => plugin.HistoryService.GetFastestRuns(dutyId, 20));

        if (bestRunsAsync.IsFirstLoad || fastestRunsAsync.IsFirstLoad)
        {
            DrawLoading("Ranking your runs...");
            return;
        }

        var bestRuns = bestRunsAsync.Value ?? new List<DutyRun>();
        var fastestRuns = fastestRunsAsync.Value ?? new List<DutyRun>();

        var half = (ImGui.GetContentRegionAvail().X - Theme.Px(12)) / 2f;
        var height = ImGui.GetContentRegionAvail().Y - Theme.Px(10);

        using (Theme.Card("##MostItems", new Vector2(half, height), true, Theme.Gold))
        {
            Theme.IconText(FontAwesomeIcon.Gem, "物品最多", Theme.Gold);
            ImGui.Dummy(new Vector2(0, Theme.Px(6)));
            DrawRunRanking(bestRuns, run => run.ItemsObtained.ToString("N0"), run => $"{run.DurationMinutes:F1}分");
        }

        ImGui.SameLine(0, Theme.Px(12));

        using (Theme.Card("##Fastest", new Vector2(half, height), true, Theme.Crystal))
        {
            Theme.IconText(FontAwesomeIcon.Bolt, "最快通关", Theme.Crystal);
            ImGui.Dummy(new Vector2(0, Theme.Px(6)));
            DrawRunRanking(fastestRuns, run => $"{run.DurationMinutes:F1}分", run => $"{run.ItemsObtained} items");
        }
    }

    private static void DrawRunRanking(List<DutyRun> runs, Func<DutyRun, string> primary, Func<DutyRun, string> secondary)
    {
        if (runs.Count == 0)
        {
            ImGui.TextColored(Theme.TextFaint, "暂无已完成记录");
            return;
        }

        var rank = 1;
        foreach (var run in runs)
        {
            var medal = rank switch
            {
                1 => new Vector4(1.0f, 0.84f, 0.0f, 1f),
                2 => new Vector4(0.78f, 0.80f, 0.84f, 1f),
                3 => new Vector4(0.80f, 0.53f, 0.27f, 1f),
                _ => Theme.TextFaint,
            };

            ImGui.TextColored(medal, $"#{rank}");
            ImGui.SameLine(Theme.Px(40));
            ImGui.TextColored(Theme.Text, primary(run));
            ImGui.SameLine(Theme.Px(110));
            ImGui.TextColored(Theme.TextMuted, secondary(run));
            ImGui.SameLine(Theme.Px(200));
            ImGui.TextColored(Theme.TextFaint, run.StartedAt.ToString("MM/dd HH:mm"));

            rank++;
        }
    }

    // ==================================================================
    // ZONE FINDER
    // ==================================================================

    private void DrawZoneFinderTab()
    {
        Theme.Callout(FontAwesomeIcon.InfoCircle, "副本战斗内容",
            "支持地下城、讨伐战和大型任务（普通、零式和绝境）。野外区域和部分特殊内容没有掉落表记录。",
            Theme.Crystal);

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));

        ImGui.AlignTextToFramePadding();
        Theme.Icon(FontAwesomeIcon.Search, Theme.TextFaint);
        ImGui.SameLine(0, Theme.Px(8));
        ImGui.SetNextItemWidth(Theme.Px(320));
        if (ImGui.InputTextWithHint("##ZoneSearch", "沙斯塔夏、泰坦、亚历山大...", ref zoneSearchQuery, 100,
                ImGuiInputTextFlags.EnterReturnsTrue))
        {
            PerformZoneSearch();
        }

        ImGui.SameLine(0, Theme.Px(10));
        if (Theme.PrimaryButton("搜索", Theme.Px(new Vector2(110, 0))))
        {
            PerformZoneSearch();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));

        if (zoneSearchPerformed && zoneSearchResults.Count == 0)
        {
            Theme.EmptyState(FontAwesomeIcon.MapSigns, "未找到区域",
                "Try a shorter or differently spelled name.");
            return;
        }

        if (zoneSearchResults.Count == 0)
        {
            Theme.EmptyState(FontAwesomeIcon.Compass, "查询任意副本的战利品表",
                "Type a dungeon, trial or raid name and press Enter.");
            return;
        }

        ImGui.AlignTextToFramePadding();
        Theme.Badge($"{zoneSearchResults.Count} 个匹配", Theme.Crystal);
        ImGui.Dummy(new Vector2(0, Theme.Px(6)));

        var tableHeight = ImGui.GetContentRegionAvail().Y - Theme.Px(6);
        using var table = ImRaii.Table("ZoneSearchResultsTable", 4,
            ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerV,
            new Vector2(0, tableHeight));
        if (!table) return;

        ImGui.TableSetupColumn("区域", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("类型", ImGuiTableColumnFlags.WidthFixed, Theme.Px(140));
        ImGui.TableSetupColumn("品级", ImGuiTableColumnFlags.WidthFixed, Theme.Px(70));
        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, Theme.Px(130));
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();

        foreach (var result in zoneSearchResults)
        {
            ImGui.TableNextRow(ImGuiTableRowFlags.None, Theme.Px(32f));

            ImGui.TableSetColumnIndex(0);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, result.Name);

            ImGui.TableSetColumnIndex(1);
            ImGui.AlignTextToFramePadding();
            Theme.Badge(result.ContentType, Theme.Crystal);

            ImGui.TableSetColumnIndex(2);
            ImGui.AlignTextToFramePadding();
            if (result.ItemLevel > 0)
                ImGui.TextColored(Theme.Gold, $"i{result.ItemLevel}");
            else
                ImGui.TextColored(Theme.TextFaint, "-");

            ImGui.TableSetColumnIndex(3);
            if (Theme.GhostButton($"View loot##{result.ContentFinderConditionId}", Theme.Px(new Vector2(120, 0))))
            {
                plugin.LootTableWindow.IsOpen = true;
                LoadZoneLootTable(result.ContentFinderConditionId);
            }
        }
    }

    // ==================================================================
    // BLACKLIST
    // ==================================================================

    private void DrawBlacklistTab()
    {
        var config = plugin.ConfigService.Configuration;
        var blacklistedIds = config.BlacklistedItemIds ?? new List<uint>();

        if (blacklistedIds.Count == 0)
        {
            Theme.EmptyState(FontAwesomeIcon.EyeSlash, "黑名单为空",
                "在战利品列表中右键点击物品即可停止追踪。");
            return;
        }

        ImGui.AlignTextToFramePadding();
        Theme.Badge($"已隐藏 {blacklistedIds.Count} 件物品", Theme.Bad);

        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(ImGui.GetContentRegionAvail().X - 160, 0));
        if (Theme.DangerButton("清空黑名单", Theme.Px(new Vector2(160, 0))))
        {
            ImGui.OpenPopup("ConfirmClearBlacklist");
        }

        DrawConfirmPopup("ConfirmClearBlacklist",
            "Remove every item from the blacklist?",
            "They will start appearing in the loot list again.",
            "Yes, clear it",
            () =>
            {
                config.BlacklistedItemIds?.Clear();
                plugin.ConfigService.Save();
            });

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));

        var tableHeight = ImGui.GetContentRegionAvail().Y - Theme.Px(6);
        using var table = ImRaii.Table("BlacklistTable", 4,
            ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerV,
            new Vector2(0, tableHeight));
        if (!table) return;

        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, Theme.Px(40));
        ImGui.TableSetupColumn("物品", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("ID", ImGuiTableColumnFlags.WidthFixed, Theme.Px(90));
        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, Theme.Px(110));
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();

        var itemsToRemove = new List<uint>();

        foreach (var itemId in blacklistedIds.ToList())
        {
            var itemRow = Plugin.DataManager.GameData?.GetExcelSheet<Lumina.Excel.Sheets.Item>()?.GetRow(itemId);

            ImGui.TableNextRow(ImGuiTableRowFlags.None, Theme.Px(34f));

            ImGui.TableSetColumnIndex(0);
            if (itemRow.HasValue && itemRow.Value.Icon > 0)
            {
                DrawItemIcon(itemRow.Value.Icon, 28f);
            }
            else
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.TextFaint, "?");
            }

            ImGui.TableSetColumnIndex(1);
            ImGui.AlignTextToFramePadding();
            if (itemRow.HasValue)
            {
                var item = itemRow.Value;
                Theme.RarityGem(item.Rarity, 9f);
                ImGui.SameLine(0, Theme.Px(7));
                ImGui.TextColored(Theme.RarityColor(item.Rarity), item.Name.ExtractText());
            }
            else
            {
                ImGui.TextColored(Theme.TextMuted, "未知物品");
            }

            ImGui.TableSetColumnIndex(2);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextFaint, itemId.ToString());

            ImGui.TableSetColumnIndex(3);
            if (Theme.GhostButton($"Restore##Remove_{itemId}", Theme.Px(new Vector2(100, 0)), Theme.Good))
            {
                itemsToRemove.Add(itemId);
            }
        }

        foreach (var itemId in itemsToRemove)
        {
            config.BlacklistedItemIds?.Remove(itemId);
        }

        if (itemsToRemove.Count > 0)
        {
            plugin.ConfigService.Save();
        }
    }

    // ==================================================================
    // EXPORT
    // ==================================================================

    private void DrawExportTab()
    {
        var history = plugin.HistoryService.GetHistory();

        Theme.SectionHeader("你的收藏", FontAwesomeIcon.Database);

        var cardWidth = (ImGui.GetContentRegionAvail().X - Theme.Px(20)) / 3f;
        Theme.StatCard(FontAwesomeIcon.Gem, "历史物品数", history.TotalItemsObtained.ToString("N0"), Theme.Gold, cardWidth);
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.CalendarAlt, "记录天数", history.DailyStatistics.Count.ToString("N0"), Theme.Crystal, cardWidth);
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.Clock, "最后更新", history.LastUpdated.ToString("MM/dd HH:mm"), Theme.Good, cardWidth);

        ImGui.Dummy(new Vector2(0, Theme.Px(16)));
        Theme.SectionHeader("导出", FontAwesomeIcon.FileExport);
        ImGui.TextColored(Theme.TextMuted, "文件将写入你的“文档”文件夹。");
        ImGui.Dummy(new Vector2(0, Theme.Px(8)));

        if (Theme.PrimaryButton("导出为 JSON", Theme.Px(new Vector2(190, 34))))
        {
            var path = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                $"LootView_History_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            plugin.HistoryService.ExportToJson(path);
            Plugin.ChatGui.Print($"[LootView] History exported to: {path}");
        }
        ImGui.SameLine(0, Theme.Px(10));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextFaint, "包含所有字段的完整历史");

        ImGui.Dummy(new Vector2(0, Theme.Px(6)));

        if (Theme.GhostButton("导出为 CSV", Theme.Px(new Vector2(190, 34))))
        {
            var path = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                $"LootView_History_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            plugin.HistoryService.ExportToCsv(path);
            Plugin.ChatGui.Print($"[LootView] History exported to: {path}");
        }
        ImGui.SameLine(0, Theme.Px(10));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextFaint, "适合表格软件");

        ImGui.Dummy(new Vector2(0, Theme.Px(18)));
        Theme.SectionHeader("危险区域", FontAwesomeIcon.ExclamationTriangle);

        Theme.Callout(FontAwesomeIcon.Trash, "删除历史记录后无法恢复",
            "所有已记录的物品、副本记录和每日统计都将被永久删除。请先导出备份。",
            Theme.Bad);

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));

        if (Theme.DangerButton("删除所有历史记录", Theme.Px(new Vector2(200, 34))))
        {
            ImGui.OpenPopup("ConfirmClear");
        }

        DrawConfirmPopup("ConfirmClear",
            "Delete your entire loot history?",
            "This removes every item, duty run and statistic. It cannot be undone.",
            "Yes, delete everything",
            () =>
            {
                plugin.HistoryService.ClearAllHistory();
                InvalidateAll();
            });

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
    }

    private static void DrawConfirmPopup(string id, string title, string body, string confirmLabel, Action onConfirm)
    {
        using var style = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Theme.Px(new Vector2(18, 16)));
        var open = true;
        using var popup = ImRaii.PopupModal(id, ref open, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoTitleBar);
        if (!popup) return;

        Theme.IconText(FontAwesomeIcon.ExclamationTriangle, title, Theme.Warn);
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Theme.Px(360));
        ImGui.TextColored(Theme.TextMuted, body);
        ImGui.PopTextWrapPos();

        Theme.Rule(8f);

        if (Theme.DangerButton(confirmLabel, Theme.Px(new Vector2(210, 32))))
        {
            onConfirm();
            ImGui.CloseCurrentPopup();
        }

        ImGui.SameLine(0, Theme.Px(10));
        if (Theme.GhostButton("取消", Theme.Px(new Vector2(110, 32))))
        {
            ImGui.CloseCurrentPopup();
        }
    }

    // ==================================================================
    // HELPERS
    // ==================================================================

    /// <summary>Queues the overview/trends statistics for the selected date range.</summary>
    private void RequestOverviewStatistics()
    {
        DateTime? start = dateRangeOption == 3 ? null : statsStartDate;
        DateTime? end = dateRangeOption == 3 ? null : statsEndDate;

        statsAsync.Ensure((dateRangeOption, start, end, itemCount),
            () => plugin.HistoryService.CalculateStatistics(start, end));
    }

    /// <summary>Queues the two period snapshots the analytics tab compares.</summary>
    private void RequestComparisonStatistics()
    {
        var days = comparisonDays;
        var currentEnd = DateTime.Now;
        var currentStart = currentEnd.AddDays(-days);
        var previousEnd = currentStart;
        var previousStart = previousEnd.AddDays(-days);

        // The range endpoints move every frame, so the key uses the day count instead.
        currentPeriodAsync.Ensure((days, itemCount, "current"),
            () => plugin.HistoryService.CalculateStatistics(currentStart, currentEnd));
        previousPeriodAsync.Ensure((days, itemCount, "previous"),
            () => plugin.HistoryService.CalculateStatistics(previousStart, previousEnd));
    }

    /// <summary>Queues the duty leaderboard and the recent-run list.</summary>
    private void RequestDutyStatistics()
    {
        dutyStatsAsync.Ensure(itemCount, () => plugin.HistoryService.CalculateDutyStatistics()
            .Where(d => d.Value.ContentType != "Content Type 0")
            .ToDictionary(k => k.Key, v => v.Value));

        recentRunsAsync.Ensure(itemCount, () => plugin.HistoryService.GetRecentDutyRuns(50)
            .Where(r => r.ContentType != "Content Type 0")
            .ToList());
    }

    /// <summary>Queues the filtered, sorted history the browser tab pages through.</summary>
    private void RequestFilteredHistory()
    {
        var search = searchQuery;
        var rarity = filterRarity;
        var zone = filterZone;
        var hqOnly = filterHQOnly;
        var ownOnly = filterOwnLootOnly;
        var descending = sortDescending;
        var column = sortColumn;

        historyAsync.Ensure((search, rarity, zone, hqOnly, ownOnly, column, descending, itemCount), () =>
        {
            // Snapshot first: the list keeps growing on the game thread while we filter.
            IEnumerable<LootItem> items = plugin.HistoryService.SnapshotItems();

            if (!string.IsNullOrWhiteSpace(search))
                items = items.Where(i => i.ItemName.Contains(search, StringComparison.OrdinalIgnoreCase));
            if (rarity != 999)
                items = items.Where(i => i.Rarity == rarity);
            if (!string.IsNullOrWhiteSpace(zone))
                items = items.Where(i => i.ZoneName.Contains(zone, StringComparison.OrdinalIgnoreCase));
            if (hqOnly)
                items = items.Where(i => i.IsHQ);
            if (ownOnly)
                items = items.Where(i => i.IsOwnLoot);

            return column switch
            {
                "ItemName" => descending ? items.OrderByDescending(i => i.ItemName).ToList() : items.OrderBy(i => i.ItemName).ToList(),
                "稀有度" => descending ? items.OrderByDescending(i => i.Rarity).ToList() : items.OrderBy(i => i.Rarity).ToList(),
                "区域" => descending ? items.OrderByDescending(i => i.ZoneName).ToList() : items.OrderBy(i => i.ZoneName).ToList(),
                _ => descending ? items.OrderByDescending(i => i.Timestamp).ToList() : items.OrderBy(i => i.Timestamp).ToList()
            };
        });
    }

    /// <summary>Drops every cached result so the next frame recomputes from scratch.</summary>
    private void InvalidateAll()
    {
        statsAsync.Invalidate();
        historyAsync.Invalidate();
        currentPeriodAsync.Invalidate();
        previousPeriodAsync.Invalidate();
        dutyStatsAsync.Invalidate();
        recentRunsAsync.Invalidate();
        bestRunsAsync.Invalidate();
        fastestRunsAsync.Invalidate();
    }

    /// <summary>Full-panel placeholder for the first computation of a tab.</summary>
    private static void DrawLoading(string message)
    {
        var avail = ImGui.GetContentRegionAvail();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + Math.Max((avail.Y - Theme.Px(80f)) * 0.4f, Theme.Px(10f)));
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max((avail.X - Theme.Px(26f)) * 0.5f, 0));

        Theme.Spinner();

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.CenteredText(message, Theme.Text);
        Theme.CenteredText("完成前游戏会继续运行", Theme.TextFaint);
    }

    /// <summary>Inline hint that a refresh is running behind the results on screen.</summary>
    private static void DrawWorkingBadge()
    {
        var dots = new string('.', 1 + (int)(Theme.Time * 3f) % 3);
        ImGui.AlignTextToFramePadding();
        Theme.Badge($"更新中{dots}", Theme.Crystal);
    }

    private void UpdateDateRange()
    {
        var now = DateTime.Now;
        switch (dateRangeOption)
        {
            case 0: // Today
                statsStartDate = now.Date;
                statsEndDate = now;
                break;
            case 1: // This Week
                statsStartDate = now.Date.AddDays(-(int)now.DayOfWeek);
                statsEndDate = now;
                break;
            case 2: // This Month
                statsStartDate = new DateTime(now.Year, now.Month, 1);
                statsEndDate = now;
                break;
            case 3: // All Time - handled with nulls in the query
                break;
        }
    }

    /// <param name="size">Given at 100%, scaled here.</param>
    private void DrawItemIcon(uint iconId, float size = 24f)
    {
        size = Theme.Px(size);

        if (iconId == 0)
        {
            ImGui.Dummy(new Vector2(size, size));
            return;
        }

        if (!iconCache.TryGetValue(iconId, out var icon))
        {
            icon = Plugin.TextureProvider.GetFromGameIcon(new Dalamud.Interface.Textures.GameIconLookup(iconId));
            iconCache[iconId] = icon;
        }

        var wrap = icon?.GetWrapOrDefault();
        if (wrap != null)
        {
            ImGui.Image(wrap.Handle, new Vector2(size, size));
        }
        else
        {
            ImGui.Dummy(new Vector2(size, size));
        }
    }

    private void PerformZoneSearch()
    {
        zoneSearchResults.Clear();
        zoneSearchPerformed = true;

        if (string.IsNullOrWhiteSpace(zoneSearchQuery))
        {
            return;
        }

        var contentFinderSheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ContentFinderCondition>();
        if (contentFinderSheet == null) return;

        var query = zoneSearchQuery.ToLower();

        foreach (var cfc in contentFinderSheet)
        {
            if (cfc.RowId == 0 || cfc.Content.RowId == 0) continue;
            if (string.IsNullOrEmpty(cfc.Name.ToString())) continue;

            var name = cfc.Name.ToString();

            if (name.ToLower().Contains(query))
            {
                zoneSearchResults.Add(new ZoneSearchResult
                {
                    ContentFinderConditionId = cfc.RowId,
                    TerritoryId = cfc.TerritoryType.RowId,
                    Name = name,
                    ContentType = GetContentTypeName(cfc.ContentType.RowId),
                    ItemLevel = cfc.ItemLevelRequired
                });
            }
        }

        zoneSearchResults = zoneSearchResults.OrderBy(r => r.Name).ToList();

        Plugin.Log.Debug($"Zone search for '{zoneSearchQuery}' found {zoneSearchResults.Count} results");
    }

    private static string GetContentTypeName(uint contentTypeId)
    {
        return contentTypeId switch
        {
            2 => "地下城",
            4 => "讨伐战",
            5 => "大型任务",
            7 => "Quest Battle",
            9 => "Guildhest",
            16 => "深层迷宫",
            21 => "绝境战",
            26 => "多变迷宫",
            28 => "异闻迷宫",
            _ => "Other"
        };
    }

    private void LoadZoneLootTable(uint contentFinderConditionId)
    {
        Plugin.Log.Debug($"Loading loot table for ContentFinderCondition {contentFinderConditionId}");
        plugin.LootTableWindow.LoadZoneById(contentFinderConditionId);
    }

    private class ZoneSearchResult
    {
        public uint ContentFinderConditionId { get; set; }
        public uint TerritoryId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public ushort ItemLevel { get; set; }
    }

    public override void Dispose()
    {
        iconCache.Clear();
    }
}
