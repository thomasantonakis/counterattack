# Campaign prematch and formation availability

- Run `CampaignPrematchAvailabilityPlayModeTests`.
- Check the abbreviated attribute headings in Formations and on both prematch squads. The paired headings show outfield and goalkeeper attributes in that order.
- Check that suspended and exhausted players remain visible and dimmed. A player with three consecutive appearances shows Tired and remains eligible.
- Launch the fixture and verify that the unavailable players have no Room tokens and the tired player still has one.
- In the packaged game, check legibility in both squad views and confirm the main menu shows 0.14.2.

Unity compiled without errors after the final text changes. The focused fixture initially passed and verified both screens and the Room token roster. The captures from that run exposed literal tag text in the tired label, which was replaced with plain text. The final reruns were interrupted by a Unity Pipeline connection reset before the assertions could complete. The initial result is under `TestResults/GameplayRegression/Runs/20261204T075039111Z/`. The latest interrupted run is under `TestResults/GameplayRegression/Runs/20261204T075900986Z/`.
