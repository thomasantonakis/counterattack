using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Random = System.Random;

internal static class CampaignMatchKits
{
    // Locked fixture kits need more separation between outfield body colors.
    private const float OutfieldBodyClashThreshold = 70f;
    private static readonly IReadOnlyDictionary<string, string[]> OpponentKitIds =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["AFC Sheffield"] = new[] { "Atleti", "Atletico away", "Porto" },
        ["AS Romans"] = new[] { "Roma away", "Roma", "RiverAway" },
        ["Athens Hounds"] = new[] { "Betis", "Roma away", "Gremio" },
        ["Aurora FC"] = new[] { "Palermo", "Inter Miami", "Real" },
        ["Bielsismo"] = new[] { "Juventus", "Valencia", "Hull" },
        ["Dynamo Giffen IF"] = new[] { "Betis", "Boca 3rd", "Brondby" },
        ["ES Val Baugeois"] = new[] { "Inter Miami", "ManU", "Sassuolo" },
        ["FC Caley"] = new[] { "Osasuna", "Rangers", "Fiorentina" },
        ["FC Grün-Weiß Galoppa"] = new[] { "Sporting", "Celtic", "Napoli" },
        ["FC Paços de Ferreira"] = new[] { "Barcelona", "Brondby", "Gremio" },
        ["FCD Vignareal"] = new[] { "Bilbao", "Fiorentina", "Torino" },
        ["Football Fortunes"] = new[] { "Blaugrana", "Torino", "Wolves" },
        ["Jedi Knights FC"] = new[] { "Vitesse", "Juventus", "Real" },
        ["Midwest Bruins FC"] = new[] { "Rangers", "PSG", "Eintracht" },
        ["Pingu Family FC"] = new[] { "Juventus", "Juventus inv", "Porto" },
        ["Priory Thistle"] = new[] { "Partick", "Everton", "Feyenoord" },
        ["SC Ontario"] = new[] { "Ajax", "Chelsea", "Norwich" },
        ["Spreadsheet Spartans"] = new[] { "Groningen Horiz", "Valladolid", "Wolves" },
        ["Swanley Wanderers"] = new[] { "Arsenal", "Lyon Home", "RiverAway" },
        ["Uzice United"] = new[] { "Liverpool", "River", "RiverAway" },
        ["Warsaw Snapshooters"] = new[] { "Eintracht", "Stuttgart", "Boca" },
        ["Wasatch Woodpeckers FC"] = new[] { "NEC", "Juventus inv", "Werder" },
        ["Willen Hatters"] = new[] { "Hull", "Wolves", "Napoli" },
        ["Winfield Wanderers"] = new[] { "Olympiacos", "Olympiacos Inv", "Napoli" },
        ["Zenit Belgica"] = new[] { "Boca", "Boca Away", "Boca 3rd" },
        ["Squidward Tentacles"] = new[] { "Squid", "Valencia Away", "Napoli" },
    };

    private static readonly (int Home, int Away)[] PairOrder =
        { (0, 0), (0, 1), (1, 0), (1, 1), (2, 0), (2, 1), (2, 2), (0, 2), (1, 2) };

    internal static (string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee) Select(
        CampaignSetup setup, IReadOnlyList<string> teams, int home, int away) =>
        SelectWithRandom(setup, teams, home, away, new Random());

    private static (string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee) SelectWithRandom(
        CampaignSetup setup, IReadOnlyList<string> teams, int home, int away, Random random)
    {
        var catalog = TokenKitCatalog.GetAllPresets();
        var outfield = catalog.Where(AllowedOutfield).ToArray();
        var humanOutfield = outfield.Where(kit => OfflineContentAccess.CanSelect(kit.EntitlementId)).ToArray();
        var keepers = catalog.Where(kit => CampaignSetupRules.IsGoalkeeperKit(kit) && !PlainWhite(kit)).ToArray();
        bool humanAway = away == CampaignDraft.HumanTeamIndex;
        var firstKeeperOptions = KeeperOptions(humanAway ? away : home);
        var secondKeeperOptions = KeeperOptions(humanAway ? home : away);
        var homeKits = TeamKits(home);
        var awayKits = TeamKits(away);
        var orderedPairs = PairOrder.Select(pair => (Home: homeKits.ElementAtOrDefault(pair.Home), Away: awayKits.ElementAtOrDefault(pair.Away)));
        // Some historical saves have fewer than three configured kits. The catalog also
        // provides alternatives if an otherwise valid shirt pair leaves no keeper combination.
        var alternatives = homeKits.Concat(OutfieldOptions(home)).Distinct()
            .SelectMany(h => awayKits.Concat(OutfieldOptions(away)).Distinct(), (h, a) => (Home: h, Away: a));
        foreach (var pair in orderedPairs.Concat(alternatives))
        {
            if (pair.Home == null || pair.Away == null || !CompatibleOutfield(pair.Home, pair.Away)) continue;
            foreach (var firstKeeper in firstKeeperOptions.Where(keeper => Compatible(keeper, pair.Home, pair.Away)))
            {
                var secondKeeper = secondKeeperOptions.FirstOrDefault(keeper =>
                    Compatible(keeper, pair.Home, pair.Away, firstKeeper));
                if (secondKeeper == null) continue;
                var homeKeeper = humanAway ? secondKeeper : firstKeeper;
                var awayKeeper = humanAway ? firstKeeper : secondKeeper;
                string referee = RefereePreviewPanel.SelectOfflineKit(pair.Home.Id, pair.Away.Id, homeKeeper.Id, awayKeeper.Id);
                return (pair.Home.Id, pair.Away.Id, homeKeeper.Id, awayKeeper.Id, referee);
            }
        }

        throw new InvalidDataException("No compatible campaign kits are available.");

        TokenKitPreset[] TeamKits(int team)
        {
            IEnumerable<TokenKitPreset> preferred = Array.Empty<TokenKitPreset>();
            if (setup.Format == CampaignFormat.WorldCup)
            {
                var national = CampaignSetupRules.InternationalKits(teams[team]);
                preferred = new[] { national.Home, national.Away };
            }
            else if (team == CampaignDraft.HumanTeamIndex)
                preferred = new[] { setup.HomeKitId, setup.AwayKitId, setup.ThirdKitId }
                    .Select(TokenKitCatalog.GetPresetByIdOrAlias)
                    .Where(kit => kit != null && OfflineContentAccess.CanSelect(kit.EntitlementId));
            else if (OpponentKitIds.TryGetValue(teams[team], out var kitIds))
            {
                // Explicit opponent preferences include Real's white shirt.
                preferred = kitIds.Select(TokenKitCatalog.GetPresetByIdOrAlias)
                    .Where(kit => kit != null && !CampaignSetupRules.IsGoalkeeperKit(kit));
                return FillTeamKits(preferred, team);
            }
            return FillTeamKits(preferred.Where(AllowedOutfield), team);
        }

        TokenKitPreset[] OutfieldOptions(int team) =>
            team == CampaignDraft.HumanTeamIndex ? humanOutfield : outfield;

        TokenKitPreset[] FillTeamKits(IEnumerable<TokenKitPreset> preferred, int team)
        {
            var fallback = OutfieldOptions(team);
            int start = fallback.Length == 0 ? 0 : team % fallback.Length;
            return preferred.Concat(fallback.Skip(start)).Concat(fallback.Take(start))
                .Distinct().Take(3).ToArray();
        }

        IEnumerable<TokenKitPreset> KeeperOptions(int team)
        {
            if (team == CampaignDraft.HumanTeamIndex)
            {
                var preferred = TokenKitCatalog.GetPresetByIdOrAlias(setup.GoalkeeperKitId);
                var ownedKeepers = keepers.Where(kit => OfflineContentAccess.CanSelect(kit.EntitlementId)).ToArray();
                return ownedKeepers.Contains(preferred)
                    ? new[] { preferred }.Concat(ownedKeepers).Distinct()
                    : ownedKeepers;
            }

            var shuffled = (TokenKitPreset[])keepers.Clone();
            for (int index = shuffled.Length - 1; index > 0; index--)
            {
                int other = random.Next(index + 1);
                (shuffled[index], shuffled[other]) = (shuffled[other], shuffled[index]);
            }
            return shuffled;
        }
    }

    internal static bool AllowedOutfield(TokenKitPreset kit) =>
        kit != null && !kit.CpuOnly && !CampaignSetupRules.IsGoalkeeperKit(kit) && !PlainWhite(kit);

    private static bool PlainWhite(TokenKitPreset kit) =>
        kit.Style.family == TokenStyleFamily.Plain && White(kit.Style.bodyColor) && White(kit.Style.accentColor);

    private static bool White(Color32 color)
    {
        // The catalog uses #E6E6E6 for white shirts.
        int minimum = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
        int maximum = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        return minimum >= 230 && maximum - minimum <= 4;
    }

    private static bool CompatibleOutfield(TokenKitPreset first, TokenKitPreset second)
    {
        if (first.Id == second.Id) return false;
        var similarity = TokenKitCatalog.GetSimilarityBreakdown(first, second);
        return !similarity.IsClash && similarity.BodyColorSimilarity < OutfieldBodyClashThreshold;
    }

    private static bool Compatible(TokenKitPreset kit, params TokenKitPreset[] others) =>
        others.All(other => kit.Id != other.Id && !TokenKitCatalog.GetSimilarityBreakdown(kit, other).IsClash);
}
