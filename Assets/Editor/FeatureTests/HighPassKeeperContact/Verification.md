# High Pass goalkeeper contact

- Run `HighPassKeeperContactPlayModeTests` in both attacking directions.
- Verify outside landings use Heading 0 and a keeper win leaves a headed pass at the landing.
- Verify an inside landing uses Aerial with the distance penalty and places the keeper and ball together for Save and Hold.
- Verify an empty landing, a nearby displacement, and a two-hex displacement when surrounded. Only the original landing occupant moves.

Unity 6000.7.0f1 compiled without errors. The contact fixture passed all eight
cases in `20261212T211404052Z`. The stationary rush fixture passed four cases
in `20261212T211453025Z`. Both runs had zero failures and skips. The first
contact run recorded seven passes and one Pipeline transport error during setup.
Native XML and per-case progress are under `TestResults/GameplayRegression/Runs/`.
