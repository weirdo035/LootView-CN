if ("设置".Length -ne 2) {
    Write-Host "【错误】脚本编码不对！请用记事本另存为【UTF-8 带 BOM】。" -ForegroundColor Red
    exit 1
}

$ErrorActionPreference = "Stop"
$root = (Get-Location).Path
$csEnc = New-Object System.Text.UTF8Encoding -ArgumentList $true

if (-not (Test-Path (Join-Path $root "src"))) {
    Write-Host "【错误】当前目录不是 LootView 源码根目录：$root" -ForegroundColor Red
    exit 1
}

Write-Host "开始完整汉化：$root" -ForegroundColor Cyan

# =========================================================
# 1. 合并多行长字符串（仅纯字面量 "..." + "..."）
# =========================================================
$mergeFiles = @(
    "src\Windows\ConfigWindow.cs",
    "src\Windows\StatisticsWindow.cs",
    "src\Windows\RollWindow.cs",
    "src\Windows\LootTableWindow.cs"
)
$mergeRegex = [regex]'(?<!\$)"((?:[^"\\]|\\.)*)"\s*\+\s*(?<!\$)"((?:[^"\\]|\\.)*)"'
foreach ($rel in $mergeFiles) {
    $p = Join-Path $root $rel
    if (Test-Path $p) {
        $t = [IO.File]::ReadAllText($p, [Text.Encoding]::UTF8)
        while ($mergeRegex.IsMatch($t)) {
            $t = $mergeRegex.Replace($t, '"$1$2"')
        }
        [IO.File]::WriteAllText($p, $t, $csEnc)
    }
}

# =========================================================
# 2. 全量精确文本替换（相对路径|||原文|||中文）
# =========================================================
$raw = @'
src\Plugin.cs|||"Click to toggle overlay"|||"点击切换悬浮窗"
src\Plugin.cs|||"Dungeon"|||"地下城"
src\Plugin.cs|||"Trial"|||"讨伐战"
src\Plugin.cs|||"Raid"|||"大型任务"
src\Plugin.cs|||"Alliance Raid"|||"团队任务"
src\Plugin.cs|||"Ultimate Raid"|||"绝境战"
src\Plugin.cs|||"Deep Dungeon"|||"深层迷宫"
src\Plugin.cs|||"Variant Dungeon"|||"多变迷宫"
src\Plugin.cs|||"Criterion Dungeon"|||"异闻迷宫"
src\Plugin.cs|||"Content Type {contentTypeId}"|||"内容类型 {contentTypeId}"

src\Services\LootTableService.cs|||"Completion Reward"|||"通关奖励"
src\Services\LootTableService.cs|||e.Source.Contains("Completion")|||(e.Source.Contains("Completion") || e.Source.Contains("通关"))
src\Services\LootTableService.cs|||"❌ Loot table data not available from external sources"|||"❌ 外部来源无可用战利品表数据"
src\Services\LootTableService.cs|||"No loot table data available from external sources"|||"外部来源无可用战利品表数据"
src\Services\LootTableService.cs|||"Game Data"|||"游戏数据"
src\Services\LootTableService.cs|||"System"|||"系统"

src\Services\LootTrackingService.RollActions.cs|||"This duty is Greed only."|||"此副本仅可贪婪。"
src\Services\LootTrackingService.RollActions.cs|||"Your current job can't Need this item."|||"你当前的职业无法需求此物品。"
src\Services\LootTrackingService.RollActions.cs|||"You can only pass on this item."|||"你只能对此物品选择放弃。"

src\Services\CurrencyService.cs|||"Player Commendations"|||"最优队员推荐"
src\Services\CurrencyService.cs|||"Player Commendation"|||"最优队员推荐"

src\UI\Charts.cs|||"No data for this range"|||"此时间范围内无数据"
src\UI\Charts.cs|||"{label}\n{value:N0} items"|||"{label}\n{value:N0} 件物品"

src\UI\ItemActions.cs|||"Try On"|||"试穿"
src\UI\ItemActions.cs|||"Copy item name"|||"复制物品名称"
src\UI\ItemActions.cs|||"Open on Garland Tools"|||"在 Garland Tools 中打开"
src\UI\ItemActions.cs|||"Open on Universalis"|||"在 Universalis 中打开"

src\UI\ItemTooltip.cs|||"No item data available."|||"无可用物品数据。"
src\UI\ItemTooltip.cs|||"Sells to vendors for {details.VendorPrice:N0} gil"|||"出售给商人可得 {details.VendorPrice:N0} 金币"
src\UI\ItemTooltip.cs|||"Market"|||"市场"
src\UI\ItemTooltip.cs|||"{price.Average(isHq):N0} gil avg"|||"均价 {price.Average(isHq):N0} 金币"
src\UI\ItemTooltip.cs|||"fetching..."|||"获取中..."
src\UI\ItemTooltip.cs|||"Item Level {d.ItemLevel}"|||"物品等级 {d.ItemLevel}"
src\UI\ItemTooltip.cs|||"Lv. {d.EquipLevel}"|||"等级 {d.EquipLevel}"
src\UI\ItemTooltip.cs|||"Bonuses"|||"属性加成"
src\UI\ItemTooltip.cs|||"{slots} materia slots · overmelding allowed"|||"{slots} 个魔晶石孔位 · 允许禁断"
src\UI\ItemTooltip.cs|||"{slots} materia slots"|||"{slots} 个魔晶石孔位"
src\UI\ItemTooltip.cs|||"Damage"|||"伤害"
src\UI\ItemTooltip.cs|||"Physical Damage"|||"物理伤害"
src\UI\ItemTooltip.cs|||"Magic Damage"|||"魔法伤害"
src\UI\ItemTooltip.cs|||"Block Strength"|||"格挡性能"
src\UI\ItemTooltip.cs|||"Block Rate"|||"格挡发动率"
src\UI\ItemTooltip.cs|||"Defense"|||"防御力"
src\UI\ItemTooltip.cs|||"Magic Defense"|||"魔法防御力"

src\UI\ItemUnlocks.cs|||"Already unlocked"|||"已解锁"
src\UI\ItemUnlocks.cs|||"Not unlocked yet"|||"尚未解锁"

src\UI\UniqueItems.cs|||"The game won't let you Need or Greed on it: pass, or let the timer run out."|||"游戏不允许你对此物品选择需求或贪婪：请放弃，或等待倒计时结束。"

src\UI\Theme.cs|||"Common"|||"普通"
src\UI\Theme.cs|||"Uncommon"|||"优良"
src\UI\Theme.cs|||"Rare"|||"精良"
src\UI\Theme.cs|||"Relic"|||"稀有"
src\UI\Theme.cs|||"Aetherial"|||"珍稀"

src\Windows\ChangelogWindow.cs|||"What's new in LootView"|||"LootView 新功能"
src\Windows\ChangelogWindow.cs|||"You're up to date"|||"已是最新版本"
src\Windows\ChangelogWindow.cs|||"Got it"|||"知道了"

src\Windows\ConfigWindow.cs|||"LootView Settings"|||"LootView 设置"
src\Windows\ConfigWindow.cs|||(FontAwesomeIcon.Magic, "Effects", "Drop flourishes and item tooltips")|||(FontAwesomeIcon.Magic, "特效", "掉落特效与物品提示")
src\Windows\ConfigWindow.cs|||"General"|||"常规"
src\Windows\ConfigWindow.cs|||"Tracking"|||"追踪"
src\Windows\ConfigWindow.cs|||"Appearance"|||"外观"
src\Windows\ConfigWindow.cs|||"History"|||"历史"
src\Windows\ConfigWindow.cs|||"Diagnostics"|||"诊断"
src\Windows\ConfigWindow.cs|||"About"|||"关于"
src\Windows\ConfigWindow.cs|||"How the overlay sits on your screen"|||"悬浮窗在屏幕上的显示方式"
src\Windows\ConfigWindow.cs|||"General settings"|||"常规设置"
src\Windows\ConfigWindow.cs|||"How LootView tracks and remembers drops"|||"LootView 如何追踪和记录掉落"
src\Windows\ConfigWindow.cs|||"History and statistics"|||"历史与统计"
src\Windows\ConfigWindow.cs|||"Reports, logs and troubleshooting"|||"报告、日志与故障排查"
src\Windows\ConfigWindow.cs|||"About LootView"|||"关于 LootView"
src\Windows\ConfigWindow.cs|||s.Label == "Diagnostics"|||s.Label == "诊断"
src\Windows\ConfigWindow.cs|||"Settings", Sections[section].Blurb|||"设置", Sections[section].Blurb
src\Windows\ConfigWindow.cs|||"Error drawing settings."|||"绘制设置时出错。"
src\Windows\ConfigWindow.cs|||"Startup"|||"启动"
src\Windows\ConfigWindow.cs|||"Contents"|||"内容"
src\Windows\ConfigWindow.cs|||"Maximum items shown"|||"最大显示物品数"
src\Windows\ConfigWindow.cs|||"stay on screen even with the loot window closed. Drag its header to move it and its edges to resize it. "|||"即使战利品窗口关闭也保持在屏幕上。拖动标题栏移动，拖动边缘调整大小。 "
src\Windows\ConfigWindow.cs|||"Background opacity"|||"背景不透明度"
src\Windows\ConfigWindow.cs|||"Slides out on the"|||"滑出时机"
src\Windows\ConfigWindow.cs|||"Drag a currency up or down to reorder it; right-click it to hide it."|||"上下拖动货币可重新排序；右键点击可隐藏。"
src\Windows\ConfigWindow.cs|||"and currencies and crystals settle as labelled sand. Switch with the jar button in the toolbar."|||"，货币和水晶会以带标签的沙粒形式沉淀。可通过工具栏的罐子按钮切换。"
src\Windows\ConfigWindow.cs|||"Pours sample drops into the jar. Nothing is added to your loot."|||"将示例掉落倒入罐子。不会添加到你的战利品记录。"
src\Windows\ConfigWindow.cs|||"When idle, fade to"|||"空闲时淡出至"
src\Windows\ConfigWindow.cs|||"% visible"|||"% 可见度"
src\Windows\ConfigWindow.cs|||"Each drop stays"|||"每个掉落停留"
src\Windows\ConfigWindow.cs|||"seconds"|||"秒"
src\Windows\ConfigWindow.cs|||"At most"|||"最多显示"
src\Windows\ConfigWindow.cs|||"rows"|||"行"
src\Windows\ConfigWindow.cs|||"Integration"|||"集成"
src\Windows\ConfigWindow.cs|||"Market prices"|||"市场价格"
src\Windows\ConfigWindow.cs|||"Sources"|||"来源"
src\Windows\ConfigWindow.cs|||"Need / Greed"|||"需求 / 贪婪"
src\Windows\ConfigWindow.cs|||"Keep results for"|||"保留结果时长"
src\Windows\ConfigWindow.cs|||"Sample items to check the layout. Nothing is sent to the game."|||"示例物品用于检查布局。不会发送到游戏。"
src\Windows\ConfigWindow.cs|||"Unavailable in this game version - LootView needs an update."|||"此游戏版本不可用 - LootView 需要更新。"
src\Windows\ConfigWindow.cs|||"The window still exists: the button in the roll panel's header brings it back whenever you need it."|||"窗口仍然存在：需要时可通过掷骰面板标题栏的按钮将其恢复。"
src\Windows\ConfigWindow.cs|||"Volume"|||"音量"
src\Windows\ConfigWindow.cs|||"Priority items"|||"优先物品"
src\Windows\ConfigWindow.cs|||"No priority set: items are listed by when their roll closes."|||"未设置优先级：物品按掷骰结束时间排序。"
src\Windows\ConfigWindow.cs|||"Drag a category up or down to reorder it."|||"上下拖动类别可重新排序。"
src\Windows\ConfigWindow.cs|||"Window"|||"窗口"
src\Windows\ConfigWindow.cs|||"Loot window scale"|||"战利品窗口缩放"
src\Windows\ConfigWindow.cs|||"Transparency"|||"透明度"
src\Windows\ConfigWindow.cs|||"Preview"|||"预览"
src\Windows\ConfigWindow.cs|||"Tooltips"|||"提示框"
src\Windows\ConfigWindow.cs|||"Show item tooltips"|||"显示物品提示框"
src\Windows\ConfigWindow.cs|||"Drop flourish"|||"掉落特效"
src\Windows\ConfigWindow.cs|||"Intensity"|||"强度"
src\Windows\ConfigWindow.cs|||"Commendations"|||"最优队员推荐"
src\Windows\ConfigWindow.cs|||"Commendation banner"|||"最优队员推荐横幅"
src\Windows\ConfigWindow.cs|||"Banner size"|||"横幅大小"
src\Windows\ConfigWindow.cs|||"Click again while it's up to see the counter"|||"显示时再次点击可查看计数"
src\Windows\ConfigWindow.cs|||"Storage"|||"存储"
src\Windows\ConfigWindow.cs|||"Collection"|||"收藏"
src\Windows\ConfigWindow.cs|||"Detection"|||"检测"
src\Windows\ConfigWindow.cs|||"Feedback"|||"反馈"
src\Windows\ConfigWindow.cs|||"Log"|||"日志"
src\Windows\ConfigWindow.cs|||"Filter log lines"|||"筛选日志行"
src\Windows\ConfigWindow.cs|||"Copy report ({selectedLogLines.Count})"|||"复制报告 ({selectedLogLines.Count})"
src\Windows\ConfigWindow.cs|||"Copy report"|||"复制报告"
src\Windows\ConfigWindow.cs|||"Auto-scroll"|||"自动滚动"
src\Windows\ConfigWindow.cs|||"Copy this line"|||"复制此行"
src\Windows\ConfigWindow.cs|||"Version {Changelog.CurrentVersion}  ·  by GitHixy"|||"版本 {Changelog.CurrentVersion}  ·  作者 GitHixy"
src\Windows\ConfigWindow.cs|||"Support"|||"支持"
src\Windows\ConfigWindow.cs|||"Support me on Patreon"|||"在 Patreon 上支持我"
src\Windows\ConfigWindow.cs|||"Shortcuts"|||"快捷键"
src\Windows\ConfigWindow.cs|||"Open on login"|||"登录时打开"
src\Windows\ConfigWindow.cs|||"Open when a duty starts"|||"进入副本时打开"
src\Windows\ConfigWindow.cs|||"Show only my loot"|||"仅显示我的战利品"
src\Windows\ConfigWindow.cs|||"How many recent drops the list keeps before the oldest fall off."|||"列表最多保留最近多少条掉落记录，超出后移除最旧的。"
src\Windows\ConfigWindow.cs|||"Currency drawer"|||"货币抽屉"
src\Windows\ConfigWindow.cs|||"Currencies on their own"|||"货币独立显示"
src\Windows\ConfigWindow.cs|||"Lock the currency panel in place"|||"锁定货币面板位置"
src\Windows\ConfigWindow.cs|||"Show the currency panel"|||"显示货币面板"
src\Windows\ConfigWindow.cs|||"Show hidden currencies ({hiddenCount})"|||"显示隐藏的货币 ({hiddenCount})"
src\Windows\ConfigWindow.cs|||"Reset order"|||"重置顺序"
src\Windows\ConfigWindow.cs|||"Loot jar"|||"战利品罐"
src\Windows\ConfigWindow.cs|||"Preview loot jar"|||"预览战利品罐"
src\Windows\ConfigWindow.cs|||"Jar on its own"|||"罐子独立显示"
src\Windows\ConfigWindow.cs|||"Lock the jar in place"|||"锁定罐子位置"
src\Windows\ConfigWindow.cs|||"Preview jar on its own"|||"单独预览罐子"
src\Windows\ConfigWindow.cs|||"Ticker"|||"滚动条"
src\Windows\ConfigWindow.cs|||"Also while the loot window is open"|||"战利品窗口打开时也显示"
src\Windows\ConfigWindow.cs|||"Preview ticker"|||"预览滚动条"
src\Windows\ConfigWindow.cs|||"Reset ticker position"|||"重置滚动条位置"
src\Windows\ConfigWindow.cs|||"Server info bar button"|||"服务器信息栏按钮"
src\Windows\ConfigWindow.cs|||"Estimate what your loot is worth"|||"估算战利品价值"
src\Windows\ConfigWindow.cs|||"Powered by Universalis"|||"由 Universalis 提供支持"
src\Windows\ConfigWindow.cs|||"They are crowd-sourced, cached for 30 minutes, and exclude the 5% market board tax."|||"价格来自众包数据，缓存 30 分钟，不含 5% 市场交易税。"
src\Windows\ConfigWindow.cs|||"Refresh prices"|||"刷新价格"
src\Windows\ConfigWindow.cs|||"Chat commands"|||"聊天命令"
src\Windows\ConfigWindow.cs|||"/lv toggles the overlay  ·  /lv config opens this window"|||"/lv 切换悬浮窗  ·  /lv config 打开此窗口"
src\Windows\ConfigWindow.cs|||"Track party loot"|||"追踪队伍战利品"
src\Windows\ConfigWindow.cs|||"Show the roll window"|||"显示掷骰窗口"
src\Windows\ConfigWindow.cs|||"Displays a live panel with every Need/Greed roll and the winner. Turn this off if you don't want the popup during loot rolls."|||"实时显示所有需求/贪婪掷骰及获胜者。如果不想要掷骰时的弹窗可关闭。"
src\Windows\ConfigWindow.cs|||"How many seconds an awarded item stays in the roll window before it disappears."|||"分配完成的物品在掷骰窗口中保留多少秒后消失。"
src\Windows\ConfigWindow.cs|||"Preview roll window"|||"预览掷骰窗口"
src\Windows\ConfigWindow.cs|||"Need / Greed / Pass buttons"|||"需求 / 贪婪 / 放弃按钮"
src\Windows\ConfigWindow.cs|||"Hide the game's Need/Greed window"|||"隐藏游戏原生的需求/贪婪窗口"
src\Windows\ConfigWindow.cs|||"Close when you've rolled on everything"|||"全部掷骰后关闭"
src\Windows\ConfigWindow.cs|||"Reopen to show results"|||"重新打开以显示结果"
src\Windows\ConfigWindow.cs|||"Dice reveal"|||"骰子揭晓动画"
src\Windows\ConfigWindow.cs|||"Chime when someone else gets an item"|||"他人获得物品时提示音"
src\Windows\ConfigWindow.cs|||"Play"|||"播放"
src\Windows\ConfigWindow.cs|||"Blacklist"|||"黑名单"
src\Windows\ConfigWindow.cs|||"Open blacklist"|||"打开黑名单"
src\Windows\ConfigWindow.cs|||"Add category"|||"添加类别"
src\Windows\ConfigWindow.cs|||"Clear"|||"清空"
src\Windows\ConfigWindow.cs|||"Lock position and size"|||"锁定位置和大小"
src\Windows\ConfigWindow.cs|||"Reset"|||"重置"
src\Windows\ConfigWindow.cs|||"Rarity colours"|||"稀有度颜色"
src\Windows\ConfigWindow.cs|||"Item names use the game's own rarity ramp: white, green, blue, purple and pink."|||"物品名称使用游戏自带的稀有度配色：白、绿、蓝、紫和粉。"
src\Windows\ConfigWindow.cs|||"Sample loot row"|||"示例战利品行"
src\Windows\ConfigWindow.cs|||"Mark collectibles you already have"|||"标记已拥有的收藏品"
src\Windows\ConfigWindow.cs|||"Particle effects"|||"粒子特效"
src\Windows\ConfigWindow.cs|||"Scales how many particles each drop spawns. 0 is minimal, 2 is maximum."|||"调整每次掉落生成的粒子数量。0 为最少，2 为最多。"
src\Windows\ConfigWindow.cs|||"Performance"|||"性能"
src\Windows\ConfigWindow.cs|||"Keep a permanent history"|||"保留永久历史记录"
src\Windows\ConfigWindow.cs|||"Auto-save every 5 minutes"|||"每 5 分钟自动保存"
src\Windows\ConfigWindow.cs|||"Save to history when clearing"|||"清空时保存到历史"
src\Windows\ConfigWindow.cs|||"Items tracked"|||"已追踪物品"
src\Windows\ConfigWindow.cs|||"Days recorded"|||"记录天数"
src\Windows\ConfigWindow.cs|||"Open statistics & history"|||"打开统计与历史"
src\Windows\ConfigWindow.cs|||"Your data stays local"|||"你的数据保存在本地"
src\Windows\ConfigWindow.cs|||"Use the old English chat reader"|||"使用旧版英文聊天读取器"
src\Windows\ConfigWindow.cs|||"Something not working?"|||"遇到问题？"
src\Windows\ConfigWindow.cs|||"Have an idea?"|||"有想法？"
src\Windows\ConfigWindow.cs|||"Report a bug"|||"报告错误"
src\Windows\ConfigWindow.cs|||"Suggest a feature"|||"建议功能"
src\Windows\ConfigWindow.cs|||"Open issues"|||"查看问题列表"
src\Windows\ConfigWindow.cs|||"Copy lines only"|||"仅复制行"
src\Windows\ConfigWindow.cs|||"Deselect"|||"取消选择"
src\Windows\ConfigWindow.cs|||"Check before you share"|||"分享前请检查"
src\Windows\ConfigWindow.cs|||"What's new"|||"新功能"
src\Windows\ConfigWindow.cs|||"Join the Discord"|||"加入 Discord"
src\Windows\ConfigWindow.cs|||"Report a problem"|||"报告问题"
src\Windows\ConfigWindow.cs|||Open the loot tracker automatically when you log into the game.|||登录游戏时自动打开战利品追踪器。
src\Windows\ConfigWindow.cs|||Open the loot tracker automatically when you enter a duty.|||进入副本时自动打开战利品追踪器。
src\Windows\ConfigWindow.cs|||Hide everything your party members pick up.|||隐藏队友拾取的所有物品。
src\Windows\ConfigWindow.cs|||A drawer that slides out beside the loot window, with every currency you hold, from gil and tomestones to scrips and seals, its cap and weekly limit. Open and close it with the coin button in the toolbar. It can also stand on its own, away from the loot window.|||从战利品窗口旁滑出的抽屉，显示你持有的所有货币（从金币、神典石到票据和军票）、上限及周限制。可用工具栏的硬币按钮开关，也可脱离战利品窗口独立显示。
src\Windows\ConfigWindow.cs|||Shows the currencies in a small window of their own instead of a drawer on the loot window, so they stay on screen even with the loot window closed. Drag its header to move it and its edges to resize it. Show and hide it with the coin button in the toolbar or /lv currencies.|||在独立小窗口中显示货币，而不是作为战利品窗口的抽屉，因此即使关闭战利品窗口也会留在屏幕上。拖动标题栏移动，拖动边缘调整大小。可用工具栏的硬币按钮或 /lv currencies 开关。
src\Windows\ConfigWindow.cs|||"Left"|||"左侧"
src\Windows\ConfigWindow.cs|||"Right"|||"右侧"
src\Windows\ConfigWindow.cs|||Instead of the list, your drops fall into a glass jar. Repeat drops merge into the item already there, and currencies and crystals settle as labelled sand. Switch with the jar button in the toolbar.|||掉落物不再显示为列表，而是落入玻璃罐中。重复掉落会合并到已有物品，货币和水晶会像带标签的沙子一样沉淀。可用工具栏的罐子按钮切换。
src\Windows\ConfigWindow.cs|||Keeps the jar on screen by itself, just the glass, without the loot window around it. Drag the space around it to move it and its edges to resize it. It holds what the loot window lists, so clearing the list empties it. It fades back while nothing is happening and comes forward when something drops in. While the loot window shows the jar, it steps aside.|||将罐子单独留在屏幕上，仅显示玻璃罐而不带战利品窗口。拖动周围空白处移动，拖动边缘调整大小。内容与战利品列表同步，清空列表即清空罐子。无事件时淡出，有掉落时浮现。当战利品窗口显示罐子时，它会自动让位。
src\Windows\ConfigWindow.cs|||New drops slide in on a slim strip, stay a few seconds and fade out. Drag it anywhere: low on the screen new drops come in at the bottom, high up at the top, and it hugs the nearer side. Repeat drops add up on one row. Minimise into it with the arrows button in the loot window's toolbar. While these settings are open you can see it to place it.|||新掉落物会滑入一条细长条中，停留几秒后淡出。可拖到任意位置：屏幕偏下时新掉落从底部进入，偏上时从顶部进入，并贴近较近的一侧。重复掉落会在同一行累加。可用战利品窗口工具栏的箭头按钮最小化到此滚动条。打开这些设置时你可以看到它以调整位置。
src\Windows\ConfigWindow.cs|||By default the ticker stands in for the loot window and hides when you open it. Turn this on to keep it running beside the window too.|||默认情况下滚动条会替代战利品窗口，并在打开战利品窗口时隐藏。开启此项可在窗口打开时也保持滚动条运行。
src\Windows\ConfigWindow.cs|||Adds a LootView entry next to the server name. Click it to toggle the overlay.|||在服务器名称旁添加一个 LootView 条目。点击可切换悬浮窗。
src\Windows\ConfigWindow.cs|||Shows a running market value above the list, priced for your home world. Only sellable items are looked up.|||在列表上方显示实时市场价值，按你的主服务器定价。仅查询可出售物品。
src\Windows\ConfigWindow.cs|||Record items your party members obtain, not just your own.|||记录队友获得的物品，而不仅是你自己的。
src\Windows\ConfigWindow.cs|||Roll straight from the roll window. Only the choices the game allows you on each item are offered, and each click sends one roll, exactly like the game's own window.|||直接从掷骰窗口掷骰。仅提供游戏允许你对每件物品做出的选择，每次点击发送一次掷骰，与游戏原生窗口完全一致。
src\Windows\ConfigWindow.cs|||Keeps the game's own loot window out of the way, so all your rolls happen in LootView.|||隐藏游戏自带的战利品窗口，让你所有掷骰都在 LootView 中完成。
src\Windows\ConfigWindow.cs|||everyone else. It opens again by itself when a new item drops.|||其他人。有新物品掉落时它会自动重新打开。
src\Windows\ConfigWindow.cs|||When an item is resolved, everyone's roll counts up from zero together and stops at its number. The lowest settle first, and the last one still climbing takes the crown.|||物品结算时，所有人的点数会从零开始一起滚动并停在各自的数字上。点数最低的最先停下，最后一个仍在滚动的将夺魁。
src\Windows\ConfigWindow.cs|||The game plays a fanfare when you win an item and nothing when you don't. This adds a soft two-note chime for items that go to someone else or to nobody. It follows the game's master and system volume and mute.|||游戏只在你赢得物品时播放胜利音效，未赢得时则没有声音。此项会为他人获得或无人获得的物品添加柔和的二音提示音。音量跟随游戏主音量和系统音量及静音设置。
src\Windows\ConfigWindow.cs|||always stay above results and items waiting on others; the priority sorts within each of those groups.|||始终保持在结果和等待他人处理的物品上方；优先级仅在各自分组内部排序。
src\Windows\ConfigWindow.cs|||Pins the overlay in place so it can't be dragged or resized by accident.|||将悬浮窗固定到位，防止意外拖动或调整大小。
src\Windows\ConfigWindow.cs|||Hover an item to see its item level, jobs, stats, bonuses, materia slots, description and market price.|||悬停物品可查看其物品等级、职业、属性、加成、魔晶石孔位、描述和市场价格。
src\Windows\ConfigWindow.cs|||Bursts of light when an item drops, coloured by its rarity.|||物品掉落时绽放光芒，颜色随稀有度变化。
src\Windows\ConfigWindow.cs|||A large banner at the top of the screen whenever another player commends you, with your new total.|||每当其他玩家给予你最优队员推荐时，在屏幕顶部显示大型横幅并展示最新总数。
src\Windows\ConfigWindow.cs|||Saves every tracked item to disk so statistics survive restarts.|||将每个追踪的物品保存到磁盘，使统计在重启后依然保留。
src\Windows\ConfigWindow.cs|||Writes history to disk periodically instead of only on logout.|||定期将历史记录写入磁盘，而不仅是在登出时写入。
src\Windows\ConfigWindow.cs|||Pushes the current list into history before the Clear button wipes it.|||在点击清空按钮清除前，先将当前列表推入历史记录。
src\Windows\ConfigWindow.cs|||Right-click any item in the loot list to stop tracking it. Manage the full list from Statistics → Blacklist.|||在战利品列表中右键点击任意物品即可停止追踪它。可在“统计与历史 → 黑名单”中管理完整列表。
src\Windows\ConfigWindow.cs|||Right-click any item in the loot list to stop tracking it. Manage the full list from Statistics -> Blacklist.|||在战利品列表中右键点击任意物品即可停止追踪它。可在“统计与历史 → 黑名单”中管理完整列表。
src\Windows\ConfigWindow.cs|||Effects are drawn entirely in the overlay and never touch the game's renderer. Lower the intensity if your frame time is tight.|||特效完全绘制在悬浮窗内，不会触碰游戏渲染器。如果帧时间紧张，请降低强度。
src\Windows\ConfigWindow.cs|||History lives in your Dalamud config folder and is never uploaded. Export it from Statistics → Export.|||历史记录保存在你的 Dalamud 配置文件夹中，绝不会上传。可在“统计与历史 → 导出”中导出。
src\Windows\ConfigWindow.cs|||History lives in your Dalamud config folder and is never uploaded. Export it from Statistics -> Export.|||历史记录保存在你的 Dalamud 配置文件夹中，绝不会上传。可在“统计与历史 → 导出”中导出。
src\Windows\ConfigWindow.cs|||1. Make the problem happen again, then come back to this page.|||1. 再次复现该问题，然后回到此页面。
src\Windows\ConfigWindow.cs|||2. Press Copy report. It copies your LootView version, a few settings and the log below. Click individual lines first if you only want to share those.|||2. 点击“复制报告”。它会复制你的 LootView 版本、部分设置和下方日志。如果只想分享部分内容，请先点击选中对应行。
src\Windows\ConfigWindow.cs|||3. Press Report a bug, tell me what you did, what you expected and what happened instead, then paste the report into the issue.|||3. 点击“报告错误”，说明你做了什么、预期结果以及实际发生了什么，然后将报告粘贴到问题中。
src\Windows\ConfigWindow.cs|||Issues are also the place for feature requests. Press Suggest a feature and describe what you'd like LootView to do and how it would help you. No log needed.|||问题列表也用于提交功能请求。点击“建议功能”，描述你希望 LootView 做什么以及它如何帮助到你。无需日志。
src\Windows\ConfigWindow.cs|||For quick questions, or to talk ideas through first, join the LootView Discord.|||如果有简单问题，或想先讨论想法，请加入 LootView 的 Discord。
src\Windows\ConfigWindow.cs|||The window resizes along with it.|||窗口会随之调整大小。

src\Windows\CurrencyDrawer.cs|||"CURRENCIES"|||"货币"
src\Windows\CurrencyDrawer.cs|||"  All hidden - right-click"|||"  已全部隐藏 - 右键点击"
src\Windows\CurrencyDrawer.cs|||"  Nothing yet"|||"  暂无记录"
src\Windows\CurrencyDrawer.cs|||"Show hidden currencies ({HiddenCount})"|||"显示隐藏的货币 ({HiddenCount})"
src\Windows\CurrencyDrawer.cs|||"Move up"|||"上移"
src\Windows\CurrencyDrawer.cs|||"Move down"|||"下移"
src\Windows\CurrencyDrawer.cs|||"Hide"|||"隐藏"
src\Windows\CurrencyDrawer.cs|||"Show hidden currencies ({hiddenCount})"|||"显示隐藏的货币 ({hiddenCount})"
src\Windows\CurrencyDrawer.cs|||"Reset order"|||"重置顺序"

src\Windows\CurrencyOverlay.cs|||"LootView currencies###LootViewCurrencies"|||"LootView 货币###LootViewCurrencies"

src\Windows\LootJar.cs|||"In the jar"|||"罐内"
src\Windows\LootJar.cs|||"Drops"|||"掉落次数"
src\Windows\LootJar.cs|||"Last one {token.LastAt:HH:mm:ss}"|||"最近一次 {token.LastAt:HH:mm:ss}"
src\Windows\LootJar.cs|||"Add to blacklist"|||"加入黑名单"

src\Windows\LootJarOverlay.cs|||"LootView jar###LootViewJarAlone"|||"LootView 罐子###LootViewJarAlone"

src\Windows\LootTableWindow.cs|||"Error displaying loot table"|||"显示战利品表时出错"
src\Windows\LootTableWindow.cs|||"Reading the loot table..."|||"正在读取战利品表..."
src\Windows\LootTableWindow.cs|||"Fetching drop data for this instance"|||"正在获取此副本的掉落数据"
src\Windows\LootTableWindow.cs|||"Load current zone"|||"加载当前区域"
src\Windows\LootTableWindow.cs|||"Couldn't load this loot table"|||"无法加载此战利品表"
src\Windows\LootTableWindow.cs|||"Try again"|||"重试"
src\Windows\LootTableWindow.cs|||"No loot data for this zone"|||"此区域无战利品数据"
src\Windows\LootTableWindow.cs|||"Nothing matches your filter"|||"没有符合筛选条件的内容"
src\Windows\LootTableWindow.cs|||"Try a different name, or reset the rarity filter."|||"请尝试其他名称，或重置稀有度筛选。"
src\Windows\LootTableWindow.cs|||"Item Name"|||"物品名称"
src\Windows\LootTableWindow.cs|||"iLvl"|||"品级"
src\Windows\LootTableWindow.cs|||"Category"|||"类别"
src\Windows\LootTableWindow.cs|||"Source"|||"来源"
src\Windows\LootTableWindow.cs|||"Rarity"|||"稀有度"
src\Windows\LootTableWindow.cs|||"Drop rate"|||"掉率"
src\Windows\LootTableWindow.cs|||"Filter by name, source or category"|||"按名称、来源或类别筛选"
src\Windows\LootTableWindow.cs|||"Work in progress"|||"开发中"
src\Windows\LootTableWindow.cs|||Loot table data is still being corrected and expanded. Some entries may be incomplete or inaccurate.|||战利品表数据仍在修正和扩充中。部分条目可能不完整或不准确。
src\Windows\LootTableWindow.cs|||"Zone Loot Table"|||"区域战利品表"
src\Windows\LootTableWindow.cs|||Loot table for this duty|||此副本的战利品表
src\Windows\LootTableWindow.cs|||"All"|||"全部"
src\Windows\LootTableWindow.cs|||"Common"|||"普通"
src\Windows\LootTableWindow.cs|||"Uncommon"|||"优良"
src\Windows\LootTableWindow.cs|||"Rare"|||"精良"
src\Windows\LootTableWindow.cs|||"Relic"|||"稀有"

src\Windows\LootTicker.cs|||"Quantity"|||"数量"
src\Windows\LootTicker.cs|||"Dismiss"|||"忽略"
src\Windows\LootTicker.cs|||"Ctrl+click"|||"Ctrl+点击"
src\Windows\LootTicker.cs|||"You obtained this"|||"你获得了此物品"
src\Windows\LootTicker.cs|||"LootView ticker - drag to move"|||"LootView 滚动条 - 拖动移动"

src\Windows\LootWindow.cs|||"Error displaying loot!"|||"显示战利品时出错！"
src\Windows\LootWindow.cs|||"No loot yet"|||"暂无战利品"
src\Windows\LootWindow.cs|||"Items you and your party obtain will appear here."|||"你和队友获得的物品会显示在这里。"
src\Windows\LootWindow.cs|||"by GitHixy"|||"作者 GitHixy"
src\Windows\LootWindow.cs|||"Clear the list and empty the jar"|||"清空列表并倒空罐子"
src\Windows\LootWindow.cs|||"Clear the current list"|||"清空当前列表"
src\Windows\LootWindow.cs|||"Hide currencies"|||"隐藏货币"
src\Windows\LootWindow.cs|||"Show currencies"|||"显示货币"
src\Windows\LootWindow.cs|||"Minimise to the ticker\nNew drops slide in on a slim strip you can drag anywhere"|||"最小化到滚动条\n新掉落物会滑入可拖到任意位置的细长条中"
src\Windows\LootWindow.cs|||"Unlock window"|||"解锁窗口"
src\Windows\LootWindow.cs|||"Lock position and size"|||"锁定位置和大小"
src\Windows\LootWindow.cs|||"Checking prices"|||"正在查询价格"
src\Windows\LootWindow.cs|||"Avg"|||"平均"
src\Windows\LootWindow.cs|||"Now"|||"当前"
src\Windows\LootWindow.cs|||"items. Prices are crowd-sourced and exclude the 5% market board tax."|||"件物品。价格来自众包数据，不含 5% 市场交易税。"
src\Windows\LootWindow.cs|||"Reset the earned total\nThe loot list is left untouched"|||"重置已赚取总额\n战利品列表保持不变"
src\Windows\LootWindow.cs|||"TIME"|||"时间"
src\Windows\LootWindow.cs|||"Remove from blacklist"|||"移出黑名单"
src\Windows\LootWindow.cs|||"Add to blacklist"|||"加入黑名单"
src\Windows\LootWindow.cs|||"Quantity"|||"数量"
src\Windows\LootWindow.cs|||"Source"|||"来源"
src\Windows\LootWindow.cs|||"Zone"|||"区域"
src\Windows\LootWindow.cs|||"Showing all party loot - click to show only yours"|||"显示全队战利品 - 点击仅显示自己的"
src\Windows\LootWindow.cs|||"Showing only your loot - click to show everyone's"|||"仅显示你的战利品 - 点击显示全队"
src\Windows\LootWindow.cs|||"Back to the list"|||"返回列表"
src\Windows\LootWindow.cs|||Your drops fall in here|||你的掉落物会落在这里
src\Windows\LootWindow.cs|||"Statistics & history"|||"统计与历史"
src\Windows\LootWindow.cs|||"Loot jar - watch your drops fall into a glass jar"|||"战利品罐 - 看你的掉落物落入玻璃罐"
src\Windows\LootWindow.cs|||"Settings"|||"设置"
src\Windows\LootWindow.cs|||"Player Commendations"|||"最优队员推荐"
src\Windows\LootWindow.cs|||"Player Commendation"|||"最优队员推荐"
src\Windows\LootWindow.cs|||"Open settings"|||"打开设置"
src\Windows\LootWindow.cs|||"Show or hide the currencies"|||"显示或隐藏货币"
src\Windows\LootWindow.cs|||"LootView window"|||"LootView 窗口"

src\Windows\RollWindow.cs|||"Loot Rolls"|||"战利品掷骰"
src\Windows\RollWindow.cs|||"Sample items to check how the window looks. Nothing here is sent to the game."|||"示例物品用于检查窗口外观。不会发送到游戏。"
src\Windows\RollWindow.cs|||"closing in {Math.Ceiling(remaining):F0}s"|||"剩余 {Math.Ceiling(remaining):F0}秒关闭"
src\Windows\RollWindow.cs|||"Show the game's Need/Greed window"|||"显示游戏原生的需求/贪婪窗口"
src\Windows\RollWindow.cs|||"Close and clear all rolls"|||"关闭并清除所有掷骰"
src\Windows\RollWindow.cs|||"Preview"|||"预览"
src\Windows\RollWindow.cs|||"Rolling..."|||"掷骰中..."
src\Windows\RollWindow.cs|||"Won by {rollInfo.WinnerName}"|||"由 {rollInfo.WinnerName} 赢得"
src\Windows\RollWindow.cs|||"You left before the result"|||"你在结果出来前离开"
src\Windows\RollWindow.cs|||"Closed"|||"已结束"
src\Windows\RollWindow.cs|||"Nobody rolled"|||"无人掷骰"
src\Windows\RollWindow.cs|||"{rollInfo.PlayerRolls.Count} decided"|||"{rollInfo.PlayerRolls.Count} 人已决定"
src\Windows\RollWindow.cs|||"Weekly limit"|||"周限制"
src\Windows\RollWindow.cs|||"Unique"|||"唯一"
src\Windows\RollWindow.cs|||"Waiting for rolls..."|||"等待掷骰..."
src\Windows\RollWindow.cs|||"Waiting on {string.Join(", ", waiting)}"|||"等待：{string.Join(", ", waiting)}"
src\Windows\RollWindow.cs|||"{g.Count()} passed"|||"{g.Count()} 人放弃"
src\Windows\RollWindow.cs|||"This item counts toward your weekly reward limit. The first such item you win, on Need or Greed alike, "|||"此物品计入你的每周奖励上限。你赢得的第一个此类物品（无论需求或贪婪），"
src\Windows\RollWindow.cs|||"Pass on {rollInfo.ItemName}"|||"放弃 {rollInfo.ItemName}"
src\Windows\RollWindow.cs|||"Roll {label} on {rollInfo.ItemName}"|||"对 {rollInfo.ItemName} 掷骰 {label}"

src\Windows\StatisticsWindow.cs|||"Statistics & History"|||"统计与历史"
src\Windows\StatisticsWindow.cs|||"Loot Statistics"|||"战利品统计"
src\Windows\StatisticsWindow.cs|||"Range"|||"范围"
src\Windows\StatisticsWindow.cs|||"Rarity split"|||"稀有度分布"
src\Windows\StatisticsWindow.cs|||"No items in this range"|||"此范围内无物品"
src\Windows\StatisticsWindow.cs|||"Play streaks"|||"连续记录"
src\Windows\StatisticsWindow.cs|||"First item   {cachedStats.FirstItemDate.Value:yyyy-MM-dd}"|||"首个物品   {cachedStats.FirstItemDate.Value:yyyy-MM-dd}"
src\Windows\StatisticsWindow.cs|||"Latest item  {cachedStats.LastItemDate.Value:yyyy-MM-dd HH:mm}"|||"最新物品  {cachedStats.LastItemDate.Value:yyyy-MM-dd HH:mm}"
src\Windows\StatisticsWindow.cs|||"Top zones"|||"热门区域"
src\Windows\StatisticsWindow.cs|||"No zone data available"|||"无可用区域数据"
src\Windows\StatisticsWindow.cs|||"Most common items"|||"最常见物品"
src\Windows\StatisticsWindow.cs|||"Item"|||"物品"
src\Windows\StatisticsWindow.cs|||"Count"|||"数量"
src\Windows\StatisticsWindow.cs|||"Last obtained"|||"最近获得"
src\Windows\StatisticsWindow.cs|||"No items to display"|||"无物品可显示"
src\Windows\StatisticsWindow.cs|||"Qty"|||"数量"
src\Windows\StatisticsWindow.cs|||"Player"|||"玩家"
src\Windows\StatisticsWindow.cs|||"Zone"|||"区域"
src\Windows\StatisticsWindow.cs|||"Source"|||"来源"
src\Windows\StatisticsWindow.cs|||"When"|||"时间"
src\Windows\StatisticsWindow.cs|||"Search item names"|||"搜索物品名称"
src\Windows\StatisticsWindow.cs|||"All rarities"|||"全部稀有度"
src\Windows\StatisticsWindow.cs|||"Filter by zone"|||"按区域筛选"
src\Windows\StatisticsWindow.cs|||"HQ only"|||"仅 HQ"
src\Windows\StatisticsWindow.cs|||"My loot only"|||"仅我的战利品"
src\Windows\StatisticsWindow.cs|||"Daily activity"|||"每日活动"
src\Windows\StatisticsWindow.cs|||"Items obtained over the last two weeks"|||"过去两周获得的物品"
src\Windows\StatisticsWindow.cs|||"Hourly pattern"|||"时段规律"
src\Windows\StatisticsWindow.cs|||"When during the day you tend to pick things up"|||"你通常在一天中什么时间拾取物品"
src\Windows\StatisticsWindow.cs|||"Rarest finds"|||"最稀有发现"
src\Windows\StatisticsWindow.cs|||"Rarity"|||"稀有度"
src\Windows\StatisticsWindow.cs|||"Obtained"|||"获得时间"
src\Windows\StatisticsWindow.cs|||"Nothing notable yet"|||"暂无明显记录"
src\Windows\StatisticsWindow.cs|||"Compare the last"|||"对比最近"
src\Windows\StatisticsWindow.cs|||"days against the period before it"|||"天与之前周期的数据"
src\Windows\StatisticsWindow.cs|||"Items obtained"|||"获得物品数"
src\Windows\StatisticsWindow.cs|||"Rarity distribution"|||"稀有度分布"
src\Windows\StatisticsWindow.cs|||"Current"|||"当前"
src\Windows\StatisticsWindow.cs|||"Previous"|||"之前"
src\Windows\StatisticsWindow.cs|||"Change"|||"变化"
src\Windows\StatisticsWindow.cs|||"Most active zones"|||"最活跃区域"
src\Windows\StatisticsWindow.cs|||"LAST {comparisonDays} DAYS"|||"最近 {comparisonDays} 天"
src\Windows\StatisticsWindow.cs|||"No activity"|||"无活动"
src\Windows\StatisticsWindow.cs|||"PREVIOUS {comparisonDays} DAYS"|||"之前 {comparisonDays} 天"
src\Windows\StatisticsWindow.cs|||"Peak activity"|||"活动高峰"
src\Windows\StatisticsWindow.cs|||"Not enough data in this window"|||"此时间窗口内数据不足"
src\Windows\StatisticsWindow.cs|||"new"|||"新增"
src\Windows\StatisticsWindow.cs|||"no data"|||"无数据"
src\Windows\StatisticsWindow.cs|||"Click a duty to inspect its best runs"|||"点击副本查看其最佳记录"
src\Windows\StatisticsWindow.cs|||"Duty"|||"副本"
src\Windows\StatisticsWindow.cs|||"Type"|||"类型"
src\Windows\StatisticsWindow.cs|||"Runs"|||"次数"
src\Windows\StatisticsWindow.cs|||"Items"|||"物品"
src\Windows\StatisticsWindow.cs|||"Per run"|||"每场"
src\Windows\StatisticsWindow.cs|||"Avg time"|||"平均时间"
src\Windows\StatisticsWindow.cs|||"Best time"|||"最佳时间"
src\Windows\StatisticsWindow.cs|||"Last run"|||"最近一次"
src\Windows\StatisticsWindow.cs|||"{stat.Value.AverageTimeMinutes:F1}m"|||"{stat.Value.AverageTimeMinutes:F1}分"
src\Windows\StatisticsWindow.cs|||"{stat.Value.FastestTimeMinutes:F1}m"|||"{stat.Value.FastestTimeMinutes:F1}分"
src\Windows\StatisticsWindow.cs|||"Duration"|||"耗时"
src\Windows\StatisticsWindow.cs|||"abandoned"|||"已放弃"
src\Windows\StatisticsWindow.cs|||"No completed runs yet"|||"暂无已完成记录"
src\Windows\StatisticsWindow.cs|||"Sastasha, Titan, Alexander..."|||"沙斯塔夏、泰坦、亚历山大..."
src\Windows\StatisticsWindow.cs|||"iLvl"|||"品级"
src\Windows\StatisticsWindow.cs|||"Unknown item"|||"未知物品"
src\Windows\StatisticsWindow.cs|||"Your collection"|||"你的收藏"
src\Windows\StatisticsWindow.cs|||"Export"|||"导出"
src\Windows\StatisticsWindow.cs|||"Files are written to your Documents folder."|||"文件将写入你的“文档”文件夹。"
src\Windows\StatisticsWindow.cs|||"Complete history with every field"|||"包含所有字段的完整历史"
src\Windows\StatisticsWindow.cs|||"Spreadsheet-friendly"|||"适合表格软件"
src\Windows\StatisticsWindow.cs|||"Danger zone"|||"危险区域"
src\Windows\StatisticsWindow.cs|||"Total items"|||"物品总数"
src\Windows\StatisticsWindow.cs|||"Unique items"|||"不重复物品"
src\Windows\StatisticsWindow.cs|||"High quality"|||"高品质 (HQ)"
src\Windows\StatisticsWindow.cs|||"Items / day"|||"日均物品"
src\Windows\StatisticsWindow.cs|||"Current streak"|||"当前连续"
src\Windows\StatisticsWindow.cs|||"Longest streak"|||"最长连续"
src\Windows\StatisticsWindow.cs|||"Days played"|||"游玩天数"
src\Windows\StatisticsWindow.cs|||"{filteredItems.Count:N0} results"|||"{filteredItems.Count:N0} 条结果"
src\Windows\StatisticsWindow.cs|||"Nothing matches these filters"|||"没有符合筛选条件的内容"
src\Windows\StatisticsWindow.cs|||"Reset filters"|||"重置筛选"
src\Windows\StatisticsWindow.cs|||"Peak hour"|||"高峰时段"
src\Windows\StatisticsWindow.cs|||"{peakHour.Key:D2}:00  ·  {peakHour.Value:N0} items"|||"{peakHour.Key:D2}:00  ·  {peakHour.Value:N0} 件物品"
src\Windows\StatisticsWindow.cs|||"Average per hour"|||"每小时平均"
src\Windows\StatisticsWindow.cs|||"{avgPerHour:F1} items"|||"{avgPerHour:F1} 件物品"
src\Windows\StatisticsWindow.cs|||"no change"|||"无变化"
src\Windows\StatisticsWindow.cs|||"No duties recorded yet"|||"暂无副本次数记录"
src\Windows\StatisticsWindow.cs|||"Duties tracked"|||"追踪副本数"
src\Windows\StatisticsWindow.cs|||"Total runs"|||"总运行次数"
src\Windows\StatisticsWindow.cs|||"Completions"|||"通关次数"
src\Windows\StatisticsWindow.cs|||"Items looted"|||"拾取物品数"
src\Windows\StatisticsWindow.cs|||"No {selectedType.ToLower()} runs recorded"|||"暂无 {selectedType.ToLower()} 记录"
src\Windows\StatisticsWindow.cs|||"No recent runs"|||"暂无最近记录"
src\Windows\StatisticsWindow.cs|||"Nothing matching this content type yet."|||"尚无符合此内容类型的记录。"
src\Windows\StatisticsWindow.cs|||"{run.DurationMinutes:F1}m"|||"{run.DurationMinutes:F1}分"
src\Windows\StatisticsWindow.cs|||"Pick a duty first"|||"请先选择一个副本"
src\Windows\StatisticsWindow.cs|||"MOST ITEMS"|||"物品最多"
src\Windows\StatisticsWindow.cs|||"FASTEST CLEARS"|||"最快通关"
src\Windows\StatisticsWindow.cs|||"Instanced battle content"|||"副本战斗内容"
src\Windows\StatisticsWindow.cs|||"Search"|||"搜索"
src\Windows\StatisticsWindow.cs|||"No zones found"|||"未找到区域"
src\Windows\StatisticsWindow.cs|||"Look up any duty's loot table"|||"查询任意副本的战利品表"
src\Windows\StatisticsWindow.cs|||"{zoneSearchResults.Count} matches"|||"{zoneSearchResults.Count} 个匹配"
src\Windows\StatisticsWindow.cs|||"Nothing is blacklisted"|||"黑名单为空"
src\Windows\StatisticsWindow.cs|||"{blacklistedIds.Count} hidden items"|||"已隐藏 {blacklistedIds.Count} 件物品"
src\Windows\StatisticsWindow.cs|||"Clear blacklist"|||"清空黑名单"
src\Windows\StatisticsWindow.cs|||"Items in history"|||"历史物品数"
src\Windows\StatisticsWindow.cs|||"Days tracked"|||"记录天数"
src\Windows\StatisticsWindow.cs|||"Last updated"|||"最后更新"
src\Windows\StatisticsWindow.cs|||"Export as JSON"|||"导出为 JSON"
src\Windows\StatisticsWindow.cs|||"Export as CSV"|||"导出为 CSV"
src\Windows\StatisticsWindow.cs|||"Deleting history cannot be undone"|||"删除历史记录后无法恢复"
src\Windows\StatisticsWindow.cs|||"Delete all history"|||"删除所有历史记录"
src\Windows\StatisticsWindow.cs|||"Cancel"|||"取消"
src\Windows\StatisticsWindow.cs|||"The game keeps running while this finishes"|||"完成前游戏会继续运行"
src\Windows\StatisticsWindow.cs|||"updating{dots}"|||"更新中{dots}"
src\Windows\StatisticsWindow.cs|||"Overview"|||"总览"
src\Windows\StatisticsWindow.cs|||"History"|||"历史"
src\Windows\StatisticsWindow.cs|||"Trends"|||"趋势"
src\Windows\StatisticsWindow.cs|||"Analytics"|||"分析"
src\Windows\StatisticsWindow.cs|||"Duties"|||"副本"
src\Windows\StatisticsWindow.cs|||"Zone Finder"|||"区域查找"
src\Windows\StatisticsWindow.cs|||"Blacklist"|||"黑名单"
src\Windows\StatisticsWindow.cs|||"Leaderboard"|||"排行榜"
src\Windows\StatisticsWindow.cs|||"Recent runs"|||"最近记录"
src\Windows\StatisticsWindow.cs|||"Best runs"|||"最佳记录"
src\Windows\StatisticsWindow.cs|||"Today"|||"今天"
src\Windows\StatisticsWindow.cs|||"This week"|||"本周"
src\Windows\StatisticsWindow.cs|||"This month"|||"本月"
src\Windows\StatisticsWindow.cs|||"All time"|||"全部时间"
src\Windows\StatisticsWindow.cs|||"All"|||"全部"
src\Windows\StatisticsWindow.cs|||"Alliance Raid"|||"团队任务"
src\Windows\StatisticsWindow.cs|||"Dungeon"|||"地下城"
src\Windows\StatisticsWindow.cs|||"Trial"|||"讨伐战"
src\Windows\StatisticsWindow.cs|||"Raid"|||"大型任务"
src\Windows\StatisticsWindow.cs|||"Deep Dungeon"|||"深层迷宫"
src\Windows\StatisticsWindow.cs|||"Criterion Dungeon"|||"异闻迷宫"
src\Windows\StatisticsWindow.cs|||"Variant Dungeon"|||"多变迷宫"
src\Windows\StatisticsWindow.cs|||"Ultimate Raid"|||"绝境战"
src\Windows\StatisticsWindow.cs|||"Content Type 0"|||"内容类型 0"
src\Windows\StatisticsWindow.cs|||Run a dungeon, trial or raid and LootView will start keeping score.|||进行一次地下城、讨伐战或大型任务，LootView 就会开始记录成绩。
src\Windows\StatisticsWindow.cs|||Dungeons, trials and raids (normal, savage and ultimate) are supported. Overworld zones and some special content have no drop table on record.|||支持地下城、讨伐战和大型任务（普通、零式和绝境）。野外区域和部分特殊内容没有掉落表记录。
src\Windows\StatisticsWindow.cs|||Type a dungeon, trial or raid name and press Enter.|||输入地下城、讨伐战或大型任务的名称后按回车。
src\Windows\StatisticsWindow.cs|||Right-click an item in the loot list to stop tracking it.|||在战利品列表中右键点击物品即可停止追踪。
src\Windows\StatisticsWindow.cs|||Every recorded item, duty run and daily statistic is removed permanently. Export a backup first.|||所有已记录的物品、副本记录和每日统计都将被永久删除。请先导出备份。
'@

$total = 0
$miss = 0
$byFile = @{}

foreach ($line in ($raw -split "`r?`n")) {
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    $parts = $line -split '\|\|\|', 3
    if ($parts.Count -lt 3) { continue }
    $rel = $parts[0]
    if (-not $byFile.ContainsKey($rel)) { $byFile[$rel] = New-Object System.Collections.ArrayList }
    [void]$byFile[$rel].Add(@($parts[1], $parts[2]))
}

foreach ($rel in $byFile.Keys) {
    $path = Join-Path $root $rel
    if (-not (Test-Path $path)) {
        Write-Warning "找不到文件: $rel"
        $miss += $byFile[$rel].Count
        continue
    }

    $text = [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8)
    $orig = $text

    foreach ($pair in $byFile[$rel]) {
        $old = [string]$pair[0]
        $new = [string]$pair[1]
        if ($text.Contains($old)) {
            $text = $text.Replace($old, $new)
            $total++
        } else {
            if (-not $text.Contains($new)) {
                Write-Warning "[未匹配] $rel : $old"
                $miss++
            }
        }
    }

    if ($text -ne $orig) {
        [IO.File]::WriteAllText($path, $text, $csEnc)
        Write-Host "[已修改] $rel" -ForegroundColor Green
    }
}

# =========================================================
# 3. 结构性/动态补丁
# =========================================================

# 3.1 ConfigWindow.cs
$pConfig = Join-Path $root "src\Windows\ConfigWindow.cs"
if (Test-Path $pConfig) {
    $t = [IO.File]::ReadAllText($pConfig, [Text.Encoding]::UTF8)
    $t = $t.Replace('"玩家获赞数"', '"最优队员推荐"').Replace('"玩家获赞"', '"最优队员推荐"')
    $t = $t.Replace('"赞横幅"', '"最优队员推荐横幅"').Replace('"赞"', '"最优队员推荐"')
    if ($t.Contains('Minions, mounts,')) {
        $t = [regex]::Replace($t, 'Minions, mounts,[\s\S]*?haven[’''`]?t\.', '宠物、坐骑、乐谱、九宫幻卡、动作、发型、肖像框及其他收藏品会在图标上显示标记：已解锁显示对勾，未解锁显示金星。')
    }
    $t = [regex]::Replace($t, 'Game language:\s*(\{[^}]+\})\.\s*Loot is read from the game''s log messages,\s*which work the same in every language\.', '游戏语言：$1。战利品通过游戏日志消息读取，在所有语言下工作方式相同。')
    [IO.File]::WriteAllText($pConfig, $t, $csEnc)
}

# 3.2 StatisticsWindow.cs
$pStat = Join-Path $root "src\Windows\StatisticsWindow.cs"
if (Test-Path $pStat) {
    $t = [IO.File]::ReadAllText($pStat, [Text.Encoding]::UTF8)
    $t = [regex]::Replace($t, '\$\"\{history\.TotalItemsObtained:N0\}[^\"]*items recorded across[^\"]*\{history\.DailyStatistics\.Count:N0\}[^\"]*days\"', '$"已记录 {history.TotalItemsObtained:N0} 件物品，共 {history.DailyStatistics.Count:N0} 天"')
    $t = [regex]::Replace($t, '\$\"\{history\.TotalItemsObtained:N0\}[^\"]*items[^\"]*across[^\"]*\{history\.DailyStatistics\.Count:N0\}[^\"]*days\"', '$"已记录 {history.TotalItemsObtained:N0} 件物品，共 {history.DailyStatistics.Count:N0} 天"')

    if (-not $t.Contains("LocalizeContentType(")) {
        $helper = @'
    private static string LocalizeContentType(string ct) => ct switch
    {
        "Dungeon" => "地下城",
        "Trial" => "讨伐战",
        "Raid" => "大型任务",
        "Alliance Raid" => "团队任务",
        "Ultimate Raid" => "绝境战",
        "Deep Dungeon" => "深层迷宫",
        "Variant Dungeon" => "多变迷宫",
        "Criterion Dungeon" => "异闻迷宫",
        _ => ct
    };

    private static string GetContentTypeName(uint contentTypeId)
'@
        $t = $t.Replace("    private static string GetContentTypeName(uint contentTypeId)", $helper)
    }

    $t = $t.Replace("d.Value.ContentType == selectedType", "(d.Value.ContentType == selectedType || LocalizeContentType(d.Value.ContentType) == selectedType)")
    $t = $t.Replace("s.Value.ContentType == selectedType", "(s.Value.ContentType == selectedType || LocalizeContentType(s.Value.ContentType) == selectedType)")
    $t = $t.Replace("r.ContentType == selectedType", "(r.ContentType == selectedType || LocalizeContentType(r.ContentType) == selectedType)")
    $t = $t.Replace("stat.Value.ContentType)", "LocalizeContentType(stat.Value.ContentType))")
    $t = $t.Replace("run.ContentType)", "LocalizeContentType(run.ContentType))")
    $t = $t.Replace("result.ContentType,", "LocalizeContentType(result.ContentType),")
    [IO.File]::WriteAllText($pStat, $t, $csEnc)
}

# 3.3 RollWindow.cs
$pRoll = Join-Path $root "src\Windows\RollWindow.cs"
if (Test-Path $pRoll) {
    $t = [IO.File]::ReadAllText($pRoll, [Text.Encoding]::UTF8)
    $t = $t.Replace('var label = choice.ToString();', 'var label = choice switch { Services.RollChoice.Need => "需求", Services.RollChoice.Greed => "贪婪", Services.RollChoice.Pass => "放弃", _ => choice.ToString() };')
    $t = $t.Replace('var note = $"Rolling {rollInfo.PendingChoice}...";', 'var noteLabel = rollInfo.PendingChoice switch { Services.RollChoice.Need => "需求", Services.RollChoice.Greed => "贪婪", Services.RollChoice.Pass => "放弃", _ => rollInfo.PendingChoice.ToString() }; var note = $"正在掷骰 {noteLabel}...";')
    $t = $t.Replace('text += "\nYou already have this unlocked.";', 'text += "\n你已经解锁了此物品。";')
    $t = $t.Replace('var name = mine ? "You" : winner;', 'var name = mine ? "你" : winner;')

    if (-not $t.Contains("LocalizeRollType(")) {
        $helper = @"
    private static string LocalizeRollType(object? t) => (t?.ToString()) switch
    {
        "Need" => "需求",
        "Greed" => "贪婪",
        "Pass" => "放弃",
        "Decided" => "已决定",
        "Pending" => "待定",
        "Rolling" => "掷骰中",
        "Timed out" => "已超时",
        "No roll" => "未掷骰",
        _ => t?.ToString() ?? ""
    };

    public override void Dispose()
"@
        $t = $t.Replace("    public override void Dispose()", $helper)
    }

    $t = $t.Replace('var ts = ImGui.CalcTextSize(roll.RollType);', 'var rollTypeText = LocalizeRollType(roll.RollType); var ts = ImGui.CalcTextSize(rollTypeText);')
    $t = $t.Replace('dl.AddText(new Vector2(pillMin.X + pillPad, textY), Theme.U32(rollColor), roll.RollType);', 'dl.AddText(new Vector2(pillMin.X + pillPad, textY), Theme.U32(rollColor), rollTypeText);')
    $t = $t.Replace('var ts = ImGui.CalcTextSize(rollType);', 'var rollTypeText = LocalizeRollType(rollType); var ts = ImGui.CalcTextSize(rollTypeText);')
    $t = $t.Replace('dl.AddText(new Vector2(pillMin.X + pillPad, textY), Theme.U32(rollColor, dim), rollType);', 'dl.AddText(new Vector2(pillMin.X + pillPad, textY), Theme.U32(rollColor, dim), rollTypeText);')
    [IO.File]::WriteAllText($pRoll, $t, $csEnc)
}

# 3.4 CommendationBanner.cs：中文横幅 + 36px 高清字体 + 轻投影
$pBanner = Join-Path $root "src\UI\CommendationBanner.cs"
if (Test-Path $pBanner) {
    $t = [IO.File]::ReadAllText($pBanner, [Text.Encoding]::UTF8)

    $t = [regex]::Replace($t, 'Plugin\.PluginInterface\.UiBuilder\.FontAtlas\.NewGameFontHandle\(\s*new GameFontStyle\(GameFontFamilyAndSize\.TrumpGothic68\)\);', 'Plugin.PluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk => tk.AddDalamudDefaultFont(36f)));')
    $t = [regex]::Replace($t, 'var title = counted > 1 \? "Player Commendations" : "Player Commendation!";', 'var title = "获得最优队员推荐！";')
    $t = $t.Replace('"Player Commendations"', '"获得最优队员推荐！"').Replace('"Player Commendation!"', '"获得最优队员推荐！"').Replace('"Player Commendation"', '"获得最优队员推荐！"')
    $t = [regex]::Replace($t, 'var detail = \$"You have \{total - \(gained - counted\):N0\} in total";', 'var detail = $"累计获得 {total - (gained - counted):N0} 次";')
    $t = [regex]::Replace($t, 'You have \{([^}]+)\} in total', '累计获得 {$1} 次')
    $t = $t.Replace('using ((null as IDisposable))', 'using (titleFont.Available ? titleFont.Push() : null)')
    $t = $t.Replace('var titleSize = 52f * scale;', 'var titleSize = 36f * scale;')
    $t = $t.Replace('var counterSize = titleSize * 1.2f;', 'var counterSize = titleSize * 1.1f;')

    $drawPattern = '(?s)private static void DrawOutlined\(ImDrawListPtr dl, ImFontPtr font, float size, Vector2 pos, string text, uint color, uint outline, float scale\)\s*\{.*?\n    \}'
    $drawNew = @'
private static void DrawOutlined(ImDrawListPtr dl, ImFontPtr font, float size, Vector2 pos, string text, uint color, uint outline, float scale)
    {
        var shadow = new Vector2(1.2f, 1.6f) * scale;
        dl.AddText(font, size, pos + shadow, outline, text);
        dl.AddText(font, size, pos + new Vector2(-0.5f, 0.5f) * scale, outline, text);
        dl.AddText(font, size, pos, color, text);
    }
'@
    if ($t -match $drawPattern) {
        $t = [regex]::Replace($t, $drawPattern, $drawNew)
    }

    [IO.File]::WriteAllText($pBanner, $t, $csEnc)
    Write-Host "[已修复] src\UI\CommendationBanner.cs" -ForegroundColor Green
}

# =========================================================
# 4. 更新清单 Description / Punchline（csproj + 所有 LootView.json）
# =========================================================
$newDesc = @"
LootView 是一款面向你与队友的实时战利品追踪器，内置永久历史记录与详细统计。

功能特色

支持所有客户端语言：英语、日语、德语和法语。

- 实时悬浮窗：列出每件掉落物的图标、稀有度、数量、获得者及获得时间。
- 估算战利品市场价值，通过 Universalis 按你所在主服务器定价。
- 悬浮窗旁的货币抽屉：显示你持有的所有货币、上限及每周神典石限制。
- 其他玩家给予你最优队员推荐时在屏幕上显示横幅。
- 掷骰期间出现的需求/贪婪面板：显示每件物品的剩余时间、各人的需求/贪婪/放弃、谁还在犹豫以及最终赢家。可直接在面板中掷骰，并隐藏游戏原生的战利品窗口。
- 已拥有的收藏品（宠物、坐骑、乐谱、九宫幻卡、动作、发型、肖像框）会在图标上显示标记。
- 详细的物品提示框：包含物品等级、职业、属性、加成、魔晶石孔位与市场价格。
- 地下城、讨伐战和大型任务的战利品表——支持当前所在副本或任意搜索的副本。
- 可搜索的历史记录：支持按物品名称、稀有度、区域、高品质（HQ）和获得者筛选。
- 统计功能：稀有度分布、热门区域、每日与每小时活动、连续游玩记录及周期对比。
- 副本追踪器：记录下本次数、通关时间、每场获得物品数及个人最佳成绩。
- 随时可导出为 JSON 或 CSV。

快速上手

输入 /lv 打开追踪器，输入 /lv config 打开设置。也可通过服务器信息栏打开。
右键点击任意物品可试穿、查询资料、复制名称或加入黑名单。
遇到错误或有想法？在 设置 > 诊断 中可复制报告并打开 GitHub 问题页面，或前往 Discord 讨论：https://discord.gg/9kjUjWDBkJ

隐私说明

你的历史记录仅保存在本地 Dalamud 配置文件夹中，绝不上传。市场价格来自 universalis.app，战利品表来自 garlandtools.org；这两类请求仅发送物品或副本 ID。可在设置中关闭价格查询。
"@
$newPunchline = "实时查看你和队友拾取的每一件掉落物品。"

$jsonFiles = Get-ChildItem $root -Recurse -Filter "LootView.json"
foreach ($f in $jsonFiles) {
    try {
        $obj = Get-Content $f.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        $obj.Description = $newDesc
        if ($obj.PSObject.Properties.Name -contains "Punchline") { $obj.Punchline = $newPunchline }
        [IO.File]::WriteAllText($f.FullName, ($obj | ConvertTo-Json -Depth 10), (New-Object System.Text.UTF8Encoding -ArgumentList $false))
        Write-Host "[已更新 JSON] $($f.FullName)" -ForegroundColor Green
    } catch { Write-Warning "JSON 更新失败: $($f.FullName)" }
}

$csproj = Join-Path $root "LootView.csproj"
if (Test-Path $csproj) {
    [xml]$xml = Get-Content $csproj -Raw -Encoding UTF8
    $pg = $xml.Project.PropertyGroup | Select-Object -First 1
    $node = $pg.SelectSingleNode("Description")
    if (-not $node) { $node = $xml.CreateElement("Description"); $pg.AppendChild($node) | Out-Null }
    $node.InnerText = $newDesc
    $pNode = $pg.SelectSingleNode("Punchline")
    if (-not $pNode) { $pNode = $xml.CreateElement("Punchline"); $pg.AppendChild($pNode) | Out-Null }
    $pNode.InnerText = $newPunchline

    $settings = New-Object System.Xml.XmlWriterSettings
    $settings.Indent = $true
    $settings.Encoding = New-Object System.Text.UTF8Encoding($false)
    $w = [System.Xml.XmlWriter]::Create($csproj, $settings)
    $xml.Save($w); $w.Close()
    Write-Host "[已更新 csproj]" -ForegroundColor Green
}

Write-Host ""
Write-Host "完整汉化完成：成功匹配 $total 条，未匹配 $miss 条。" -ForegroundColor Cyan