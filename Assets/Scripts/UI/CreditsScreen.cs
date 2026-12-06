using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CreditsScreen : MonoBehaviour
{
    public const string SceneName = "Credits";
    private const float OutroSeconds = 5f;

    [SerializeField] private Button backButton;

    private static bool quitting;
    private static bool canQuit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        quitting = false;
        canQuit = false;
#if UNITY_STANDALONE && !UNITY_EDITOR
        Application.wantsToQuit -= OnWantsToQuit;
        Application.wantsToQuit += OnWantsToQuit;
#endif
    }

    private static bool OnWantsToQuit()
    {
        // Standalone proof builds have their own scene list and exit codes.
        if (canQuit || !Application.CanStreamedLevelBeLoaded(SceneName))
            return true;

        Quit();
        return false;
    }

    public static void Quit()
    {
        if (quitting)
            return;

        quitting = true;
        CounterAttack.Online.OnlineFrontendSession.Current?.Close();
        SceneManager.LoadSceneAsync(SceneName);
    }

    private void Awake()
    {
        backButton.gameObject.SetActive(!quitting);
    }

    private IEnumerator Start()
    {
        if (!quitting)
            yield break;

        // Start the hold after the credits have had a frame to render.
        yield return null;
        float deadline = Time.realtimeSinceStartup + OutroSeconds;
        while (Time.realtimeSinceStartup < deadline && !DismissPressed())
            yield return null;

        canQuit = true;
        Application.Quit();
    }

    private static bool DismissPressed()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            return true;

        for (KeyCode button = KeyCode.Mouse0; button <= KeyCode.Mouse6; button++)
        {
            if (Input.GetKeyDown(button))
                return true;
        }

        return false;
    }

    public void BackToMainMenu()
    {
        if (!quitting)
            SceneManager.LoadScene("MainMenu");
    }
}
