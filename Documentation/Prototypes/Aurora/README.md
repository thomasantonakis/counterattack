# Aurora full-time report · Trello 259

## Resume in a fresh session

The owner selected full-screen Aurora with Broadcast typography, no badges, team-colored headers, filters and bars, and a visible Room background. This branch is a browser prototype only. Review the owner's feedback before starting the Unity implementation. The card is in Doing.

Open index.html in the Counterattack VS Code window and the browser. The preview loads Anton and Poppins directly from the checkout. Room.png is a Unity Edit Mode capture from the adaptive preset 1 pose with the side-panel projection shift. Runtime grass, players and HUD are absent. In Unity keep the live Room visible under the overlay and check contrast against the populated pitch. Do not ship the screenshot as a backdrop.

## Unity implementation checklist

- Follow AGENTS.md and CONTRIBUTING.md. Check branch and PR state first. Start new product work from fresh origin/master and align the version with the next release tag. Preserve unrelated edits including local font assets. Use Unity CLI for loaded scene changes. Room was clean and stopped during capture. Recheck before editing.
- Inspect Room/MainCanvas/EndGamePanel and the serialized references in Assets/Scripts/UI/EndGamePanelManager.cs and PostMatchReportController.cs. Author the overlay, team tint layers, tabs, row fills and hover states in Edit Mode. Keep Canvas/MatchStatsUI/Stats untouched. Review Assets/Editor/PostMatch*EditorTools.cs for any authoring steps that might overwrite changes.
- Preserve all three 21-entry text arrays in order. The prototype splits after Possession, with 11 rows on the left and 10 on the right including six headings. Bars compare the first quantity in multi-value rows. Preserve actual formatters and confirm bar meaning on paired metrics. Use live team colors with readable text even for similar or very light kits.
- Preserve the scorer grouping and minutes, recap scrolling, missing-data and online history states, pending and completed penalties, and real return-to-menu action. Check long names, many scorers, a draw, 0–0 and shootouts. Replay and Shootout demo are preview controls only.
- Keep Top Performers metrics, team filters and paging, PostMatchPitchView period, possession, player, movement and recovery controls, PostMatchLuckView check coverage, and PostMatchRatingView player breakdowns. Browser data and plots are illustrative. Unity remains authoritative for all numbers, available filters, extra time and interactions.
- Use unscaled time for short score and bar reveals. Test hover, focus, selected tabs, disabled controls and repeat opens. Verify compilation and visual behavior at 1280×720, 1440×900 and 1920×1080. Follow project rules for additional coverage if behavior changes.

## Prototype verification

Chrome exercised all five tabs, pagination, team and metric selection, recovery view, player details, replay, shootout toggle and menu dialog. All 21 entries fit on the three desktop sizes. At 390×844 the report stacks and scrolls vertically. No Unity implementation, build or gameplay tests are included.
