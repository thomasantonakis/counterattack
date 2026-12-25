using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CounterAttack.Online;
using Newtonsoft.Json;
using UnityEngine;

public sealed class ContentEntitlement
{
    [JsonProperty("entitlement_id")] public string Id { get; private set; }
    [JsonProperty("display_name")] public string DisplayName { get; private set; }
    [JsonProperty("description")] public string Description { get; private set; }
    [JsonProperty("multiplayer_policy")] public string MultiplayerPolicy { get; private set; }
    [JsonProperty("content_type")] public string ContentType { get; private set; }
}

public static class ContentEntitlementCatalog
{
    private const string InternationalType = "international_teams";
    private const string WorldCupCardType = "World Cup";
    private const string Field = "entitlement_id";
    private const string Resource = "dlc-catalog";

    public static IReadOnlyDictionary<string, ContentEntitlement> Read(string json, ICollection<string> issues)
    {
        var entries = new Dictionary<string, ContentEntitlement>(StringComparer.Ordinal);
        try
        {
            var definitions = JsonConvert.DeserializeObject<ContentEntitlement[]>(json ?? "null");
            if (definitions == null || definitions.Length == 0)
            {
                issues.Add("The DLC catalog is missing or empty.");
                return entries;
            }

            foreach (var definition in definitions)
            {
                if (string.IsNullOrWhiteSpace(definition?.Id))
                {
                    issues.Add("A DLC catalog entry is missing its entitlement_id.");
                    continue;
                }

                if (!Regex.IsMatch(definition.Id, @"^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$"))
                    issues.Add($"Invalid DLC entitlement identifier '{definition.Id}'.");

                if (!entries.TryAdd(definition.Id, definition))
                    issues.Add($"Duplicate DLC entitlement '{definition.Id}'.");

                if (string.IsNullOrWhiteSpace(definition.DisplayName)
                    || string.IsNullOrWhiteSpace(definition.Description)
                    || string.IsNullOrWhiteSpace(definition.ContentType))
                    issues.Add($"DLC entitlement '{definition.Id}' requires a display name, description and content type.");
                if (definition.MultiplayerPolicy != null
                    && !Enum.GetNames(typeof(OnlineSharingPolicy)).Contains(definition.MultiplayerPolicy))
                    issues.Add($"DLC entitlement '{definition.Id}' has an invalid multiplayer policy.");
            }
        }
        catch (JsonException exception)
        {
            issues.Add($"Invalid DLC catalog JSON. {exception.Message}");
        }

        return entries;
    }

    public static (IReadOnlyList<string> Issues, IReadOnlyDictionary<string, string> InternationalTeams) Inspect(
        IReadOnlyDictionary<string, ContentEntitlement> catalog, IReadOnlyList<OnlineDraftCard> cards,
        IReadOnlyList<TokenKitPreset> kits)
    {
        var issues = new List<string>();
        bool IsInternational(string id) =>
            id != null && catalog.TryGetValue(id, out var entry) && entry.ContentType == InternationalType;

        void CheckReference(string record, string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                issues.Add($"{record} is missing entitlement_id.");
            else if (!catalog.ContainsKey(id))
                issues.Add($"{record} references unknown entitlement '{id}' (no DLC catalog entry).");
        }

        var internationalCards = cards.Where(card =>
            string.Equals(card.type, WorldCupCardType, StringComparison.OrdinalIgnoreCase)).ToArray();
        foreach (var card in cards)
        {
            string record = $"{(card.goalkeeper ? "goalkeepers.csv" : "outfield_players.csv")} {card.id} ({card.name})";
            CheckReference(record, card.EntitlementId);
            if (string.Equals(card.type, WorldCupCardType, StringComparison.OrdinalIgnoreCase)
                != IsInternational(card.EntitlementId))
                issues.Add($"{record} has inconsistent World Cup and entitlement classifications.");
        }

        foreach (var kit in kits)
            CheckReference($"Kit {kit.Id}", kit.EntitlementId);

        var assignedKits = new HashSet<TokenKitPreset>();
        var internationalTeams = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var squad in internationalCards.GroupBy(card => card.country, StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(squad.Key))
            {
                issues.Add("A World Cup card is missing its nationality.");
                continue;
            }

            bool completeSquad = squad.Count(card => card.goalkeeper) == 2 && squad.Count(card => !card.goalkeeper) == 16;
            if (!completeSquad)
                issues.Add($"{squad.Key} requires 16 international outfielders and two international goalkeepers.");

            var home = CreateNewGameManager.FindInternationalTeamKit(kits, squad.Key, away: false);
            var away = CreateNewGameManager.FindInternationalTeamKit(kits, squad.Key, away: true);
            bool uniqueKits = home != null && away != null
                && kits.Count(kit => string.Equals(kit.DisplayName, home.DisplayName, StringComparison.OrdinalIgnoreCase)) == 1
                && kits.Count(kit => string.Equals(kit.DisplayName, away.DisplayName, StringComparison.OrdinalIgnoreCase)) == 1;
            if (!uniqueKits)
                issues.Add($"{squad.Key} requires one unambiguous home kit and one unambiguous away kit.");
            if (home != null) assignedKits.Add(home);
            if (away != null) assignedKits.Add(away);

            string id = squad.First().EntitlementId;
            if (!IsInternational(id) || squad.Any(card => card.EntitlementId != id)
                || home?.EntitlementId != id || away?.EntitlementId != id)
                issues.Add($"{squad.Key} must reference one international entitlement across its squad and both kits.");
            else if (completeSquad && uniqueKits)
                internationalTeams.Add(squad.Key, id);
        }

        foreach (var kit in kits.Where(kit => IsInternational(kit.EntitlementId) && !assignedKits.Contains(kit)))
            issues.Add($"International kit {kit.Id} has no matching national squad and kit slot.");

        return (issues, internationalTeams);
    }

    internal static IReadOnlyDictionary<string, ContentEntitlement> LoadBundled(ICollection<string> issues)
    {
        var catalog = Read(Resources.Load<TextAsset>(Resource)?.text, issues);
        if (!catalog.TryGetValue(EntitlementManager.BaseGame, out var baseGame) || baseGame.ContentType != "base")
            issues.Add("The DLC catalog requires a base entry with content type 'base'.");

        // An ambiguous or malformed product definition cannot confirm commercial ownership.
        return issues.Count == 0 ? catalog : new Dictionary<string, ContentEntitlement>();
    }

    internal static IReadOnlyDictionary<string, string> InspectBundled(
        IReadOnlyDictionary<string, ContentEntitlement> catalog, ICollection<string> issues)
    {
        if (catalog.Count == 0) return new Dictionary<string, string>();
        try
        {
            var inspection = Inspect(catalog, OnlineDraftCatalog.Load(), TokenKitCatalog.GetAllPresets());
            foreach (string issue in inspection.Issues) issues.Add(issue);
            return inspection.InternationalTeams;
        }
        catch (InvalidOperationException exception)
        {
            issues.Add(exception.Message);
            return new Dictionary<string, string>();
        }
    }

    // Cosmetic changes must not invalidate either live sessions or saved checkpoints.
    internal static string WithoutAppearance(string resource, string text)
    {
        string normalized = text.Replace("\r\n", "\n").TrimStart('\uFEFF');
        if (resource != "outfield_players" && resource != "goalkeepers") return normalized;
        var lines = normalized.Split('\n');
        var headers = lines[0].Split(',');
        var keep = Enumerable.Range(0, headers.Length)
            .Where(i => !PlayerAppearance.Fields.Contains(headers[i].Trim(), StringComparer.OrdinalIgnoreCase)).ToArray();
        if (keep.Length == headers.Length) return normalized;
        for (int i = 0; i < lines.Length; i++)
        {
            var cells = lines[i].Split(',');
            if (cells.Length == headers.Length)
                lines[i] = string.Join(",", keep.Select(index => cells[index]));
        }
        return string.Join("\n", lines);
    }

    // Preserve the pre-DLC compatibility hash. The bundled CSV column is appended
    // and kit selection metadata is written on its own lines before the kit fields.
    internal static string WithoutMetadata(string resource, string text)
    {
        string normalized = WithoutAppearance(resource, text);
        if (resource.StartsWith("Kits/", StringComparison.Ordinal))
        {
            normalized = Regex.Replace(normalized, "^[ \t]*\"cpu_only\"[ \t]*:[ \t]*(?:true|false)[ \t]*,[ \t]*\n",
                "", RegexOptions.Multiline | RegexOptions.CultureInvariant);
            return Regex.Replace(normalized, "^[ \t]*\"entitlement_id\"[ \t]*:[ \t]*\"(?:[^\"\\\\\n]|\\\\.)*\"[ \t]*,[ \t]*\n",
                "", RegexOptions.Multiline | RegexOptions.CultureInvariant);
        }

        var lines = normalized.Split('\n');
        if (!lines[0].EndsWith("," + Field, StringComparison.Ordinal))
            return normalized;

        int headerCommas = lines[0].Count(value => value == ',');
        for (int i = 0; i < lines.Length; i++)
        {
            // Only strip the last field from rows with the expected column count.
            int lastComma = lines[i].LastIndexOf(',');
            if (lastComma >= 0 && (lines[i].Count(value => value == ',') == headerCommas))
                lines[i] = lines[i].Substring(0, lastComma);
        }

        return string.Join("\n", lines);
    }
}
