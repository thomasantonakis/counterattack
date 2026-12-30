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

    private void Awake() => okButton.onClick.AddListener(Close);

    /// <param name="save">Saves the match, and returns the name of the save or the reason why it failed.</param>
    public void Show(Func<(bool saved, string message)> save)
    {
        if (IsOpen) return;
        IsSaving = true;
        previousSelection = EventSystem.current?.currentSelectedGameObject;
        EventSystem.current?.SetSelectedGameObject(null);
        titleText.text = "Saving Game...";
        messageText.text = string.Empty;
        okButton.gameObject.SetActive(false);
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        StartCoroutine(Save(save));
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
        titleText.text = result.saved ? "Game Saved" : "Game Not Saved";
        messageText.text = result.message;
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
