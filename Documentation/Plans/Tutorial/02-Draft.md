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

Open **Tools → Tutorial → Edit Draft** or select
`Assets/Resources/TutorialDraftScenario.asset` in the Project window.

Under **Before the first roll**, set **Panels** to 1, 2 or 3. Edit each message
in order. Page one highlights the entire Shooting/Saving column on both rosters.
The first Next click removes both outlines. The same footer shows each page. Only **Next** is available until the
last page, which begins the first-pick roll. On Away turns, **Next** assigns the
displayed player directly to the configured shirt. During a Home pick or swap
the button disappears and the coaching text uses the full panel.

Select a round to edit its cards.

1. Under **Deal**, search by name, country or pack, then open a card's dropdown.
   Choosing an unused player replaces that card. Choosing an existing player
   exchanges the two names, even across rounds. The coaching stays with the pick.
2. Use **<** and **>** to change the left-to-right deal. For example, move Fruin
   right twice to show him third while still picking him first.
3. Under **Pick order**, use **↑** and **↓** to change when a card is selected.
   Its team, shirt and coaching move with it. Its position in the deal stays fixed.
4. Choose a **Home** or **Away** shirt to exchange assignments with its current
   owner. Home is the learner. Away picks require Next.
5. For a drag-only Home pick, start the coaching with `Drag` or include a prompt
   such as `[Drag Fruin to #9]`. Both forms ignore case. Other Home prompts
   allow quick picks by double-click as well as dragging to the correct shirt.
6. Review the coaching, swaps and completion message, then save the project.
   Use Undo to reverse edits. Restart the tutorial to see the revised script.

Draft uses Hot Seat. Home always wins the opening roll and takes the first pick. Each Away pick waits
for a separate **Next** click, including consecutive Away turns across rounds.

Use all 28 distinct players and give each side shirts 2–11 and 13–16 once each.
Shirts 1 and 12 are reserved for the dealt goalkeepers. **Swaps** uses home
shirt numbers in order. Update **Coaching** and **Completion** when changing the
lineup. The shipped scenario starts Littlewood at 8 and Pavlovic at 10 after
the two swaps. Room currently uses Single Player with the resulting rosters and the opponent kicks off.

### Scene transitions

Start Draft immediately blocks the intro buttons and shows the loading screen
while Draft loads. Start Match opens the first-half coin toss. Press **R** or
wait five seconds. Away wins, rolls automatically on its turn and takes kickoff.
Choose **Left to Right** to continue to Room. The saved opening setup includes
the result and attacking direction.
