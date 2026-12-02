# ECE3200final-CyberCasino

Open the repository root in Tuanjie 1.8.5 (editor `2022.3.62t7`). Open `Assets/CasinoFloor/CasinoLobby.scene` and press **Play**. The lobby is also the startup scene for builds.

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
