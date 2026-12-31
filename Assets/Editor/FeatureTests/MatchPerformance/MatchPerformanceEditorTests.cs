using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

/// <summary>The cheaper ways of doing repeated work give exactly what the old ways gave.</summary>
public sealed class MatchPerformanceEditorTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<GameObject> made = new();

    [TearDown]
    public void Clear()
    {
        foreach (var item in made) if (item != null) Object.DestroyImmediate(item);
        made.Clear();
        HexCell.SetGlobalOccupancyHighlightsVisible(false);
    }

    private T Make<T>() where T : Component
    {
        var item = new GameObject(typeof(T).Name);
        made.Add(item);
        if (typeof(T) == typeof(HexCell)) item.AddComponent<MeshRenderer>();
        return item.AddComponent<T>();
    }

    [Test]
    public void HexesDoNotPollTheirHighlightSwitch()
        => Assert.That(typeof(HexCell).GetMethod("Update", Hidden | BindingFlags.Public), Is.Null, "about 1,900 calls per frame");

    [TestCase(true)]
    [TestCase(false)]
    public void TheHighlightSwitchOfOneHexReachesAllOfThem(bool fromInspector)
    {
        var cells = new[] { Make<HexCell>(), Make<HexCell>(), Make<HexCell>() };
        HexCell.SetGlobalOccupancyHighlightsVisible(false);
        foreach (bool shown in new[] { true, false, true })
        {
            if (fromInspector)
            {
                // The Inspector writes the field and then calls OnValidate.
                cells[1].showOccupancyHighlights = shown;
                typeof(HexCell).GetMethod("OnValidate", Hidden).Invoke(cells[1], null);
            }
            else cells[1].SetOccupancyHighlightsVisible(shown);
            Assert.That(cells.Select(cell => cell.showOccupancyHighlights), Is.All.EqualTo(shown));
        }
    }

    [Test]
    public void EditModeAlwaysSearchesForPlayers()
    {
        int before = PlayerToken.InLoadedScenes().Count;
        var first = Make<PlayerToken>();
        Assert.That(PlayerToken.InLoadedScenes().Count, Is.EqualTo(before + 1));
        first.gameObject.SetActive(false);
        Assert.That(PlayerToken.InLoadedScenes(), Contains.Item(first), "the bench counts too");
        Object.DestroyImmediate(first.gameObject);
        Assert.That(PlayerToken.InLoadedScenes().Count, Is.EqualTo(before));
    }

    [Test]
    public void EventNumbersGoOnFromAnyHistory()
    {
        var match = Make<MatchManager>();
        int Next()
        {
            match.EnsureGameplayEventLogInitialized();
            return (int)typeof(MatchManager).GetField("nextGameplayEventSequence", Hidden).GetValue(match);
        }
        List<GameplayEvent> Numbers(params int[] numbers) => numbers.Select(number => new GameplayEvent { sequenceNumber = number }).ToList();

        match.gameData = new MatchManager.GameData { events = null };
        Assert.That(Next(), Is.EqualTo(1), "a new match");
        match.gameData.events.AddRange(Numbers(1, 2));
        Assert.That(Next(), Is.EqualTo(3));
        match.gameData.events.Add(null);
        match.gameData.events.AddRange(Numbers(40, 7));
        Assert.That(Next(), Is.EqualTo(41), "the highest counts, not the last");
        match.gameData.events = Numbers(3, 90, 5);
        Assert.That(Next(), Is.EqualTo(91), "a loaded history");
        match.gameData = new MatchManager.GameData { events = Numbers(100, 101, 102) };
        Assert.That(Next(), Is.EqualTo(103), "another match of the same length");
        match.gameData.events.RemoveRange(1, 2);
        Assert.That(Next(), Is.EqualTo(103), "a number is never used twice");
        match.gameData.events.AddRange(Numbers(200));
        Assert.That(Next(), Is.EqualTo(201));
    }

    [Test]
    public void TraceTextIsWhatTheWholeDocumentGives()
    {
        var text = new RoomAIDecisionTraceText();
        var document = new RoomAIDecisionTraceDocument { schemaVersion = 5, sourceGameplaySave = "a \"save\".json", createdUtc = "c", updatedUtc = "0" };
        string Written()
        {
            var file = new System.IO.StringWriter();
            text.Write(file, document);
            return file.ToString();
        }
        void Same(string when) => Assert.That(Written(), Is.EqualTo(JsonConvert.SerializeObject(document, Formatting.Indented)), when);
        Same("empty");
        for (int i = 1; i <= 6; i++)
        {
            document.decisions.Add(new RoomAIDecisionTraceEntry
            {
                mode = i % 2 == 0 ? "HumanInput" : "HumanShadow", decisionNumber = i, selectedAction = "two\nlines, \"quotes\" and Ö",
                ball = new RoomHexCoordinates { x = i, z = -i },
                alternatives = i % 3 == 0 ? new List<RoomAIDecisionTraceCandidate> { new() { rank = 1, reasons = new List<string> { "a", "b" } }, new() } : null
            });
            document.updatedUtc = i.ToString();
            Same($"entry {i}");
        }
        document.decisions[2].humanComment = "a note";
        text.Changed(document.decisions[2]);
        Same("a note on an earlier entry");
        document.decisions.Add(null);
        Same("an empty entry");

        document = JsonConvert.DeserializeObject<RoomAIDecisionTraceDocument>(Written());
        document.decisions.Add(new RoomAIDecisionTraceEntry { decisionNumber = 7 });
        Same("reopened from disk");
        document = new RoomAIDecisionTraceDocument { decisions = null };
        Same("no list");
    }
}
