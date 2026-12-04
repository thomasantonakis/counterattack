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

    private static void AssertFormationAvailability(CampaignHubMenu hub)
    {
        var ui = new SerializedObject(hub);
        var panel = (GameObject)ui.FindProperty("lineupPanel").objectReferenceValue;
        var headers = panel.GetComponentsInChildren<TMP_Text>()
            .Where(text => text.transform.parent.name == "Roster Column Headers").Select(text => text.text);
        Assert.That(headers, Is.SupersetOf(new[] { "PAC", "DRI", "HD/AE", "HP", "RES", "SH/SV", "TK/HN" }));
        var rows = ui.FindProperty("lineupSlots");
        foreach (int jersey in new[] { 3, 18 })
        {
            var slot = (CampaignFormationSlot)rows.GetArrayElementAtIndex(jersey - 1).objectReferenceValue;
            var name = slot.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>();
            Assert.That(name.canvasRenderer.GetAlpha(), Is.EqualTo(.45f).Within(.01f));
        }

        var tired = (CampaignFormationSlot)rows.GetArrayElementAtIndex(3).objectReferenceValue;
        Assert.That(tired.transform.Find("ContentWrapper/PlayerNameInSlot").GetComponent<TMP_Text>().text,
            Does.EndWith(" · Tired"));
    }

    private static void AssertPrematchAvailability(CampaignHubMenu hub, bool humanHome)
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
            .Select(index => (CampaignFormationSlot)rows.GetArrayElementAtIndex(index).objectReferenceValue);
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
