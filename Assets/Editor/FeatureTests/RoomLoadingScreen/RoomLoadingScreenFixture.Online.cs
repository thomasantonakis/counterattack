using System.Collections;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class OnlineFullRoomSceneFixture
{
    public IEnumerator GuestWaitsForAuthoritativeBoard()
    {
        yield return EnterMainMenu();
        InitializeFixture();
        SuppressLegacyRoomRunner();
        var data = Data(16, false, useFrontendSeats: true);
        var version = new OnlineCompatibility("ground-wire-v7", "ground-rules-v1", OnlineFullRoomBootstrap.Catalog);
        var protocol = OnlineFrontendSessionPolicy.CreateMatchProtocol("room-loading", "home", "away", version);
        protocol.BindAuthenticatedAccount("home", "host", version);
        protocol.BindAuthenticatedAccount("away", "guest", version);
        yield return LoadNativeRoom(data, false, protocol.MatchId);
        var host = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var state = new OnlineGroundPassAuthority(host.match, protocol).Capture();

        yield return EnterMainMenu();
        session.Dispose();
        session = null;
        yield return LoadNativeRoom(data, true, protocol.MatchId, throughLoadingScreen: true);
        var guest = Object.FindAnyObjectByType<OnlineRoomStartup>().Board;
        var ball = Object.FindAnyObjectByType<RoomLoadingScreen>().GetComponentInChildren<UnityEngine.UI.RawImage>().rectTransform;
        Quaternion before = ball.localRotation;
        Vector2 position = ball.anchoredPosition;
        float started = Time.unscaledTime;
        yield return new WaitForSecondsRealtime(.15f);
        Assert.That(RoomLoadingScreen.IsVisible, Is.True, "Local construction cannot reveal the guest board.");
        Assert.That(ball.anchoredPosition, Is.EqualTo(position));
        float expected = -360f * (Time.unscaledTime - started);
        float turned = Mathf.DeltaAngle(before.eulerAngles.z, ball.localEulerAngles.z);
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(turned, expected)), Is.LessThan(20f));

        guest.Display(state, "Test authority publication");
        float deadline = Time.realtimeSinceStartup + 10f;
        while (RoomLoadingScreen.IsVisible && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(RoomLoadingScreen.IsVisible, Is.False);
    }

    private static IEnumerator EnterMainMenu()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
        float deadline = Time.realtimeSinceStartup + 15f;
        while (SceneManager.GetActiveScene().name != "MainMenu" && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MainMenu"));
        yield return null;
    }
}
