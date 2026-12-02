# 赌客行为与核查

`CyberCasino.GuestBehavior` 是独立的纯 C# 程序集。每次入桌创建一个 `GuestTableSession`，同一牌桌再次进入也会获得新的 `SessionId` 和初始状态。首版固定两个席位，按谨慎富翁、好赌新手排序。赌客 ID `cautious-tycoon` 和 `gambling-novice` 在每次入桌时保持一致，跨入桌的回调和 UI 应同时使用 `SessionId`。

## Windows A、B、C 接入顺序

1. **C 入桌。** 现有入口是 `CasinoAnchor.TableRequested`。牌桌流程就绪后，C 的控制器在启用时订阅、停用时取消订阅。进入牌桌时用 `new GuestTableSession(anchor.anchorId)` 创建会话，并交给 A、B 使用同一实例。当前大厅检测到订阅者即由其接管交互，因此请在牌桌流程能接管时订阅。
2. **A 开局。** 调用 `GetBetDecisions(minimumBet)` 获得每位赌客的 `ShouldBet` 和建议下注额 `Amount`。此调用可反复读取，由 A 接受实际下注并管理下注阶段。B 在 A 接受下注时展示该决定的 `Reaction`。
3. **A 报告动作及核查。** 每个独立动作调用一次 `ObserveAction(actionId, observerGuestIds, riskIncrease)`，合并传入该动作的完整观察者名单。把 `Reactions` 交给 B。如果 `NewInspection` 有值，A 可读取发起者和原动作，给出结论后调用 `ResolveInspection(request.Id, confirmed)`。把返回的反应交给 B。若出现 `Failure`，A 结束本次牌桌玩法，C 可从快照读取失败信息。待核查期间的暂停和结算时机由 A 控制。
4. **A 结算。** 按实际局序调用 `SettleRound(roundId, settlements)`，一次提交该局的完整赌客结果。B 展示返回的离桌反应，并用 `GetSnapshot().Guests` 刷新状态。C、A、B 在游戏主线程上按流程调用会话。
5. **C 退桌。** 用 `GetSnapshot()` 读取最终余额、连输次数、离桌状态、待核查请求和失败信息，完成汇总后释放会话引用。按 `SessionId` 路由回调，以免上一场的动作或结算进入新会话。

B 可用 `reaction.Guest.Id` 和 `reaction.Type` 选择反馈，显示 `reaction.Line`、`reaction.Guest.Alertness` 等。反应和快照记录返回时的状态，可以留存并用于回放。当前项目已有大厅事件，A、B 的牌局和 UI 数据接口尚未落库。此处的字段、ID、返回值和调用顺序是首版约定；若队友用自己的程序集定义文件，可引用 `CyberCasino.GuestBehavior`。

## 首版规则

人物文案及性格设定见[人物库](../../Design/GuestCatalog.json)。这是设计数据，运行时人物库仍待接入。身份带有两个性格因子，生成时从该身份的三条介绍中抽取一条。固定人物关系按英文姓名查找，对应的一句说明可追加到介绍末尾，关联人物可以分别出现。

人物库中的「谨慎」设定为连输两把离桌。下面的表格和规则描述当前 C# 原型，原型中的谨慎富翁在连输三局后离桌。

| 角色 | 初始筹码 | 初始建议下注 | 初始意愿 | 每输一局 | 意愿下限 | 自动离桌 |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| 谨慎富翁 | 1000 | 100 | 80 | −20 | 20 | 连输三局 |
| 好赌新手 | 400 | 40 | 85 | −8 | 25 | 无 |

- `GuestProfiles.cs` 集中维护数值和台词。建议下注按当前意愿与初始意愿的比例向下取整，并限制在桌面最低下注和当前余额之间。筹码低于最低下注时，建议额为 0，赌客仍可留在桌边观察。
- 输局增加连输次数并降低意愿，赢局清零连输次数并保留当前意愿。平局 `Push`、未参与 `DidNotPlay` 或省略该赌客都保留其当局状态，前两者的筹码净变化必须为 0。
- A 提供筹码净变化，赢局用非负数，输局用非正数。模块在结算时一次更新余额，建议下注调用只读。局 ID 和动作 ID 分别在一次入桌内去重，区分大小写，成功处理后的重放不会产生新的反应。无效结算整批拒绝，可用相同局 ID 修正重试。每局每位赌客只有一条结算记录。
- 有效观察者必须在桌，并且出现在 A 的当次名单中。同一名单内重复的赌客 ID 只计一次。非负增量累加到各自警觉，最大 100，警觉上升时产生起疑反应。正增量动作后，警觉达到 60、且当前没有待处理核查的观察者可要求核查。
- 同一时间只保留一份核查。同时合格时按席位顺序选一位，谨慎富翁优先。待核查期间，观察者仍可因新动作增加警觉。未选中或等待期间已经达线的赌客，待核查清除后如果又观察到一个独立的正增量动作，仍有资格发起。
- 未查实会清除待核查，并把发起者的警觉设为 35，其他人保留当前值。后续新动作可让该发起者再次达到 60。对重复或过期的核查结论返回 `Ignored`。查实会返回 `CheatingConfirmed`，会话保留失败快照，停止接受后续结算或观察，下注决定均为 0。

## 最小调用示例

```csharp
using CyberCasino.GuestBehavior;

var table = new GuestTableSession("table.blackjack");
var bets = table.GetBetDecisions(10);
var guest = bets[0].Guest;

var observed = table.ObserveAction("action-1", new[] { guest.Id }, 60);
if (observed.NewInspection != null)
{
    var verdict = table.ResolveInspection(observed.NewInspection.Id, confirmed: false);
    // A 消费 verdict.Failure，B 展示 verdict.Reaction。
}

var reactions = table.SettleRound("round-1", new[]
{
    new RoundSettlement(guest.Id, GuestRoundOutcome.Loss, -bets[0].Amount)
});
var summary = table.GetSnapshot();
```

## Mac 本地验证

从开发仓库根目录执行。演示入口只在显式定义 `GUEST_BEHAVIOR_MONO_DEMO` 时编译，临时生成物会在命令结束时清理。

```sh
(
  set -eu
  module=Assets/GuestBehavior
  out=$(mktemp -d "${TMPDIR:-/tmp}/guest-behavior.XXXXXX")
  trap 'rm -rf "$out"' EXIT
  mcs -langversion:7.2 -sdk:4.7.2 -warnaserror -target:library \
    -out:"$out/CyberCasino.GuestBehavior.dll" "$module"/*.cs
  mcs -langversion:7.2 -sdk:4.7.2 -warnaserror -define:GUEST_BEHAVIOR_MONO_DEMO \
    -r:"$out/CyberCasino.GuestBehavior.dll" -out:"$out/GuestBehaviorMonoDemo.exe" \
    "$module/GuestBehaviorMonoDemo.cs"
  mono "$out/GuestBehaviorMonoDemo.exe"
)
```

本次验证使用 Mac 上的 Mono 6.12。团结 1.8.5（`2022.3.62t7`）编辑器导入和场景联调有待在对应编辑器中验证。
