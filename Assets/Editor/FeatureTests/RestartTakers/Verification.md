# Restart takers

- [x] Run `RestartTakerEditorTests` in EditMode for free kicks, corners, throw-ins for both teams, and penalties awarded during a match.
- [x] Run the `free_kick_keeper` and `corner_keeper` cases of `LegacyRestartPreparationPlayModeTests` for rejected goalkeeper input, outfield player placement, and goalkeeper setup movement.
- [ ] Check packaged restart selection and the main-menu version.

Unity compiled cleanly. Native results under `TestResults/GameplayRegression/Runs/`:

| Scope | Passed | Failed | Skipped | XML |
| --- | ---: | ---: | ---: | --- |
| EditMode baseline before the change | 1 | 6 | 0 | `20261207T231615666Z/results.xml` |
| EditMode after the change | 9 | 0 | 0 | `20261208T054327281Z/results.xml` |
| Free-kick PlayMode case | 1 | 0 | 0 | `20261208T054403958Z/results.xml` |
| Corner PlayMode case | 1 | 0 | 0 | `20261208T054445123Z/results.xml` |
