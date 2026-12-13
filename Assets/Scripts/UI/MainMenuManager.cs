using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    private const string CreateLoadRoomSceneName = "CreateLoadRoom";
    [SerializeField] private MenuConfirmation quitConfirmation;
    [SerializeField] private GameObject mainMenuHeader;
    [SerializeField] private GameObject mainMenuOptions;
    [SerializeField] private GameObject campaignHeader;
    [SerializeField] private GameObject campaignOptions;
    [SerializeField] private Button campaignButton;
    [SerializeField] private Button campaignBackButton;

    [SerializeField] private AboutMenuPage aboutPage;
    [SerializeField] private GameObject[] aboutForeground;

    private static bool returnToCampaign;
    private GameObject aboutMenuSelection;
    private readonly List<GameObject> hiddenAboutForeground = new();

    private void Start()
    {
        OfflineContentAccess.Subscribe(RefreshWorldCupAccess);
        if (!returnToCampaign) return;
        returnToCampaign = false;
        ShowCampaignMenu(true);
    }

    private void OnDestroy() => OfflineContentAccess.Unsubscribe(RefreshWorldCupAccess);

    private void RefreshWorldCupAccess()
    {
        if (campaignOptions == null || !campaignOptions.activeSelf) return;
        var button = campaignOptions.transform.Find("WorldCupButton")?.GetComponent<Button>();
        if (button == null) return;
        button.interactable = OfflineContentAccess.CanSelect(OfflineContentAccess.InternationalTeams);
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = OfflineContentAccess.Label("World Cup", OfflineContentAccess.InternationalTeams);
    }

    public void OpenCampaignSetup(int format)
    {
        CampaignSetupMenu.Open((CampaignFormat)format);
    }

    public void OpenCampaignSaves() => CreateLoadRoomManager.OpenCampaignBrowser();

    public static void ReturnToCampaignMenu()
    {
        returnToCampaign = true;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
        SceneManager.LoadScene("MainMenu");
    }

    public void PlaySinglePlayerGame()
    {
        OpenCreateLoadRoom(ApplicationManager.SinglePlayerGameMode);
    }

    public void PlayHotSeatGame()
    {
        OpenCreateLoadRoom(ApplicationManager.HotSeatGameMode);
    }

    public void PlayMultiPlayerGame()
    {
        ApplicationManager.EnsureInstanceExists();
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        SceneManager.LoadScene(CounterAttack.Online.OnlineModeMenu.SceneName);
    }

    public void PlayCampaignMode()
    {
        ShowCampaignMenu(true);
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
    }

    public void BackFromCampaign()
    {
        ShowCampaignMenu(false);
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
    }

    private void ShowCampaignMenu(bool showCampaign)
    {
        mainMenuHeader.SetActive(!showCampaign);
        mainMenuOptions.SetActive(!showCampaign);
        campaignHeader.SetActive(showCampaign);
        campaignOptions.SetActive(showCampaign);
        if (showCampaign) RefreshWorldCupAccess();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject((showCampaign ? campaignBackButton : campaignButton).gameObject);
    }

    public void OpenRules()
    {
        RulesViewer.OpenRules();
    }

    public void OpenShop()
    {
        Debug.Log("Options Opened!");
    }

    public void OpenAbout()
    {
        if (aboutPage.gameObject.activeSelf) return;

        aboutMenuSelection = EventSystem.current?.currentSelectedGameObject;
        foreach (var item in aboutForeground)
        {
            if (!item.activeSelf) continue;
            hiddenAboutForeground.Add(item);
            item.SetActive(false);
        }
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        aboutPage.Show(this);
    }

    public void CloseAbout()
    {
        aboutPage.gameObject.SetActive(false);
        foreach (var item in hiddenAboutForeground) item.SetActive(true);
        hiddenAboutForeground.Clear();
        EventSystem.current?.SetSelectedGameObject(aboutMenuSelection != null
            ? aboutMenuSelection : campaignButton.gameObject);
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
    }

    public void OpenCredits()
    {
        SceneManager.LoadScene(CreditsScreen.SceneName);
    }

    public void ExitGameFromMainMenu()
    {
        quitConfirmation.ShowQuit();
    }

    private static void OpenCreateLoadRoom(string gameMode)
    {
        ApplicationManager.EnsureInstanceExists();
        ApplicationManager.Instance.SetSelectedRoomGameMode(gameMode);
        Debug.Log($"Opening {gameMode} create/load room.");
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        SceneManager.LoadScene(CreateLoadRoomSceneName);
    }
}
