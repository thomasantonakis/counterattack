# DLC content classification

Phase 1 adds one commercial package reference per player card and kit. The package IDs are distributor-independent. Existing draft settings, kit pickers, team lists and campaign setup continue to use their existing rules.

## Content inventory

| Entitlement | Display name | Content type | Outfielders | Goalkeepers | Active kit presets |
| --- | --- | --- | ---: | ---: | ---: |
| base | Counter Attack | base | 96 | 14 | 0 confirmed |
| players_expansion | Extra Player Cards | player_cards | 85 | 2 | 0 |
| international_teams | International Teams | international_teams | 288 | 36 | 36 |
| Blank, owner review pending | | | 0 | 0 | 78 |
| **Total** | | | **469** | **52** | **114** |

The appended column is **`entitlement_id`** in both **`Assets/Resources/outfield_players.csv`** and **`Assets/Resources/goalkeepers.csv`**. The existing `Type` values provide the classification. `TableTopia` is the default card pool, `Not TableTopia` is the existing optional extra pool, and `World Cup` identifies international-roster cards. A card's nationality alone does not classify it.

The active kit definitions are JSON in **`Assets/Resources/Kits/kit-picker-v1-11-supported.json`**. No kit or jersey definition CSV is tracked. The similarly named JSON under `Tools/` is a separate input for the kit matrix generator with a different kit inventory. Runtime setup uses the Resources asset.

The catalog at [Assets/Resources/dlc-catalog.json](../../Assets/Resources/dlc-catalog.json) defines the entitlement ID, display name, description and content type. Team associations are derived from card and kit records. A future kit pack can add a catalog entry with content type `kits` and reference its ID on each kit it includes.

Example active kit entry:

```json
{
  "arg": {
    "entitlement_id": "international_teams",
    "examples": "Argentina",
    "pattern": "VerticalStripes",
    "config": {}
  }
}
```

This excerpt omits the kit's style settings. Keep the entitlement property on its own line before the existing fields so cosmetic metadata edits preserve the legacy compatibility fingerprint.

## National roster and kit associations

The existing data supplies **18 country-specific home/away kit pairs**. Every row below has 16 outfielders and two goalkeepers, with entitlement `international_teams` on all 20 underlying records. The project supplies no fixed grouping of those countries into nine head-to-head pairings. World Cup draws a 16-team field dynamically from the 18 available countries.

| Country | Home kit ID | Away kit ID |
| --- | --- | --- |
| Argentina | `arg` | `args` |
| Belgium | `bel` | `belaway` |
| Brazil | `bra` | `braw` |
| England | `eng` | `engaway` |
| France | `fra` | `fraaway` |
| Germany | `ger` | `geraway` |
| Greece | `gre` | `grea` |
| Ireland | `ireland` | `irelandaway` |
| Italy | `ita` | `itaa` |
| Ivory Coast | `civ` | `civa` |
| Japan | `japan` | `japana` |
| Mexico | `mex` | `Mexaway` |
| Netherlands | `ned` | `nedaway2` |
| Nigeria | `nigeria` | `nigeriaaway` |
| Portugal | `por` | `poraway` |
| Scotland | `sco` | `scoa` |
| Spain | `esp` | `espa` |
| USA | `usa` | `usaa` |

## Manual commercial classification

The following preset IDs have an empty `entitlement_id` and remain selectable under the current kit rules. The owner needs to designate which belong to `base` or to a future kit package. The six generic goalkeeper kits merit an explicit decision because the World Cup and regular modes both use them.

- Club, generic and utility-style kits (72). `Everton`, `Chelsea`, `BlackYellow`, `BlackWhite`, `Palmeiras`, `Rangers`, `Fiorentina`, `Napoli`, `Squid`, `ManU`, `Liverpool`, `Osasuna`, `Palermo`, `Norwich`, `Brondby`, `Athinaikos`, `Villarreal`, `Inter Miami`, `Wolves`, `Valencia`, `Real`, `Torino`, `Leipzig`, `Sevilla`, `Boca`, `RiverAway`, `PSG`, `Atletico away`, `NEC`, `Boca Away`, `Stuttgart`, `Ajax`, `River`, `Boca 3rd`, `Dortmund`, `Arsenal`, `Lille`, `Werder`, `Haag`, `Betis`, `Barcelona`, `Sassuolo`, `Inter`, `Gremio`, `Milan`, `Bilbao`, `Leverkusen`, `Eintracht`, `Juventus`, `Atleti`, `Porto`, `Blaugrana`, `Partick`, `Olympiacos`, `Feyenoord`, `Hull`, `Vitesse`, `Lecce`, `Groningen`, `Juventus inv`, `Inter Inv`, `Valladolid`, `Milan Inv`, `Olympiacos Inv`, `Valencia Away`, `Groningen H`, `Zwolle`, `Sporting`, `Celtic`, `Roma away`, `Lyon Home`, `Roma`.
- Generic goalkeeper kits (6). `gk1`, `gk2`, `gk4`, `gk5`, `gk3`, `gk6`.

## Load paths and future availability

- Offline match setup discovers countries from the outfield CSV's `World Cup` rows. `DraftManager` parses both CSVs into `Player` and `Goalkeeper` and assembles national rosters by type and nationality, using squad numbers where available. `MatchStatsUI` reads player names and nationalities for previews.
- `OnlineDraftCatalog` reads the same CSVs into local `OnlineDraftCard` records. Online setup uses the same World Cup country discovery and `OnlineDraftAuthority` builds national rosters. Campaign setup and the regular campaign draft use this catalog for capacity and cards, while `CampaignHubData` builds World Cup national rosters from it.
- `TokenKitCatalog` loads active `TokenKitPreset` records. Match setup, online setup, campaign and the pause menu consume those presets. Rendering resolves existing kit IDs and aliases. Each national kit already resolves by country name or by country name plus “Away.”
- World Cup setup gets selectable countries from the existing international list. `CampaignScheduleBuilder` requires the managed country and at least 16 eligible countries, then draws 15 opponents and runs four groups of four into the knockout stage. Existing fixtures also use generic goalkeeper kits and their current clash checks.
- A future ownership check can use the derived country-to-entitlement result from `ContentEntitlementCatalog.Inspect`. It validates 16 outfielders, two goalkeepers and unique home/away kits on one international package per country. Use the same records to compute permission to manage a squad or to populate offline and online card checkboxes and kit selections. Check the opponent pool separately for complete usable rosters and kits. Owner approval is needed on whether unowned but installed countries can serve as opponents.
- Do not gate reopening a legacy campaign on a newly calculated tournament draw. Test saved tournaments and reconcile the future opponent policy with their persisted schedules before adding restrictions.

## Validation and compatibility

The diagnostic reports missing and unknown IDs, duplicate catalog IDs, incomplete or mixed national rosters, missing or ambiguous national kits and unmatched international kits. It logs warnings and supplies a team mapping for later availability work. Missing IDs stay distinct from confirmed base-game content.

Card metadata is read from the bundled data and excluded from serialized card payloads. Save IDs, card order, kit IDs and saved roster formats are preserved. The online compatibility digest excludes the appended CSV field and the standalone JSON metadata lines while continuing to hash existing fields. The EOS integration uses the same compatibility and transport contracts.
