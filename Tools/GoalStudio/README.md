# Goal Studio

Run `node Tools/GoalStudio/server.cjs` from the checkout and visit http://127.0.0.1:8765/.
Use `PORT=8766 node Tools/GoalStudio/server.cjs` if the tackle preview already occupies that port.

The preview reads the project kit catalogue and serves six PNGs from Assets/Art/UI/MatchEvents/Goals.
Choose a pattern and team. Single-striped teams expose local angle and width controls.
Reset restores the selected preset. The server accepts no writes.

Keep the crop bounds, two-colour mapping and single-stripe projection aligned with GoalCelebration.cs and GoalCelebration.shader.
