using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SubstitutionMenuView : MonoBehaviour
{
    public TextMeshProUGUI titleText;

    public TextMeshProUGUI homeTeamTitleText;
    public TextMeshProUGUI awayTeamTitleText;
    public TextMeshProUGUI homeSubsRemainingText;
    public TextMeshProUGUI awaySubsRemainingText;

    public Transform homePlayingListContent;
    public Transform homeBenchListContent;
    public Transform awayPlayingListContent;
    public Transform awayBenchListContent;
    public TextMeshProUGUI[] homePlayingRows;
    public TextMeshProUGUI[] homeBenchRows;
    public TextMeshProUGUI[] awayPlayingRows;
    public TextMeshProUGUI[] awayBenchRows;

    public Transform homeSubstitutionRowsContainer;
    public Transform awaySubstitutionRowsContainer;

    public SubstitutionDropdownRowView[] homeRows;
    public SubstitutionDropdownRowView[] awayRows;

    public Button backButton;
    public Button confirmButton;

    [System.Serializable]
    public sealed class RosterRowBackground
    {
        public TextMeshProUGUI label;
        public Image background;
    }

    public RosterRowBackground[] rosterRowBackgrounds;
    [SerializeField] private Sprite yellowCard;
    [SerializeField] private Sprite redCard;
    public const string DisciplineCardName = "DisciplineCard";

    public void SetRosterStatus(TextMeshProUGUI label, Color color)
    {
        if (rosterRowBackgrounds == null) return;
        foreach (var row in rosterRowBackgrounds)
            if (row.label == label && row.background != null)
            {
                if (row.background.TryGetComponent<Outline>(out _))
                    row.background.gameObject.SetActive(label.gameObject.activeSelf);
                else
                    row.background.color = color;
                return;
            }
    }

    public void SetRosterPlayer(TextMeshProUGUI label, string displayName, PlayerToken token)
    {
        label.text = displayName;
        if (token != null)
        {
            string markers = MatchStatsUI.LineupMarkerText(token.wasSubbedOn, token.wasSubbedOff,
                token.isInjured || token.requiresSubstitution);
            if (markers.Length > 0) label.text = displayName + " " + markers;
        }

        if (label.transform.Find(DisciplineCardName)?.GetComponent<Image>() is { } icon)
        {
            icon.sprite = token == null ? null : token.isSentOff ? redCard : token.isBooked ? yellowCard : null;
            icon.enabled = icon.sprite != null;
        }
        SetRosterStatus(label, SubstitutionMenuManager.RosterStatusColor(token));
    }

    public const string AttributeLabelName = "SubstitutionAttributeStrip";
    public const int AttributeCount = 7;

    public void SetRosterAttributes(TextMeshProUGUI label, PlayerToken token,
        MatchManager.RosterPlayer rosterPlayer = null, bool goalkeeper = false)
    {
        Transform attributes = label.transform.Find(AttributeLabelName);
        if (attributes == null) return;

        attributes.gameObject.SetActive(token != null || rosterPlayer != null);
        if (token != null)
        {
            bool keeper = token.IsGoalKeeper;
            SetRatings(attributes, token.pace, token.dribbling, keeper ? token.aerial : token.heading,
                token.highPass, token.resilience, keeper ? token.saving : token.shooting,
                keeper ? token.handling : token.tackling);
        }
        else if (rosterPlayer != null)
        {
            SetRatings(attributes, rosterPlayer.pace, rosterPlayer.dribbling,
                goalkeeper ? rosterPlayer.aerial : rosterPlayer.heading, rosterPlayer.highPass,
                rosterPlayer.resilience, goalkeeper ? rosterPlayer.saving : rosterPlayer.shooting,
                goalkeeper ? rosterPlayer.handling : rosterPlayer.tackling);
        }
    }

    private static void SetRatings(Transform attributes, params int[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            int value = values[i];
            Transform badge = attributes.GetChild(i);
            badge.GetComponentInChildren<TextMeshProUGUI>(true).text = value.ToString();
            badge.GetComponent<Image>().color = value >= 5 ? new Color32(26, 180, 167, 255)
                : value >= 3 ? new Color32(247, 144, 87, 255) : new Color32(225, 98, 85, 255);
        }
    }

    public void PopulatePlayingTokenRoster(bool home, IEnumerable<PlayerToken> roster)
    {
        PopulateTokenRoster(GetPlayingRows(home), roster
            .OrderByDescending(token => token.isPlaying && token.IsGoalKeeper).ToArray());
    }

    public void PopulateTokenRoster(TextMeshProUGUI[] rows, PlayerToken[] roster)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            var label = rows[i];
            if (label == null) continue;
            var token = i < roster.Length ? roster[i] : null;
            label.gameObject.SetActive(token != null);
            SetRosterAttributes(label, token);
            string displayName = token == null ? string.Empty
                : $"{token.jerseyNumber}. {token.playerName}" + (token.IsGoalKeeper ? " (GK)" : "");
            SetRosterPlayer(label, displayName, token);
        }
    }

    public SubstitutionDropdownRowView[] GetRows(bool isHomeTeam)
    {
        SubstitutionDropdownRowView[] configuredRows = isHomeTeam ? homeRows : awayRows;
        if (configuredRows != null && configuredRows.Length > 0)
        {
            return configuredRows;
        }

        Transform container = isHomeTeam ? homeSubstitutionRowsContainer : awaySubstitutionRowsContainer;
        return container != null
            ? container.GetComponentsInChildren<SubstitutionDropdownRowView>(true)
            : new SubstitutionDropdownRowView[0];
    }

    public TextMeshProUGUI[] GetPlayingRows(bool isHomeTeam)
    {
        TextMeshProUGUI[] configuredRows = isHomeTeam ? homePlayingRows : awayPlayingRows;
        if (configuredRows != null && configuredRows.Length > 0)
        {
            return configuredRows;
        }

        Transform container = isHomeTeam ? homePlayingListContent : awayPlayingListContent;
        return container != null
            ? container.GetComponentsInChildren<TextMeshProUGUI>(true)
            : new TextMeshProUGUI[0];
    }

    public TextMeshProUGUI[] GetBenchRows(bool isHomeTeam)
    {
        TextMeshProUGUI[] configuredRows = isHomeTeam ? homeBenchRows : awayBenchRows;
        if (configuredRows != null && configuredRows.Length > 0)
        {
            return configuredRows;
        }

        Transform container = isHomeTeam ? homeBenchListContent : awayBenchListContent;
        return container != null
            ? container.GetComponentsInChildren<TextMeshProUGUI>(true)
            : new TextMeshProUGUI[0];
    }

    public bool HasRequiredReferences()
    {
        SubstitutionDropdownRowView[] resolvedHomeRows = GetRows(true);
        SubstitutionDropdownRowView[] resolvedAwayRows = GetRows(false);
        TextMeshProUGUI[] resolvedHomePlayingRows = GetPlayingRows(true);
        TextMeshProUGUI[] resolvedHomeBenchRows = GetBenchRows(true);
        TextMeshProUGUI[] resolvedAwayPlayingRows = GetPlayingRows(false);
        TextMeshProUGUI[] resolvedAwayBenchRows = GetBenchRows(false);
        return homeTeamTitleText != null
            && awayTeamTitleText != null
            && homeSubsRemainingText != null
            && awaySubsRemainingText != null
            && homePlayingListContent != null
            && homeBenchListContent != null
            && awayPlayingListContent != null
            && awayBenchListContent != null
            && homeSubstitutionRowsContainer != null
            && awaySubstitutionRowsContainer != null
            && backButton != null
            && confirmButton != null
            && HasUsableTextRows(resolvedHomePlayingRows, 11)
            && HasUsableTextRows(resolvedHomeBenchRows, 7)
            && HasUsableTextRows(resolvedAwayPlayingRows, 11)
            && HasUsableTextRows(resolvedAwayBenchRows, 7)
            && HasUsableRows(resolvedHomeRows)
            && HasUsableRows(resolvedAwayRows);
    }

    private static bool HasUsableRows(SubstitutionDropdownRowView[] rows)
    {
        if (rows == null || rows.Length == 0)
        {
            return false;
        }

        foreach (SubstitutionDropdownRowView row in rows)
        {
            if (row == null || row.outgoingDropdown == null || row.incomingDropdown == null)
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasUsableTextRows(TextMeshProUGUI[] rows, int minimumCount)
    {
        if (rows == null || rows.Length < minimumCount)
        {
            return false;
        }

        for (int i = 0; i < minimumCount; i++)
        {
            if (rows[i] == null)
            {
                return false;
            }
        }

        return true;
    }
}
