using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TutorialIntro : MonoBehaviour
{
    [Serializable]
    public class Lesson
    {
        public string title;
        [TextArea] public string explanation;
        public RectTransform target;
    }

    public GameObject panel;
    public GameObject menu;
    public Button tutorial;
    public Button next;
    public Button exit;
    public Button startDraft;
    public TMP_Text heading;
    public TMP_Text body;
    public PlayerCard fruin;
    public GoalkeeperCard mikhailov;
    public RefereePreviewCard bakker;
    public RectTransform highlight;
    public Lesson[] lessons;
    public event Action DraftRequested;
    private int index;

    private void Awake()
    {
        tutorial.onClick.AddListener(Open);
        next.onClick.AddListener(Advance);
        exit.onClick.AddListener(Close);
        startDraft.onClick.AddListener(RequestDraft);
    }

    private void LateUpdate()
    {
        if (tutorial.gameObject.activeSelf != menu.activeInHierarchy)
            tutorial.gameObject.SetActive(menu.activeInHierarchy);
    }

    public void Open()
    {
        index = 0;
        menu.SetActive(false);
        panel.SetActive(true);
        fruin.UpdatePlayerCard(new Player(ReadCard("outfield_players", "Fruin")));
        mikhailov.UpdatePlayerCard(new Goalkeeper(ReadCard("goalkeepers", "Mikhailov")));
        bakker.Display("Bakker", "Netherlands", 4);
        ShowLesson();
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

    private void ShowLesson()
    {
        var lesson = lessons[index];
        heading.text = lesson.title;
        body.text = lesson.explanation;
        var target = lesson.target;
        fruin.gameObject.SetActive(target && target.IsChildOf(fruin.transform));
        mikhailov.gameObject.SetActive(target && target.IsChildOf(mikhailov.transform));
        bakker.gameObject.SetActive(target && target.IsChildOf(bakker.transform));
        highlight.gameObject.SetActive(target != null);
        if (target)
        {
            highlight.SetParent(target, false);
            highlight.anchorMin = Vector2.zero;
            highlight.anchorMax = Vector2.one;
            highlight.sizeDelta = new Vector2(16, 8);
            highlight.anchoredPosition = Vector2.zero;
        }
        bool last = index == lessons.Length - 1;
        next.gameObject.SetActive(!last);
        startDraft.gameObject.SetActive(last);
        (last ? startDraft : next).Select();
    }

    public void Close()
    {
        panel.SetActive(false);
        menu.SetActive(true);
        tutorial.gameObject.SetActive(true);
        tutorial.Select();
    }

    public void RequestDraft()
    {
        if (!panel.activeSelf || index != lessons.Length - 1) return;
        if (DraftRequested == null)
        {
            body.text = "The scripted draft is coming in the next tutorial chapter. Choose Exit to return to the menu.";
            return;
        }
        Close();
        DraftRequested.Invoke();
    }
}
