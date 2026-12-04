using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public static partial class CampaignMatchResumeSceneFixture
{
    public static IEnumerator TieBreakerCannotBeChangedFromPauseBeforeOrAfterResume() =>
        Run(verifyPrematch: false, verifyFixtureTieBreaker: true);

    private static void AssertFixtureTieBreakerLocked()
    {
        var match = MatchManager.Instance;
        string original = match.gameData.gameSettings.tiebreaker;
        var pause = Object.FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include);
        pause.PauseGame();
        pause.editSettings.onClick.Invoke();
        var tieBreaker = pause.editTiebreakerDropdown;
        Assert.That(tieBreaker.interactable, Is.False);
        Assert.That(match.CanChangeTiebreaker(), Is.False);
        Assert.That(tieBreaker.options[tieBreaker.value].text, Is.EqualTo(original));
        Assert.That(pause.editPlayerAssistanceDropdown.interactable, Is.True);
        tieBreaker.SetValueWithoutNotify((tieBreaker.value + 1) % tieBreaker.options.Count);
        typeof(PauseMenuManager).GetMethod("ApplyEditSettingsFromControls", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(pause, null);
        Assert.That(match.gameData.gameSettings.tiebreaker, Is.EqualTo(original));
        pause.CloseEditSettingsPanel();
    }
}
