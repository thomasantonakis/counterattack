# Slow code found while measuring CPU vs CPU matches

Measured in the Editor on a 4-core Intel Mac, December 2026, on branch `feature/cpu-match-player`. Each open item has a Trello card with a ready prompt for a session in the master checkout.

| What | Cost | State |
|---|---|---|
| Ground-pass targets are listed again on every frame while a CPU can choose a pass (`GroundBallManager.PopulateValidGroundPassTargets`) | 765 ms and 31.6 MB of garbage per frame at kick-off, 584 targets | Card 318. Fixed on this branch |
| Dialog check searches the scene by name (`GameInputManager.IsPresentationModalActive`, `GameObject.Find` for each panel name, 15 callers) | 9.2 ms per frame in `GameInputManager.Update`, 4.1 ms in `CameraController.Update`, about 1.5 ms in each of three others | Card 317. Fixed on this branch: panels are found once per scene. This also speeds up normal play |
| High-pass and long-ball target lists test every defender for every target | About 230 ms per list | Fixed on this branch: only defenders next to the ball can block the start of an aerial pass |
| High-pass and long-ball target lists are rebuilt whenever a pass could be chosen | Same lists, built again although nobody asked | Fixed for unattended matches: built when a manager looks at them (`MatchManager.AerialTargetsOnDemand`) |
| Free-kick setup names the match state for every hex | 4.3 ms per look | Fixed on this branch |
| The CPU decision trace rewrites its whole file after every decision (`RoomAIDecisionTraceService`) | 8 ms per click of a person at first, 14 ms after 300 clicks | Card 319. Fixed on `feature/performance-improvements` |
| Hexes poll a highlight switch, and the stats panel refreshes every second | 0.45 ms per frame, and 14 ms per refresh | Card 320. Fixed on `feature/performance-improvements` |
| The CPU planner repeats distance and passing-lane checks | 82 of 131 ms in one defensive decision | Card 321. Mostly fixed on this branch |
| The event log hashes the whole match twice per input (`MatchManager.ComputeGameplayStateHash`) | About 9 ms per input | Card 322. Fixed on `feature/performance-improvements` |

A 15-minute match with seed 2 went from 194 s to 54 s, and stayed the same match move for move from the event log change onwards.

On the current code a 2 x 45 match takes about 7 minutes in the Editor. Of the time per frame, about 16 ms is the Editor itself (it repaints the Game view on every frame), so further gains need the built game.
