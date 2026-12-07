using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class KeyboardShortcutsEditorTests
{
    [TestCase(1, true)]
    [TestCase(2, false)]
    [TestCase(3, false)]
    public void MovementReachOverlaysRequireNoviceAssistance(int assistance, bool expected)
    {
        var previousMatch = MatchManager.Instance;
        var root = new GameObject("Keyboard shortcut test");
        root.SetActive(false);
        try
        {
            var match = root.AddComponent<MatchManager>();
            var movement = root.AddComponent<MovementPhaseManager>();
            MatchManager.Instance = match;
            match.difficulty_level = assistance;
            movement.isActivated = true;

            var canShow = typeof(MovementPhaseManager).GetMethod("CanShowHeldReachOverlay",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(canShow.Invoke(movement, null), Is.EqualTo(expected));
        }
        finally
        {
            Object.DestroyImmediate(root);
            MatchManager.Instance = previousMatch;
        }
    }

    [TestCase(1, true, false, false)]
    [TestCase(1, true, true, false)]
    [TestCase(1, false, false, true)]
    [TestCase(1, false, true, true)]
    [TestCase(2, true, false, true)]
    public void ReachChordsDoNotDispatchLongBallKey(int assistance, bool ctrl, bool shift, bool reachesGameplay)
    {
        var previousMatch = MatchManager.Instance;
        var root = new GameObject("Keyboard input routing test");
        root.SetActive(false);
        int dispatched = 0;
        void ObserveKey(KeyPressData key)
        {
            if (key.key == KeyCode.L && !key.isConsumed) dispatched++;
        }

        GameInputManager.OnKeyPress += ObserveKey;
        try
        {
            var match = root.AddComponent<MatchManager>();
            var input = root.AddComponent<GameInputManager>();
            MatchManager.Instance = match;
            match.difficulty_level = assistance;

            input.SimulateKeyDataPress(KeyCode.L, ctrl: ctrl, shift: shift);

            Assert.That(dispatched, Is.EqualTo(reachesGameplay ? 1 : 0));
        }
        finally
        {
            GameInputManager.OnKeyPress -= ObserveKey;
            Object.DestroyImmediate(root);
            MatchManager.Instance = previousMatch;
        }
    }

    [Test]
    public void SharedRulesPrefabContainsKeyboardShortcutsChapter()
    {
        var blocks = RulesViewerEditorTools.LoadDocument();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RulesViewerEditorTools.PrefabPath);
        var entries = prefab.GetComponent<RulesViewer>().entries;
        var chapter = entries.Single(entry => entry.anchor == "keyboard_shortcuts");

        Assert.That(chapter.contentsButton, Is.Not.Null);
        Assert.That(chapter.text.text, Is.EqualTo("Keyboard Shortcuts"));
        Assert.That(entries.Select(entry => entry.text.text), Is.EqualTo(blocks.Select(block => block.text)));
        Assert.That(entries.Any(entry => entry.text.text.Contains("<link=\"keyboard_shortcuts\">")), Is.True);
    }
}
