# Multiplayer menu audio

- Check authored control feedback in the multiplayer lobby and role picker, checkpoint browser, match setup, Draft and coin toss, Room pause overlays, and Rules Viewer.
- Check that generic selection and directional navigation use the existing clips, that rejected navigation is silent, and that scenes share one audio player.
- Run the `OnlineMenuAudioPlayModeTests` fixture in PlayMode.

Unity compiled with zero script errors. The focused PlayMode fixture passed all
three cases with zero failures or skips.
Native results: `TestResults/GameplayRegression/Runs/20261126T111443718Z/results.xml`.

## 0.15.0 port to master

The live Unity Editor compiled with zero script errors. Focused PlayMode runs
used the rebuilt Draft and Room scenes and the shared settings control flow.
Native XML and per-case progress are under `TestResults/GameplayRegression/Runs/`.

| PlayMode filter | Passed | Failed | Skipped | Run |
| --- | ---: | ---: | ---: | --- |
| `OnlineMenuAudioPlayModeTests` | 3 | 0 | 0 | `20261206T144305113Z` |
| `OnlineSharedSettingsPlayModeTests` | 1 | 0 | 0 | `20261206T143750907Z` |
| `SharedOnlineSettingsPlayModeTests` | 4 | 0 | 0 | `20261206T144416233Z` |
| `OnlineFrontendEntryPlayModeTests` | 4 | 5 | 0 | `20261206T143634999Z` |

The new exact-length and hexadecimal join-code case passed. The five existing
frontend failures reproduced at the same assertions on unmodified master
(`da000daf`). The baseline run `20261206T144014740Z` reproduced the
`entry`, `save-guard`, `persistent-lifetime`, and `back` failures. A retry
of `host-early-setup` after a Pipeline socket error reproduced its assertion
in `20261206T144127403Z`.

The Mac build script passed Bash syntax checking and archived a root-level
Mono crash report from a signed test bundle before verifying its signature.
Packaged main-menu version verification is pending.
