# Pieces of eight

Check the silver coin at the top right or press **I** on foot. Both show your character’s spendable balance. It follows you when you change ships, join another crew, return home or reconnect. Solo and each [server profile](shared-voyages.md#profiles) have separate balances.

## Winning a prize

Sink an enemy by flooding its hull or win a [boarding](boarding.md). The same ship pays once. Winning on deck also gives access to [crates and chests](cargo.md). Take the goods home as usual. A second boarding or sinking that same prize after cast-off adds no more silver. A replacement ship can pay again. Losing a boarding costs the usual loot and leaves your silver intact.

The director chose a single prize split between the human players on the winning ship. Hired hands can win it for the crew and take no share. For a sinking, the ship that landed the last damaging hull hit earns the prize when the target floods. For boarding, the crew earns it when the defenders lose, including surrender. Other ships in the same ocean receive nothing.

### First payout curve

| Enemy tier | Crew prize | Two sailors |
| --- | ---: | ---: |
| 1 | 100 | 50 each |
| 2 | 225 | 113 and 112 |
| 3 | 400 | 200 each |
| 4 | 625 | 313 and 312 |
| 5 | 900 | 450 each |
| 6 | 1,225 | 613 and 612 |
| 7 | 1,600 | 800 each |
| 8 | 2,025 | 1,013 and 1,012 |
| 9 | 2,500 | 1,250 each |

The initial tuning uses 25 × (tier + 1)² for both navies. It follows the enemy’s actual tier even when a patrol slot changes hands. Any leftover whole coins go one at a time in connection order. The director can judge the curve after trying an early and late fight. Prices and selling are reserved for a future port merchant. Existing hull choices, gear and hiring stay free.

## Payment and art

The [purse](../Assets/Scripts/Purse.cs) checks positive amounts, available funds and the signed integer limit. Use `TrySpendSilver` and `TryCreditSilver` from the voyage authority after validating a transaction. Clients receive their own balance with their private inventory. The coin is independent of the item list.

Codex created the [silver icon](../Assets/Resources/PieceOfEight.png) for Pirate Game with OpenAI’s built-in image generator. The uneven edge and cross with alternating castles and lions draw on a [Mexico City eight-reales cob from 1706–1714](https://commodorecoins.com/treasure/1706-1714-mexico-8-reales-from-the-1715-fleet/). No source photograph is included. The original illustration can ship with the game and its source under the project’s asset terms.

## PG-Test

Use matching protocol 58 builds. Run each case from a separate working folder. The solo test uses a temporary PlayerPrefs key. The server checks use temporary profiles and dedicated test ports.

- Run `-solo -silverTest -patrolVoyage S9`. The test stages hull hits, water and a defeated watch. For each of 18 ships it sinks one, boards a fresh one, checks both rewards and spends the total. Then it checks replacement, boarding twice and sinking the captured ship. Inspect the two deck and two pack images in `Builds`. The total should be 2,700 before the last test payments.
- Relaunch with the same arguments plus `-silverReload`. The test verifies 2,693 after a credit of five and payment of twelve, then clears the test key.
- Run [two clients and a server](shared-voyages.md#repeatable-checks) with `-companyTest`. Expect 100 and 0 on separate ships, then 213 and 112 after joining and sinking a tier 2 enemy. Restart all three on the same port with `-companyTest -silverReload` to check both balances without another payout.
- Use `-moraleTest -classicPatrol` in solo or on a fresh server and two clients. Expect 100 in solo, 50 each in co-op and physical loot in both. Repeat with `-escape` for a loss that preserves the 17 previously issued test pieces.
