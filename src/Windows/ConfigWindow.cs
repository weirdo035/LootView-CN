using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using LootView.Services;
using LootView.UI;

namespace LootView.Windows;

public class ConfigWindow : Window
{
    private readonly Plugin plugin;
    private readonly ConfigurationService configService;

    private int section;

    private const string RepoUrl = "https://github.com/GitHixy/LootView";
    private const int ReportLineLimit = 200;

    // Diagnostics view state. The filtered list is rebuilt only when the log or the filter changes.
    private int logLevelFilter;
    private string logSearch = string.Empty;
    private bool logAutoScroll = true;
    private readonly HashSet<LogEntry> selectedLogLines = [];
    private List<LogEntry> visibleLogLines = [];
    private (int Revision, int Level, string Search) logViewKey = (-1, -1, string.Empty);
    private int scrolledRevision = -1;

    private static readonly (FontAwesomeIcon Icon, string Label, string Blurb)[] Sections =
    [
        (FontAwesomeIcon.SlidersH, "常规", "Window behaviour and what the tracker shows"),
        (FontAwesomeIcon.Crosshairs, "追踪", "Which loot events LootView listens for"),
        (FontAwesomeIcon.PaintBrush, "外观", "悬浮窗在屏幕上的显示方式"),
        (FontAwesomeIcon.Magic, "特效", "掉落特效与物品提示"),
        (FontAwesomeIcon.Database, "历史", "Long-term storage and statistics"),
        (FontAwesomeIcon.Bug, "诊断", "Logs, bug reports and feature ideas"),
        (FontAwesomeIcon.InfoCircle, "关于", "Version, links and support"),
    ];

    public ConfigWindow(Plugin plugin, ConfigurationService configService)
        : base("LootView Settings###LootViewConfig")
    {
        this.plugin = plugin;
        this.configService = configService;

        Size = new Vector2(660, 480);
        SizeConstraintMin = new Vector2(600, 420);
        SizeConstraintMax = new Vector2(1100, 900);
        WindowFlags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
    }

    protected override void DrawContents()
    {
        try
        {
            var config = configService.Configuration;
            BgAlpha = Math.Max(config.BackgroundAlpha, 0.85f);

            Theme.WindowHeader(FontAwesomeIcon.Cog, "设置", Sections[section].Blurb);

            var avail = ImGui.GetContentRegionAvail();
            var railWidth = Theme.Px(158f);

            DrawNavRail(new Vector2(railWidth, avail.Y));

            ImGui.SameLine(0, Theme.Px(12));

            using var pane = Theme.Region("##ConfigPane", new Vector2(0, avail.Y));
            if (!pane) return;

            switch (section)
            {
                case 0: DrawGeneral(); break;
                case 1: DrawTracking(); break;
                case 2: DrawAppearance(); break;
                case 3: DrawEffects(); break;
                case 4: DrawHistory(); break;
                case 5: DrawDiagnostics(); break;
                case 6: DrawAbout(); break;
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Error drawing config window");
            ImGui.TextColored(Theme.Bad, "绘制设置时出错。");
        }
    }

    private void DrawNavRail(Vector2 size)
    {
        var dl = ImGui.GetWindowDrawList();
        var origin = ImGui.GetCursorScreenPos();

        dl.AddRectFilled(origin, origin + size, Theme.U32(Theme.Panel, 0.55f), Theme.Radius);
        dl.AddRect(origin, origin + size, Theme.U32(Theme.Line, 0.8f), Theme.Radius, ImDrawFlags.None, 1f);

        using var child = Theme.Region("##ConfigNav", size);
        if (!child) return;

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        for (var i = 0; i < Sections.Length; i++)
        {
            var (icon, label, _) = Sections[i];
            var selected = section == i;

            var p = ImGui.GetCursorScreenPos();
            var inset = Theme.Px(4);
            var w = ImGui.GetContentRegionAvail().X - inset * 2;
            var h = Theme.Px(34f);

            ImGui.SetCursorScreenPos(new Vector2(p.X + inset, p.Y));
            if (ImGui.InvisibleButton($"##nav{i}", new Vector2(w, h)))
                section = i;

            var hovered = ImGui.IsItemHovered();
            var min = new Vector2(p.X + inset, p.Y);
            var max = new Vector2(p.X + inset + w, p.Y + h);

            if (selected)
            {
                dl.AddRectFilled(min, max, Theme.U32(Theme.Gold, 0.13f), Theme.Radius);
                dl.AddRectFilled(min, new Vector2(min.X + Theme.Px(2.5f), max.Y), Theme.U32(Theme.Gold, 0.95f), 1.5f);
            }
            else if (hovered)
            {
                dl.AddRectFilled(min, max, Theme.U32(Theme.Crystal, 0.12f), Theme.Radius);
            }

            var tint = selected ? Theme.GoldBright : hovered ? Theme.Text : Theme.TextMuted;

            using (ImRaii.PushFont(UiBuilder.IconFont))
            {
                var glyph = icon.ToIconString();
                var gs = ImGui.CalcTextSize(glyph);
                dl.AddText(new Vector2(min.X + Theme.Px(15) - gs.X * 0.5f, min.Y + (h - gs.Y) * 0.5f), Theme.U32(tint), glyph);
            }

            var ts = ImGui.CalcTextSize(label);
            dl.AddText(new Vector2(min.X + Theme.Px(30), min.Y + (h - ts.Y) * 0.5f), Theme.U32(tint), label);

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
        }
    }

    // ------------------------------------------------------------------
    // Sections
    // ------------------------------------------------------------------

    private void DrawGeneral()
    {
        var config = configService.Configuration;

        Theme.SectionHeader("启动", FontAwesomeIcon.PowerOff);

        var openOnLogin = config.OpenOnLogin;
        if (Theme.ToggleRow("登录时打开", ref openOnLogin,
                "登录游戏时自动打开战利品追踪器。"))
        {
            config.OpenOnLogin = openOnLogin;
            configService.Save();
        }

        var showOnDutyStart = config.ShowOnDutyStart;
        if (Theme.ToggleRow("进入副本时打开", ref showOnDutyStart,
                "进入副本时自动打开战利品追踪器。"))
        {
            config.ShowOnDutyStart = showOnDutyStart;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("内容", FontAwesomeIcon.ListUl);

        var showOnlyMyLoot = config.ShowOnlyOwnLoot;
        if (Theme.ToggleRow("仅显示我的战利品", ref showOnlyMyLoot,
                "隐藏队友拾取的所有物品。"))
        {
            config.ShowOnlyOwnLoot = showOnlyMyLoot;
            config.ShowOnlyMyLoot = showOnlyMyLoot;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.Text, "最大显示物品数");
        ImGui.SameLine(0, Theme.Px(6));
        Theme.HelpMarker("列表最多保留最近多少条掉落记录，超出后移除最旧的。");
        ImGui.SameLine(0, Theme.Px(14));

        var maxItems = config.MaxDisplayedItems;
        if (Theme.SliderInt("##MaxItems", ref maxItems, 10, 200, 210f))
        {
            config.MaxDisplayedItems = maxItems;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var showCurrencies = config.ShowCurrencyPanel;
        if (Theme.ToggleRow("货币抽屉", ref showCurrencies,
                "从战利品窗口旁滑出的抽屉，显示你持有的所有货币（从金币、神典石到票据和军票）、上限及周限制。可用工具栏的硬币按钮开关，也可脱离战利品窗口独立显示。"))
        {
            config.ShowCurrencyPanel = showCurrencies;
            configService.Save();
        }

        if (config.ShowCurrencyPanel)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            var currencyAlone = config.CurrencyAlone;
            if (Theme.ToggleRow("货币独立显示", ref currencyAlone,
                    "在独立小窗口中显示货币，而不是作为战利品窗口的抽屉，因此即使关闭战利品窗口也会留在屏幕上。拖动标题栏移动，拖动边缘调整大小。可用工具栏的硬币按钮或 /lv currencies 开关。"))
            {
                config.CurrencyAlone = currencyAlone;
                // Turning it on should show it straight away, wherever the drawer was.
                if (currencyAlone)
                    config.CurrencyPanelOpen = true;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            if (config.CurrencyAlone)
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.Text, "背景不透明度");
                ImGui.SameLine(0, Theme.Px(14));
                var opacity = (int)MathF.Round(config.CurrencyAloneOpacity * 100f);
                if (Theme.SliderInt("##CurrencyAloneOpacity", ref opacity, 0, 100, 140f))
                {
                    config.CurrencyAloneOpacity = opacity / 100f;
                    configService.Save();
                }
                ImGui.SameLine(0, Theme.Px(8));
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.TextMuted, "%");

                ImGui.Dummy(new Vector2(0, Theme.Px(2)));
                var currencyLocked = config.CurrencyAloneLocked;
                if (Theme.ToggleRow("锁定货币面板位置", ref currencyLocked,
                        "Pins the panel where it is, so it can't be dragged or resized by mistake."))
                {
                    config.CurrencyAloneLocked = currencyLocked;
                    configService.Save();
                }

                if (!config.CurrencyPanelOpen)
                {
                    ImGui.Dummy(new Vector2(0, Theme.Px(2)));
                    if (Theme.GhostButton("显示货币面板", Theme.Px(new Vector2(200, 28))))
                    {
                        config.CurrencyPanelOpen = true;
                        configService.Save();
                    }
                }
            }
            else
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.Text, "滑出时机");
                ImGui.SameLine(0, Theme.Px(14));

                var side = config.CurrencyPanelOnLeft ? 0 : 1;
                if (Theme.SegmentedControl("##CurrencySide", ref side, "左侧", "右侧"))
                {
                    config.CurrencyPanelOnLeft = side == 0;
                    configService.Save();
                }
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            ImGui.TextColored(Theme.TextFaint, "上下拖动货币可重新排序；右键点击可隐藏。");

            var hiddenCount = config.HiddenCurrencies.Count;
            var hasOrder = config.CurrencyOrder.Count > 0;
            if (hiddenCount > 0 || hasOrder)
            {
                ImGui.Dummy(new Vector2(0, Theme.Px(2)));
                if (hiddenCount > 0 && Theme.GhostButton($"显示隐藏的货币 ({hiddenCount})", Theme.Px(new Vector2(230, 28))))
                    plugin.LootWindow.Currencies.ShowHidden();
                if (hiddenCount > 0 && hasOrder)
                    ImGui.SameLine(0, Theme.Px(10));
                if (hasOrder && Theme.GhostButton("重置顺序", Theme.Px(new Vector2(130, 28))))
                    plugin.LootWindow.Currencies.ResetOrder();
            }
            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var jarView = config.LootJarView;
        if (Theme.ToggleRow("战利品罐", ref jarView,
                "掉落物不再显示为列表，而是落入玻璃罐中。重复掉落会合并到已有物品，货币和水晶会像带标签的沙子一样沉淀。可用工具栏的罐子按钮切换。"))
        {
            config.LootJarView = jarView;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        if (Theme.GhostButton("预览战利品罐", Theme.Px(new Vector2(170, 28))))
            plugin.LootWindow.PreviewJar();
        ImGui.SameLine(0, Theme.Px(10));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextFaint, "将示例掉落倒入罐子。不会添加到你的战利品记录。");

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var jarAlone = config.JarAlone;
        if (Theme.ToggleRow("罐子独立显示", ref jarAlone,
                "将罐子单独留在屏幕上，仅显示玻璃罐而不带战利品窗口。拖动周围空白处移动，拖动边缘调整大小。内容与战利品列表同步，清空列表即清空罐子。无事件时淡出，有掉落时浮现。当战利品窗口显示罐子时，它会自动让位。"))
        {
            config.JarAlone = jarAlone;
            configService.Save();
        }

        if (config.JarAlone)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "空闲时淡出至");
            ImGui.SameLine(0, Theme.Px(14));
            var opacity = (int)MathF.Round(config.JarAloneIdleOpacity * 100f);
            if (Theme.SliderInt("##JarAloneOpacity", ref opacity, 0, 100, 140f))
            {
                config.JarAloneIdleOpacity = opacity / 100f;
                configService.Save();
            }
            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "% 可见度");

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            var jarLocked = config.JarAloneLocked;
            if (Theme.ToggleRow("锁定罐子位置", ref jarLocked,
                    "Pins the jar where it is, so grabbing a token never drags or resizes it by mistake."))
            {
                config.JarAloneLocked = jarLocked;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            if (Theme.GhostButton("单独预览罐子", Theme.Px(new Vector2(190, 28))))
                plugin.LootJarOverlay.Preview();
            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        var showTicker = config.ShowTicker;
        if (Theme.ToggleRow("滚动条", ref showTicker,
                "新掉落物会滑入一条细长条中，停留几秒后淡出。可拖到任意位置：屏幕偏下时新掉落从底部进入，偏上时从顶部进入，并贴近较近的一侧。重复掉落会在同一行累加。可用战利品窗口工具栏的箭头按钮最小化到此滚动条。打开这些设置时你可以看到它以调整位置。"))
        {
            config.ShowTicker = showTicker;
            configService.Save();
        }

        if (config.ShowTicker)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            var withWindow = config.TickerWithWindowOpen;
            if (Theme.ToggleRow("战利品窗口打开时也显示", ref withWindow,
                    "默认情况下滚动条会替代战利品窗口，并在打开战利品窗口时隐藏。开启此项可在窗口打开时也保持滚动条运行。"))
            {
                config.TickerWithWindowOpen = withWindow;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "每个掉落停留");
            ImGui.SameLine(0, Theme.Px(14));
            var seconds = config.TickerSeconds;
            if (Theme.SliderInt("##TickerSeconds", ref seconds, 3, 30, 140f))
            {
                config.TickerSeconds = seconds;
                configService.Save();
            }
            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "秒");

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "最多显示");
            ImGui.SameLine(0, Theme.Px(14));
            var tickerRows = config.TickerRows;
            if (Theme.SliderInt("##TickerRows", ref tickerRows, 1, 10, 140f))
            {
                config.TickerRows = tickerRows;
                configService.Save();
            }
            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "行");

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            if (Theme.GhostButton("预览滚动条", Theme.Px(new Vector2(170, 28))))
                plugin.LootTicker.Preview();
            ImGui.SameLine(0, Theme.Px(8));
            if (Theme.GhostButton("重置滚动条位置", Theme.Px(new Vector2(170, 28))))
            {
                config.TickerX = 0.82f;
                config.TickerY = 0.72f;
                configService.Save();
            }
            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("集成", FontAwesomeIcon.PlugCircleBolt);

        var showDtrBar = config.ShowDtrBar;
        if (Theme.ToggleRow("服务器信息栏按钮", ref showDtrBar,
                "在服务器名称旁添加一个 LootView 条目。点击可切换悬浮窗。"))
        {
            config.ShowDtrBar = showDtrBar;
            configService.Save();
            plugin.UpdateDtrBarVisibility(showDtrBar);
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("市场价格", FontAwesomeIcon.Coins);

        var enablePrices = config.EnableMarketPrices;
        if (Theme.ToggleRow("估算战利品价值", ref enablePrices,
                "在列表上方显示实时市场价值，按你的主服务器定价。仅查询可出售物品。"))
        {
            config.EnableMarketPrices = enablePrices;
            configService.Save();
        }

        if (config.EnableMarketPrices)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(6)));
            var world = plugin.MarketPriceService.WorldName;
            Theme.Callout(FontAwesomeIcon.CloudDownloadAlt, "由 Universalis 提供支持",
                (world is null
                    ? "Prices come from universalis.app, for the world your character is from. "
                    : $"Prices come from universalis.app, for {world}. ") +
                "价格来自众包数据，缓存 30 分钟，不含 5% 市场交易税。",
                Theme.Crystal);

            ImGui.Dummy(new Vector2(0, Theme.Px(8)));
            if (Theme.GhostButton("刷新价格", Theme.Px(new Vector2(150, 30))))
            {
                plugin.MarketPriceService.ClearCache();
            }
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.Terminal, "聊天命令",
            "/lv 切换悬浮窗  ·  /lv config 打开此窗口", Theme.Crystal);
    }

    private void DrawTracking()
    {
        var config = configService.Configuration;

        Theme.SectionHeader("来源", FontAwesomeIcon.Crosshairs);

        var trackPartyLoot = config.TrackAllPartyLoot;
        if (Theme.ToggleRow("追踪队伍战利品", ref trackPartyLoot,
                "记录队友获得的物品，而不仅是你自己的。"))
        {
            config.TrackAllPartyLoot = trackPartyLoot;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("需求 / 贪婪", FontAwesomeIcon.Dice);

        var enableRollTracking = config.EnableRollTracking;
        if (Theme.ToggleRow("显示掷骰窗口", ref enableRollTracking,
                "实时显示所有需求/贪婪掷骰及获胜者。如果不想要掷骰时的弹窗可关闭。"))
        {
            config.EnableRollTracking = enableRollTracking;
            configService.Save();

            if (!enableRollTracking)
            {
                plugin.LootTracker.ClearAllRolls();
            }
        }

        if (config.EnableRollTracking)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "保留结果时长");
            ImGui.SameLine(0, Theme.Px(6));
            Theme.HelpMarker("分配完成的物品在掷骰窗口中保留多少秒后消失。");
            ImGui.SameLine(0, Theme.Px(14));

            var resultSeconds = config.RollResultSeconds;
            if (Theme.SliderInt("##RollResultSeconds", ref resultSeconds, 5, 120, 210f))
            {
                config.RollResultSeconds = resultSeconds;
                configService.Save();
            }

            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "秒");

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            if (Theme.GhostButton("预览掷骰窗口", Theme.Px(new Vector2(170, 28))))
                plugin.RollWindow.ShowPreview();
            ImGui.SameLine(0, Theme.Px(10));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextFaint, "示例物品用于检查布局。不会发送到游戏。");

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            var showRollButtons = config.ShowRollButtons;
            if (Theme.ToggleRow("需求 / 贪婪 / 放弃按钮", ref showRollButtons,
                    "直接从掷骰窗口掷骰。仅提供游戏允许你对每件物品做出的选择，每次点击发送一次掷骰，与游戏原生窗口完全一致。"))
            {
                config.ShowRollButtons = showRollButtons;
                configService.Save();
            }

            if (config.ShowRollButtons && !plugin.LootTracker.CanRollFromWindow)
            {
                ImGui.TextColored(Theme.Warn, "此游戏版本不可用 - LootView 需要更新。");
            }

            if (config.ShowRollButtons)
            {
                ImGui.Dummy(new Vector2(0, Theme.Px(4)));
                var hideNative = config.HideNativeRollWindow;
                if (Theme.ToggleRow("隐藏游戏原生的需求/贪婪窗口", ref hideNative,
                        "隐藏游戏自带的战利品窗口，让你所有掷骰都在 LootView 中完成。 窗口仍然存在：需要时可通过掷骰面板标题栏的按钮将其恢复。"))
                {
                    config.HideNativeRollWindow = hideNative;
                    configService.Save();
                    plugin.NativeLootWindow.Refresh();
                }
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            var closeWhenDone = config.CloseRollsWhenDone;
            if (Theme.ToggleRow("全部掷骰后关闭", ref closeWhenDone,
                    "对所有待选物品做出需求、贪婪或放弃选择后，掷骰窗口将关闭，而不是等待 其他人。有新物品掉落时它会自动重新打开。"))
            {
                config.CloseRollsWhenDone = closeWhenDone;
                configService.Save();
                if (!closeWhenDone)
                    plugin.RollWindow.RestoreIfDismissed();
            }

            if (config.CloseRollsWhenDone)
            {
                ImGui.Dummy(new Vector2(0, Theme.Px(4)));
                var reopenForResults = config.ReopenRollsForResults;
                if (Theme.ToggleRow("重新打开以显示结果", ref reopenForResults,
                        "Brings the roll window back when an item is resolved, so you see who got it, then closes it again. Off, the window stays closed until the next drop."))
                {
                    config.ReopenRollsForResults = reopenForResults;
                    configService.Save();
                }
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            var animateReveal = config.AnimateRollReveal;
            if (Theme.ToggleRow("骰子揭晓动画", ref animateReveal,
                    "物品结算时，所有人的点数会从零开始一起滚动并停在各自的数字上。点数最低的最先停下，最后一个仍在滚动的将夺魁。"))
            {
                config.AnimateRollReveal = animateReveal;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            var chimeOnLost = config.ChimeOnLostRoll;
            if (Theme.ToggleRow("他人获得物品时提示音", ref chimeOnLost,
                    "游戏只在你赢得物品时播放胜利音效，未赢得时则没有声音。此项会为他人获得或无人获得的物品添加柔和的二音提示音。音量跟随游戏主音量和系统音量及静音设置。"))
            {
                config.ChimeOnLostRoll = chimeOnLost;
                configService.Save();
            }

            if (config.ChimeOnLostRoll)
            {
                ImGui.Dummy(new Vector2(0, Theme.Px(4)));
                ImGui.Indent(Theme.Px(10));
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.Text, "音量");
                ImGui.SameLine(0, Theme.Px(14));

                var volume = (int)MathF.Round(config.ChimeVolume * 100f);
                if (Theme.SliderInt("##ChimeVolume", ref volume, 5, 100))
                {
                    config.ChimeVolume = volume / 100f;
                    configService.Save();
                }

                ImGui.SameLine(0, Theme.Px(10));
                if (Theme.GhostButton("播放", Theme.Px(new Vector2(70, 0))))
                    plugin.RollWindow.TestChime();
                ImGui.Unindent(Theme.Px(10));
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(8)));
            DrawRollPriority();

            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.Ban, "黑名单",
            "在战利品列表中右键点击任意物品即可停止追踪它。可在“统计与历史 → 黑名单”中管理完整列表。",
            Theme.Warn);

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        if (Theme.GhostButton("打开黑名单", Theme.Px(new Vector2(160, 30))))
        {
            plugin.StatisticsWindow.IsOpen = true;
        }
    }

    /// <summary>
    /// The kinds of item the roll window lists first. Rows are dragged up or down like the currencies,
    /// with buttons for the same moves; categories are added from a menu and removed with the cross.
    /// </summary>
    private void DrawRollPriority()
    {
        var config = configService.Configuration;
        var order = config.RollPriorityOrder;

        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.Text, "优先物品");
        ImGui.SameLine(0, Theme.Px(6));
        Theme.HelpMarker("在掷骰窗口中优先列出的物品类别，按此顺序排列。仍需你选择的物品 始终保持在结果和等待他人处理的物品上方；优先级仅在各自分组内部排序。");

        if (order.Count == 0)
            ImGui.TextColored(Theme.TextFaint, "未设置优先级：物品按掷骰结束时间排序。");
        else
            ImGui.TextColored(Theme.TextFaint, "上下拖动类别可重新排序。");

        ImGui.Dummy(new Vector2(0, Theme.Px(2)));

        var width = Math.Min(ImGui.GetContentRegionAvail().X, Theme.Px(380f));
        var rowHeight = Math.Max(Theme.Px(30f), ImGui.GetTextLineHeight() + Theme.Px(12f));
        var buttonSize = rowHeight - Theme.Px(6f);
        var dl = ImGui.GetWindowDrawList();

        (int From, int To)? move = null;
        var remove = -1;

        for (var i = 0; i < order.Count; i++)
        {
            var category = order[i];
            var rowMin = ImGui.GetCursorScreenPos();
            var rowMax = rowMin + new Vector2(width, rowHeight);
            // The buttons on the right sit outside the drag handle, so a click on them never starts a drag.
            var buttonsWidth = 3 * buttonSize + 2 * Theme.Px(4f) + Theme.Px(6f);
            var handleWidth = width - buttonsWidth;

            ImGui.PushID($"prio_{category}");
            ImGui.InvisibleButton("##row", new Vector2(handleWidth, rowHeight));
            var hovered = ImGui.IsItemHovered();
            var dragging = ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 3f);
            if (dragging)
            {
                var mouseY = ImGui.GetMousePos().Y;
                var next = mouseY < rowMin.Y ? i - 1 : mouseY > rowMax.Y ? i + 1 : i;
                if (next != i && next >= 0 && next < order.Count)
                    move = (i, next);
            }

            var bg = dragging ? Theme.U32(Theme.Gold, 0.12f)
                   : hovered ? Theme.U32(Theme.SurfaceHover, 0.7f)
                   : Theme.U32(Theme.Surface, 0.6f);
            dl.AddRectFilled(rowMin, rowMax, bg, Theme.Radius);
            dl.AddRect(rowMin, rowMax, dragging ? Theme.U32(Theme.Gold, 0.6f) : Theme.U32(Theme.Line), Theme.Radius, ImDrawFlags.None, 1f);

            var textY = rowMin.Y + (rowHeight - ImGui.GetTextLineHeight()) * 0.5f;
            dl.AddText(new Vector2(rowMin.X + Theme.Px(10f), textY), Theme.U32(Theme.GoldBright), $"{i + 1}.");
            Theme.ClipText(dl, new Vector2(rowMin.X + Theme.Px(34f), textY), handleWidth - Theme.Px(40f),
                Services.RollPriority.Label(category), Theme.U32(Theme.Text));

            // IconButton takes its size at 100% and scales it itself.
            var size = buttonSize / Theme.Px(1f);
            var buttonY = rowMin.Y + (rowHeight - buttonSize) * 0.5f;
            ImGui.SetCursorScreenPos(new Vector2(rowMin.X + handleWidth + Theme.Px(6f), buttonY));
            if (Theme.IconButton("##up", FontAwesomeIcon.ArrowUp, "Move up", size: size) && i > 0)
                move = (i, i - 1);
            ImGui.SameLine(0, Theme.Px(4f));
            if (Theme.IconButton("##down", FontAwesomeIcon.ArrowDown, "Move down", size: size) && i < order.Count - 1)
                move = (i, i + 1);
            ImGui.SameLine(0, Theme.Px(4f));
            if (Theme.IconButton("##remove", FontAwesomeIcon.Times, "Remove", Theme.Bad, size: size))
                remove = i;

            ImGui.SetCursorScreenPos(new Vector2(rowMin.X, rowMax.Y + Theme.Px(4f)));
            ImGui.PopID();
        }

        if (move is { } m)
        {
            (order[m.From], order[m.To]) = (order[m.To], order[m.From]);
            configService.Save();
        }
        else if (remove >= 0)
        {
            order.RemoveAt(remove);
            configService.Save();
        }

        var missing = Services.RollPriority.All.Where(c => !order.Contains(c)).ToList();
        if (missing.Count > 0)
        {
            if (Theme.GhostButton("添加类别", Theme.Px(new Vector2(150, 28))))
                ImGui.OpenPopup("##AddRollPriority");

            if (ImGui.BeginPopup("##AddRollPriority"))
            {
                foreach (var category in missing)
                {
                    if (ImGui.MenuItem(Services.RollPriority.Label(category)))
                    {
                        order.Add(category);
                        configService.Save();
                    }
                }
                ImGui.EndPopup();
            }
        }

        if (order.Count > 0)
        {
            if (missing.Count > 0)
                ImGui.SameLine(0, Theme.Px(10));
            if (Theme.GhostButton("清空", Theme.Px(new Vector2(100, 28))))
            {
                order.Clear();
                configService.Save();
            }
        }
    }

    private void DrawAppearance()
    {
        var config = configService.Configuration;

        Theme.SectionHeader("窗口", FontAwesomeIcon.WindowMaximize);

        var lockPos = config.LockWindowPosition;
        if (Theme.ToggleRow("锁定位置和大小", ref lockPos,
                "将悬浮窗固定到位，防止意外拖动或调整大小。"))
        {
            config.LockWindowPosition = lockPos;
            config.LockWindowSize = lockPos;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.Text, "战利品窗口缩放");
        ImGui.SameLine(0, Theme.Px(6));
        Theme.HelpMarker("缩放战利品窗口和货币抽屉中的所有内容：文字、行、图标和按钮。 窗口会随之调整大小。");
        ImGui.SameLine(0, Theme.Px(14));

        var scalePercent = (int)MathF.Round(config.LootWindowScale * 100f);
        if (Theme.SliderInt("##LootWindowScale", ref scalePercent,
                (int)(LootWindow.MinScale * 100), (int)(LootWindow.MaxScale * 100), 210f))
        {
            config.LootWindowScale = scalePercent / 100f;
            configService.Save();
        }

        ImGui.SameLine(0, Theme.Px(8));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, "%");

        if (Math.Abs(config.LootWindowScale - 1f) > 0.001f)
        {
            ImGui.SameLine(0, Theme.Px(10));
            if (Theme.GhostButton("重置", Theme.Px(new Vector2(60, 0))))
            {
                config.LootWindowScale = 1f;
                configService.Save();
            }
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("透明度", FontAwesomeIcon.Adjust);

        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.Text, "背景不透明度");
        ImGui.SameLine(0, Theme.Px(14));

        var bgAlpha = config.BackgroundAlpha;
        if (Theme.Slider("##BgAlpha", ref bgAlpha, 0.0f, 1.0f, "%.2f", 210f))
        {
            config.BackgroundAlpha = bgAlpha;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.TextColored(Theme.TextFaint, "预览");
        ImGui.Dummy(new Vector2(0, Theme.Px(2)));
        DrawOpacityPreview(bgAlpha);

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.Palette, "稀有度颜色",
            "物品名称使用游戏自带的稀有度配色：白、绿、蓝、紫和粉。",
            Theme.Crystal);

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        DrawRarityLegend();
    }

    private static void DrawOpacityPreview(float alpha)
    {
        var dl = ImGui.GetWindowDrawList();
        var p = ImGui.GetCursorScreenPos();
        var w = Math.Min(ImGui.GetContentRegionAvail().X, Theme.Px(300f));
        var h = Theme.Px(46f);
        var max = new Vector2(p.X + w, p.Y + h);

        // Checkerboard so the alpha is actually legible.
        var cell = Theme.Px(8f);
        for (var y = 0f; y < h; y += cell)
        {
            for (var x = 0f; x < w; x += cell)
            {
                var odd = ((int)(x / cell) + (int)(y / cell)) % 2 == 1;
                dl.AddRectFilled(
                    new Vector2(p.X + x, p.Y + y),
                    new Vector2(Math.Min(p.X + x + cell, max.X), Math.Min(p.Y + y + cell, max.Y)),
                    Theme.U32(odd ? Theme.Line : Theme.Panel, 0.9f));
            }
        }

        dl.AddRectFilled(p, max, Theme.U32(Theme.Ink, alpha), Theme.Radius);
        dl.AddRect(p, max, Theme.U32(Theme.Line), Theme.Radius, ImDrawFlags.None, 1f);
        dl.AddText(new Vector2(p.X + Theme.Px(12), p.Y + h * 0.5f - ImGui.GetTextLineHeight() * 0.5f),
            Theme.U32(Theme.Text), "示例战利品行");

        ImGui.Dummy(new Vector2(w, h));
    }

    private static void DrawRarityLegend()
    {
        uint[] rarities = [1, 2, 3, 4, 7];
        foreach (var r in rarities)
        {
            Theme.RarityGem(r, 10f);
            ImGui.SameLine(0, Theme.Px(5));
            ImGui.TextColored(Theme.RarityColor(r), Theme.RarityName(r));
            ImGui.SameLine(0, Theme.Px(14));
        }
        ImGui.NewLine();
    }

    private void DrawEffects()
    {
        var config = configService.Configuration;

        Theme.SectionHeader("提示框", FontAwesomeIcon.CommentDots);

        var showTooltips = config.ShowTooltips;
        if (Theme.ToggleRow("显示物品提示框", ref showTooltips,
                "悬停物品可查看其物品等级、职业、属性、加成、魔晶石孔位、描述和市场价格。"))
        {
            config.ShowTooltips = showTooltips;
            configService.Save();
        }

        var showUnlockStatus = config.ShowUnlockStatus;
        if (Theme.ToggleRow("标记已拥有的收藏品", ref showUnlockStatus,
                "宠物、坐骑、乐谱、九宫幻卡、动作、发型、肖像框及其他收藏品会在图标上显示标记：已解锁显示对勾，未解锁显示金星。"))
        {
            config.ShowUnlockStatus = showUnlockStatus;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("掉落特效", FontAwesomeIcon.Magic);

        var enableParticles = config.EnableParticleEffects;
        if (Theme.ToggleRow("粒子特效", ref enableParticles,
                "物品掉落时绽放光芒，颜色随稀有度变化。"))
        {
            config.EnableParticleEffects = enableParticles;
            configService.Save();
        }

        if (config.EnableParticleEffects)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(6)));
            ImGui.Indent(Theme.Px(10));

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "强度");
            ImGui.SameLine(0, Theme.Px(6));
            Theme.HelpMarker("调整每次掉落生成的粒子数量。0 为最少，2 为最多。");
            ImGui.SameLine(0, Theme.Px(14));

            var particleIntensity = config.ParticleIntensity;
            if (Theme.Slider("##ParticleIntensity", ref particleIntensity, 0.0f, 2.0f, "%.1f", 210f))
            {
                config.ParticleIntensity = particleIntensity;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            Theme.Meter(config.ParticleIntensity / 2f, Theme.Px(210f), 6f,
                config.ParticleIntensity > 1.4f ? Theme.Warn : Theme.Gold);

            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("最优队员推荐", FontAwesomeIcon.Medal);

        var showCommendationBanner = config.ShowCommendationBanner;
        if (Theme.ToggleRow("最优队员推荐横幅", ref showCommendationBanner,
                "每当其他玩家给予你赞美时，在屏幕顶部显示大型横幅并展示最新总数。"))
        {
            config.ShowCommendationBanner = showCommendationBanner;
            configService.Save();
        }

        if (config.ShowCommendationBanner)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "横幅大小");
            ImGui.SameLine(0, Theme.Px(14));

            var bannerPercent = (int)MathF.Round(config.CommendationBannerScale * 100f);
            if (Theme.SliderInt("##CommendationBannerScale", ref bannerPercent,
                    (int)(CommendationBanner.MinScale * 100), (int)(CommendationBanner.MaxScale * 100), 210f))
            {
                config.CommendationBannerScale = bannerPercent / 100f;
                configService.Save();
            }

            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "%");

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            if (Theme.GhostButton("预览", Theme.Px(new Vector2(110, 28))))
                plugin.CommendationBanner.Preview();
            ImGui.SameLine(0, Theme.Px(10));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextFaint, "显示时再次点击可查看计数");

            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.Feather, "性能",
            "特效完全绘制在悬浮窗内，不会触碰游戏渲染器。如果帧时间紧张，请降低强度。",
            Theme.Crystal);
    }

    private void DrawHistory()
    {
        var config = configService.Configuration;
        var history = plugin.HistoryService.GetHistory();

        Theme.SectionHeader("存储", FontAwesomeIcon.Database);

        var enableHistory = config.EnableHistoryTracking;
        if (Theme.ToggleRow("保留永久历史记录", ref enableHistory,
                "将每个追踪的物品保存到磁盘，使统计在重启后依然保留。"))
        {
            config.EnableHistoryTracking = enableHistory;
            configService.Save();
        }

        if (config.EnableHistoryTracking)
        {
            ImGui.Indent(Theme.Px(10));

            var autoSave = config.EnableHistoryAutoSave;
            if (Theme.ToggleRow("每 5 分钟自动保存", ref autoSave,
                    "定期将历史记录写入磁盘，而不仅是在登出时写入。"))
            {
                config.EnableHistoryAutoSave = autoSave;
                configService.Save();
            }

            var saveOnClear = config.SaveToHistoryOnClear;
            if (Theme.ToggleRow("清空时保存到历史", ref saveOnClear,
                    "在点击清空按钮清除前，先将当前列表推入历史记录。"))
            {
                config.SaveToHistoryOnClear = saveOnClear;
                configService.Save();
            }

            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.SectionHeader("收藏", FontAwesomeIcon.ChartPie);

        var cardWidth = Math.Min((ImGui.GetContentRegionAvail().X - Theme.Px(10)) / 2f, Theme.Px(220f));
        Theme.StatCard(FontAwesomeIcon.Gem, "已追踪物品", history.TotalItemsObtained.ToString("N0"), Theme.Gold, cardWidth);
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.CalendarAlt, "记录天数", history.DailyStatistics.Count.ToString("N0"), Theme.Crystal, cardWidth);

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));
        if (Theme.PrimaryButton("打开统计与历史", Theme.Px(new Vector2(220, 32))))
        {
            plugin.StatisticsWindow.IsOpen = true;
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.ShieldAlt, "你的数据保存在本地",
            "历史记录保存在你的 Dalamud 配置文件夹中，绝不会上传。可在“统计与历史 → 导出”中导出。",
            Theme.Good);
    }

    /// <summary>How loot is being read, and on English clients a way back to the old chat reader.</summary>
    private void DrawDetection()
    {
        var config = configService.Configuration;
        var isEnglish = Plugin.ClientState.ClientLanguage == Dalamud.Game.ClientLanguage.English;

        Theme.SectionHeader("检测", FontAwesomeIcon.Language);

        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Math.Min(ImGui.GetContentRegionAvail().X, Theme.Px(520f)));
        ImGui.TextColored(Theme.TextMuted, plugin.LootTracker.UsesLogMessages
            ? $"游戏语言：{Plugin.ClientState.ClientLanguage}。战利品通过游戏日志消息读取，在所有语言下工作方式相同。"
            : $"Game language: {Plugin.ClientState.ClientLanguage}. Loot is read with the old English chat reader.");
        ImGui.PopTextWrapPos();

        if (!isEnglish)
            return;

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var legacy = config.UseLegacyChatReader;
        if (Theme.ToggleRow("使用旧版英文聊天读取器", ref legacy,
                "Only if drops or rolls go missing: reads loot from the English chat text, the way LootView did before 1.6.0. Please report what went missing so it can be fixed."))
        {
            config.UseLegacyChatReader = legacy;
            configService.Save();
        }
    }

    private void DrawDiagnostics()
    {
        Theme.SectionHeader("反馈", FontAwesomeIcon.CommentDots);

        Theme.Callout(FontAwesomeIcon.Bug, "遇到问题？",
            "1. 再次复现该问题，然后回到此页面。\n2. 点击“复制报告”。它会复制你的 LootView 版本、部分设置和下方日志。如果只想分享部分内容，请先点击选中对应行。\n3. 点击“报告错误”，说明你做了什么、预期结果以及实际发生了什么，然后将报告粘贴到问题中。",
            Theme.Warn);

        ImGui.Dummy(new Vector2(0, Theme.Px(6)));
        Theme.Callout(FontAwesomeIcon.Lightbulb, "有想法？",
            "问题列表也用于提交功能请求。点击“建议功能”，描述你希望 LootView 做什么以及它如何帮助到你。无需日志。\n如果有简单问题，或想先讨论想法，请加入 LootView 的 Discord。",
            Theme.Crystal);

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        if (Theme.PrimaryButton("报告错误", Theme.Px(new Vector2(140, 32))))
            OpenUrl(NewIssueUrl("bug", "[Bug] ",
                "**What happened?**\n\n\n**What did you expect?**\n\n\n**Steps to reproduce**\n1. \n\n**Diagnostics report**\n<!-- Settings → Diagnostics → Copy report, then paste here -->\n"));

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.GhostButton("建议功能", Theme.Px(new Vector2(150, 32)), Theme.Crystal))
            OpenUrl(NewIssueUrl("enhancement", "[Feature] ",
                "**What would you like LootView to do?**\n\n\n**How would it help you?**\n\n"));

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.GhostButton("查看问题列表", Theme.Px(new Vector2(120, 32))))
            OpenUrl($"{RepoUrl}/issues");

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.GhostButton("Discord", Theme.Px(new Vector2(100, 32)), Theme.DiscordBlurple))
            OpenUrl(Plugin.DiscordUrl);

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));
        DrawDetection();

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));
        Theme.SectionHeader("日志", FontAwesomeIcon.Terminal);

        RefreshLogView();

        if (Theme.SegmentedControl("##LogLevel", ref logLevelFilter, "All", "Info", "Warnings", "Errors"))
            RefreshLogView();

        ImGui.SameLine(0, Theme.Px(10));
        ImGui.SetNextItemWidth(Math.Max(ImGui.GetContentRegionAvail().X, Theme.Px(120f)));
        if (ImGui.InputTextWithHint("##LogSearch", "筛选日志行", ref logSearch, 100))
            RefreshLogView();

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var copyLabel = selectedLogLines.Count > 0 ? $"复制报告 ({selectedLogLines.Count})" : "复制报告";
        if (Theme.PrimaryButton(copyLabel, Theme.Px(new Vector2(150, 30))))
        {
            ImGui.SetClipboardText(BuildReport());
        }
        if (ImGui.IsItemHovered())
            Theme.Tooltip(selectedLogLines.Count > 0
                ? "Copies your setup and the selected lines, ready to paste into an issue."
                : $"Copies your setup and the last {ReportLineLimit} lines shown, ready to paste into an issue.");

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.GhostButton("仅复制行", Theme.Px(new Vector2(130, 30))))
        {
            ImGui.SetClipboardText(string.Join("\n", ReportLines().Select(e => e.Format())));
        }

        if (selectedLogLines.Count > 0)
        {
            ImGui.SameLine(0, Theme.Px(8));
            if (Theme.GhostButton("取消选择", Theme.Px(new Vector2(90, 30))))
                selectedLogLines.Clear();
        }

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.DangerButton("清空", Theme.Px(new Vector2(70, 30))))
        {
            Plugin.Log.Clear();
            selectedLogLines.Clear();
            RefreshLogView();
        }

        ImGui.SameLine(0, Theme.Px(12));
        ImGui.AlignTextToFramePadding();
        ImGui.Checkbox("自动滚动", ref logAutoScroll);

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        DrawLogLines();

        ImGui.Dummy(new Vector2(0, Theme.Px(6)));
        Theme.Callout(FontAwesomeIcon.UserSecret, "分享前请检查",
            "The log can contain character names from your party. Feel free to remove anything you'd rather keep private before posting. It only lives in memory and is cleared when the game closes.",
            Theme.TextMuted);
    }

    private void DrawLogLines()
    {
        var height = Math.Max(ImGui.GetContentRegionAvail().Y - Theme.Px(70f), Theme.Px(240f));
        using var card = Theme.Card("##LogCard", new Vector2(0, height));
        if (!card) return;

        using var rows = Theme.Region("##LogRows", Vector2.Zero, ImGuiWindowFlags.HorizontalScrollbar);
        if (!rows) return;

        if (visibleLogLines.Count == 0)
        {
            ImGui.TextColored(Theme.TextFaint, logViewKey.Level == 0 && logSearch.Length == 0
                ? "Nothing logged yet."
                : "No lines match the current filter.");
            return;
        }

        for (var i = 0; i < visibleLogLines.Count; i++)
        {
            var entry = visibleLogLines[i];
            var selected = selectedLogLines.Contains(entry);

            using (ImRaii.PushColor(ImGuiCol.Text, LevelColor(entry.Level)))
            {
                if (ImGui.Selectable($"{entry.Format()}##log{i}", selected))
                {
                    if (!selectedLogLines.Remove(entry))
                        selectedLogLines.Add(entry);
                }
            }

            using var popup = ImRaii.ContextPopupItem($"##logctx{i}");
            if (popup.Success && ImGui.Selectable("复制此行"))
                ImGui.SetClipboardText(entry.Format());
        }

        if (logAutoScroll && scrolledRevision != Plugin.Log.Revision)
        {
            ImGui.SetScrollHereY(1f);
            scrolledRevision = Plugin.Log.Revision;
        }
    }

    private void RefreshLogView()
    {
        var key = (Plugin.Log.Revision, logLevelFilter, logSearch);
        if (key == logViewKey) return;
        logViewKey = key;

        var minLevel = (LogLevel)logLevelFilter;
        visibleLogLines = Plugin.Log.Snapshot()
            .Where(e => e.Level >= minLevel)
            .Where(e => logSearch.Length == 0
                        || e.Message.Contains(logSearch, StringComparison.OrdinalIgnoreCase)
                        || (e.Exception?.Contains(logSearch, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();

        // Lines that scrolled out of the buffer can't be copied any more.
        var all = Plugin.Log.Snapshot().ToHashSet();
        selectedLogLines.RemoveWhere(e => !all.Contains(e));
    }

    private IEnumerable<LogEntry> ReportLines()
    {
        return selectedLogLines.Count > 0
            ? selectedLogLines.OrderBy(e => e.Time)
            : visibleLogLines.Skip(Math.Max(0, visibleLogLines.Count - ReportLineLimit));
    }

    private string BuildReport()
    {
        var config = configService.Configuration;
        var sb = new StringBuilder();

        sb.AppendLine("### LootView diagnostics");
        sb.AppendLine($"- LootView: {Changelog.CurrentVersion}");
        sb.AppendLine($"- Dalamud: {typeof(Dalamud.Plugin.IDalamudPluginInterface).Assembly.GetName().Version}");
        sb.AppendLine($"- Game language: {Plugin.ClientState.ClientLanguage} (detection: {(plugin.LootTracker.UsesLogMessages ? "log messages" : "English chat")})");
        sb.AppendLine($"- Settings: party loot {OnOff(config.TrackAllPartyLoot)}, only my loot {OnOff(config.ShowOnlyOwnLoot)}, " +
                      $"roll window {OnOff(config.EnableRollTracking)}, history {OnOff(config.EnableHistoryTracking)}, " +
                      $"market prices {OnOff(config.EnableMarketPrices)}");
        sb.AppendLine($"- Generated: {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine();
        sb.AppendLine("```text");
        foreach (var entry in ReportLines())
            sb.AppendLine(entry.Format());
        sb.AppendLine("```");

        return sb.ToString();

        static string OnOff(bool value) => value ? "on" : "off";
    }

    private static Vector4 LevelColor(LogLevel level) => level switch
    {
        LogLevel.Error => Theme.Bad,
        LogLevel.Warning => Theme.Warn,
        LogLevel.Info => Theme.Text,
        _ => Theme.TextMuted,
    };

    private static string NewIssueUrl(string label, string title, string body)
        => $"{RepoUrl}/issues/new?labels={label}&title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";

    private void DrawAbout()
    {
        Theme.SectionHeader("LootView", FontAwesomeIcon.Gem);

        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, $"版本 {Changelog.CurrentVersion}  ·  作者 GitHixy");
        ImGui.SameLine(0, Theme.Px(12));
        if (Theme.GhostButton("新功能", Theme.Px(new Vector2(120, 0)), Theme.Gold))
        {
            plugin.ChangelogWindow.ShowAll();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(6)));
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Math.Min(ImGui.GetContentRegionAvail().X, Theme.Px(420f)));
        ImGui.TextColored(Theme.Text,
            "A live loot tracker for Final Fantasy XIV: every drop you and your party earn, with duty statistics, roll results and searchable history.");
        ImGui.PopTextWrapPos();

        ImGui.Dummy(new Vector2(0, Theme.Px(14)));
        Theme.SectionHeader("支持", FontAwesomeIcon.Heart);

        using (ImRaii.PushColor(ImGuiCol.Button, new Vector4(1.0f, 0.26f, 0.30f, 0.85f))
                   .Push(ImGuiCol.ButtonHovered, new Vector4(1.0f, 0.36f, 0.40f, 1.0f))
                   .Push(ImGuiCol.ButtonActive, new Vector4(0.85f, 0.20f, 0.24f, 1.0f))
                   .Push(ImGuiCol.Text, Theme.Text))
        {
            if (ImGui.Button("在 Patreon 上支持我", Theme.Px(new Vector2(230, 34))))
                OpenUrl("https://www.patreon.com/GitHixy");
        }

        ImGui.SameLine(0, Theme.Px(10));
        if (Theme.GhostButton("加入 Discord", Theme.Px(new Vector2(150, 34)), Theme.DiscordBlurple))
            OpenUrl(Plugin.DiscordUrl);

        ImGui.SameLine(0, Theme.Px(10));
        if (Theme.GhostButton("GitHub", Theme.Px(new Vector2(110, 34))))
            OpenUrl(RepoUrl);

        ImGui.SameLine(0, Theme.Px(10));
        if (Theme.GhostButton("报告问题", Theme.Px(new Vector2(150, 34))))
            section = Array.FindIndex(Sections, s => s.Label == "诊断");

        ImGui.Dummy(new Vector2(0, Theme.Px(14)));
        Theme.SectionHeader("快捷键", FontAwesomeIcon.Keyboard);

        ShortcutRow("/lv", "切换战利品悬浮窗");
        ShortcutRow("/lv config", "打开此设置");
        ShortcutRow("右键点击一行", "加入黑名单或复制物品");
    }

    private static void ShortcutRow(string command, string description)
    {
        var dl = ImGui.GetWindowDrawList();
        var p = ImGui.GetCursorScreenPos();
        var ts = ImGui.CalcTextSize(command);
        var pad = Theme.Px(new Vector2(7, 2.5f));
        var keyMax = p + ts + pad * 2;

        dl.AddRectFilled(p, keyMax, Theme.U32(Theme.Panel, 0.95f), 4f);
        dl.AddRect(p, keyMax, Theme.U32(Theme.Line), 4f, ImDrawFlags.None, 1f);
        dl.AddText(p + pad, Theme.U32(Theme.GoldBright), command);

        ImGui.Dummy(new Vector2(Math.Max(keyMax.X - p.X, Theme.Px(130f)), keyMax.Y - p.Y));
        ImGui.SameLine(0, Theme.Px(12));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, description);
        ImGui.Dummy(new Vector2(0, Theme.Px(2)));
    }

    private static void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Failed to open {Url}", url);
        }
    }
}
