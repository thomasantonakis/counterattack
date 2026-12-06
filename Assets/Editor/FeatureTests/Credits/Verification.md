# Credits verification

- Run the PlayMode fixture `CreditsPlayModeTests` to check the authored credits, Main Menu round trip, and the five-second unscaled hold after quit confirmation.
- In the packaged macOS and Windows players, confirm the Main Menu shows 0.14.8. Open Credits, click the background, press Escape, and wait more than five seconds. The credits should stay open until you select Back to Main Menu.
- Quit through a game menu and through the normal desktop quit command. With no input, the credits should stay visible for five seconds with the Back button hidden before the player closes. On separate runs, click anywhere or press Escape while the credits are visible and confirm the player closes immediately.
