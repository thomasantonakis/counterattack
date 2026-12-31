# Faster CPU planning with unchanged answers

The CPU planner spent most of its time on the race for a loose pass, the counterattack exposure of every move and straight ground paths. They now reuse what an unchanged board already answered. `PreviousPassRace.cs` keeps the earlier code as the reference.

- [ ] EditMode `PassRaceSpeedEditorTests`: same pass races, same exposure, same ground paths on random boards
- [ ] Related EditMode: `CodexTacticianProviderEditorTests`, `HumanShadowPerformanceEditorTests`, `KickoffOpeningEditorTests`, `ReportedMatchDecisionRegressionTests`, `ActionSequenceEditorTests`
