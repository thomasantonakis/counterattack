using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed partial class GoalkeeperBoxEntryFixture
{
    public IEnumerator RunPostMatchHover(bool lineup)
    {
        Board(1);
        var camera = Child("Owned inspection camera").AddComponent<Camera>(); camera.tag = "MainCamera";
        camera.gameObject.SetActive(true);
        camera.transform.position = new Vector3(0, 25, -15);
        camera.transform.LookAt(attacker.transform);
        var canvasObject = new GameObject("Owned hover label", typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(root.transform);
        var textObject = new GameObject("Owned hover text", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        textObject.transform.SetParent(canvasObject.transform);
        Set(input, "hoverNameCanvas", canvasObject.GetComponent<Canvas>());
        Set(input, "hoverNameRect", textObject.GetComponent<RectTransform>());
        Set(input, "hoverNameLabel", textObject.GetComponent<TMPro.TextMeshProUGUI>());
        GameObject panel = null;
        try
        {
            Assert.That(EndGamePanelManager.IsVisible, Is.False);
            if (lineup) input.SetLineupHoverToken(attacker);
            else Invoke(input, "ApplyHoverTarget", attacker, attacker.currentHex, true);
            Invoke(input, "UpdateHoverNameLabel");
            Assert.That(canvasObject.activeSelf, Is.True, "Names still appear during ordinary match inspection.");
            panel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PostMatchReportEditorTools.PrefabPath), root.transform);
            panel.SetActive(true);
            Assert.That(EndGamePanelManager.IsVisible, Is.True);
            Invoke(input, "UpdateHoverNameLabel");
            Assert.That(canvasObject.activeSelf, Is.False, "An already-visible label disappears as Full Time opens.");
            input.SetLineupHoverToken(attacker);
            Invoke(input, "ApplyHoverTarget", attacker, attacker.currentHex, true);
            Invoke(input, "ProcessInputs");
            Invoke(input, "UpdateHoverNameLabel");
            Assert.That(canvasObject.activeSelf, Is.False);
            Assert.That(input.InspectionHoverToken, Is.Null);
            Assert.That(input.hoveredToken, Is.Null);
            panel.SetActive(false);
            Assert.That(EndGamePanelManager.IsVisible, Is.False);
            if (lineup) input.SetLineupHoverToken(attacker);
            else Invoke(input, "ApplyHoverTarget", attacker, attacker.currentHex, true);
            Invoke(input, "UpdateHoverNameLabel");
            Assert.That(canvasObject.activeSelf, Is.True, "Closing the report restores ordinary inspection.");
            yield return null;
        }
        finally { if (panel != null) Object.DestroyImmediate(panel); }
    }

    public IEnumerator RunPreviewBars()
    {
        Board(1);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PostMatchReportEditorTools.PrefabPath);
        var panel = Object.Instantiate(prefab, root.transform);
        try
        {
            panel.SetActive(true);
            var controller = panel.GetComponent<PostMatchReportController>();
            var row = System.Array.Find(panel.GetComponent<AuroraReport>().comparisons,
                r => r.metric == AuroraReport.Metric.AerialPasses);
            IEnumerator CheckFill()
            {
                Assert.That(row.left.localScale.x, Is.Zero);
                Assert.That(row.right.localScale.x, Is.Zero);
                float deadline = Time.realtimeSinceStartup + 4;
                while (row.left.localScale.x < .5f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(row.left.localScale.x, Is.EqualTo(.5f).Within(.0001f));
                Assert.That(row.right.localScale.x, Is.EqualTo(3f / 7f).Within(.0001f));
            }

            yield return CheckFill();
            controller.ShowPlayers();
            Assert.That(row.left.gameObject.activeInHierarchy, Is.False);
            controller.ShowStats();
            yield return CheckFill();
            var target = row.left.GetComponentInParent<UnityEngine.UI.Selectable>();
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            UnityEngine.EventSystems.ExecuteEvents.Execute(target.gameObject, pointer,
                UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
            yield return CheckFill();
        }
        finally { Object.DestroyImmediate(panel); }
    }
}
