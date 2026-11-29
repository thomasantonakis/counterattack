# Movement Phase availability

- Use the header candidate light blue in Novice and Intermediate assistance.
- Highlight current-phase eligible players across AttMP, DefMP and 2f2.
- Leave a selected player's origin highlighted until their move becomes a stable entry. Restore the previous fill on completion, forfeit or phase change.
- Carry authority coordinates through the manager and spectator publications. Spectators receive display coordinates only.

Run the `MovementAvailabilityPlayModeTests` fixture in PlayMode. It exercises
committed offline moves through all three phases, and authenticates online
commands before replaying the captures on manager and spectator views.

Unity compiled with zero C# errors. All eight focused PlayMode cases passed
with zero failures or skips. The native XML and per-case progress are in
`TestResults/GameplayRegression/Runs/20261129T131554217Z/`. The online cases
use the manager and spectator wire formats in one Windows Editor.

Broader affected coverage includes `Assets/Tests/PlayMode/Features/OnlineMovement/`
fixture `OnlineMovementSummaryPlayModeTests` for moved-token panel behavior and
`Assets/Tests/PlayMode/Features/OnlineSpectators/` fixture
`OnlineSpectatorViewPlayModeTests` for spectator Room lifecycle.
