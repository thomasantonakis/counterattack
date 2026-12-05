# DLC content classification

Phase 1 adds one commercial package reference per player card and kit. The package IDs are distributor-independent. Existing draft settings, kit pickers, team lists and campaign setup continue to use their existing rules.

## Content inventory

| Entitlement | Display name | Content type | Outfielders | Goalkeepers | Active kit presets |
| --- | --- | --- | ---: | ---: | ---: |
| base | Counter Attack | base | 96 | 14 | 30 |
| players_expansion | Extra Player Cards | player_cards | 85 | 2 | 0 |
| international_teams | International Teams | international_teams | 288 | 36 | 36 |
| kits_expansion | Kits Expansion | kits | 0 | 0 | 48 |
| **Total** | | | **469** | **52** | **114** |

The appended column is **`entitlement_id`** in both **`Assets/Resources/outfield_players.csv`** and **`Assets/Resources/goalkeepers.csv`**. The existing `Type` values provide the classification. `TableTopia` is the default card pool, `Not TableTopia` is the existing optional extra pool, and `World Cup` identifies international-roster cards. A card's nationality alone does not classify it.

The active kit definitions are JSON in **`Assets/Resources/Kits/kit-picker-v1-11-supported.json`**. No kit or jersey definition CSV is tracked. The similarly named JSON under `Tools/` is a separate input for the kit matrix generator with a different kit inventory. Runtime setup uses the Resources asset.

The catalog at [Assets/Resources/dlc-catalog.json](../../Assets/Resources/dlc-catalog.json) defines the entitlement ID, display name, description, content type and optional multiplayer sharing policy. Team associations are derived from card and kit records. A future kit pack can add a catalog entry with content type `kits` and reference its ID on each kit it includes.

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

## Kit classification

All 114 active kit presets have an entitlement. The 36 national presets keep `international_teams`, regardless of their pattern. Of the 78 other presets, six `gk*` kits and 24 plain outfield kits belong to `base`. The 48 other presets belong to `kits_expansion`.

| Expansion pattern | Kits |
| --- | ---: |
| Vertical stripes | 28 |
| Single stripe | 10 |
| Horizontal stripes | 4 |
| Sleeved | 3 |
| Roma | 3 |
| **Total** | **48** |

## Load paths and future availability

- Offline match setup discovers countries from the outfield CSV's `World Cup` rows. `DraftManager` parses both CSVs into `Player` and `Goalkeeper` and assembles national rosters by type and nationality, using squad numbers where available. `MatchStatsUI` reads player names and nationalities for previews.
- `OnlineDraftCatalog` reads the same CSVs into local `OnlineDraftCard` records. Online setup uses the same World Cup country discovery and `OnlineDraftAuthority` builds national rosters. Campaign setup and the regular campaign draft use this catalog for capacity and cards, while `CampaignHubData` builds World Cup national rosters from it.
- `TokenKitCatalog` loads active `TokenKitPreset` records. Match setup, online setup, campaign and the pause menu consume those presets. Rendering resolves existing kit IDs and aliases. Each national kit already resolves by country name or by country name plus “Away.”
- World Cup setup gets selectable countries from the existing international list. `CampaignScheduleBuilder` requires the managed country and at least 16 eligible countries, then draws 15 opponents and runs four groups of four into the knockout stage. Existing fixtures also use generic goalkeeper kits and their current clash checks.
- A future ownership check can use the derived country-to-entitlement result from `ContentEntitlementCatalog.Inspect`. It validates 16 outfielders, two goalkeepers and unique home/away kits on one international package per country. Phase 3 uses the single package for local International and World Cup creation. Phase 4 uses the same package for both online seats. Country and opponent availability come from the complete set of 18 squads. [Entitlement policies](EntitlementEngine.md).
- Do not gate reopening a legacy campaign on a newly calculated tournament draw. Test saved tournaments and reconcile the future opponent policy with their persisted schedules before adding restrictions.

## Validation and compatibility

The diagnostic reports missing and unknown IDs, duplicate catalog IDs, incomplete or mixed national rosters, missing or ambiguous national kits and unmatched international kits. It logs warnings and supplies a team mapping for later availability work. Missing IDs stay distinct from confirmed base-game content.

Card metadata is read from the bundled data and excluded from serialized card payloads. Save IDs, card order, kit IDs and saved roster formats are preserved. Phases 1–3 excluded entitlement metadata from the existing online digest. Phase 4 hashes the full runtime catalog, including entitlement assignments and sharing policy, and advances the EOS setup wire version. Existing card payloads still omit entitlement metadata.
