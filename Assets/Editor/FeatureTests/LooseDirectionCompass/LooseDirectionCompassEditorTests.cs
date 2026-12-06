using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[Category("LooseDirectionCompass")]
public sealed class LooseDirectionCompassEditorTests
{
    private const string PanelFixture = "Assets/Tests/Fixtures/RoomResolutionPanels.prefab";

    [TestCase(1, 0f, -1f)]
    [TestCase(2, -.8660254f, -.5f)]
    [TestCase(3, -.8660254f, .5f)]
    [TestCase(4, 0f, 1f)]
    [TestCase(5, .8660254f, .5f)]
    [TestCase(6, .8660254f, -.5f)]
    public void ResolvedCompassPointsAlongThePitchAndStops(int roll, float x, float y)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/LooseDirectionCompass.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var compass = instance.GetComponent<LooseDirectionCompass>();
            var arrow = (RectTransform)instance.transform.GetChild(0);
            compass.Begin();
            Assert.That(compass.isActiveAndEnabled, Is.True);

            compass.Resolve(roll);
            Assert.That(compass.gameObject.activeSelf, Is.True);
            Assert.That(compass.enabled, Is.False);
            Assert.That(Vector3.Distance(arrow.localRotation * Vector3.up, new Vector3(x, y)), Is.LessThan(.001f));
            Assert.That(arrow.localPosition.sqrMagnitude, Is.LessThan(.001f));
            Assert.That(arrow.rect.height, Is.GreaterThan(((RectTransform)instance.transform).rect.height / 2f));

            compass.Hide();
            Assert.That(compass.gameObject.activeSelf, Is.False);
        }
        finally { Object.DestroyImmediate(instance); }
    }

    [Test]
    public void AuthoredPanelsPlaceCompassBesideOnlyTheDirectionDie()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PanelFixture);
        var duel = prefab.GetComponentInChildren<DuelResolutionPanelController>(true);
        var header = prefab.GetComponentInChildren<HeaderChallengePanelController>(true);
        foreach (var direction in new[] { duel.looseDirection, duel.continuationDirection, header.direction })
        {
            Assert.That(direction.compass, Is.Not.Null);
            var compass = (RectTransform)direction.compass.transform;
            Assert.That(compass.parent, Is.SameAs(direction.die.transform));
            Assert.That(compass.anchorMin, Is.EqualTo(new Vector2(1f, .5f)));
            Assert.That(compass.anchorMax, Is.EqualTo(compass.anchorMin));
            Assert.That(compass.anchoredPosition.x - compass.rect.width / 2f, Is.EqualTo(12f));
            Assert.That(compass.anchoredPosition.y, Is.Zero);
            Assert.That(compass.GetComponent<Image>().sprite, Is.Not.Null);
            Assert.That(compass.GetChild(0).GetComponent<Image>().sprite, Is.Not.Null);
        }
        foreach (var distance in new[] { duel.looseDistance, duel.continuationDistance, header.distance })
            Assert.That(distance.compass, Is.Null);
    }
}
