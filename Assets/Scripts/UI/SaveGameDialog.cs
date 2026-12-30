using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Tells the manager that the match is being saved, then how it went. It stays until they choose OK.</summary>
public sealed class SaveGameDialog : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Button okButton;

    private GameObject previousSelection;
    public bool IsOpen => gameObject.activeSelf;
    public bool IsSaving { get; private set; }

    private void Awake()
    {
        okButton.onClick.AddListener(Close);
        if (okButton.transition == Selectable.Transition.Animation)
            okButton.gameObject.AddComponent<MenuConfirmationBackHover>();
    }

    /// <param name="save">Saves the match, and returns the name of the save or the reason why it failed.</param>
    public void Show(Func<(bool saved, string message)> save)
    {
        if (IsOpen) return;
        Open();
        IsSaving = true;
        titleText.text = "Saving Game...";
        messageText.text = string.Empty;
        okButton.gameObject.SetActive(false);
        StartCoroutine(Save(save));
    }

    public void ShowSaved(string name)
    {
        if (IsOpen) return;
        Open();
        ShowResult(true, name);
    }

    private void Open()
    {
        previousSelection = EventSystem.current?.currentSelectedGameObject;
        EventSystem.current?.SetSelectedGameObject(null);
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
    }

    private IEnumerator Save(Func<(bool saved, string message)> save)
    {
        // Saving holds up the game for a moment. Let the message reach the screen first.
        yield return null;
        yield return null;
        (bool saved, string message) result;
        try { result = save(); }
        catch (Exception exception)
        {
            // Without this the window would stay open with no way out.
            Debug.LogException(exception);
            result = (false, exception.Message);
        }
        ShowResult(result.saved, result.message);
    }

    private void ShowResult(bool saved, string message)
    {
        titleText.text = saved ? "Game Saved" : "Game Not Saved";
        messageText.text = message;
        okButton.gameObject.SetActive(true);
        IsSaving = false;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
    }

    // [Enter] presses the selected button. A click next to OK would take the selection away.
    private void LateUpdate()
    {
        var events = EventSystem.current;
        if (!IsSaving && events != null && events.currentSelectedGameObject != okButton.gameObject) okButton.Select();
    }

    public void Close()
    {
        if (!IsOpen || IsSaving) return;
        gameObject.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(
            previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
        previousSelection = null;
        MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
    }
}
