using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class SubstitutionRosterAttributesEditorTests
{
    private GameObject instance;
    private SubstitutionMenuView view;
    private TextMeshProUGUI row;
    private Transform strip;

    [SetUp]
    public void SetUp()
    {
        instance = new GameObject("Test substitution view", typeof(RectTransform), typeof(Canvas), typeof(SubstitutionMenuView));
        view = instance.GetComponent<SubstitutionMenuView>();
        row = new GameObject("Test player row", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        row.transform.SetParent(instance.transform, false);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/SubstitutionAttributeStrip.prefab");
        strip = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, row.transform)).transform;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(instance);
    }

    [Test]
    public void BadgesAndNumbersAreCenteredAndReadOnly()
    {
        Assert.That(strip.childCount, Is.EqualTo(7));
        var playerCard = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/PlayerCardPrefab.prefab");
        var cardFont = playerCard.GetComponentsInChildren<TMP_Text>(true).Single(label => label.name == "PaceValue").font;
        for (int i = 0; i < strip.childCount; i++)
        {
            var image = strip.GetChild(i).GetComponent<Image>();
            var text = image.GetComponentInChildren<TextMeshProUGUI>();
            var expectedAnchor = new Vector2((i + 0.5f) / strip.childCount, 0.5f);
            Assert.That(image.sprite, Is.Not.Null);
            Assert.That(image.raycastTarget || text.raycastTarget, Is.False);
            Assert.That(image.rectTransform.anchorMin, Is.EqualTo(expectedAnchor));
            Assert.That(image.rectTransform.anchorMax, Is.EqualTo(expectedAnchor));
            Assert.That(image.rectTransform.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(image.rectTransform.sizeDelta.x, Is.EqualTo(image.rectTransform.sizeDelta.y));
            Assert.That(text.alignment, Is.EqualTo(TextAlignmentOptions.MidlineGeoAligned));
            Assert.That(text.font, Is.SameAs(cardFont));
            Assert.That(text.color, Is.EqualTo(Color.white));
            text.text = (i + 1).ToString();
            text.ForceMeshUpdate();
            Assert.That(text.textInfo.characterCount, Is.EqualTo(1));
            var glyph = text.textInfo.characterInfo[0];
            Assert.That(glyph.isVisible, Is.True);
            Vector2 glyphCenter = (glyph.bottomLeft + glyph.topRight) * 0.5f;
            Assert.That(Vector2.Distance(glyphCenter, text.rectTransform.rect.center), Is.LessThan(0.1f));
            Assert.That(text.rectTransform.offsetMin, Is.EqualTo(Vector2.zero));
            Assert.That(text.rectTransform.offsetMax, Is.EqualTo(Vector2.zero));
        }
    }

    [TestCase(false, "3", "5", "6")]
    [TestCase(true, "6", "2", "1")]
    public void SavedRosterRatingsUseTheCorrectPositionAndClearWhenEmpty(
        bool keeper, string third, string sixth, string seventh)
    {
        row.text = "1. Example · IN";
        var player = new MatchManager.RosterPlayer
        {
            pace = 1, dribbling = 2, heading = 3, highPass = 4, resilience = 5,
            shooting = 5, tackling = 6, aerial = 6, saving = 2, handling = 1
        };
        instance.SetActive(false);
        view.SetRosterAttributes(row, null, player, keeper);
        Assert.That(strip.gameObject.activeSelf, Is.True);
        Assert.That(strip.GetComponentsInChildren<TextMeshProUGUI>(true).Select(value => value.text),
            Is.EqualTo(new[] { "1", "2", third, "4", "5", sixth, seventh }));
        Assert.That(row.text, Is.EqualTo("1. Example · IN"));

        view.SetRosterAttributes(row, null);
        Assert.That(strip.gameObject.activeSelf, Is.False);
    }
    [Test]
    public void LiveRatingsAndInjuryIndicationUseTheSameRow()
    {
        var background = new GameObject("Test status background", typeof(RectTransform), typeof(Image))
            .GetComponent<Image>();
        background.transform.SetParent(instance.transform, false);
        view.rosterRowBackgrounds = new[]
        {
            new SubstitutionMenuView.RosterRowBackground { label = row, background = background }
        };
        background.color = new Color32(231, 240, 240, 255);
        background.gameObject.AddComponent<Outline>();
        var striping = background.color;
        var token = new GameObject("Test player", typeof(PlayerToken)).GetComponent<PlayerToken>();
        token.transform.SetParent(instance.transform, false);
        token.jerseyNumber = 6;
        token.playerName = "Example";
        token.pace = 4;
        token.requiresSubstitution = true;

        view.PopulateTokenRoster(new[] { row }, new[] { token });

        Assert.That(row.text, Is.EqualTo("6. Example <sprite=\"LineupStatusIcons\" name=\"Injury\">"));
        Assert.That(background.color, Is.EqualTo(striping));
        Assert.That(background.gameObject.activeSelf, Is.True);
        Assert.That(strip.GetChild(0).GetComponentInChildren<TextMeshProUGUI>().text, Is.EqualTo("4"));

        token.MarkSubbedOff();
        view.PopulateTokenRoster(new[] { row }, new[] { token });
        Assert.That(row.text, Is.EqualTo("6. Example <sprite=\"LineupStatusIcons\" name=\"SubOff\">"));

        view.PopulateTokenRoster(new[] { row }, new PlayerToken[0]);
        Assert.That(background.gameObject.activeSelf, Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void IncomingGoalkeeperStaysAtTheTopOfPlaying(bool home)
    {
        var nextRow = new GameObject("Second player row", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        nextRow.transform.SetParent(instance.transform, false);
        if (home) view.homePlayingRows = new[] { row, nextRow };
        else view.awayPlayingRows = new[] { row, nextRow };

        var outfielder = new GameObject("Outfielder", typeof(PlayerToken)).GetComponent<PlayerToken>();
        outfielder.transform.SetParent(instance.transform, false);
        outfielder.InitializeAttributesFromRoster(new MatchManager.RosterPlayer { name = "Outfielder" }, 2);
        var keeper = new GameObject("Incoming goalkeeper", typeof(PlayerToken)).GetComponent<PlayerToken>();
        keeper.transform.SetParent(instance.transform, false);
        keeper.InitializeAttributesFromRoster(new MatchManager.RosterPlayer { name = "Keeper" }, 12);
        keeper.MarkSubbedOn();

        view.PopulatePlayingTokenRoster(home, new[] { outfielder, keeper });

        Assert.That(row.text, Does.StartWith("12. Keeper (GK)"));
        Assert.That(row.text, Does.Contain("SubOn"));
        Assert.That(nextRow.text, Is.EqualTo("2. Outfielder"));
    }

}
