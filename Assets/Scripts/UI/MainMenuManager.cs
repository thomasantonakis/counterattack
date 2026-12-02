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

    private static bool returnToCampaign;

    private void Start()
    {
        if (!returnToCampaign) return;
        returnToCampaign = false;
        ShowCampaignMenu(true);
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
