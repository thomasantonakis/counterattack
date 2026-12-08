# Experienced decision timeouts

## Timer and Long Ball follow-up

- [ ] Verify the banner shows the final fractional second and then announces grace at zero.
- [ ] Verify Experienced Long Ball keeper rush highlights only legal destinations and uses an orange hover in both directions.
- [ ] Verify legal GBP, FTP, HP, and LB targets turn orange under the cursor. Verify the decision owner and the other online screen see the same hover.
- [ ] Verify Experienced headed-pass destinations have no idle yellow fill and still accept legal targets.
- [ ] Verify legal F3, MP, HP, FTP, goalkeeper box, snapshot blocker, and duel reposition destinations turn orange on hover in Experienced. Verify the base destination or path color returns when the cursor moves away.
- [ ] Verify the guest receives the grace transition promptly and the host accepts an eligible input received before imposing its fallback.

## Focused Unity verification

- [x] EditMode fixture `ExperiencedTimeoutEditorTests` covers the 500 ms buffer, a superseded fallback, a committed move that finishes normally, and a required target that waits for the player.
- [x] PlayMode fixture `ExperiencedTimeoutPlayModeTests` covers forced MP and clock release, pass-target expiry, an expired F3 move in progress, a selected F3 token that has yet to move, and a destination click during the grace period. Experienced F3 phases start with 10 seconds per eligible player.
- [ ] Verify paired packaged play on macOS and Windows. Check a timeout while the guest owns a choice, an expired pass target, ranked shot targets, and the main-menu version.
- [ ] Verify the remaining specialized fallbacks in their gameplay flows, including aerial nominations, keeper distribution, restart setup, and coin toss.

The coin-toss choice uses a 10-second allowance in Experienced. The normal
out-of-bounds goal kick defaults to the standard pass option. Required
clearance and placement steps retain player input while no legal skip is
available.

Native XML and per-case progress are retained under
`TestResults/GameplayRegression/Runs/`.
