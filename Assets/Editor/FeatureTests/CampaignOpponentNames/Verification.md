# Campaign opponent names

- Run the EditMode fixture `CampaignOpponentNamesTests`.
- Check that a 26-team season uses all 25 regular names when the player's name is distinct.
- Check that an exact match or close spelling removes the matching opponent. In a 26-team league or season, Squidward Tentacles fills the resulting slot.
- Check that smaller draws contain unique regular names, exclude clashing names, and vary with the seed.
- In the packaged game, check that long names and accented characters are readable in the draft and standings, and that the main menu shows version 0.14.1.

Unity compilation completed with zero errors. The eight EditMode cases failed against the original numbered names, then passed after the change with zero failures or skips. Native XML and per-case progress are retained locally under `TestResults/GameplayRegression/Runs/20261203T193458260Z/` and `TestResults/GameplayRegression/Runs/20261203T193628595Z/`, respectively.

The short-name follow-up reproduced the AS ROma clash in both a 25-team and a 26-team season. The 11-case fixture passed in full after the fix, including the AS Rom boundary case. Unity compiled without errors. Native XML and per-case progress are retained locally under `TestResults/GameplayRegression/Runs/20261203T194128787Z/` for the reproduction and `TestResults/GameplayRegression/Runs/20261203T194216119Z/` for the passing run.
