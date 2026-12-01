# 德州扑克桌面开发说明

团结引擎 1.8.5（编辑器 `2022.3.62t7`）项目。德州扑克是俯视赌场大厅中第一张接通进桌和结算流程的牌桌。本次开发覆盖固定荷官视角、牌与筹码显示、行动和计时提示、技能按钮、NPC 反应和事件音效。

## 运行与快速验证

用团结打开仓库根目录。构建从 [CasinoLobby.scene](../CasinoFloor/CasinoLobby.scene) 启动，德州桌场景也已加入 [构建场景列表](../../ProjectSettings/EditorBuildSettings.asset)。

1. 在大厅进入 **Play Mode**。用 **WASD** 或方向键移动到德州桌的荷官侧，按 **E** 进桌。大厅左门通往洗手间，右门通往经理办公室。其他牌桌继续显示占位面板，可按 **Esc** 关闭。
2. 在 **Game** 标签中点 **Deal cards**。假数据发出三张公共牌、各座位的两张手牌和示例筹码，并开启 8 秒荷官窗口。
3. 点击 **Peek** 或 **Distract**。前者触发 2 号位起疑，后者触发 3 号位起疑。座位短暂高亮，桌毡保留最新提示，并播放起疑音效。如果错过窗口，可点上方的 **Open dealer window** 重新开启。
4. 点 **Settle hand → Return to lobby**。结算窗显示本手示例底池，返回后恢复进桌前的位置。再次按 **E** 会开一场新会话，从 `PRE-FLOP` 开始，公共牌和手牌为空，各座位下注与底池归零，初始行动座位为 2 号位。桌面的 **Lobby [Esc]** 也可提前返回。

也可以直接打开 [PokerTablePreview.scene](PokerTablePreview.scene)，点 **Play** 后切到 **Game**。建议先用 16:9 查看布局。编辑模式的 **Hierarchy** 里可见 `Main Camera` 和 `Poker Table` 两个根对象，牌桌 Canvas 在运行时生成。

## 已开发内容

| 模块 | 行为 |
| --- | --- |
| 大厅入口 | `CasinoWalk` 找到附近牌桌的荷官点，按 E 调用 `CasinoAnchor.RequestGame()`。监听者通过 `TableRequested` 收到请求，调用 `TryHandleRequest()` 认领。德州锚点 `table.poker` 加载已配置的场景，未认领的请求显示大厅占位面板。 |
| 荷官视角 | 上方三个 NPC 座位复用大厅立绘，中央是桌毡、五个公共牌槽和底池，下方是荷官操作区。牌背与桌毡使用占位图。 |
| 牌与筹码 | 公共牌及每座两张手牌支持正面、牌背和空位。座位显示剩余筹码及本轮下注，桌面单独显示底池。正数金额旁显示筹码图标，归零时保留数字。 |
| 行动与计时 | 行动座位以金色描边和 `TO ACT` 标识。计时对象独立显示在秒数旁，支持指定座位、荷官窗口或无计时。归零显示红色 `00 s` 与 `TIME UP`，随后由状态源决定如何推进。 |
| 技能 | 按外部数据渲染名称、可用状态和禁用原因。有效点击向上游发送技能 ID。 |
| NPC 反应 | 根据座位 ID 高亮约 3 秒，同时显示事件原文、技能效果和疑心变化。提示在高亮结束后保留，下一条有效反应替换它，开新一手时清空。 |
| 音效与结算 | 发牌、有效点击和 NPC 起疑各有短音效。音效按类型与事件 ID 去重，界面刷新只更新显示。结算文案由快照提供，返回动作由场景控制器绑定。 |

## 开发预览

**DEV PREVIEW** 工具栏在编辑器和 Development Build 中可用。常规进桌与模拟结算流程可直接使用桌面上方按钮。

| 控件 | 验证方法 |
| --- | --- |
| **Deal hands**、**Next street** | 先发座位牌背，公共牌仍为 0。连点三次 **Next street**，公共牌从 0 变为 3、4、5 张。模拟转牌先盖住第四张，河牌时翻开，3 号位也会亮牌。 |
| **New hand** | 清空公共牌、手牌、下注、底池、旧反应和结算，保留座位筹码。 |
| **Next actor** | 轮换 NPC 行动座位，核对金色描边、`TO ACT` 和当前行动者同步变化。 |
| **Open dealer window**、**Close dealer window** | 开启时计时对象切到荷官，NPC 维持行动高亮。关闭时恢复 NPC 计时。假数据中 `Swap` 显示 `Not equipped`。 |
| **-5 s**、**+5 s**、**Reset time** | 调整当前计时。减到 0 后，先显示 `TIME UP`，再由假数据源换到下一位 NPC，或关闭过期的荷官窗口。 |
| **Test A (Seat 02)**、**Test B (Seat 03)** | A 使 2 号位起疑（`+12`），B 使 3 号位放松警惕（`-7`）。按 A → B → A 可验证重复 A 保留 B 的提示和原有高亮计时。A 播放起疑声，B 展示负向变化。 |

## 正式策略接口

当前由 [PokerTablePreview.cs](PokerTablePreview.cs) 提供可替换的样例数据。正式牌局和策略模块负责发牌、下注、筹码结算、NPC 决策、技能判定、疑心数值和超时推进。桌面负责把这些结果显示出来，并上报用户的技能意图。接口位于 `CyberCasino.Poker` 命名空间。

| 方向 | 接口 | 接入方式 |
| --- | --- | --- |
| 桌面 → 策略 | `PokerTableView.SkillRequested`，类型为 `Action<string>` | 订阅后收到技能 ID。策略模块用自己的当前会话、牌局和窗口状态校验并执行请求，再发布结果。组件停用或销毁时解除订阅。 |
| 策略 → 桌面 | `PokerTableView.Render(PokerTableState state)` | 下发当前完整快照。初次接入和状态变化时调用，快照先于引用其座位的反应事件发布。 |
| 策略 → 桌面 | `PokerTableView.PlayReaction(PokerTableReaction reaction)` | 下发座位反应、技能效果和带符号的疑心变化。按座位 ID 定位，并以稳定的事件 ID 去重。 |
| 策略 → 桌面 | `PokerTableView.PlaySound(PokerTableSound sound, string eventId)` | 发牌时传 `PokerTableSound.Deal` 和稳定的发牌事件 ID。有效 UI 点击由视图产生点击音，起疑音由反应事件触发。返回值表示这次调用是否开始播放。 |
| 场景控制器 → 桌面 | `PokerTableView.SetLobbyAction(Action exit)` | 为顶部大厅按钮和结算返回按钮绑定场景切换。 |

德州锚点已配置场景路径。接入德州策略时可直接替换牌桌的数据源。扩展其他桌位时，处理器可按 `anchorId` 匹配请求，并在 `TableRequested` 回调中调用 `TryHandleRequest()` 认领。

### 快照字段

完整字段与可见性枚举见 [PokerTableState.cs](PokerTableState.cs)。

| 数据 | 字段与约定 |
| --- | --- |
| 牌局 | `HandId` 在同一手内保持稳定，开新手时更新。 `Street` 是当前街道的显示文本。 `CommunityCards` 按发牌顺序提供。 |
| 座位 | `Seats` 按荷官视角从左到右排列。每个座位提供稳定的 `Id`、`Name`、可选的 `Portrait`、剩余筹码 `Stack`、本轮下注 `Bet` 和 `HoleCards`。当前布局读取前三个座位。 |
| 牌面 | `PokerCard` 包含 `Rank`、`Suit` 和 `Visibility`。正面用 `FaceUp`，牌背用 `FaceDown`，空位用 `Empty`。隐藏的牌可直接传 `PokerCard.FaceDown`。开新手时传空牌数组，并将本轮 `Bet` 与 `Pot` 清零。 |
| 底池 | `Pot` 是显示金额，由策略模块提供。各座位的 `Bet` 与底池分别渲染。 |
| 行动与计时 | `ActingSeatId` 控制行动高亮。 `TimerTarget` 可为 `Seat`、`Dealer` 或 `None`。选择 `Seat` 时传 `TimerSeatId`，它可以和行动座位不同。 `RemainingSeconds` 是当前显示秒数。 |
| 技能列表 | `Skills` 提供 `Id`、`Label`、`Available` 和 `DisabledReason`。视图按数组顺序显示前三个技能，禁用原因只在对应按钮不可用时显示。 |
| 结算 | `Settlement` 有文字时显示结算窗，清空时关闭。结算快照可同时将 `TimerTarget` 设为 `None`、清空行动座位，并把技能设为不可用。 |

### 事件字段与去重

- `PokerTableReaction(eventId, seatId, message, effect, suspicionDelta, sound)` 接收会话内唯一的 `EventId`、目标 `SeatId`、提示 `Message`、效果文字 `Effect`、可空整数 `SuspicionDelta` 和可选 `AudioClip Sound`。重复投递沿用原事件 ID，每个新事件使用新 ID。仅使用旧构造函数时可显示反应，正式接入以带 ID 的构造函数启用去重。
- 正向疑心变化播放默认起疑音。传入 `Sound` 时优先播放指定片段。反应按 `EventId` 去重，音效按 `(PokerTableSound, eventId)` 去重。去重范围是该桌面实例的整个会话，跨手有效，再进桌建立新会话。
- 先渲染包含目标座位的快照，再发反应。 `Render` 可重复调用。更换 `HandId` 会清除上一手的反应表现，下一手的牌、下注等按新快照渲染。

### 接线示例

在 [PokerTablePreview.scene](PokerTablePreview.scene) 的 `Poker Table` 对象上替换 `PokerTablePreview`，保留 `PokerTableView` 和已绑定的美术、音频引用。替换组件负责初始化 `EventSystem`（当前预览使用 `StandaloneInputModule`）、绑定返回动作、订阅技能事件，并在 Unity 主线程发布快照和事件。顶部手牌操作按钮由当前假数据源通过同程序集的内部方法 `SetHandAction` 配置。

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
| [CasinoWalk.cs](../CasinoFloor/CasinoWalk.cs)、[CasinoAnchor.cs](../CasinoFloor/CasinoAnchor.cs) | 大厅移动、桌位请求与认领、返回位置。 |
| [PokerTablePreview.cs](PokerTablePreview.cs) | 样例牌局、计时源、测试事件、模拟结算和场景切换。 |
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

## 音效来源

三段音效均由 Kenney 提供，授权为 CC0 1.0。

| 项目音效 | 原始文件 | 长度 |
| --- | --- | --- |
| `DealCard.ogg` | [Casino Audio](https://kenney.nl/assets/casino-audio) 的 `cardSlide1.ogg` | 0.601 秒 |
| `ButtonClick.ogg` | [Interface Sounds](https://kenney.nl/assets/interface-sounds) 的 `click_001.ogg` | 0.100 秒 |
| `NpcSuspicion.ogg` | [Interface Sounds](https://kenney.nl/assets/interface-sounds) 的 `error_002.ogg` | 0.165 秒 |
