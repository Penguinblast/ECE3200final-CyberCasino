# ECE3200final-CyberCasino

Open the repository root in Tuanjie 1.8.5 (editor `2022.3.62t7`). Open `Assets/CasinoFloor/CasinoLobby.scene` and press **Play**. The lobby is also the startup scene for builds.

The interface starts in Simplified Chinese. Use **English** or **简体中文** in the top bar to change languages, including while connected to a table. The game remembers the choice on this device.

Choose **Poker practice** from the lobby to try the dealer-window and dealing preview. Practice uses sample hands and a sample pot. Connect to either poker table on the floor for the casino's live game.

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
