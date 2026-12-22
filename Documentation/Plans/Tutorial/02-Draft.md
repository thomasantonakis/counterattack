# 02-Draft.md — Tutorial Draft

### Implementation

Reuse the regular Draft scene, including its cards, roster slots, first-pick roll and alternating turns.

Script seven mixed rounds, with selections and coaching explanations.

| Round | Picks in order |
|---|---|
| 1 | User Fruin, CPU Longo, User Stewart, CPU Kalla |
| 2 | CPU Ruiz, User Denier, CPU Gortz, User Patras |
| 3 | User Baez, CPU Ferraro, User Rusu, CPU Marell |
| 4 | CPU Gaham, User Petersen, CPU Sang, User Buzek |
| 5 | User André Noruega, CPU Walton, User Pavlovic, CPU Wilson |
| 6 | CPU Vladoiu, User Kanaras, CPU Muirhead, User Littlewood |
| 7 | User Yaneva, CPU Bank, User Ribeiro, CPU O'Connor |

Retain the detailed coaching instructions and card presentation order from the agreed draft scenario.

- Demonstrate early bench selections.
- Accelerate routine picks.
- Restrict user interactions to the expected cards and roster slots.
- Guide the user through the Stewart–Littlewood and Rusu–Pavlovic swaps.
- Transfer the final predetermined squads to Room.

### Acceptance

- All seven rounds follow the script.
- The user learns how to select and rearrange their squad.
- The final roster matches the agreed tutorial lineup.

### Editing the lesson

Select `Assets/Resources/TutorialDraftScenario.asset` in the Unity Inspector.
Each round lists four picks in **turn order**. Set **Player** to the exact name in
`Assets/Resources/outfield_players.csv`. **Display Position** controls where that
card appears from left to right, independently of turn order. Use positions 1–4
once each per round. Set **Team** to Home for the learner or Away for the CPU.
Draft uses Hot Seat. Home always wins the opening roll and takes the first pick. Each Away pick waits
for a separate **Next** click, including consecutive Away turns across rounds.

Use all 28 distinct players and give each side shirts 2–11 and 13–16 once each.
Shirts 1 and 12 are reserved for the dealt goalkeepers. **Swaps** uses home
shirt numbers in order. Update **Coaching** and **Completion** when changing the
lineup. The shipped scenario starts Littlewood at 8 and Pavlovic at 10 after
the two swaps. Room currently uses Single Player with the resulting rosters and the opponent kicks off.
