# Campaign prematch verification

- Check that both squads render with starting and bench sections, eligible players only, and the CPU projection from the rotation planner.
- Verify Cancel keeps the campaign and checkpoint intact. Drag within the player's side and confirm the Room JSON retains the edit.
- Verify the toss must resolve before Room opens. Fresh and restarted matches play the intro; loading an in-progress checkpoint continues directly.
- Verify the match JSON uses saved kickoff and weather, compatible outfield and goalkeeper kits, and a valid referee with an unused kit.
- Verify campaign pause Settings leave fixture lighting, weather, the ball and kit selectors locked. CPU difficulty stays fixed.
- Verify the packaged main menu shows 0.13.5.

## Verification result

Unity 6000.5.3f1 compiled cleanly. The focused EditMode run passed 6 cases
with no failures or skips (`TestResults/GameplayRegression/Runs/20261203T170933549Z/results.xml`).
The focused PlayMode run passed 1 case with no failures or skips after adjusting
the squad heading layout (`TestResults/GameplayRegression/Runs/20261203T171224164Z/results.xml`).
The PlayMode result directory contains the lineup and toss captures. Packaged checks remain pending.

## Single-player opening coin toss

The `CampaignCoinTossEditorTests` fixture passed six cases with no failures or skips.
It covers keyboard ownership for either human team, the CPU rolling automatically,
the CPU choosing either direction, and the human receiving kickoff when the CPU
wins or when the human selects kickoff.
Native XML is in `TestResults/GameplayRegression/Runs/20261203T182650671Z/results.xml`.
The campaign launch and checkpoint PlayMode case also passed with no failures or skips.
Its native XML is in `TestResults/GameplayRegression/Runs/20261203T182728523Z/results.xml`.
