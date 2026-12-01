# Audio volume sliders

- [x] Compile through the running Unity Editor.
- [x] Reopen Main Menu and Room and verify the three authored bindings, labels, widths and row bounds. Check that the Room audio rows fit above Display and the log status.
- [x] Run the `AudioVolumeSliders` EditMode category. Four passed, zero failed or skipped. Preferences cover old On/Off, the default of 8, persistence, gain scaling and shared slider updates. Native XML is at `TestResults/GameplayRegression/Runs/20261201T055506609Z/results.xml`.
- [x] Run the `AudioVolumeSliders` PlayMode category. Three passed, zero failed or skipped. Host, guest and spectator checks drive the authored controls and verify local audio output levels, mute, reopening the panel, and unchanged match settings. The manager cases also check that no shared settings command was sent. Native XML is at `TestResults/GameplayRegression/Runs/20261201T055536124Z/results.xml`.
- [ ] In packaged players, verify the Main Menu shows version 0.12.1. During one online match, change a different volume on the host, guest and spectator machines. Listen on each machine and confirm the other machines are unaffected. Restart each player to check persistence.
