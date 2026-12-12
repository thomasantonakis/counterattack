# Goalkeeper trajectory wall

- [x] Verify in-box contact preference and closest-first selection for both directions.
- [x] Verify legal wall catches, outside wall interceptions, failed rolls, pushes, and continuation in both directions.
- [x] Verify legal shot and header saves from outside the box, and the outside-only shot dive and block choices.
- [x] Rerun the affected FTP destination, ordinary interception, and Quick Throw cases from the original fix.
- [ ] Confirm the packaged main menu shows 0.15.19.

Unity 6000.7.0f1 compiled cleanly. The focused EditMode run passed 5 cases with no failures or skips.

Native results under `TestResults/GameplayRegression/Runs/`

- `20261212T085420674Z/results.xml` records the five EditMode cases.
- `20261212T085618609Z/results.xml` records 29 PlayMode passes and a Pipeline connection reset during the outside-shot hand-contact case.
- `20261212T090005359Z/results.xml` records 17 original regression passes. Pipeline transport errors interrupted the hand-contact retry and one rightward FTP path case.
- `20261212T090425651Z/results.xml` records passing reruns of hand contact and the rightward FTP, plus the failed illegal dive and free-kick branches. A Pipeline reset interrupted the legacy block duplicate, which passed in the feature run.

No cases were skipped in these runs. Each interrupted gameplay scenario passed in one of the recorded runs. The legacy direct wall-contact expectation now requires a roll. The automatic recovery exception applies to a defender occupying the intended FTP destination.

## Online compatibility

Rules advanced to `frontend-rules-v24` with `session-wire-v10`. Unity compiled cleanly. The live host admission check rejected a v23 client and accepted a v24 client with otherwise matching compatibility. The five stable-checkpoint cases passed, including v23, with no failures or skips. Native XML is in `TestResults/GameplayRegression/Runs/20261212T091203370Z/results.xml`.

## Outside-shot choice wording

The on-screen instruction and the B action label now say whether the keeper can attempt a block. The focused `GoalkeeperTrajectoryWallPlayModeTests.OutsideShotChoice` cases check both wordings and the shooter-roll continuation when the keeper is out of blocking reach. Unity compiled cleanly. The block and decline cases passed in `TestResults/GameplayRegression/Runs/20261212T133015073Z/results.xml`.
