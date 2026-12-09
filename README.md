# CyberCasino · Unity 2022.3.49f1c1

在 Unity Hub 打开项目根目录，使用 **Unity 2022.3.49f1c1**。点击 Play 从启动菜单进入，选存档后连接大厅里的德州或三骰桌。本项目使用 URP 14.0.11。

此版整合 GitHub main `49f99ad` 的启动流程和游戏内容、develop `5bb264f` 的 21 点发牌更新、`cbbf392` 的像素素材，以及 `034ad37` 的暂停菜单、背景音乐和音量设置。德州保留底部两排牌和 Q 袖口，三骰保留 3D 骰盅及真实拖动，轮盘保留双视图和机关。

## 德州和三骰 QTE

| 触发 | 屏幕提示 | 成功效果 |
| --- | --- | --- |
| 三骰下注完成后按 Q，选袖口骰和目标骰 | 依次按 J、K、L，每个键 1 秒 | 只交换选中的两颗骰子，每轮可尝试一次 |
| 三骰选中机械骰或数码骰后按 ↑ / ↓ | 两键，每个键 1.3 秒 | 调整目标骰，基础警觉分别加 4 / 6 |
| 德州 A→D 或 D→A | 两键，末键长按约 0.38 秒 | 翻开牌头或牌尾七张 |
| 德州点击赌客或袖口暗牌、右击牌堆暗牌、拖拽换牌、调整牌序 | 随手法显示两到四个圆环 | 只执行当前选中的手法 |
| 德州发第二张手牌、从牌尾或指定位置控牌发牌 | 末键圆环变绿后按下 | 按所选位置控牌发牌 |

操作开始有 0.3 秒准备时间。圆环逐个倒数，按错或超时会增加警觉，目标保持原样。真实牌局时钟继续流逝，成功时不再额外扣除旧技能秒数。设置暂停或窗口失焦时停止计时。普通发手牌拖牌头第一张。发公共牌时正常顺序会烧掉牌头第一张，再发第二张。摇盅和开盅仍用鼠标，下注和结算沿用牌桌规则。现有的操作速度强化会放宽圆环和精准窗口。

回归入口为 Unity 批处理的 `-executeMethod DealerQteVerification.Run`。

## 轮盘桌更新

保留左侧原轮盘，右侧改成赌客围桌、公开下注筹码和同步的小轮盘。顾客自动下注，点击轮盘中心开转。Q 换球、A/D 选区域、T 倾斜；落点前用 ←/→ 偏移一格，配有闪烁窗口提示。不同视图共享同一结果，偏向只改变概率，不保证命中。规则及成本见 [轮盘桌方案](docs/RouletteTable.md)。

## 右下角骰子控制器

右下角显示三颗骰子的类型和实际已知点数；未知显示「?」。← → 选骰位（也可点击小窗），↑ ↓ 调整机械／数码骰。机械每次成功调整基础警觉 +4、数码 +6，需通过两键 QTE，可多次调整；警觉数值会按局外减暴露增益修正。已知边界空操作不收费；未知机械骰的盲调尝试统一计费，不通过费用泄漏边界。下注期间和开盅后禁止改点。测试套装也不提供透视：盅内普通／重复面／配重骰未知；数码骰可传讯，机械骰只显示已知预设或操作能确定推导出的点数。普通及配重骰不能按键直接改点。

## 三骰桌当前操作引导

屏幕底部只显示当前一步的短提示，中英文随设置切换。自动下注时提示等待并标记正在考虑的顾客；轮到荷官时给骰盅加脉冲角标和左右手势箭头。袖口选骰、选择目标、圆环 QTE、松手开盅、自动派彩及下一轮也有各自提示。提示不拦截点击，设置／暂停和奖励界面不会叠加操作引导。

## 赌客经济与连续接待更新

德州、轮盘、三骰共用收益／性格驱动的下注策略。赢后更愿意加码，连续亏损会收缩，谨慎与知足等性格会离场。一次接待含多轮，累计净赚 200、顾客离场或被抓才结束；正常每轮只派彩，接待结束才支付 10% 工资与发放升级。测试时已提供四种特殊骰各一颗，筹码堆叠随金额变化，袖口手部也已重画。详细数值与测试入口见 [赌客经济方案](docs/GuestEconomy.md)。

## 三骰桌交互与呈现更新

桌面只保留人物、警觉条、筹码、骰盅与骰子；不常驻显示阶段、警觉数值、总点数、大小结果或净收益。筹码数字只在悬停时出现，完整规则收进齿轮的「玩法介绍」。

顾客押完之后按 Q，袖口展开三颗备用骰。点击备用骰，再点击（或拖到）桌上目标骰子，进入三键 QTE；成功时两颗骰子真正交换，旧骰回到对应袖口。右键备用骰轮换已购买的类型；黑市装备只配置袖口。摇动前桌上三颗骰子可见，开盅后自动结算并播放 3.5 秒反馈，再下拉骰盅或按 ↓ 开始下一局。

德州与三骰共用 `CasinoGuestFeedback` 的赢家弹跳、输家色调、情绪和筹码轨迹；三骰增加逐人下注发言、下注筹码飞行、输赢派彩、筹码余额渐变和结算时的操作锁定。验证入口 `DicePresentationVerification.Run`。

## 上游团结引擎项目说明

下方保留上游说明，其中的团结引擎版本和 .scene 路径为上游版本配置。当前 Unity 项目使用本页顶部的版本和入口。

# ECE3200final-CyberCasino

Open the repository root in Tuanjie 1.8.5 (editor `2022.3.62t7`). Open `Assets/Startup/CasinoStartup.scene` and press **Play**. Builds open on this main menu, which features the bilingual CyberCasino2027 title and animated rain. Choose **Enter Casino** to select one of three local save slots. The first slot also recognizes progress from earlier builds.

An empty slot opens the four-panel prologue in the selected language. Click to advance or wait six seconds for the next panel. Click after the fourth panel to create the save and enter the lobby. Existing slots show player credits, level, and the last save time, and open directly in the lobby. Use **Clear** on a slot and confirm its number to delete that slot and its recovery copy. A new save highlights Baccarat for the first wager, intervention, settlement and upgrade. The guide then points to the office or mirror. Skip it in the guide bar or replay it from the pause menu.

The interface starts in Simplified Chinese. Use **English** or **简体中文** on the main menu or in the in-game top bar to change languages, including while connected to a table. The game remembers the choice on this device.

Choose **Poker Practice** from the main menu or lobby to try the dealer-window and dealing preview. Use the on-screen return button to leave practice, or press **Esc** to pause it. Practice uses sample hands and a sample pot. Connect to either poker table on the floor for the casino's live game.

The bundled UI font is a subset of Noto Sans SC, distributed under the [SIL Open Font License](Assets/FontLicenses/NotoSansSC-OFL.txt).

- Move the cursor over any table or side room to select it. The rooms brighten on hover. Click to connect. **Esc** opens the shared pause menu in the lobby, side rooms, games and upgrade screen. The menu explains when you can leave, shows your current operation and last settlement, and can save progress and return to the title.
- Connect to the restroom mirror and accept an offering. The footer tracks the visitor's table and desired result. Deliver that result at the indicated table to earn their trust.
- Connect to Ichiro's office computer and select one of three contracts. House profit and guest payouts share the same ledger. Successful contracts pay credits and experience, and levels shorten the round lockout. Expired contracts charge a fine.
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

Contracts cover net casino profit, four distinct tables, rare results at two tables, two fulfilled wishes, roulette-only profit, three consecutive house wins, profit at both arcade devices, and completing a monitored round without triggering an inspection.

The local demo combines the poker view and CC0 Kenney audio from `poker-table`, the deal and showdown code from `codex/dealer-prototype`, and the betting, suspicion and inspection logic from `feature/guest-behavior`. Poker uses that combined flow for Texas Hold'em and VIP Poker. Blackjack uses live guest betting, manual dealing, and the shoe controls from `develop`. At Baccarat, choose a 20-chip wager for the guest, deal the opening pair, optionally exchange the next two cards, then reveal and apply the third-card rules. The receipt separates the guest wager from the casino net and the hacker’s earnings. Roulette opens its live wheel.

The Three-Dice Table replaces the old Sic Bo controls. Choose Big or Small for each guest, shake the cup sideways twice and release to reveal, then press **Space** or drag the cup up to settle. The **Reveal dice** and **Settle bets** buttons also support mouse-only play. Successful rounds offer the shared run upgrade. After settlement, select **Black Market / Equipment** at the top of the dice table to equip special dice, or press **↓** at the table to start the next round. Leaving the table saves its current round.

The south arcade contains the Duck Race, Pinball, and Slot Machine from `develop`. The back door at the northwest end of the main hall opens the Black Market street. Select the merchant in sunglasses to open the buy and sell interface. Use the marked door or choose **Return to lobby** in the pause menu. The slot machine runs in the background. Visit its terminal to claim one upgrade after a 12-spin operating cycle. The street merchant starts with an empty catalog.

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
- NPC decision contexts are restricted to their own cards. The current hole-card visibility rules are described below.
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

## Live roulette and table guests

- Click Roulette from the floor and confirm each guest's wager before starting the wheel. Its 33 pockets are 12 red, 12 black, 8 gray and a green zero. Red and black pay 5:3, gray pays 3:1, and any exact pocket pays 31:1. Payouts are rounded down to whole chips.
- A round takes three spins. After each spin the house ledger and guest chip balances update. Continue to the next wager or pay 3 credits per remaining spin to leave early. The third spin offers one upgrade for the entire series.
- The rotor and ball animate for about six seconds. During the highlighted intervention window, click a pocket to redirect the ball. Onlookers may request an inspection, which pauses the wheel. Confirmed tampering forfeits the remaining series and counts as a strike.
- Live Poker, VIP Poker and Roulette use the same guest catalog. Guests have two traits and can respond differently to similar wagers, losses and suspicious actions.

## Table-to-table upgrades

- Choose a casino table from the floor to begin a run. All six casino tables offer one upgrade choice after a successful round's payout. Poker practice is a separate activity.
- Choose one of up to three upgrades. You can then go straight back to the floor to choose the next table, or keep playing at the same table. Achieved upgrades carry between tables and the save restores pending picks on relaunch.
- The run includes one free reroll. Confirmed tampering adds a strike and two strikes end the run. Starting at eight successful rounds, the reward screen offers the option to extract and preserve the earned credits.
- The manager's computer offers contracts. The contract clock pauses while you pick an upgrade and your next table.
