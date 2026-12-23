# 03-Room.md — Tutorial Match

See [the recording handoff](RoomRecordingHandoff.md) for phases 3A–3G and the Editor workflow.

### Implementation

Use the regular offline Room scene with the squads produced by the tutorial draft.

### Recorded match and next deliverable

The selected take is `Final-GoalScored.json`. Follow the [handoff and CSV specification](RoomRecordingHandoff.md). [RoomActions.csv](RoomActions.csv) contains 191 gameplay inputs and two coaching-only Next prompts after the celebration, with one row per learner action. The author fills in coaching text before runtime integration.

| Stage | Recorded sequence |
|---|---|
| Opening | Set the recorded formation, then play Away kickoff and back pass |
| Away attack | Movement, passing, first-time pass, interception attempt and tackles |
| Home counterattack | Attah wins possession, Walton delivers the high pass and Fruin contests the header |
| First attempt | Baez shoots, Zimmer saves and the ball breaks loose |
| Finish | Soares scores for 1–0 at 11′. Let the full celebration play before completion. Skip post-goal pre-kickoff and restart. |

- Show the author's text on a separate Room coaching panel before every Home and Away action.
- Home must click the exact token or hex (x, z) or press the required key. Reject unrelated input while preserving pause and exit.
- Away waits for Next before each individual input, including consecutive selections and confirmations.
- Highlight expected controls, tokens and target hexes.
- Use real gameplay mechanics and scripted dice outcomes.
- Preserve normal animations, dice panels and possession transitions.
- Provide completion and early-exit flows returning to the Main Menu.

### Acceptance

- The entire scenario completes through normal gameplay actions.
- Unexpected inputs cannot derail the script.
- Both tackle outcomes, the header and the goal occur deterministically.
- Tutorial state is cleaned up when leaving Room.

## Implementation order

Each stage gets its own feature branch, PR and focused Unity tests.

1. Intro
2. Draft
3. Room
