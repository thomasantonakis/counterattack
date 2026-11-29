# Online target hover

Run the PlayMode fixture `OnlineTargetHoverPlayModeTests`. The cases use the
native Room and the normal gameplay decision publications. They round-trip the
transient pointer over the wire and verify target color on both peers, no
selection on hover, cleanup when the pointer leaves, and rejection of an older
decision's hover. Novice Ground Ball Pass, First Time Pass and Quick Throw also
check the path preview.

The restart cases cover ground, high and long free kicks, short and high
corners, a ground goal kick and a goalkeeper kick, and both throw-in choices.
The Ground Ball Pass case also exercises host reception and guest capture.
A packaged two-machine EOS session is separate from this fixture.

- [x] Windows Unity compilation completed with zero errors.
- [x] PlayMode passed 17 cases, with zero failures and zero skips.
- [x] Retained native XML and per-case progress in
  `TestResults/GameplayRegression/Runs/20261129T162922056Z/`.
- [ ] In a paired packaged match, hover targets with each manager taking a
  turn. Confirm that both boards show the preview and that it clears when
  the pointer leaves.
