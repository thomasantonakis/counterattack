using System.Collections;
using CounterAttack.Online;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public sealed class RoomLoadingScreen : MonoBehaviour
{
    private const float StartupTimeout = 45f;
    private static RoomLoadingScreen current;

    [SerializeField] private RectTransform[] balls;

    public static bool IsVisible => current != null;

    public static void OpenRoom()
    {
        if (IsVisible) return;

        var prefab = Resources.Load<RoomLoadingScreen>("UI/RoomLoadingScreen");
        current = Instantiate(prefab);
        DontDestroyOnLoad(current.gameObject);
        EventSystem.current?.SetSelectedGameObject(null);
        current.StartCoroutine(current.LoadRoom());
    }

    private IEnumerator LoadRoom()
    {
        var source = SceneManager.GetActiveScene();
        // Let the overlay paint before Unity starts integrating Room assets.
        yield return null;
        if (SceneManager.GetActiveScene() != source)
        {
            Hide();
            yield break;
        }
        yield return SceneManager.LoadSceneAsync(OnlineRoomStartup.SceneName);

        var room = SceneManager.GetActiveScene();
        var online = FindAnyObjectByType<OnlineRoomStartup>();
        var intro = RoomMatchIntro.Instance;
        float deadline = Time.realtimeSinceStartup + StartupTimeout;
        while (room.name == OnlineRoomStartup.SceneName && SceneManager.GetActiveScene() == room)
        {
            if (OnlineFrontendSession.Current?.Error != null && online?.Board != null)
                break; // Let the existing online failure UI show through.

            if (intro?.IsHoldingMatch != true && RoomMatchIntro.IsRoomPresentationReady(MatchManager.Instance)
                && MatchInitialized(online))
                break;

            if (Time.realtimeSinceStartup >= deadline)
            {
                Debug.LogError("Room did not finish loading.");
                if (OnlineFrontendSession.Current != null)
                {
                    OnlineFrontendSession.Current.Close();
                    OnlineModeMenu.ReturnFromFailedRoom("Room did not finish loading.");
                }
                else if (!CampaignRoomMatch.TryReturn()) SceneManager.LoadScene("MainMenu");
                yield return null;
                break;
            }

            yield return null;
        }

        Hide();
    }

    internal static bool CanStartIntro() =>
        !IsVisible || MatchInitialized(FindAnyObjectByType<OnlineRoomStartup>());

    private static bool MatchInitialized(OnlineRoomStartup online) =>
        OnlineRoomSession.Current?.HasInitialData == true
            ? online?.Board?.HasPresentedRoom == true
            : MatchManager.Instance?.RoomInitializationFinished == true;

    internal static void RevealIntro()
    {
        if (current != null) current.Hide();
    }

    private void Hide()
    {
        current = null;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void Update()
    {
        var rotation = Quaternion.Euler(0f, 0f, -360f * (Time.unscaledTime % 1f));
        foreach (var ball in balls)
            ball.localRotation = rotation;
    }
}
