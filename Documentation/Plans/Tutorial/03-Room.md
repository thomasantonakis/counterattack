# 03-Room.md — Tutorial Match

See [the recording handoff](RoomRecordingHandoff.md) for phases 3A–3G and the Editor workflow.

### Implementation

Use the regular offline Room scene with the squads produced by the tutorial draft.

| Stage | Script |
|---|---|
| Kickoff | Opposition kickoff and back pass |
| Movement | Opposition advances its forwards, user covers attackers and presses the ball |
| 2f2 | Opposition creates a passing outlet |
| Passing | Opposition passes towards No. 10 |
| Dribbling | Ruiz advances and stops, three teammates move |
| First tackle | Denier challenges and loses without fouling |
| Second tackle | Petersen wins the ball and repositions |
| Counterattack | User creates a passing lane, passes and advances |
| High pass | Baez delivers to Fruin |
| Header | Fruin wins the challenge and heads to Pavlovic |
| Finish | Pavlovic enters the penalty area and scores a snapshot |

- Author a deterministic board setup and exact action sequence.
- Show coaching before each Away action. Each Next click permits exactly one Away action.
- While coaching Home, accept only the instructed input and keep pause and exit available.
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
