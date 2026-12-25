# Faster hex searches

Trello card 315. CPU planning spends most of its time in `HexGridUtils.FindPath` and `HexCell.GetNeighbors`. Both now reuse their storage. Results and their order must not change.

- [ ] EditMode fixture `HexSearchEditorTests`: routes, reach, neighbours and distances equal the previous implementation on random boards
