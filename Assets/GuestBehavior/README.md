# 赌客行为与核查

`CyberCasino.GuestBehavior` 是独立的纯 C# 程序集。唯一的人物库在 [Resources/GuestCatalog.json](Resources/GuestCatalog.json)，包含 29 个身份（编号跳过 23）、87 条中文简介、36 个英文姓名和 4 组固定关系。每个身份按经济背景设置 400、700 或 1000 起始筹码。

轮盘沿用两个席位。每次入桌在身份池和姓名池各自无放回抽样，再从对应身份的三条简介中抽一条。抽到固定关系成员时会附上该姓名对应的一句原文。关联的两人可以分别出现。身份编号 `IdentityId` 跨会话稳定，`GuestState.Id` 用于本次会话的下注、观察和结算。座位从 1 开始。传入相同种子、座位数和同序选项，可以在同一运行环境复现身份、姓名、简介和幸运信息。每次入桌仍分配新的 `SessionId` 和赌客 ID。

## 双性格规则

| 性格 | 效果 |
| --- | --- |
| 好赌 | 初始意愿 85，每输一局减 8，下限 25。普通角色为 80、减 20、下限 20。 |
| 谨慎 | 第二次连续输局结算时立即离桌。赢局清零，平局和未参加保留连输次数。 |
| 守财奴 | 下注上限是当前筹码的 5% 向下取整与底注中的较大值，且最多押当前余额。 |
| 胆大 | 优先选合法的高风险高回报项，下注额乘 1.5。只有一个合法选项时也乘 1.5。 |
| 贪心 | 净盈利达到初始筹码的 20% 时乘 1.25。低于门槛则恢复。 |
| 知足 | 入桌后累计赢至少三把且净盈利大于 0 时，结算后立即离桌。 |
| 多疑 | 每次实际观察到异常，警觉增量乘 1.5。 |
| 轻信 | 每次实际观察到异常，警觉增量乘 0.5，累计保留半点。 |
| 随大流 | 忽略自己的下注，只统计同桌其他人已确认并公开、且选项仍合法的下注。严格超过半数就选该项。平票、无多数或暂无公开下注时按自身偏好选。 |
| 迷信 | 入桌时固定抽取一个幸运座位和一个幸运玩法。选项或当前座位任一命中就乘 1.25，两项全中也只乘一次。都不匹配时乘 0.9。 |

下注先检查该客仍在桌、桌面未判失败、余额足够付底注。接着选玩法，随大流的多数覆盖胆大的风险偏好，其余情况按风险偏好或选项顺序选择。基础注是初始筹码的 10%，乘以当前意愿与初始意愿的比例并向下取整。接着应用胆大、贪心、迷信的金额倍率，最终向下取整并限制在底注、守财奴上限和余额之间。随大流只改变选项，胆大的金额倍率仍然有效。只传底注的 `GetBetDecisions(minimumBet)` 使用一个 ID 为 `default` 的普通选项和空的公开下注名单。

同一动作的警觉上限为 100。正增量动作后，在实际观察该动作的赌客中按座位顺序选出第一位警觉至少为 60 的人发起核查。已有核查时，其他动作仍可累积警觉。核查清除后，其他达线赌客观察新的正增量动作时可以发起核查。核查清除只把发起者的警觉设回 35。核查查实返回 `CheatingConfirmed` 并结束会话，后续结算和观察无效果，下注额为 0。

## 与大厅和牌桌对接

1. **入桌（C）。** 在启用时订阅 `CasinoAnchor.TableRequested`，停用时取消订阅。处理函数只在能处理该 `anchorId` 时返回 `true`，其余锚点可继续走大厅的占位面板。轮盘在引擎层用 `Resources.Load<TextAsset>("GuestCatalog")` 和 `JsonUtility.FromJson<GuestCatalogData>` 加载人物库，再创建 `new GuestTableSession(anchorId, catalog, seatCount, options, seed)`。用同一会话实例处理该桌的所有事件。
2. **下注（A、B）。** 用底注、按默认偏好排序的合法选项及其 `BetRisk`、当前轮已经确认和公开的下注创建 `BetContext`。通过 `GetBetDecision(guestId, context)` 获取一位赌客的选择、金额和台词。可用 `GetBetDecisions(context)` 预览整桌。两个接口都只读，使用赌客入桌时分配的座位；牌桌控制器确认下注后才将 `PublicBet` 传给下一位。每位下注者提供至多一个公开选项。
3. **观察与核查（A、B）。** 每个独立动作调用一次 `ObserveAction(actionId, observerGuestIds, riskIncrease)`，一次传入完整的实际观察者名单，由界面展示 `Reactions`。离桌角色不再观察，名单中重复的 ID 只计一次。若返回 `NewInspection`，牌桌应暂停下注和结算，查证其 `ActionId` 后用 `ResolveInspection(request.Id, confirmed)` 提交结论。重复或过期的核查 ID 返回 `Ignored`。
4. **结算与离桌（A、B、C）。** 一次调用 `SettleRound(roundId, settlements)` 结算整局。每位赌客至多一条记录。赢局传入非负筹码净变化，输局传入非正值，平局或未参与传入 0。无效结算整批拒绝，可以修正后用同一 ID 重试。成功接收的局 ID 和动作 ID 分别去重。用返回的离桌反应和 `GetSnapshot()` 更新界面，按 `SessionId` 路由回调，在离开桌面后释放会话。模块从游戏主线程调用。

## Mono 验证

在仓库根目录执行。命令分别编译纯 C# 程序集和验证入口，读取同一份运行时人物库，并验证轮盘从确认下注到结算、核查、离桌的流程。

```sh
(
  set -eu
  module=Assets/GuestBehavior
  out=$(mktemp -d "${TMPDIR:-/tmp}/guest-behavior.XXXXXX")
  trap 'rm -rf "$out"' EXIT
  mcs -langversion:7.2 -sdk:4.7.2 -warnaserror -target:library \
    -out:"$out/CyberCasino.GuestBehavior.dll" "$module"/*.cs
  mcs -langversion:7.2 -sdk:4.7.2 -warnaserror -define:GUEST_BEHAVIOR_MONO_DEMO \
    -r:System.Web.Extensions -r:"$out/CyberCasino.GuestBehavior.dll" \
    -out:"$out/GuestBehaviorMonoDemo.exe" \
    "$module/GuestBehaviorMonoDemo.cs" Assets/CasinoFloor/RouletteGame.cs
  mono "$out/GuestBehaviorMonoDemo.exe" "$module/Resources/GuestCatalog.json"
)
```
