# Shared online match settings

- Run the `SharedOnlineSettings` PlayMode category. It covers both pause requesters, authority permission checks, settings publications, and local dropdown expansion.
- In a paired standalone match on the same commit, enter Settings from each seat in turn. Verify both panels open, the other seat's option list stays closed, and accepted values appear live.
- Check that Home can edit tiebreaker, player assistance, weather, fixture lighting, ball colour and Home kits, while Away can edit the Away kits only. Check local sound levels and resolution separately on each machine.
- Use Back on either machine and confirm both panels close while the match remains paused.

Unity compilation passed. The focused PlayMode rerun passed both cases, with zero failures or skips. The first run exposed a test fixture that opened a dropdown before Unity initialized the control. Both runs are retained at `TestResults/GameplayRegression/Runs/20261201T063830578Z/results.xml` and `TestResults/GameplayRegression/Runs/20261201T063952915Z/results.xml`.

The host permission follow-up compiled and passed all four PlayMode cases, with zero failures or skips. The cases cover Rain and Snow with each pause requester, live Weather and Player Assistance updates on Away, and authority rejection of Away edits to both fields. Native XML is at `TestResults/GameplayRegression/Runs/20261201T091800165Z/results.xml`.
