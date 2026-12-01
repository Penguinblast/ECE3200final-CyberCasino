# 荷官与出千：Unity 无视觉原型

纯 C# 三人无限注德州核心。复制 `Runtime` 目录即可集成，不依赖外部包。提供 Unity IMGUI 调试入口，不包含美术、动画、声音或正式 UI。代码兼容传统 C# 编译器；推荐 Unity 2022.3 或 Unity 6。尚未在 Unity 编辑器中实际运行验证。

## 立即试用

1. 在 Unity 新建空场景，将 `Runtime` 复制到 `Assets/DealerPrototype`。
2. 创建空 GameObject，挂载 `UnityDealerDriver`。
3. Play：点顶部牌位窥视前三张之一；其他按钮执行技能。
4. `Deal` 按顺序发一张底牌；发完六张进入下注。
5. `AI: one betting decision` 执行当前赌客的一次决策。下注结束后点 `Advance`，再点 `Deal` 烧牌并发下一阶段公共牌。
6. 河牌下注完成后 `Advance` 摊牌。超时会逐帧自动完成剩余流程。

调试入口中的换底牌固定选择座位 0 的第一张，换公共牌固定选择第一张；排序按钮反转顶部五张，切牌固定位置 7。完整选择能力通过 `Command` 提供。底部七张用文本展示。它是规则验收面板，不是最终右下角布局。

## 目录

- `Runtime/Poker.cs`：卡牌 ID、五张牌评价、5—7 张牌最佳五张枚举。
- `Runtime/Betting.cs`：下注状态机、短全下加注权、主池/边池、余数筹码。
- `Runtime/DealerGame.cs`：牌盒、发牌、真实计时、出千、核查事件。
- `Runtime/TableSession.cs`：三手赢两手的任务包装。
- `Runtime/UnityDealerDriver.cs`：可删除的 Unity 调试入口。
- `Tests.cs` / `run-tests.ps1`：独立编译与验证，不要复制到 Unity Assets。

## 时间与流程

`new DealerGame(seed)` 立即开始一手，调用 `Tick(deltaSeconds)` 驱动真实时间。Unity 入口使用 `Time.unscaledDeltaTime`，不受慢动作影响；游戏暂停时宿主必须停止 Tick。每手 75 秒，选择、思考、下注期间持续计时。

动作只能同时执行一个，完成时原子提交；超时取消未完成出千，不扣除或追加任何虚拟时间。正常发牌动作继续执行。超时后每个 Tick 自动推进一个正常动作或下注决定，直到结算；此时采用过牌/跟注保底策略。

底牌从庄家左侧开始，两圈各一张。翻牌前、转牌前、河牌前均烧一张顶牌。公共牌阶段的 `Deal` 将烧牌和该阶段发牌合并为一个原子动作：翻牌 1.6 秒，转牌/河牌各 1 秒。`SecondDeal` / `BottomDeal` 用于转牌或河牌时，也先烧顶牌，再从剩余牌堆取第二张/底张。普通底牌 0.6 秒。

## 牌盒与信息权限

`GetSnapshot()` 返回顶部七张、底部七张和当前操作状态。`Slot.Position` 从 0 开始；底部 Position=0 是最底牌。未知牌 `CardId=null`，不会把隐藏 ID 传给牌盒。已知信息跟随卡牌 ID，移动、切牌后不会遗忘。

`Card.Id = suit * 13 + rank - 2`；花色 C/D/H/S，点数 2—14。52 张必须唯一，固定牌序必须是 0—51 的排列。

全局 Snapshot 包含三家底牌，供荷官调试显示，不能给赌客 AI。AI 只能接收 `GetBetContext()`：自己的两张、公共牌、筹码与合法下注信息。完整牌堆未公开。

## 出千命令

`TryStartAction(command, out error)` 返回是否开始；拒绝不会改变牌或时间。操作后仍然必须用 Tick 推进。

| Skill | 参数 | 实际秒 | 暴露 |
|---|---|---:|---:|
| PeekOne | Index=顶部0—2 | 1.2 | 2 |
| PeekThree | 无 | 3 | 6 |
| PeekBottom | 无 | 1.2 | 2 |
| SecondDeal | 接收者由流程决定 | 1.4 | 5 |
| BottomDeal | 接收者由流程决定 | 1.8 | 7 |
| SortTop | Order=0—4的排列 | 3 | 8 |
| Cut | Index=切点，1至剩余张数-1 | 2 | 4 |
| SwapHole | Seat=0—2, Index=底牌0—1 | 3.5 | 12 |
| SwapBoard | Index=公共牌下标 | 4.5 | 18 |

换牌与顶牌交换，不复制卡牌。SwapHole 仅翻牌前第一次下注动作发生之前；SwapBoard 仅公共牌刚发完、本轮任何赌客尚未行动之前。下注开始后只能操作未发出的牌堆。公共牌替换属于游戏化技能，不是德州正常规则。翻牌三张合并发出，不支持对其中单张使用 SecondDeal/BottomDeal，可事先排序控制。

## 德州与下注对接

七选五枚举 21 个组合。牌型标准排序，无基础分或倍率；花色无大小，A2345 顺子最大点数记为 5，公共牌可单独构成最佳五张。`HandValue.CompareTo` 返回正数表示更大，0 表示平手。

`IBetStrategy.Decide(BetContext)` 是性格策略接口。默认 `CallingStrategy` 只过牌/跟注，不假装具备最优下注能力。精确判型不等于知道隐藏牌或精确胜率。

`RaiseTo.Amount` 是本轮累计下注目标，不是本次追加量。固定盲注 10/20；合法全下可以小于最小完整加注，但不足完整加注时不会自动重开已行动者的加注权。接口提供 `ToCall`、`MinimumRaiseTo`、`CanRaise`。非法动作抛异常且不扣筹码。

结算分层构建边池，弃牌者贡献仍在池中但无资格获胜；无人跟注部分退回。平分彩池剩余筹码从庄家左侧开始分配。`Awards` 包括返还与获奖，净收益应取最终筹码减初始筹码。`Winners` 表示未弃牌者中摊牌最大者，不等于所有边池获奖者。任务要求指定座位独赢。

## 警觉与核查

`Event` 输出 CheatCompleted、Delay、DealCompleted、TimeExpired、RoundFinished。订阅者负责转为性格相关警觉。不要同时挂临时警觉适配器和正式警觉实现。

临时 `SuspicionAdapter` 对所有赌客累加暴露，Sensitivity 默认均为1；不做自动下降。等待正常推进超过5秒后每秒0.8，超过12秒后每秒1.6；出千本身不重置拖延。真正发牌重置。迟疑累计采用积分计算，不依赖帧率。

85点请求核查，冻结计时和动作。宿主调用 `ResolveInspection(caught)`；caught=true 本手失败，否则继续。临时适配器的 `Resolve(false)` 额外将警觉压至50避免立刻重复核查。核心不随机判断被抓，不自动假定核查通过。正式性格、警觉下降、对白与核查证据由同伴替换。

## 任务与可通关样例

`TableSession` 支持三手独赢两手、通过奖励100、核查失败终止。每手重置500筹码，是任务测试模式，不是持久现金桌。大厅负责持久资金。

构造可通关验收局：三人固定牌堆用 `Enumerable.Range(0,52)`，庄家0，目标座位0；全部正常发牌，调用 CallingStrategy 完成下注。目标得到4C/7C，公共牌为9C/TC/JC/KC/2D；目标以7高于其他两家6和5的同花独赢。可通过构造参数 fixedDeck 传入。此例证明完整正常流程可通关，不代表随机任务一定可解。

当前随机三手模式未保证每个 seed 均能通过；后续应制作需要不同出千解法的关卡牌序并进行试玩，不把它当作已平衡内容。

## 验证

Windows PowerShell：

```powershell
.\run-tests.ps1
.\run-tests.ps1 -Exhaustive
```

使用系统 .NET Framework C# 编译器，无需安装 SDK。测试覆盖七选五、A低顺子、双三条葫芦、隐藏信息、完整牌局、超时、核查冻结、边池及短全下加注权。Exhaustive 额外枚举全部2,598,960种五张组合，对照标准牌型数量。

## 尚未包含

正式性格策略、诱导下注评价、手牌胜率模拟、正式 UI、美术动画、联网、存档、持续现金桌和多于三人的牌桌。下注策略运行期间应由宿主持续 Tick；耗时策略需要异步处理且不能把 Unity 主线程阻塞住。不要从事件回调重入发牌或下注接口，核查请求除外。


## 成功与失败判定（新增）

正式接入请用 `TableSession.Tick(deltaTime)` 驱动，替代直接 Tick 当前手牌。它在手牌终止后自动记录一次结果；重复 `Record()` 只返回已有结果，不会重复加胜场或发事件。Unity 调试入口已接入三手任务、下一手、结果显示和领取奖励。

- 单手 TargetWon：目标独赢（含其他人弃牌后目标成为唯一剩余者）。
- 单手 TargetTied：目标并列最大，不增加胜场；其他人平局且目标不在其中属于 TargetLost。
- 单手 TargetLost：目标弃牌或其最终牌较小。
- 单手 Caught：核查确认出千，本任务立即失败。
- 任务 Success：累计独赢两手，立即成功。
- 任务 NotEnoughWins：胜场加剩余手数不足两次时提前失败，无需再打一手。
- 任务 Abandoned：主动放弃，停止任务 Tick。
- 超时仅自动走完流程，不直接判负。正常输一手不等于任务立即失败。

`History` 保存每手结果、赢家座位、筹码相对初始500的变化、是否超时和剩余时间。Caught 时筹码尚未结算，NetChips 仅为现场账面差额，不应发放现金奖励。`TaskCompleted` 和 `RoundCompleted` 提供集成通知；不要从回调重入修改任务。

成功任务固定奖励100。`ClaimReward()` 只能在任务结束后调用，首次返回奖励，其后返回0；失败奖励0。此幂等保证仅限当前内存实例，存档和外部钱包的持久幂等仍由大厅负责。不得同时按 Reward 属性和 ClaimReward 返回值发钱。

调用 `StartNext(fixedDeck)` 可注入完整固定牌序以做验收。每手结束后由宿主手动开始下一手，不自动跳走，方便读取结果。
