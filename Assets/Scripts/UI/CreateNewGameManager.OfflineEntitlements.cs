using TMPro;
using UnityEngine.UI;

public partial class CreateNewGameManager
{
    private bool subscribedOfflineEntitlements;

    private bool EnforceOfflineEntitlements => OfflineContentAccess.Enabled && onlineSetupConfirmation == null
        && GetRequestedCreateLoadGameMode() != ApplicationManager.OnlineGameMode;

    private void BindOfflineEntitlements()
    {
        if (GetRequestedCreateLoadGameMode() == ApplicationManager.OnlineGameMode) return;
        subscribedOfflineEntitlements = true;
        OfflineContentAccess.Subscribe(RefreshOfflineEntitlements);
        if (EnforceOfflineEntitlements) RefreshOfflineEntitlements();
    }

    private void OnDestroy()
    {
        if (subscribedOfflineEntitlements)
            OfflineContentAccess.Unsubscribe(RefreshOfflineEntitlements);
    }

    private void RefreshOfflineEntitlements()
    {
        if (onlineSetupConfirmation != null || GetRequestedCreateLoadGameMode() == ApplicationManager.OnlineGameMode)
            return;

        if (matchTypeDropdown.options.Count > 1)
        {
            matchTypeDropdown.options[1].text = InternationalMatchTypeLabel;
            matchTypeDropdown.RefreshShownValue();
        }
        RefreshCountryLabels(homeInternationalTeamDropdown);
        RefreshCountryLabels(awayInternationalTeamDropdown);
        RefreshKitLabels(homeKitDropdown);
        RefreshKitLabels(awayKitDropdown);
        RefreshKitLabels(homeGKKitDropdown);
        RefreshKitLabels(awayGKKitDropdown);
        ApplyOfflineCardAvailability();
        UpdateKitValidationForCurrentSelection();
    }

    private void RefreshCountryLabels(TMP_Dropdown dropdown)
    {
        if (dropdown == null || dropdown.options.Count != internationalTeamNames.Count) return;
        for (int i = 0; i < internationalTeamNames.Count; i++)
            dropdown.options[i].text = CountryLabel(internationalTeamNames[i]);
        dropdown.RefreshShownValue();
    }

    private string InternationalMatchTypeLabel => OnlineEntitlementLabel(
        CountryLabel(MatchTypeInternational), OfflineContentAccess.InternationalTeams, onlineLocalTeam);

    private string CountryLabel(string name) =>
        EnforceOfflineEntitlements ? OfflineContentAccess.Label(name, OfflineContentAccess.InternationalTeams) : name;

    private void RefreshKitLabels(TMP_Dropdown dropdown)
    {
        var presets = GetPresetListForDropdown(dropdown);
        if (dropdown == null || dropdown.options.Count != presets.Count) return;
        for (int i = 0; i < presets.Count; i++)
            dropdown.options[i].text = KitOptionLabel(presets[i], dropdown);
        dropdown.RefreshShownValue();
        if (dropdown == awayKitDropdown && awayKitItemThumbnail != null && awayKitItemThumbnail.gameObject.activeSelf)
        {
            RefreshAwayKitCaption();
            var popup = dropdown.transform.Find("Dropdown List");
            if (popup != null && popup.gameObject.activeSelf) PaintAwayKitPopup(popup);
        }
    }

    private string KitOptionLabel(TokenKitPreset kit, TMP_Dropdown dropdown = null) =>
        EnforceOfflineEntitlements ? OfflineContentAccess.Label(kit.DisplayName, kit.EntitlementId)
            : OnlineEntitlementLabel(kit.DisplayName, kit.EntitlementId, OnlineKitSeat(dropdown));

    private void ApplyOfflineCardAvailability()
    {
        if (IsInternationalMatchSelected()) return;
        bool extra = !EnforceOfflineEntitlements || OfflineContentAccess.CanSelect(OfflineContentAccess.ExtraPlayers);
        bool international = !EnforceOfflineEntitlements || OfflineContentAccess.CanSelect(OfflineContentAccess.InternationalTeams);
        ApplyAvailability(includeNonTabletopiaToggle, extra);
        ApplyAvailability(includeNonTabletopiaGKToggle, extra);
        ApplyAvailability(includeInternationalsToggle, international);
        ApplyAvailability(includeInternationalsGKToggle, international);
        if (!includeTabletopiaToggle.isOn && !includeNonTabletopiaToggle.isOn && !includeInternationalsToggle.isOn)
            includeTabletopiaToggle.SetIsOnWithoutNotify(true);
        if (!includeTabletopiaGKToggle.isOn && !includeInternationalsGKToggle.isOn)
            includeTabletopiaGKToggle.SetIsOnWithoutNotify(true);
    }

    private static void ApplyAvailability(Toggle toggle, bool available)
    {
        toggle.interactable = available;
        if (!available) toggle.SetIsOnWithoutNotify(false);
    }

    private string OfflineSelectionError()
    {
        if (!EnforceOfflineEntitlements) return string.Empty;
        if (IsInternationalMatchSelected())
        {
            string error = OfflineContentAccess.SelectionError(OfflineContentAccess.InternationalTeams, "International match");
            if (error.Length > 0) return error;
        }

        foreach (var dropdown in new[] { homeKitDropdown, awayKitDropdown, homeGKKitDropdown, awayGKKitDropdown })
        {
            string error = OfflineContentAccess.KitError(GetSelectedKitPreset(dropdown));
            if (error.Length > 0) return error;
        }

        return string.Empty;
    }
}
