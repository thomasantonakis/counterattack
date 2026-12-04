using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public static partial class CampaignMatchResumeSceneFixture
{
    public static IEnumerator ShowsUnavailableAndTiredPlayersButSpawnsOnlyEligibleSquad() =>
        Run(verifyPrematch: true, verifyPrematchAvailability: true);

    public static IEnumerator UnavailablePlayersFollowDefaultSlotOrderAtTheEndOfTheBench() =>
        Run(verifyPrematch: true, verifyPrematchAvailability: true, verifyBenchOrder: true);

    private static void AssertFormationAvailability(CampaignHubMenu hub, bool verifyBenchOrder)
    {
        var ui = new SerializedObject(hub);
        var panel = (GameObject)ui.FindProperty("lineupPanel").objectReferenceValue;
        var headers = panel.GetComponentsInChildren<TMP_Text>()
            .Where(text => text.transform.parent.name == "Roster Column Headers").Select(text => text.text);
        Assert.That(headers, Is.SupersetOf(new[] { "PAC", "DRI", "HD/AE", "HP", "RES", "SH/SV", "TK/HN" }));
        var columns = Elements("rosterStatistics").Concat(Elements("rosterStatisticHeadings")).ToArray();
        Assert.That(columns, Has.Length.EqualTo(16));
        Assert.That(columns.All(column => !column.gameObject.activeSelf), Is.True);
        var apply = Field<UnityEngine.UI.Button>(hub, "saveLineup");
        Assert.That(apply.gameObject.activeInHierarchy, Is.True);
        Assert.That(((RectTransform)apply.transform).anchoredPosition, Is.EqualTo(new Vector2(698f, -493f)));
        hub.SelectLineupSlot(5);
        hub.SelectLineupSlot(6);
        Assert.That(apply.interactable, Is.True);
        apply.onClick.Invoke();
        Assert.That(apply.interactable, Is.False);

        hub.ShowPage((int)CampaignHubMenu.Page.Rosters);
        Assert.That(columns.All(column => column.gameObject.activeInHierarchy), Is.True);
        Assert.That(apply.gameObject.activeInHierarchy, Is.False);
        hub.ShowPage((int)CampaignHubMenu.Page.Lineup);

        System.Collections.Generic.IEnumerable<TMP_Text> Elements(string property)
        {
            var elements = ui.FindProperty(property);
            return Enumerable.Range(0, elements.arraySize)
                .Select(index => (TMP_Text)elements.GetArrayElementAtIndex(index).objectReferenceValue);
        }

        var rows = ui.FindProperty("lineupSlots");
        foreach (int jersey in new[] { 3, 18 })
        {
            int index = verifyBenchOrder && jersey == 18 ? 1 : jersey - 1;
            var slot = (CampaignFormationSlot)rows.GetArrayElementAtIndex(index).objectReferenceValue;
            var name = slot.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>();
            Assert.That(name.canvasRenderer.GetAlpha(), Is.EqualTo(.45f).Within(.01f));
        }

        var tired = (CampaignFormationSlot)rows.GetArrayElementAtIndex(3).objectReferenceValue;
        Assert.That(tired.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>().text,
            Does.EndWith(" · Tired"));
    }

    private static void AssertPrematchAvailability(CampaignHubMenu hub, bool humanHome, bool verifyBenchOrder)
    {
        var panel = Field<CampaignPrematchPanel>(hub, "prematch");
        var ui = new SerializedObject(panel);
        var canDrag = typeof(CampaignFormationSlot).GetProperty("CanDrag", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (string side in new[] { "home", "away" })
        {
            var title = (TMP_Text)ui.FindProperty(side + "Title").objectReferenceValue;
            var header = title.transform.parent.Find("Starting XI");
            Assert.That(header.GetComponentsInChildren<TMP_Text>().Skip(1).Select(label => label.text),
                Is.EqualTo(new[] { "PAC", "DRI", "HD/AE", "HP", "RES", "SH/SV", "TK/HN" }));
        }

        var rows = ui.FindProperty(humanHome ? "homeSlots" : "awaySlots");
        var slots = Enumerable.Range(0, rows.arraySize)
            .Select(index => (CampaignFormationSlot)rows.GetArrayElementAtIndex(index).objectReferenceValue).ToArray();
        Assert.That(slots.Skip(11).Take(5).All(slot => (bool)canDrag.GetValue(slot)), Is.True);
        Assert.That(slots.Skip(16).Select(slot => Label(slot, "Jersey#").text),
            Is.EqualTo(verifyBenchOrder ? new[] { "18", "3" } : new[] { "3", "18" }));
        foreach (int jersey in new[] { 3, 18 })
        {
            var slot = slots.Single(row => Label(row, "Jersey#").text == jersey.ToString());
            var name = Label(slot, "PlayerNameInSlot");
            Assert.That(name.text, Is.Not.Empty.And.Not.EqualTo("Unavailable"));
            Assert.That(name.canvasRenderer.GetAlpha(), Is.EqualTo(.45f).Within(.01f));
            Assert.That((bool)canDrag.GetValue(slot), Is.False);
        }

        var tired = slots.Single(row => Label(row, "Jersey#").text == "4");
        Assert.That(Label(tired, "PlayerNameInSlot").text, Does.EndWith(" · Tired"));
        Assert.That(Label(tired, "PlayerNameInSlot").canvasRenderer.GetAlpha(), Is.EqualTo(1f).Within(.01f));
        Assert.That((bool)canDrag.GetValue(tired), Is.True);

        static TMP_Text Label(CampaignFormationSlot slot, string name) =>
            slot.transform.Find("ContentWrapper/" + name).GetComponent<TMP_Text>();
    }
}
