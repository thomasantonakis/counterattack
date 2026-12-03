using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

internal static class CampaignMatchKits
{
    private static readonly (int Home, int Away)[] PairOrder =
        { (0, 0), (0, 1), (1, 0), (1, 1), (2, 0), (2, 1), (2, 2) };

    internal static (string Home, string Away, string HomeKeeper, string AwayKeeper, string Referee) Select(
        CampaignSetup setup, IReadOnlyList<string> teams, int home, int away)
    {
        var catalog = TokenKitCatalog.GetAllPresets();
        var outfield = catalog.Where(AllowedOutfield).ToArray();
        var keepers = catalog.Where(kit => CampaignSetupRules.IsGoalkeeperKit(kit) && !PlainWhite(kit)).ToArray();
        var homeKits = TeamKits(home);
        var awayKits = TeamKits(away);
        var orderedPairs = PairOrder.Select(pair => (Home: homeKits[pair.Home], Away: awayKits[pair.Away]));
        // Some historical saves have fewer than three configured kits. The catalog also
        // provides alternatives if an otherwise valid shirt pair leaves no keeper combination.
        var alternatives = homeKits.Concat(outfield).Distinct()
            .SelectMany(h => awayKits.Concat(outfield).Distinct(), (h, a) => (Home: h, Away: a));
        foreach (var pair in orderedPairs.Concat(alternatives))
        {
            if (!Compatible(pair.Home, pair.Away)) continue;
            foreach (var homeKeeper in KeeperOptions(home).Where(keeper => Compatible(keeper, pair.Home, pair.Away)))
            {
                var awayKeeper = KeeperOptions(away).FirstOrDefault(keeper => Compatible(keeper, pair.Home, pair.Away, homeKeeper));
                if (awayKeeper == null) continue;
                string referee = RefereePreviewPanel.SelectOfflineKit(pair.Home.Id, pair.Away.Id, homeKeeper.Id, awayKeeper.Id);
                return (pair.Home.Id, pair.Away.Id, homeKeeper.Id, awayKeeper.Id, referee);
            }
        }

        throw new InvalidDataException("No compatible campaign kits are available.");

        TokenKitPreset[] TeamKits(int team)
        {
            IEnumerable<TokenKitPreset> preferred = System.Array.Empty<TokenKitPreset>();
            if (setup.Format == CampaignFormat.WorldCup)
            {
                var national = CampaignSetupRules.InternationalKits(teams[team]);
                preferred = new[] { national.Home, national.Away };
            }
            else if (team == CampaignDraft.HumanTeamIndex)
                preferred = new[] { setup.HomeKitId, setup.AwayKitId, setup.ThirdKitId }.Select(TokenKitCatalog.GetPresetByIdOrAlias);
            int start = team % outfield.Length;
            return preferred.Where(AllowedOutfield).Concat(outfield.Skip(start)).Concat(outfield.Take(start))
                .Distinct().Take(3).ToArray();
        }

        IEnumerable<TokenKitPreset> KeeperOptions(int team)
        {
            var preferred = team == CampaignDraft.HumanTeamIndex
                ? TokenKitCatalog.GetPresetByIdOrAlias(setup.GoalkeeperKitId) : keepers[team % keepers.Length];
            return keepers.Contains(preferred) ? new[] { preferred }.Concat(keepers).Distinct() : keepers;
        }
    }

    internal static bool AllowedOutfield(TokenKitPreset kit) =>
        kit != null && !CampaignSetupRules.IsGoalkeeperKit(kit) && !PlainWhite(kit);

    private static bool PlainWhite(TokenKitPreset kit) =>
        kit.Style.family == TokenStyleFamily.Plain && White(kit.Style.bodyColor) && White(kit.Style.accentColor);

    private static bool White(Color32 color)
    {
        // The catalog uses #E6E6E6 for white shirts.
        int minimum = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
        int maximum = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        return minimum >= 230 && maximum - minimum <= 4;
    }

    private static bool Compatible(TokenKitPreset kit, params TokenKitPreset[] others) =>
        others.All(other => kit.Id != other.Id && !TokenKitCatalog.GetSimilarityBreakdown(kit, other).IsClash);
}
