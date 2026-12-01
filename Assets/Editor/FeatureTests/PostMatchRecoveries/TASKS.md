# Full Time recovery map

- [x] Add an authored Heatmap / Recovery spots dropdown to Room and the shared Full Time prefab.
- [x] Use recorded ball recoveries and interceptions with team and period filters.
- [x] Include recoveries in the online Full Time report.
- [x] Compile in the open Unity Editor and run `PostMatchRecoveriesEditorTests` in EditMode. Three passed with zero failures or skips.
- [x] Check the authored Room layout in Edit Mode. The view captions and dropdown option fit the measured filter row.

Native XML: `TestResults/GameplayRegression/Runs/20261201T151213634Z/results.xml`.

Additional affected coverage: `PostMatchPitchEditorTests` in `Assets/Editor/FeatureTests/PostMatchPitch/` for the existing heatmap controls, and `OnlineFullTimeReportEditorTests` in `Assets/Editor/FeatureTests/OnlineFullTimeReport/` for the existing report transfer and size limits.

Kit colors follow-up: Unity compiled cleanly. The authored report mesh showed the
correct primary fill and concentric secondary border for both teams. The focused
EditMode fixture passed all three cases under
`TestResults/GameplayRegression/Runs/20261201T194739595Z/results.xml`.
