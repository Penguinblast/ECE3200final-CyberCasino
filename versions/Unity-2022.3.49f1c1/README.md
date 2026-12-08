# 本地 Unity 2022.3.49f1 适配版（2026-12-03）

本地目录：`E:\Vital_document\CUHKSZ\课程文件\ECE3200\Final`。
本版以 GitHub main `f3118e6` 为基础，整合 `codex/fix-live-cheating` 的鼠标交互、下注、筹码结算和下一手流程，保留中英切换。改动保存在本地分支 `local/instant-gestures-20261203`，未推送远端。

## 打开项目

在 Unity Hub 中添加此目录，选择 **Unity 2022.3.49f1**。空白项目窗口会自动载入大厅，直接点击 **Play** 即可；Play 启动场景固定为 `Assets/CasinoFloor/CasinoLobby.unity`。也可通过 `Tools > CyberCasino > Open Main Lobby` 手动回到主场景。默认不会覆盖尚未保存的场景修改。
已移除团结引擎专属 infinity 依赖，改用 URP 14.0.11，将 `.scene` 转为 `.unity` 并转换 YAML 标记，资源 GUID 保持不变。旧试玩包和原 Git 状态保留在相邻 `Final-backup-20261203`。

## 本版操作（优先于下文旧规则）

- **所有技能即时生效**：发动前先检查当前阶段的时间，足够则立即扣除技能成本，不再等待。时间不足不扣费、不改牌。
- 思考、拖动时真实倒计时仍继续。动画只是表现，不锁定下一次操作，也不会再额外扣一次技能成本。
- **拖住顶部牌或可交换的底牌，左右晃动两次**：直接收入袖口／与袖中牌交换；松开鼠标不会再重复执行。晃动需要清楚的左右反向移动，轻微手抖不会触发。
- **按住 Q**：伸出左手腕并展示已经藏入袖口的牌，单次扣 0.4 秒；按住不重复收费。可从手腕上的牌直接拖动发牌或换牌。松开收回，未使用的牌仍在袖中。袖口为空不会生成牌，也不扣时。
- **按住 A 和 D**：立即查看前七张并展开牌扇，单次扣 4 秒，按住不重复收费。松开任一键收起牌扇；已看过的牌仍保留已知状态。可以按住组合键从牌扇直接拖牌。七张已经全部知道时再次打开只查看记忆，不重复收费。
- 点击单张牌仍可即时窥牌；普通拖放仍可发牌／换牌；全部操作继续遵守德州顺序、操作窗口和核查限制。
- 准备阶段从准备时间扣费，正式阶段从荷官时间扣费；技能恰好花完剩余时间时先生效，再关闭操作窗口。剩余下注、分筹码和下一手不会被跳过。

## 鼠标牌桌与暂停设置（最新操作规则）

- 顶部仅显示当前阶段、阶段剩余时间和「设置」。移除旧标题边界、底部任务文字、操作解释及发牌／准备就绪按钮。
- 拖动第一张牌给高亮赌客，可直接结束准备并开始发牌。每发完一轮自动开始下注；下注完成自动进入下一轮公共牌。无需点下一阶段。
- 发手牌期间可以拖动交换已经发出的手牌；公共牌可以在发出之前通过控牌安排。下注开始后停止出千。
- 发牌全部通过拖牌完成，包括拖第二张、底牌和袖口牌。倒计时耗尽后系统补齐当前阶段并立即推进，不跳过赌客依次下注。
- 准备 20 秒、发手牌 25 秒、每轮公共牌 15 秒；各阶段独立计时，下注和结算不消耗荷官操作时间。已取消牌桌中的十秒调整／准备就绪步骤。
- 「设置」或 Esc 打开暂停菜单，冻结牌局及任务计时。小游戏菜单包含玩法介绍、音效设置和返回游戏。在二级页面按 Esc 返回暂停菜单，再按 Esc 继续游戏。大厅的 Esc 菜单包含语言切换、音效设置和返回大厅。
- 按住 Q 伸出手臂时，鼠标仍可操作牌桌和袖口牌。袖口牌仅伸手时显示并可交换，松开立即隐藏；空袖口也可伸手。

## 验证

`Tools/DealerPrototype/run-live-tests.ps1`：即时技能、时间边界、隐藏信息、卡牌唯一性、下注顺序和边池检查。
Unity 批处理：`-batchmode -quit -projectPath <Final绝对路径> -executeMethod InstantInputVerification.Run -logFile <日志路径>`，验证 Q/A+D 不连扣、晃动入袖、场景打开、引用及终端结算。

---

# ECE3200final-CyberCasino

Open the repository root in Tuanjie 1.8.5 (editor `2022.3.62t7`). Open `Assets/CasinoFloor/CasinoLobby.scene` and press **Play**. The lobby is also the startup scene for builds.

The interface starts in Simplified Chinese. Use **English** or **简体中文** in the top bar to change languages, including while connected to a table. The game remembers the choice on this device.

The bundled UI font is a subset of Noto Sans SC, distributed under the [SIL Open Font License](Assets/FontLicenses/NotoSansSC-OFL.txt).

- Move the cursor over any table or side room to select it. The rooms brighten on hover. Click to connect, then use **Esc** to disconnect or return to the lobby.
- Connect to the restroom mirror and accept an offering. The footer tracks the visitor's table and desired result. Deliver that result at the indicated table to earn their trust.
- Connect to Ichiro's office computer and accept a contract. House profit and guest payouts share the same ledger. Successful contracts pay credits and experience, and levels shorten the round lockout. Expired contracts charge a fine.
- At Texas Hold'em and VIP Poker, choose a remote operation and watch the actual hand play out. Take larger risks to rig a rare result. Alarmed guests can request an inspection. Purging the trace costs 4 credits. Aborting discards the hand without ledger progress.

Mirror trust, credits, contract progress, and the remaining contract time are saved automatically. The timer runs while the game is active.

## Demo mechanics

| Patron trait | Effect |
| --- | --- |
| Cautious | Believes after three fulfilled wishes, asks for ordinary wins while skeptical |
| Compulsive | Believes after one fulfilled wish, starts by asking for triple six |
| Generous | Doubles trusted offerings and keeps asking for ordinary wins |
| Superstitious | Always asks for roulette number 17, adds a bonus once convinced |
| Collector | Moves to another table after each fulfilled wish to collect its signature result |
| High roller | Returns to VIP Poker, asks for royal flushes and raises offerings faster after trusting |

Contracts cover net casino profit, four distinct tables, rare results at two tables, two fulfilled wishes, roulette-only profit, and three consecutive house wins.

The local demo combines the poker view and CC0 Kenney audio from `poker-table`, the deal and showdown code from `codex/dealer-prototype`, and the betting, suspicion and inspection logic from `feature/guest-behavior`. Poker uses that combined flow for Texas Hold'em and VIP Poker. Blackjack, Roulette, Baccarat, and Sic Bo use their compact outcome controls.

### Later design note

A spoofed report or another consumable could let the player file a fabricated completion with Ichiro. Give it a tradeoff such as an audit chance or a limited inventory. For the current demo, only actual ledger progress completes contracts.


## Live dealer controls (fix-live-cheating)

The poker terminal now starts with a shuffled, undealt deck, not a preselected winner.
The 75-second clock runs while inspecting and choosing actions. Before expiry, dealing
and betting advance only when clicked; after expiry the core completes the normal hand.

- **Deal next**: one hole card, or the current community-card stage including its burn.
- **Bet / next stage**: one NPC betting decision; once betting is complete, opens the next street (click Deal next to reveal it).
- **Reveal one** then a top slot: reveal one of the first three cards after 1.2 real seconds.
- **Peek top 3 / Peek bottom**: reveal actual cards, keeping knowledge as they move.
- Click two of the first five top slots without Reveal one selected: swap their deck positions (3 seconds). Unknown faces remain unknown.
- **Deal second / Deal bottom**: actually deal that card to the next seat, or as the turn/river after burning. Not available for the combined three-card flop.
- **Cut at 7**: move the top seven to the bottom.
- Click a hole card before the first preflop bet: exchange it with the top card.
- Click a public card before the first bet of that street: exchange it with the top card.
- The right-hand deck window shows top seven, bottom seven, and operation status. Bottom row is read-only; Peek bottom reveals its first slot.
- All three hole-card hands are visible to the dealer for planning. NPC decision contexts remain restricted to their own cards.
- Completed cheats and delayed dealing feed actual exposure into the guest inspection system. A pending inspection blocks play and freezes the hand clock; Purge trace resumes, Abort confirms failure.

Invalid or busy actions show an error and do not change cards. No operation selects a winner or injects a predefined winning hand. Final results come from the existing Hold'em evaluator and ledger integration.

Regression tests: `powershell -ExecutionPolicy Bypass -File Tools/DealerPrototype/run-live-tests.ps1` (Windows .NET Framework compiler). Covers pre-deal input, reveal persistence, second/bottom dealing, a real swap changing the winner, timeout, and inspection. The new deck window is built at runtime by the existing view; no prefab replacement is required.


## Standing guest UI

Seats now use the existing full-body character sprites directly, with two upright cards in front and a vertical alertness bar beside the face. No new generated art is required. The active seat is marked by a gold line at the feet, not a character info box.

- Hover near a character to reveal their name and identity/personality traits. Move away to hide the details.
- Wealth is represented by three growing/shrinking chip stacks next to the cards (one visible token per 50 chips, maximum 30 tokens). This is an approximate visual quantity; hover shows the exact animated amount and recent gain/loss. Hover lifts the pile slightly without changing actual funds. Current wager remains separately labelled BET.
- Alertness follows `PokerSeatState.Alertness` (0–100), animating in either direction, including decreases after a cleared inspection.
- `PokerSeatState.IsPartner` displays ALLY; `IsEscortTarget` displays ESCORT. Both may be active together. They are independent from the mirror wish and the current winner.
- In the lobby's CasinoNetwork component, set **pokerPartnerSeat** and **pokerEscortSeat** to 0/1/2 (left/middle/right), or -1 for none. These public fields can also be updated by mission code while the table is open. Defaults are -1 because no escort/cooperation mission source currently exists. Reserve players do not inherit the departing guest's markers.

All layout is runtime-generated; the existing PokerHackView prefab and scenes remain usable.


## Hidden information and expanded cheats (latest balance)

This section supersedes the earlier statement that all hole cards are visible. Hole cards now remain face-down unless that exact card was previously revealed in the deck, explicitly peeked in a hand, or the round has reached showdown. Knowledge follows the unique card ID through sorting, burying, dealing and swapping. A blind swap does not reveal the replacement. Public cards are public and remain known if moved back into the deck. AI still knows only its own hand plus public cards.

The deck window now highlights the affected reveal slots and shows an action progress bar/percentage. Faces appear only on completion, never during an unfinished peek. Reveal animations are deferred.

Additional controls:

- **Peek top 7**: 4s / 4 exposure; reveals the seven visible top slots.
- **Peek hole card**, then click a dealt card: 1.8s / 3 exposure; reveals only that card. Without this mode, a hole-card click still requests replacement (preflop before betting).
- **Bury top**: 1s / 1 exposure; moves the first card to the bottom without revealing it.
- **Swap top/bottom**: 1.5s / 3 exposure; exchanges two real cards without revealing unknown faces.
- **Distract (-8)**: 2.5s; reduces existing guest alertness by 8, twice per hand. It cannot clear a pending inspection and cannot be used to bypass an inspection.

Rebalanced existing actions: single/bottom peek 1.2s/1 exposure; top-three peek 2s/2; second deal 1.4s/2; bottom deal 1.8s/3; top-five reorder 2s/3; cut 1.5s/1; hole replacement 2.5s/5; public replacement 3s/8. The hand timer remains 75 real seconds. Delay alertness now starts after 12 seconds without normal dealing, rising 0.2/sec until 25 seconds, then 0.4/sec. These are prototype tuning values, not a claim of final balance.


## Mouse-first dealer prototype (latest)

This section supersedes the earlier click-two-to-sort / click-hole-to-replace controls. Primary operations now use real card-shaped targets. Extra buttons are hidden in the **Tools** drawer; normal dealing, peeking, marking and exchanging do not require that drawer.

### Mouse controls

| Input | Result |
|---|---|
| Left click any of the top seven cards | Start a 1.2-second peek; it stays hidden until completion |
| Click a dealt hole card or held sleeve card | Timed peek of that one card |
| Right click a known top card | Mark it (1.5s), maximum three marks per hand |
| Drag between the first five top positions | Reorder those two positions (2s); unknown cards stay unknown |
| Drag a top card to the highlighted next guest, or their next empty hole slot | Deal that exact card; non-top selection is a timed controlled deal, not a free normal deal |
| Drag the bottom-most card to the next guest | Bottom deal |
| Drag a top card onto an existing hole card, or the hole card back to a top slot | Exchange the two real cards before the first preflop betting action |
| Drag a top card to the sleeve slot | Store it; if the sleeve is occupied, exchange them |
| Drag the sleeve card onto an existing hole card | Exchange the held card and that hole card before preflop betting |
| Drag sleeve to the next guest / next empty public slot | Deal the held card |
| Drag a top card onto an existing public card | Replace it before the first bet of that street |
| Drag a top card to the next empty public slot | Deal the public stage; the selected card becomes the first new public card and the remaining flop/burn still happen legally in inventory |

For normal public dealing the current top card is the burn: dragging the second card is the ordinary public-stage deal. Dragging another top card is a higher-exposure controlled public deal. Three-card flop remains a single logical action. Subsequent flop cards come from the remaining deck.

A visual proxy follows the pointer. Invalid drops fade out and never change rules. After a valid drop the core action consumes real time; only completion commits card movement. Exchanges have a short travel feedback; newly revealed physical cards have a width-flip reveal. Two left/right reversals while holding a card can confirm a sleight-style drop, but this optional gesture is cosmetic: it does not bypass conditions, shorten action duration, or alter success. Plain dragging works too. Cancelling or dropping outside targets has no effect. Busy, inspection, timeout and hand changes invalidate input.

### Preparation and preservation

The lobby terminal creates a **20-second preparation phase**, followed by the existing **75-second live hand**. Thinking consumes the current phase timer. During preparation you can inspect, rearrange, mark and store a card. Choose normal **Shuffle** (3s) or **Keep top 5** (4s), then **Start dealing**. The preservation shuffle randomizes only the tail and keeps exactly the first five current positions. A normal shuffle breaks unmarked position knowledge; marked cards and the held sleeve card remain recognizable. Manual start requires a completed shuffle; preparation expiry cancels unfinished actions and begins with the current valid deck. It never manufactures a winning hand.

The sleeve holds exactly one real card, not a copy. All 52 unique IDs must remain distributed among deck, hands, board, burn pile and sleeve; `HasValidCardInventory()` is provided for integration checks. Marks show the current deck position or 'out of deck'; they do not reveal unrelated cards. Sleeve/marks reset for a new hand.

### Ally and cover

`CasinoNetwork.pokerPartnerSeat` now defaults to **0** for prototype play (set -1 to disable; existing serialized configurations remain authoritative). The ally badge is independent of escort status. A departed guest replaced by a reserve cannot keep acting as an ally.

- **Report**: 1s / 1 exposure, reports only the ally's own dealt cards.
- **Hold / Call / Raise / Fold**: 0.6s / 1 exposure to send an intent. Hold checks if possible, otherwise folds; Call checks/calls; Raise makes a legal minimum raise if permitted, otherwise calls. The intent is applied when that seat is processed by Bet / next stage; it never controls another guest.
- **Cover**: 1s / 2 exposure, grants eight real seconds of 70% reduced action/delay exposure. Two uses per hand. It does not erase accumulated evidence, block inspection, or freeze the main timer.
- The old Distract button remains in Tools as a separate prototype calming action.

### Validation

`Tools/DealerPrototype/run-live-tests.ps1` covers preparation expiry, real versus preservation shuffle, sleeve operations, marker tracking, ally reports/signals, timed cover, controlled dealing, hidden information and 52-card conservation.

`Tools/DealerPrototype/InteractionSmoke.cs` can be copied to an Editor folder in an isolated Unity project containing the PokerTable sources, then invoked with `-executeMethod InteractionSmoke.Run`. It dispatches click, right-click, valid drag, invalid drag and busy input through the actual pointer components. This is a simulated input smoke test, not a full human playthrough of the lobby.


## Paced betting, payouts and continuing at the table (latest)

The lobby uses `PacedRoundDriver`, which disables the core's old frame-by-frame timeout fallback. Expiry now closes dealer cheats only. The remaining hole/community cards are dealt with timed actions, and NPCs continue betting in the normal order. No timeout or normal result invokes Return to lobby.

- Every betting street has a 3-second initial grace period, then one action per 1.5 seconds. Active dealer actions and inspection pause the decision scheduler; the real dealer clock still runs outside inspection. At most one decision happens per tick, even after a large frame delay.
- Blinds are posted after the six hole cards. Dealer / SB / BB markers rotate each new hand. Three-player preflop starts at the dealer; postflop starts left of the dealer. Folded and all-in seats are skipped by the betting engine.
- NPCs can check, call, bet, raise, fold and go all-in. Exact current hand evaluation plus a deliberately simple personality-weighted heuristic determines non-ally actions. This is a prototype policy, not an optimal poker solver. A street caps AI raises at three to prevent repeated raises dominating the prototype. Ally commands still override that ally's policy within legal limits.
- Each person shows their last action; the bottom action history shows the recent sequence. Folded players are dimmed. Once everyone but one folds, that player receives the pot without unnecessarily revealing the board.
- At showdown, money is settled once in the rules. The UI then plays a 3.5-second presentation: the pot shrinks, chip proxies fly to each recipient, the recipient stacks grow, profitable winners bounce with a laugh caption, and losers dim/slump. Shared winners get SPLIT labels. These are basic procedural reactions using existing sprites, not new facial animation art.
- A bottom result panel appears after the transfer; it keeps the table visible and lists every seat's received amount, net change and balance. Next hand and Return to lobby are explicit choices. Main/side pots and refunds use the actual `Awards` array; a refund is not necessarily a profit.
- Next hand carries all three actual ending balances, including the house seat. A broke/retired guest may be replaced with a reserve buying in for 400; a broke house seat explicitly rebuys 1500. Buy-ins are logged and are not classified as poker profit. Balances persist during this application session/table visit, not across application restarts. A confirmed-inspection reset starts a fresh guest session.
- `CasinoSession.RecordPokerHand` records the real house net rather than the old fixed demo payout, and ignores duplicate hand IDs within the session. Mission profit uses this actual delta. Poker seat chips belong to those seats; the hacker's CREDITS remain a separate mission/ability currency and are not silently awarded the entire pot.

Validation additionally covers all four betting streets/order, paced timeout, early fold win, side-pot eligibility, duplicate payout blocking and carrying balances into a new hand. `Tools/DealerPrototype/TerminalSmoke.cs` can be copied into an isolated Unity Editor project with the core, guest, terminal, CasinoSession and PokerTable sources. It exercises the actual terminal through expiry, payout, staying at table, ledger recording and starting the next hand.

## 2026-12-05 牌桌修复
整手牌共用 120 秒，下注期间可继续操作。A→D 翻开牌顶七张，D→A 翻开牌底七张；翻牌后保持已知，不再打开查看浮层。底池无边框，悬停显示金额；个人筹码与本局累计下注筹码分开摆放。修复整手计时与旧调整窗口冲突、零秒跨阶段卡死问题。

## 三骰桌原型（2026-12-06）
下排原骰宝入口已接入三骰收钱桌。拖骰进投掷区开骰，20 秒超时自动结算；双击内应配合。结算后进入黑市，购买重复面／配重／机械／数码骰并装备三个骰位。规则、价格、资金与存档边界见 [完整方案](docs/ThreeDicePrototype.md)。Unity 回归入口：`DiceSmoke.Run`。

### 骰盅和键盘（2026-12-06）
抓住骰盅左右摇晃两次后松手开盅；Tab 或底部骰位选择骰子。机械骰开盅后 A/D 微调；数码骰开盅前 1–6 设定点数。Space 结算。模型和骰盅为运行时三维网格，结果朝上面与实际点数同步。详见三骰桌说明。
