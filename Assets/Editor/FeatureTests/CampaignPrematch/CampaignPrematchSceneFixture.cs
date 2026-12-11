using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static partial class CampaignMatchResumeSceneFixture
{
    private static int EditHumanLineup(CampaignHubMenu hub, bool humanHome, CampaignFixture fixture)
    {
        var panel = Field<CampaignPrematchPanel>(hub, "prematch");
        var home = Slots("homeSlots");
        var away = Slots("awaySlots");
        var human = humanHome ? home : away;
        var cpu = humanHome ? away : home;
        var progress = (CampaignMatchDayProgress)typeof(CampaignHubMenu)
            .GetField("progress", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hub);
        var cpuTeam = (humanHome ? fixture.AwayTeam : fixture.HomeTeam).Value;
        Assert.That(cpu.Take(11).Select(Jersey), Is.EqualTo(progress.PlanSimulatedLineup(fixture, cpuTeam).Jerseys));
        var unavailable = human.Single(slot => Jersey(slot) == 3);
        var unavailableName = unavailable.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>();
        Assert.That(unavailableName.canvasRenderer.GetAlpha(), Is.LessThan(1f));
        AssertFits(Field<TMP_Text>(panel, "homeTitle"));
        AssertFits(Field<TMP_Text>(panel, "awayTitle"));

        var source = human[1].GetComponent<PlayerSlotDragHandler>();
        var bench = human.Skip(12).First(slot => Jersey(slot) > 0);
        int starter = Jersey(human[1]);
        int replacement = Jersey(bench);
        var pointer = new PointerEventData(EventSystem.current)
        {
            pointerDrag = source.gameObject, dragging = true, button = PointerEventData.InputButton.Left
        };
        source.OnBeginDrag(pointer);
        try
        {
            cpu[1].GetComponent<PlayerSlotDropHandler>().OnDrop(pointer);
            human[0].GetComponent<PlayerSlotDropHandler>().OnDrop(pointer);
            Assert.That(Jersey(human[1]), Is.EqualTo(starter));
            pointer.pointerCurrentRaycast = new RaycastResult { gameObject = bench.gameObject };
            source.OnDrag(pointer);
            bench.GetComponent<PlayerSlotDropHandler>().OnDrop(pointer);
            Assert.That(Jersey(human[1]), Is.EqualTo(replacement));
            Assert.That(Jersey(bench), Is.EqualTo(starter));
        }
        finally { source.OnEndDrag(pointer); }
        return replacement;

        CampaignFormationSlot[] Slots(string field)
        {
            var values = new SerializedObject(panel).FindProperty(field);
            return Enumerable.Range(0, values.arraySize)
                .Select(index => (CampaignFormationSlot)values.GetArrayElementAtIndex(index).objectReferenceValue).ToArray();
        }

        static int Jersey(CampaignFormationSlot slot) =>
            int.TryParse(slot.transform.Find("ContentWrapper/Jersey#").GetComponent<TMP_Text>().text, out int jersey) ? jersey : 0;
    }

    internal static IEnumerator CompletePrematch(CampaignHubMenu hub, bool humanHome, bool capture)
    {
        var panel = Field<CampaignPrematchPanel>(hub, "prematch");
        Assert.That(panel.gameObject.activeInHierarchy, Is.True);
        Assert.That(Field<Button>(panel, "playMatch").interactable, Is.True);
        Field<Button>(panel, "playMatch").onClick.Invoke();
        var coin = Field<CoinTossPanelController>(hub, "prematchCoinToss");
        Assert.That(coin.IsOpen, Is.True);
        Assert.That(coin.transform.GetSiblingIndex(), Is.GreaterThan(panel.transform.GetSiblingIndex()));
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(CampaignSession.HubSceneName));
        Assert.That(CampaignRoomMatch.IsActive, Is.False);

        coin.dicePanel.Roll(new RollInputOverride { hasOverride = true, roll = humanHome ? 6 : 1 });
        coin.dicePanel.Roll(new RollInputOverride { hasOverride = true, roll = humanHome ? 1 : 6 });
        coin.dicePanel.AdvanceResult(float.PositiveInfinity);
        coin.AdvanceChoices();
        Assert.That(coin.kickoffButton.interactable, Is.True);
        if (capture) yield return Capture("campaign-coin-toss");
        coin.kickoffButton.onClick.Invoke();
        coin.AdvanceChoices();
        yield return WaitFor(() => CampaignRoomMatch.IsActive, "Room launch must follow the resolved toss.");
    }

    private static void AssertLockedPauseSettings()
    {
        var pause = Object.FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include);
        var settings = MatchManager.Instance.gameData.gameSettings;
        var expected = Conditions();
        pause.PauseGame();
        pause.editSettings.onClick.Invoke();
        Assert.That(pause.editSettingsPanel.activeSelf, Is.True);
        Assert.That(pause.editPlayerAssistanceDropdown.interactable, Is.True);
        foreach (var dropdown in new[] { pause.editWeatherDropdown, pause.editFixtureLightingDropdown,
                     pause.editBallColorDropdown, pause.editHomeKitDropdown, pause.editAwayKitDropdown,
                     pause.editHomeGKKitDropdown, pause.editAwayGKKitDropdown })
        {
            Assert.That(dropdown.interactable, Is.False, dropdown.name);
            if (dropdown.options.Count > 1) dropdown.value = (dropdown.value + 1) % dropdown.options.Count;
        }
        Assert.That(Conditions(), Is.EqualTo(expected));
        pause.CloseEditSettingsPanel();

        string[] Conditions() => new[] { settings.weatherConditions, settings.fixtureLighting, settings.ballColor,
            settings.homeKit, settings.awayKit, settings.homeGKKit, settings.awayGKKit,
            settings.homeRoomPersona, settings.awayRoomPersona };
    }
}
