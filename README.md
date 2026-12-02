# ECE3200final-CyberCasino

Open the repository root in Tuanjie 1.8.5 (editor `2022.3.62t7`). Open `Assets/CasinoFloor/CasinoLobby.scene` and press Play. The lobby is also the startup scene for builds.

- Move with WASD or the arrow keys. The left doorway leads to the restroom, and the right doorway leads to the manager's office.
- Approach the dealer side of **Roulette** and press E to open the playable table. Each visit seats two randomly generated guests. Their cards show their names, backgrounds, traits, chips, and alertness.
- Confirm the guests' bets one seat at a time, then spin to settle the round. The minimum stake is 10 chips. Guests can bet on red (18 of 37 pockets, pays 1:1) or green zero (1 of 37, pays 35:1). Confirmed bets are public, so guests who follow the crowd may change their choice. The table records each payout and marks guests who leave.
- Use the dealer actions to test what guests notice. An early wheel check is lawful and visible to both seats. Attempting to touch the ball is cheating and visible to seat 1. An inspection pauses the table until you check the flagged action. A cleared inspection resumes play, and confirmed cheating ends the session.
- Press Esc or the leave button to return to the lobby. Reenter Roulette for a new session. The other tables still open their reserved panels with E.

See the [guest behavior guide](Assets/GuestBehavior/README.md) for trait rules, integration APIs, and the Mono verification command.
