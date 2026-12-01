# Credits verification

- Run the PlayMode fixture `CreditsPlayModeTests` to check the authored credits, Main Menu round trip, and the five-second unscaled hold after quit confirmation.
- In the packaged macOS and Windows players, confirm the Main Menu shows 0.12.8. Open Credits, check the text and spacing, wait for more than five seconds, and return using Back to Main Menu.
- Quit through a game menu and through the normal desktop quit command. Check that the credits stay visible for five seconds with the Back button hidden, then that the player closes.
