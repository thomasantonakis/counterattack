# Rules article text selection

- Run `RulesViewerPlayModeTests.ArticleSelectionGestures` to check reverse drag,
  drag from the article margin, word and paragraph selection, the selection
  highlight, sidebar targets, wheel scrolling, and clearing on close.
- In the packaged game, open Rules from the main menu and during a match.
  Confirm article selection, Ctrl/Cmd+C, and scrollbar use in both.

Unity compilation succeeded. The focused `RulesViewerPlayModeTests` fixture
passed 4 tests with 0 failures and 0 skips. Native results are in
`TestResults/GameplayRegression/Runs/20261209T171423477Z/results.xml`.
The reviewed selection capture is in
`TestResults/GameplayRegression/Runs/RulesViewerVisuals/article-selection.png`.
The packaged checks are pending.
