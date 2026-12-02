# Campaign Draft

- Run the Campaign Draft EditMode and PlayMode fixtures, plus the Campaign Setup and player-table scene checks.
- Open a four-team League draft from Setup. Check the hover arrow, the dealt keepers in jerseys 1 and 12, and the initial rivalry list order.
- In the player pool, check all nine filters and that each sort cycles descending, ascending, then default on the third click. Campaign, offline and online player tables should have no Type column.
- Pick with drag and drop or double-click to the first free outfield slot. Check the card leaves the shared pool, the original Starting XI and Team Average rows update, rival decimals fit inside their circles, and each round rotates the first team to the back.
- Open Back, cancel the confirmation, then check the draft can continue. Accepting Back discards the picks and restores the original setup.
- After round 16, check that the standard slot drag swaps jerseys during the draft and remains available until Confirm Roster. Confirm should open the empty CampaignHub scene and retain the confirmed squads in memory. World Cup should use Confirm Setup and skip the draft.
- Verify confirmation assigns every CPU club its Hotseat outfield starters and bench jerseys, preserves the human jersey choices and dealt CPU keepers, and retains the numbered rosters in CampaignHub.
