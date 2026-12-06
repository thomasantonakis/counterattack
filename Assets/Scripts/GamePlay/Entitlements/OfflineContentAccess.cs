using System;
using System.Linq;
using CounterAttack.Online;
using CounterAttack.SteamIntegration;

public static class OfflineContentAccess
{
    public const string InternationalTeams = "international_teams";
    public const string ExtraPlayers = "players_expansion";
    public const string LockedSuffix = " <sprite=\"EntitlementIcons\" name=\"Locked\">";
    public const string UnavailableSuffix = " <sprite=\"EntitlementIcons\" name=\"Unavailable\">";
    public const string SharedSuffix = " <sprite=\"EntitlementIcons\" name=\"Shared\">";

    public static bool Enabled
    {
        get
        {
#if UNITY_EDITOR
            return UnityEditor.SessionState.GetBool("CounterAttack.OfflineDlcEnforcement", false);
#else
            return EntitlementDistribution.IsSteam;
#endif
        }
#if UNITY_EDITOR
        set
        {
            if (value == Enabled) return;
            UnityEditor.SessionState.SetBool("CounterAttack.OfflineDlcEnforcement", value);
            TestModeChanged?.Invoke();
        }
#endif
    }

#if UNITY_EDITOR
    private static event Action TestModeChanged;
#endif

    public static void Subscribe(Action changed)
    {
        if (EntitlementDistribution.Mode == EntitlementBuildMode.NonCommercial) return;
        var manager = EntitlementManager.Instance;
        manager.OwnershipChanged += changed;
        manager.StatusChanged += changed;
#if UNITY_EDITOR
        TestModeChanged += changed;
#endif
    }

    public static void Unsubscribe(Action changed)
    {
        if (EntitlementDistribution.Mode == EntitlementBuildMode.NonCommercial) return;
        var manager = EntitlementManager.Instance;
        manager.OwnershipChanged -= changed;
        manager.StatusChanged -= changed;
#if UNITY_EDITOR
        TestModeChanged -= changed;
#endif
    }

    public static bool CanSelect(string entitlementId) =>
        !Enabled || EntitlementManager.Instance.IsOwned(entitlementId);

    public static string Label(string name, string entitlementId)
    {
        if (!Enabled) return name;
        return EntitlementManager.Instance.GetOwnership(entitlementId) switch
        {
            EntitlementOwnership.Owned => name,
            EntitlementOwnership.NotOwned => name + LockedSuffix,
            _ => name + UnavailableSuffix
        };
    }

    public static string SelectionError(string entitlementId, string name)
    {
        if (!Enabled) return string.Empty;
        return EntitlementManager.Instance.GetOwnership(entitlementId) switch
        {
            EntitlementOwnership.Owned => string.Empty,
            EntitlementOwnership.NotOwned => $"{name} requires DLC ownership.",
            _ => $"{name}: ownership is temporarily unavailable."
        };
    }

    public static string KitError(TokenKitPreset kit) =>
        kit == null ? string.Empty : SelectionError(kit.EntitlementId, kit.DisplayName);

    public static string KitChangeError(TokenKitPreset kit, string previouslySelected)
    {
        if (!Enabled || kit == null) return string.Empty;
        // A save may keep its current kit even when the owner cannot choose it for a new match.
        return TokenKitCatalog.GetPresetByIdOrAlias(previouslySelected)?.Id == kit.Id
            ? string.Empty : KitError(kit);
    }

    internal static OnlineDraftCard[] LoadCampaignDraftPool() =>
        OnlineDraftCatalog.Load().Where(card => CanSelect(card.EntitlementId)).ToArray();

    internal static string CampaignCreationError(CampaignSetup setup)
    {
        var kits = new[] { setup.HomeKitId, setup.AwayKitId, setup.ThirdKitId, setup.GoalkeeperKitId }
            .Select(TokenKitCatalog.GetPresetByIdOrAlias).ToArray();
        if (kits.Any(kit => kit?.CpuOnly == true)) return "Choose an available campaign kit.";
        if (!Enabled) return string.Empty;
        string baseError = EntitlementManager.Instance.BaseGameAccessError();
        if (baseError.Length > 0) return baseError;
        if (setup.Format == CampaignFormat.WorldCup)
        {
            string error = SelectionError(InternationalTeams, "World Cup");
            if (error.Length > 0) return error;
        }

        return kits.Select(KitError).FirstOrDefault(error => error.Length > 0) ?? string.Empty;
    }
}
