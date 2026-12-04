# Campaign prematch and formation availability

- Run `CampaignPrematchAvailabilityPlayModeTests`.
- Check the abbreviated attribute headings in Formations and on both prematch squads. The paired headings show outfield and goalkeeper attributes in that order.
- Check that suspended and exhausted players remain visible and dimmed. A player with three consecutive appearances shows Tired and remains eligible.
- Launch the fixture and verify that the unavailable players have no Room tokens and the tired player still has one.
- Run the bench-order case `UnavailablePlayersFollowDefaultSlotOrderAtTheEndOfTheBench` to check a gap-free eligible bench and a dimmed tail in default slot order.
- In Formations, check that only squad attributes and availability are visible and Apply Formation works from its original position. Switch to Rosters and check that the statistics columns return.
- In the packaged game, check both squad views and confirm the main menu shows 0.14.3.

Unity compiled without errors after the final text changes. The focused fixture initially passed and verified both screens and the Room token roster. The captures from that run exposed literal tag text in the tired label, which was replaced with plain text. The final reruns were interrupted by a Unity Pipeline connection reset before the assertions could complete. The initial result is under `TestResults/GameplayRegression/Runs/20261204T075039111Z/`. The latest interrupted run is under `TestResults/GameplayRegression/Runs/20261204T075900986Z/`.

For 0.14.3, the focused bench-order test passed (1 passed, 0 failed, 0 skipped) after retrying a Pipeline transport failure. The run verified Formations, Rosters, the Prematch bench, and the actual Room token roster. Native results and screenshots are under `TestResults/GameplayRegression/Runs/20261204T081524266Z/`.
