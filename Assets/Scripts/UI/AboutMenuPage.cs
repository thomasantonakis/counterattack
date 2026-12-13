using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class AboutMenuPage : MonoBehaviour
{
    [SerializeField] private ScrollRect article;
    [SerializeField] private Button backButton;

    private MainMenuManager menu;
    private GameObject lastSelection;

    public void Show(MainMenuManager owner)
    {
        menu = owner;
        lastSelection = null;
        gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();
        article.StopMovement();
        article.verticalNormalizedPosition = 1f;
        EventSystem.current?.SetSelectedGameObject(backButton.gameObject);
    }

    private void LateUpdate()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            BackToMainMenu();
            return;
        }

        var selection = EventSystem.current?.currentSelectedGameObject;
        if (selection == lastSelection) return;
        lastSelection = selection;
        if (selection == null || !selection.transform.IsChildOf(article.content)) return;

        var viewport = article.viewport.rect;
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(article.viewport, selection.transform);
        float scrollRange = article.content.rect.height - viewport.height;
        if (scrollRange <= 0f) return;

        float offset = bounds.max.y > viewport.yMax ? bounds.max.y - viewport.yMax
            : Mathf.Min(0f, bounds.min.y - viewport.yMin);
        if (offset == 0f) return;
        article.StopMovement();
        article.verticalNormalizedPosition = Mathf.Clamp01(article.verticalNormalizedPosition + offset / scrollRange);
    }

    public void BackToMainMenu() => menu.CloseAbout();

    public void OpenCredits() => menu.OpenCredits();

    public void BuyBoardGame() => OpenWebsite("https://counterattackgame.com/product/counter-attack-board-game/");
    public void VisitOfficialSite() => OpenWebsite("https://counterattackgame.com/");

    public void ReadOrigins() => OpenWebsite("https://counterattackgame.com/about-us/");
    public void ReadRulebookUpdate() => OpenWebsite("https://counterattackgame.com/2020/05/01/updated-rule-book-now-available/");
    public void SeeHowToPlay() => OpenWebsite("https://counterattackgame.com/how-to-play-the-game/");

    private static void OpenWebsite(string address)
    {
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        Application.OpenURL(address);
    }
}
