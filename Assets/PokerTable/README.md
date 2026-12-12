# 德州扑克桌面开发说明

团结引擎 1.8.5（编辑器 `2022.3.62t7`）项目。德州扑克是俯视赌场大厅中第一张接通进桌和结算流程的牌桌。本次开发覆盖固定荷官视角、牌与筹码显示、行动和计时提示、技能按钮、NPC 反应和事件音效。

## 运行与快速验证

用团结打开仓库根目录。构建从 [CasinoLobby.scene](../CasinoFloor/CasinoLobby.scene) 启动，德州桌场景也已加入 [构建场景列表](../../ProjectSettings/EditorBuildSettings.asset)。

1. 在大厅进入 **Play Mode**，点击顶部的 **扑克练习**。练习场使用示例牌局。直接点击大厅里的德州或 VIP 扑克桌，会进入正式牌局。
2. 在 **Game** 标签中点 **Open dealer window**，在首张牌发出前开启 8 秒荷官窗口。此时能点 **Stack Deck** 和 **Distract**。**Peek** 和 **Swap** 会在出现第一张暗牌后可用。
3. 逐次点击 **Deal next card**，按座位顺序发两轮暗牌。然后点 **Deal flop → Deal turn → Deal river**，公共牌数依次为 0 → 3 → 4 → 5。每次发牌前都可打开荷官窗口。窗口计时在发牌时继续，过期后可以重新开启。
4. 河牌发完后点击 **Settle hand**，结算窗会显示本手示例底池。可直接开始下一手，或用 **Return to lobby** 返回大厅。桌面的 **Lobby [Esc]** 也可提前返回。

也可以直接打开 [PokerTablePreview.scene](PokerTablePreview.scene)，点 **Play** 后切到 **Game**。在 16:9 和 4:3 下，发出首张暗牌并打开荷官窗口即可点击全部四个技能。编辑模式的 **Hierarchy** 里可见 `Main Camera` 和 `Poker Table` 两个根对象，牌桌 Canvas 在运行时生成。

## 已开发内容

| 模块 | 行为 |
| --- | --- |
| 大厅入口 | 大厅顶部的「扑克练习」加载独立练习场。正常点击赌桌会进入正式牌局。 |
| 荷官视角 | 上方三个 NPC 座位复用大厅立绘，中央是桌毡、五个公共牌槽和底池，下方是荷官操作区。牌背与桌毡使用占位图。 |
| 牌与筹码 | 每手从同一副 52 张牌堆发出暗牌与公共牌。公开快照的暗牌只传牌背。座位显示剩余筹码及本轮示例下注，桌面单独显示示例底池。 |
| 行动与计时 | 行动座位以金色描边和 `TO ACT` 标识。计时对象独立显示在秒数旁，支持指定座位、荷官窗口或无计时。归零显示红色 `00 s` 与 `TIME UP`，随后由状态源决定如何推进。 |
| 技能 | 显示四个技能的名称、可用状态和禁用原因。控制器按手牌、窗口、阶段、时间和目标校验意图。正式技能效果由后续步骤接入。 |
| NPC 反应 | 根据座位 ID 高亮约 3 秒，同时显示事件原文、技能效果和疑心变化。提示在高亮结束后保留，下一条有效反应替换它，开新一手时清空。 |
| 音效与结算 | 发牌、有效点击和 NPC 起疑各有短音效。音效按类型与事件 ID 去重，界面刷新只更新显示。结算文案由快照提供，返回动作由场景控制器绑定。 |

## 开发预览

**DEV PREVIEW** 工具栏在编辑器和 Development Build 中可用。常规进桌与模拟结算流程可直接使用桌面上方按钮。

验证发牌顺序时，在牌桌场景的 `Poker Table` 对象上勾选 **Use Fixed Deck Order**，然后进桌或点 **New hand**。固定牌序按梅花、方块、红桃、黑桃排列，各花色从 2 到 A。

| 控件 | 验证方法 |
| --- | --- |
| **Deal next card**、**Next street** | 使用与常规桌面相同的发牌状态。前者每次发一张暗牌，后者按街发出 3、1、1 张公共牌。 |
| **New hand** | 清空公共牌、手牌、下注、底池、旧反应和结算，保留座位筹码。 |
| **Next actor** | 轮换 NPC 行动座位，核对金色描边、`TO ACT` 和当前行动者同步变化。 |
| **-5 s**、**+5 s**、**Reset time** | 调整当前计时。减到 0 后先显示 `TIME UP`，随后换到下一位 NPC，或关闭过期的荷官窗口并恢复 NPC 计时。 |
| **Test A (Seat 02)**、**Test B (Seat 03)** | A 使 2 号位起疑（`+12`），B 使 3 号位放松警惕（`-7`）。按 A → B → A 可验证重复 A 保留 B 的提示和原有高亮计时。A 播放起疑声，B 展示负向变化。 |

## 正式策略接口

[PokerHand.cs](PokerHand.cs) 管理整手牌的牌堆、真实牌面、发牌阶段和结算状态。[PokerTablePreview.cs](PokerTablePreview.cs) 发布公开快照、示例下注和底池，并处理计时、技能校验及场景切换。接口位于 `CyberCasino.Poker` 命名空间。

| 方向 | 接口 | 接入方式 |
| --- | --- | --- |
| 桌面 → 策略 | `PokerTableView.SkillRequested`，类型为 `Action<string>` | 订阅后收到技能 ID。策略模块用自己的当前会话、牌局和窗口状态校验并执行请求，再发布结果。组件停用或销毁时解除订阅。 |
| 桌面 → 当前控制器 | `PokerTableView.ContextualSkillRequested` | 同程序集内传入渲染时绑定的手牌 ID、窗口 ID、阶段和目标。控制器重新校验当前状态。发牌或重新打开窗口会更新窗口 ID。 |
| 策略 → 桌面 | `PokerTableView.Render(PokerTableState state)` | 下发当前完整快照。初次接入和状态变化时调用，快照先于引用其座位的反应事件发布。 |
| 策略 → 桌面 | `PokerTableView.PlayReaction(PokerTableReaction reaction)` | 下发座位反应、技能效果和带符号的疑心变化。按座位 ID 定位，并以稳定的事件 ID 去重。 |
| 策略 → 桌面 | `PokerTableView.PlaySound(PokerTableSound sound, string eventId)` | 发牌时传 `PokerTableSound.Deal` 和稳定的发牌事件 ID。有效 UI 点击由视图产生点击音，起疑音由反应事件触发。返回值表示这次调用是否开始播放。 |
| 场景控制器 → 桌面 | `PokerTableView.SetLobbyAction(Action exit)` | 为顶部大厅按钮和结算返回按钮绑定场景切换。 |

正式牌局由大厅的 `CasinoNetwork` 和 `PokerTerminal` 驱动。练习场继续使用 `PokerTablePreview` 作为数据源。

### 快照字段

完整字段与可见性枚举见 [PokerTableState.cs](PokerTableState.cs)。

| 数据 | 字段与约定 |
| --- | --- |
| 牌局 | `HandId` 在同一手内保持稳定，开新手时更新。`Street` 是当前街道的显示文本。`Phase` 表示下一步牌局动作。`CommunityCards` 按发牌顺序提供。 |
| 操作机会 | `PendingDealCount` 表示下一批发牌数量。`HoleCardTargets` 提供当前可用的座位 ID 和从 0 开始的暗牌槽位。两者可以同时存在。`DealerWindowId` 为 0 时窗口已关闭。 |
| 座位 | `Seats` 按荷官视角从左到右排列。每个座位提供稳定的 `Id`、`Name`、可选的 `Portrait`、剩余筹码 `Stack`、本轮下注 `Bet` 和 `HoleCards`。当前布局读取前三个座位。 |
| 牌面 | `PokerCard` 包含 `Rank`、`Suit` 和 `Visibility`。正面用 `FaceUp`，牌背用 `FaceDown`，空位用 `Empty`。隐藏的牌可直接传 `PokerCard.FaceDown`。开新手时传空牌数组，并将本轮 `Bet` 与 `Pot` 清零。 |
| 底池 | `Pot` 是显示金额，由策略模块提供。各座位的 `Bet` 与底池分别渲染。 |
| 行动与计时 | `ActingSeatId` 控制行动高亮。 `TimerTarget` 可为 `Seat`、`Dealer` 或 `None`。选择 `Seat` 时传 `TimerSeatId`，它可以和行动座位不同。 `RemainingSeconds` 是当前显示秒数。 |
| 技能列表 | `Skills` 提供 `Id`、`Label`、`Available` 和 `DisabledReason`。视图按数组顺序显示前四个技能，禁用原因只在对应按钮不可用时显示。 |
| 结算 | `Settlement` 有文字时显示结算窗，清空时关闭。结算快照可同时将 `TimerTarget` 设为 `None`、清空行动座位，并把技能设为不可用。 |

### 事件字段与去重

- `PokerTableReaction(eventId, seatId, message, effect, suspicionDelta, sound)` 接收会话内唯一的 `EventId`、目标 `SeatId`、提示 `Message`、效果文字 `Effect`、可空整数 `SuspicionDelta` 和可选 `AudioClip Sound`。重复投递沿用原事件 ID，每个新事件使用新 ID。仅使用旧构造函数时可显示反应，正式接入以带 ID 的构造函数启用去重。
- 正向疑心变化播放默认起疑音。传入 `Sound` 时优先播放指定片段。反应按 `EventId` 去重，音效按 `(PokerTableSound, eventId)` 去重。去重范围是该桌面实例的整个会话，跨手有效，再进桌建立新会话。
- 先渲染包含目标座位的快照，再发反应。 `Render` 可重复调用。更换 `HandId` 会清除上一手的反应表现，下一手的牌、下注等按新快照渲染。

### 接线示例

在 [PokerTablePreview.scene](PokerTablePreview.scene) 的 `Poker Table` 对象上替换 `PokerTablePreview`，保留 `PokerTableView` 和已绑定的美术、音频引用。替换组件负责初始化 `EventSystem`（当前预览使用 `StandaloneInputModule`）、绑定返回动作、订阅技能事件，并在 Unity 主线程发布快照和事件。顶部按钮通过同程序集的内部方法 `SetHandAction` 和 `SetDealerWindowAction` 配置。

```csharp
using System;
using CyberCasino.Poker;

public static class PokerStrategyExample
{
    // 策略回调接受技能 ID，并在自己的牌局上下文中处理它。
    public static void Connect(PokerTableView view, Action<string> requestSkill, Action returnToLobby)
    {
        view.SkillRequested += requestSkill;
        view.SetLobbyAction(returnToLobby);
    }

    public static void PublishDeal(PokerTableView view, PokerTableState snapshot, string dealEventId)
    {
        view.Render(snapshot);
        view.PlaySound(PokerTableSound.Deal, dealEventId);
    }

    public static void PublishSkillResult(PokerTableView view, PokerTableState snapshot, PokerTableReaction result)
    {
        view.Render(snapshot);
        view.PlayReaction(result);
    }

    public static void Disconnect(PokerTableView view, Action<string> requestSkill)
    {
        view.SkillRequested -= requestSkill;
        view.SetLobbyAction(null);
    }
}
```

## 文件索引

| 文件 | 职责 |
| --- | --- |
| [CasinoNetwork.cs](../CasinoFloor/CasinoNetwork.cs) | 大厅入口及正式牌局的路由。 |
| [PokerHand.cs](PokerHand.cs) | 52 张牌堆、暗牌真实牌面、发牌与结算阶段。 |
| [PokerTablePreview.cs](PokerTablePreview.cs) | 公开快照、计时、技能校验、模拟结算和场景切换。 |
| [PokerTableState.cs](PokerTableState.cs) | 快照、座位、牌、技能、计时和反应数据。 |
| [PokerTableView.cs](PokerTableView.cs)、[PokerTableView.Layout.cs](PokerTableView.Layout.cs) | 数据渲染、技能 ID 上报、反应与音效去重、运行时 UI 布局。 |

## 实际验证记录

以下数字是各阶段在团结 1.8.5 隔离项目的 Play Mode 自动检查数。16:9 与 4:3 画面已在对应阶段实际渲染并查看，最终大厅流程也通过了发行版 C# 条件编译检查。

| 阶段 | 已通过的检查 |
| --- | --- |
| 固定视角预览 | 53 项，覆盖界面、按钮命中、倒计时、座位反应和大厅往返。 |
| 公共牌、手牌与筹码 | 130 项，覆盖 0 → 3 → 4 → 5、牌面可见性、筹码及新手清空。 |
| 行动座位与计时 | 156 项，覆盖 NPC 切换、荷官窗口、归零与后续状态、外部快照。 |
| 技能与反应 | 52 项，覆盖禁用原因、技能 ID、反应定位、提示保留、中文显示及重复事件。 |
| 音效与结算往返 | 59 项，从大厅 E 键绑定的交互方法入桌，验证模拟操作、结算返回原位和重新进桌。采样到 Unity 的发牌与起疑音频输出，重复快照和相同事件 ID 保持静默，禁用按钮也保持静默。 |
| 技能与发牌基础 | 147 项，覆盖 52 张牌的唯一性、固定牌序、逐张暗牌发放、公开牌背、荷官窗口与目标校验、逐街发牌、结算返回和两种画面比例的四个按钮点击。 |

## 音效来源

下列德州基础音效由 Kenney 提供，授权为 CC0 1.0。

| 项目音效 | 原始文件 | 长度 |
| --- | --- | --- |
| `CasinoSfx/CardDeal.ogg` | [Casino Audio](https://kenney.nl/assets/casino-audio) 的 `cardSlide1.ogg`，已裁剪 | 0.167 秒 |
| `ButtonClick.ogg` | [Interface Sounds](https://kenney.nl/assets/interface-sounds) 的 `click_001.ogg` | 0.100 秒 |
| `NpcSuspicion.ogg` | [Interface Sounds](https://kenney.nl/assets/interface-sounds) 的 `error_002.ogg` | 0.165 秒 |

`Assets/Resources/CasinoSfx` 中的纸牌、骰子和筹码录音取自 [Kenney Casino Audio](https://kenney.nl/assets/casino-audio)。按键撞击和弹珠碰撞取自 [Kenney Impact Sounds](https://kenney.nl/assets/impact-sounds)，机械开关取自 [Kenney RPG Audio](https://kenney.nl/assets/rpg-audio)，授权均为 CC0 1.0。赛鸭欢呼取自 Nocturnal_Vanguard 的 [Cheers](https://opengameart.org/content/cheers-0)，授权为 CC0 1.0。其余短提示音为项目合成。
