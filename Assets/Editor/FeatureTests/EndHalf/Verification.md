# End-half offer

Run EndHalfEditorTests in EditMode and EndHalfPlayModeTests in PlayMode.

- Verify both attacks, all four periods, refusal, expiry and tie-break transitions.
- In Hot Seat, check O, Enter, Esc, footer hover, dragging to the stats edge and blocked pitch input.
- Against Mike and Ted, verify play continues and no repeat offer until the next action.
- With two players and a spectator, check the defender alone can answer within ten seconds.

For a hands-on check, run only the explicit DragCardPreview test from the PlayMode tab.
Use the Game view to drag from anywhere on the card except the two buttons.
Each countdown second lasts 12 real seconds. Answer with a button, Enter or Esc.
The preview automatically refuses after two minutes.
