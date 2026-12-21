using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public sealed class TutorialIntro : MonoBehaviour
{
    public class Lesson
    {
        public string title;
        public string explanation;
        public RectTransform target;
        public RawImage photo;
    }

    public GameObject panel;
    public GameObject menu;
    public Button tutorial;
    public Button next;
    public Button back;
    public Button exit;
    public GameObject backdrop;
    public RectTransform content;
    public TMP_Text leniency;
    public Button startDraft;
    public TMP_Text heading;
    public TMP_Text body;
    public PlayerCard fruin;
    public GoalkeeperCard mikhailov;
    public RefereePreviewCard bakker;
    public RectTransform highlight;
    [Header("Pitch illustrations")]
    public RawImage pitch;
    public RawImage zonesOfInfluence;
    public RawImage finalThirds;
    private Lesson[] lessons;
    private Coroutine slide;
    private int index;

    private void Awake()
    {
        lessons = TutorialIntroLessons.Create(this);
        tutorial.onClick.AddListener(Open);
        back.onClick.AddListener(Previous);
        next.onClick.AddListener(Advance);
        exit.onClick.AddListener(Close);
        startDraft.onClick.AddListener(RequestDraft);
    }

    public void Open()
    {
        index = 0;
        tutorial.gameObject.SetActive(false);
        backdrop.SetActive(true);
        panel.SetActive(true);
        fruin.UpdatePlayerCard(new Player(ReadCard("outfield_players", "Fruin")));
        mikhailov.UpdatePlayerCard(new Goalkeeper(ReadCard("goalkeepers", "Mikhailov")));
        bakker.Display("Bakker", "Netherlands", 4);
        ShowLesson(false);
    }

    private static System.Collections.Generic.Dictionary<string, string> ReadCard(string resource, string name)
    {
        var lines = Resources.Load<TextAsset>(resource).text.Split('\n');
        var columns = lines[0].Trim().Split(',');
        var row = lines.First(line => line.StartsWith(name + ",", StringComparison.Ordinal));
        var values = row.Trim().Split(',');
        return columns.Select((column, i) => (key: column.Replace(" ", ""), value: values[i]))
            .ToDictionary(pair => pair.key, pair => pair.value);
    }

    public void Advance()
    {
        if (!panel.activeSelf || index >= lessons.Length - 1) return;
        index++;
        ShowLesson();
    }

    private void Previous()
    {
        if (!panel.activeSelf || index == 0) return;
        index--;
        ShowLesson();
    }

    private void LateUpdate()
    {
        if (!panel.activeSelf)
        {
            if (tutorial.gameObject.activeSelf != menu.activeInHierarchy)
                tutorial.gameObject.SetActive(menu.activeInHierarchy);
            return;
        }
        FitContent();
    }

    private void FitContent()
    {
        var size = ((RectTransform)panel.transform).rect.size;
        content.localScale = Vector3.one * Mathf.Min(1f, size.x / 2540f, size.y / 1470f);
    }

    private void ShowLesson(bool animate = true)
    {
        var lesson = lessons[index];
        heading.text = lesson.title;
        body.text = lesson.explanation;
        var target = lesson.target;
        if (pitch) pitch.gameObject.SetActive(false);
        if (zonesOfInfluence) zonesOfInfluence.gameObject.SetActive(false);
        if (finalThirds) finalThirds.gameObject.SetActive(false);
        if (lesson.photo && lesson.photo.texture)
        {
            var photo = lesson.photo;
            var bounds = ((RectTransform)photo.transform.parent).rect.size;
            var pixels = new Vector2(photo.texture.width, photo.texture.height);
            photo.rectTransform.sizeDelta = pixels * Mathf.Min(bounds.x / pixels.x, bounds.y / pixels.y);
            photo.gameObject.SetActive(true);
        }
        fruin.gameObject.SetActive(target && target.IsChildOf(fruin.transform));
        mikhailov.gameObject.SetActive(target && target.IsChildOf(mikhailov.transform));
        bakker.gameObject.SetActive(target && target.IsChildOf(bakker.transform));
        FitContent();
        MoveHighlight(target, animate);
        back.interactable = index > 0;
        bool last = index == lessons.Length - 1;
        next.gameObject.SetActive(!last);
        startDraft.gameObject.SetActive(last);
        (last ? startDraft : next).Select();
    }

    private void MoveHighlight(RectTransform target, bool animate)
    {
        if (slide != null) StopCoroutine(slide);
        slide = null;
        bool visible = highlight.gameObject.activeSelf;
        highlight.gameObject.SetActive(target != null);
        if (!target) return;

        Canvas.ForceUpdateCanvases();
        // Both player prefabs nest the rating inside a value panel in the attribute row.
        var row = target == leniency.rectTransform ? target : (RectTransform)target.parent.parent;
        var center = highlight.parent.InverseTransformPoint(row.TransformPoint(row.rect.center));
        var size = row.rect.size * (row.lossyScale.x / highlight.parent.lossyScale.x) + new Vector2(32, 8);
        if (target == leniency.rectTransform)
        {
            // The referee label is printed on the card artwork, left of the rating.
            center.x = 0;
            size.x = ((RectTransform)highlight.parent).rect.width * .8f;
        }
        if (animate && visible && Application.isPlaying)
            slide = StartCoroutine(SlideTo(center, size));
        else
        {
            highlight.anchoredPosition = center;
            highlight.sizeDelta = size;
        }
    }

    private System.Collections.IEnumerator SlideTo(Vector2 position, Vector2 size)
    {
        var start = highlight.anchoredPosition;
        var startSize = highlight.sizeDelta;
        const float duration = .22f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float progress = Mathf.SmoothStep(0, 1, elapsed / duration);
            highlight.anchoredPosition = Vector2.Lerp(start, position, progress);
            highlight.sizeDelta = Vector2.Lerp(startSize, size, progress);
            yield return null;
        }
        highlight.anchoredPosition = position;
        highlight.sizeDelta = size;
        slide = null;
    }

    public void Close()
    {
        panel.SetActive(false);
        MoveHighlight(null, false);
        backdrop.SetActive(false);
        tutorial.gameObject.SetActive(true);
        tutorial.Select();
    }

    public void RequestDraft()
    {
        if (!panel.activeSelf || index != lessons.Length - 1) return;
        Close();
        ApplicationManager.EnsureInstanceExists();
        SceneManager.sceneLoaded += AttachTutorial;
        SceneManager.LoadScene("Draft");
    }

    private static void AttachTutorial(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        SceneManager.sceneLoaded -= AttachTutorial;
        if (scene.name != "Draft") return;
        var manager = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<DraftManager>(true)).Single();
        manager.currentSettings = new TutorialDraftSettings();
    }
}
