using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CounterAttack.Online
{
    // Binds the existing Room pause menu to the shared control lane.
    internal sealed partial class OnlineNativeRoomPause : MonoBehaviour
    {
        private OnlineGroundPassBoard board;
        private PauseMenuManager view;
        private TMP_Dropdown[] fields;
        private (string value, string label)[][] options;
        private string[] values;
        private OnlineGroundPassState state;
        private bool namingSave;
        private string saveMessage;
        private TMP_Text resumeLabel;
        private TMP_Text leaveLabel;
        private string normalResumeLabel;
        private string normalLeaveLabel;
        private GameObject[] regularPauseActions;
        private Guid? selectedSave;
        private Guid durableMatchId = Guid.NewGuid();
        private Func<string> saveUnavailable;
        private Action<string, Action> commitSave;
        private Action afterNamedSave;
        private string terminalMessage;
        private bool allowDepartedCheckpoint;
        private bool waitingForHost;
        internal OnlineRecoveryPoint RecoveryPoint { get; set; }
        private string recoveryStatus;
        private SubstitutionMenuView substitutions;
        private SubstitutionDropdownRowView localRow;
        private OnlineGroundPassTokenState[] outgoing = Array.Empty<OnlineGroundPassTokenState>();
        private OnlineGroundPassTokenState[] incoming = Array.Empty<OnlineGroundPassTokenState>();
        private bool selectingPlayers;
        private string defaultSubstitutionConfirmLabel;
        private bool IsHome => board.localTeam == OnlineTeam.Home;
        private bool Nomination => IsHome ? state?.homeEmergencyKeeper == true : state?.awayEmergencyKeeper == true;

        internal void Bind(OnlineGroundPassBoard source, PauseMenuManager pause, SubstitutionMenuView substitutionView)
        {
            board = source;
            view = pause;
            resumeLabel = view.resumeButton.GetComponentInChildren<TMP_Text>(true);
            normalResumeLabel = resumeLabel?.text;
            leaveLabel = view.backToMainMenuButton.GetComponentInChildren<TMP_Text>(true);
            normalLeaveLabel = leaveLabel?.text;
            regularPauseActions = new[]
            {
                view.saveMatchButton.gameObject, view.saveMatchAsButton.gameObject,
                view.editSettings.gameObject, view.substitutionsButton.gameObject, view.quitButton?.gameObject
            }.Where(action => action != null).ToArray();
            substitutions = substitutionView;
            board.controls.LocalEscapeHandler = CloseSubstitutionsOrSettings;
            view.resumeButton.onClick.AddListener(board.controls.Resume);
            view.backToMainMenuButton.onClick.AddListener(BackToMainMenu);
            view.quitButton?.onClick.AddListener(() => view.QuitConfirmation.ShowQuit(
                () => OnlineFrontendSession.Current?.Close()));
            view.editSettings.onClick.AddListener(() => board.controls.SetSettingsOpen(true));
            view.editSettingsBackButton.onClick.AddListener(() => CloseSettings());
            view.saveMatchButton.interactable = false;
            view.saveMatchAsButton.interactable = false;
            view.saveMatchButton.onClick.AddListener(() => commitSave?.Invoke(null, null));
            view.saveMatchAsButton.onClick.AddListener(() => OpenSaveAs());
            view.saveAsSaveButton.onClick.AddListener(() => commitSave?.Invoke(view.saveNameInput.text.Trim(), afterNamedSave));
            view.saveAsCancelButton.onClick.AddListener(CancelSaveAs);
            view.captureLogFileButton.interactable = false;
            view.substitutionsButton.interactable = false;
            if (substitutions != null)
            {
                defaultSubstitutionConfirmLabel = substitutions.confirmButton.GetComponentInChildren<TMP_Text>(true)?.text;
                localRow = substitutions.GetRows(IsHome).FirstOrDefault();
                foreach (bool home in new[] { true, false })
                    foreach (var row in substitutions.GetRows(home))
                        row.gameObject.SetActive(row == localRow);
                localRow?.outgoingDropdown.onValueChanged.AddListener(_ =>
                {
                    if (selectingPlayers) RefreshIncoming();
                });
                view.substitutionsButton.onClick.AddListener(() =>
                {
                    if (state?.keeperActionBlocked != true)
                    {
                        board.controls.OpenSubstitutionReview();
                        return;
                    }
                    MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
                    selectingPlayers = true;
                    RefreshSubstitutions();
                    Refresh();
                });
                substitutions.confirmButton.onClick.AddListener(() =>
                {
                    if (state?.substitutionReview != null) board.controls.FinishSubstitutionReview(true);
                    else SubmitRosterChoice();
                });
                substitutions.backButton.onClick.AddListener(() => CloseSubstitutionsOrSettings());
                BindReviewRows();
            }
            view.pausePanel.SetActive(false);
            view.editSettingsPanel.SetActive(false);
            fields = new[] { view.editTiebreakerDropdown, view.editPlayerAssistanceDropdown,
                view.editWeatherDropdown, view.editFixtureLightingDropdown, view.editBallColorDropdown,
                view.editHomeKitDropdown, view.editAwayKitDropdown, view.editHomeGKKitDropdown, view.editAwayGKKitDropdown };
            options = new (string value, string label)[fields.Length][];
            for (int i = 0; i < fields.Length; i++)
            {
                int index = i;
                fields[index].onValueChanged.AddListener(value =>
                {
                    if (options[index] == null || value < 0 || value >= options[index].Length) return;
                    var field = (OnlineRoomSettings.Field)index;
                    if (state?.settingsOpen == true && OnlineRoomSettings.CanEdit(board.localTeam, field))
                        board.controls.ChangeSetting(field, options[index][value].value);
                    SelectPublishedValue(index);
                    Refresh();
                });
            }
        }

        internal void TickAutosave(OnlineGroundPassState publication) => autosave?.Invoke(publication);

        private Action<OnlineGroundPassState> autosave;

        internal void BindCheckpointHost(OnlineMatchProtocol protocol, OnlineSharedPause pause,
            OnlineGroundPassAuthority authority, string guestAccount, OnlineCheckpointStore store, OnlineCompatibility compatibility)
        {
            selectedSave = OnlineRoomSession.Current?.SelectedSlot;
            if (selectedSave.HasValue)
                RecoveryPoint = OnlineRecoveryPoint.FromSnapshot(board.match.gameData.runtimeSnapshot);
            if (selectedSave == OnlineCheckpointStore.AutosaveSlot) selectedSave = null;
            durableMatchId = OnlineRoomSession.Current?.DurableMatch ?? durableMatchId;

            OnlineCheckpoint Capture(string name)
            {
                var match = board.match;
                match.EnsureGameplayEventLogInitialized();
                var savedUtc = DateTime.UtcNow;
                var snapshot = match.CreateRuntimeSnapshot();
                snapshot.savedAtUtc = savedUtc.ToString("O");
                var data = OnlineRoomLaunchData.Copy(match.gameData);
                data.runtimeSnapshot = snapshot;
                data.sourceSavePath = null;
                data.lastSavedUtc = snapshot.savedAtUtc;
                return new OnlineCheckpoint
                {
                    matchId = durableMatchId,
                    checkpointId = Guid.NewGuid(),
                    savedUtc = savedUtc,
                    displayName = name,
                    hostAccount = protocol.HostAccountId,
                    guestAccount = guestAccount,
                    protocol = compatibility.Protocol,
                    rules = compatibility.Rules,
                    catalog = compatibility.Catalog,
                    match = data
                };
            }

            (long revision, string decision) lastSaved = (-1, null);
            bool wasSaveable = false;
            double retryAfter = 0;
            autosave = publication =>
            {
                if (!RoomSaveService.CanCaptureOnline(board.match, protocol, pause, publication, out _, autosave: true))
                {
                    wasSaveable = false;
                    return;
                }

                var checkpoint = (publication.revision, publication.decisionId);
                // Clock-only publications do not create a new gameplay checkpoint.
                if ((wasSaveable && checkpoint == lastSaved) || Time.realtimeSinceStartupAsDouble < retryAfter) return;

                try
                {
                    var saved = Capture(OnlineCheckpointStore.AutosaveName);
                    store.SaveAutosave(saved);
                    RecoveryPoint = OnlineRecoveryPoint.FromSnapshot(saved.match.runtimeSnapshot);
                    lastSaved = checkpoint;
                    wasSaveable = true;
                }
                catch (Exception error) when (error is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException
                    or Newtonsoft.Json.JsonException or ArgumentException)
                {
                    retryAfter = Time.realtimeSinceStartupAsDouble + 5;
                    Debug.LogWarning($"Online autosave write failed: {error.GetType().Name}");
                }
            };
            string Guard()
            {
                var publication = allowDepartedCheckpoint ? pause.Capture(authority) : state;
                return RoomSaveService.CanCaptureOnline(board.match, protocol, pause, publication, out string reason, allowDepartedCheckpoint)
                    ? null : reason;
            }
            saveUnavailable = Guard;
            commitSave = (requestedName, onSaved) =>
            {
                // Capture and write synchronously on the same authority thread as command admission.
                var current = pause.Capture(authority);
                if (!RoomSaveService.CanCaptureOnline(board.match, protocol, pause, current, out var reason, allowDepartedCheckpoint))
                {
                    ShowSaveMessage(reason);
                    return;
                }
                if (requestedName == null && !selectedSave.HasValue)
                {
                    OpenSaveAs(onSaved);
                    return;
                }
                if (requestedName != null && (requestedName.Length == 0 || requestedName.Length > 100))
                {
                    ShowSaveMessage("Enter a save name of up to 100 characters.");
                    return;
                }
                try
                {
                    var checkpoint = Capture(requestedName ?? store.Load(selectedSave.Value).displayName);
                    selectedSave = store.Save(checkpoint, requestedName == null ? selectedSave : null);
                    RecoveryPoint = OnlineRecoveryPoint.FromSnapshot(checkpoint.match.runtimeSnapshot);
                    if (namingSave && onSaved == null) MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
                    CloseSaveAs();
                    ShowSaveMessage($"Saved {checkpoint.displayName}.");
                }
                catch (Exception error) when (error is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException
                    or Newtonsoft.Json.JsonException or ArgumentException)
                {
                    Debug.LogWarning($"Online checkpoint write failed: {error.GetType().Name}");
                    ShowSaveMessage("Could not save the match. Try again.");
                    return;
                }
                onSaved?.Invoke();
            };
        }

        internal void UnbindCheckpointHost()
        {
            saveUnavailable = null;
            commitSave = null;
            autosave = null;
            CloseSaveAs();
        }

        private void BackToMainMenu()
        {
            if (saveUnavailable == null || saveUnavailable() != null)
            {
                LeaveMatch();
                return;
            }

            view.LeaveMatchConfirmation.Show(() => commitSave?.Invoke(null, LeaveMatch), LeaveMatch);
        }

        private void LeaveMatch()
        {
            if (terminalMessage != null) Time.timeScale = 1;
            OnlineFrontendSession.Current?.Close();
            OnlineRoomSession.Current?.Dispose();
            MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
            SceneManager.LoadScene("MainMenu");
        }

        private void OpenSaveAs(Action onSaved = null)
        {
            if (saveUnavailable == null) return;
            if (saveUnavailable() is { } reason)
            {
                ShowSaveMessage(reason);
                return;
            }
            if (view.LeaveMatchConfirmation.IsOpen) view.LeaveMatchConfirmation.Close(playBackCue: false);
            MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
            afterNamedSave = onSaved;
            var settings = board.match.gameData.gameSettings;
            namingSave = true;
            view.saveNameInput.SetTextWithoutNotify($"{settings.homeTeamName} vs {settings.awayTeamName}");
            view.savePreviewText.text = "Save a new online checkpoint on this device.";
            view.saveModalStatusText.text = "";
            view.overwriteConfirmPanel.SetActive(false);
            Refresh();
            view.saveNameInput.ActivateInputField();
        }

        private void CloseSaveAs()
        {
            afterNamedSave = null;
            namingSave = false;
            Refresh();
        }

        private void CancelSaveAs()
        {
            MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
            CloseSaveAs();
        }

        private void ShowSaveMessage(string message)
        {
            if (namingSave) view.saveModalStatusText.text = message;
            else if (view.LeaveMatchConfirmation.IsOpen) view.LeaveMatchConfirmation.ShowError(message);
            else
            {
                saveMessage = message;
                Refresh();
            }
        }

        internal void Display(OnlineGroundPassState publication)
        {
            state = publication;
            if (state.roomSettings != null && (values == null || !values.SequenceEqual(state.roomSettings)))
            {
                values = (string[])state.roomSettings.Clone();
                for (int i = 0; i < fields.Length; i++)
                {
                    var choices = OnlineRoomSettings.Options((OnlineRoomSettings.Field)i, board.match.gameData.gameSettings).ToArray();
                    if (options[i] == null || !options[i].SequenceEqual(choices))
                    {
                        options[i] = choices;
                        fields[i].ClearOptions();
                        fields[i].AddOptions(choices.Select(option => option.label).ToList());
                        if (i >= (int)OnlineRoomSettings.Field.HomeKit)
                            KitDropdownPreview.BindById(fields[i], choices.Select(option => option.value),
                                i >= (int)OnlineRoomSettings.Field.HomeKeeper);
                    }
                    SelectPublishedValue(i);
                }
            }
            Refresh();
            if (state.substitutionReview != null) DisplaySubstitutionReview(state.substitutionReview);
            else if (selectingPlayers) RefreshSubstitutions();
        }

        internal void PresentClosedMatch(string message, bool allowCheckpoint = false)
        {
            terminalMessage = message;
            allowDepartedCheckpoint = allowCheckpoint && saveUnavailable != null;
            board.rollPanels.HideAfterDeparture();
            board.match.coinTossPanel?.HidePublishedToss();
            if (board.nativeShootout != null) board.nativeShootout.gameObject.SetActive(false);
            if (RoomInputOwnership.IntroActive) RoomMatchIntro.Instance.Skip();
            board.match.SetPauseMenuOpen(true);
            Time.timeScale = 0;
            Refresh();
        }

        private void SelectPublishedValue(int index)
        {
            fields[index].SetValueWithoutNotify(Math.Max(0, Array.FindIndex(options[index], option => option.value == values[index])));
            fields[index].RefreshShownValue();
        }

        private bool CloseSettings()
        {
            if (!view.editSettingsPanel.activeSelf) return false;
            board.controls.SetSettingsOpen(false);
            return true;
        }

        private bool CloseSubstitutionsOrSettings()
        {
            if (view.LeaveMatchConfirmation.TryClose() || view.QuitConfirmation?.TryClose() == true) return true;
            if (CloseSettings()) return true;
            if (namingSave)
            {
                CancelSaveAs();
                return true;
            }
            if (state?.substitutionReview != null && terminalMessage == null)
            {
                if (substitutions.backButton.interactable)
                {
                    MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
                    board.controls.FinishSubstitutionReview(false);
                }
                return true;
            }
            if (!selectingPlayers) return false;
            MenuAudioPlayer.Play(GameplayAudioPool.MenuBack);
            selectingPlayers = false;
            Refresh();
            return true;
        }

        private void RefreshSubstitutions()
        {
            if (localRow == null || state?.tokens == null) return;
            if (substitutions.confirmButton.GetComponentInChildren<TMP_Text>(true) is { } confirmLabel)
                confirmLabel.text = defaultSubstitutionConfirmLabel;
            bool replacement = IsHome ? state.homeKeeperReplacement : state.awayKeeperReplacement;
            bool forcedKeeper = IsHome ? state.homeForcedKeeperSubstitution : state.awayForcedKeeperSubstitution;
            foreach (var row in reviewRows) row.view.gameObject.SetActive(row.view == localRow);
            substitutions.backButton.interactable = true;
            string previous = Selected(localRow.outgoingDropdown, outgoing)?.id;
            outgoing = state.tokens.Where(token => token.runtime != null && token.runtime.teamSide == board.localTeam.ToString()
                && token.runtime.isPlaying && token.onBoard && !token.runtime.isSentOff)
                .Where(token => Nomination || replacement ? !token.runtime.isGoalKeeper
                    : !forcedKeeper || token.runtime.isGoalKeeper && token.runtime.requiresSubstitution)
                .OrderBy(token => token.runtime.jerseyNumber).ToArray();
            SetOptions(localRow.outgoingDropdown, outgoing, previous);
            localRow.outgoingDropdown.interactable = true;
            localRow.incomingDropdown.interactable = !Nomination;
            substitutions.titleText.text = Nomination ? "Nominate goalkeeper" : "Substitutions";
            var settings = board.match.gameData.gameSettings;
            substitutions.homeTeamTitleText.text = settings.homeTeamName;
            substitutions.awayTeamTitleText.text = settings.awayTeamName;
            substitutions.homeSubsRemainingText.text = $"{board.match.GetSubstitutionsRemaining(true)} substitutions left";
            substitutions.awaySubsRemainingText.text = $"{board.match.GetSubstitutionsRemaining(false)} substitutions left";
            foreach (bool home in new[] { true, false })
            {
                var roster = board.tokens.Where(token => token.isHomeTeam == home)
                    .OrderBy(token => token.jerseyNumber).ToArray();
                substitutions.PopulatePlayingTokenRoster(home, roster.Where(token => token.isPlaying || token.isSentOff));
                substitutions.PopulateTokenRoster(substitutions.GetBenchRows(home), roster.Where(token => !token.isPlaying && !token.isSentOff).ToArray());
            }
            RefreshIncoming();
        }

        private void RefreshIncoming()
        {
            var selected = Selected(localRow.outgoingDropdown, outgoing);
            bool replacement = IsHome ? state.homeKeeperReplacement : state.awayKeeperReplacement;
            string previous = Selected(localRow.incomingDropdown, incoming)?.id;
            incoming = selected == null || Nomination ? Array.Empty<OnlineGroundPassTokenState>()
                : state.tokens.Where(token => token.runtime != null && token.runtime.teamSide == board.localTeam.ToString()
                    && !token.runtime.isPlaying && !token.runtime.wasSubbedOff && !token.runtime.isSentOff
                    && token.runtime.isGoalKeeper == (replacement || selected.runtime.isGoalKeeper))
                    .OrderBy(token => token.runtime.jerseyNumber).ToArray();
            SetOptions(localRow.incomingDropdown, incoming, previous);
            substitutions.confirmButton.interactable = selected != null && (Nomination ? board.controls.CanNominateKeeper
                : incoming.Length > 0 && board.controls.CanManageSubstitutions);
        }

        private static OnlineGroundPassTokenState Selected(TMP_Dropdown dropdown, OnlineGroundPassTokenState[] candidates)
            => dropdown.value >= 0 && dropdown.value < candidates.Length ? candidates[dropdown.value] : null;

        private static void SetOptions(TMP_Dropdown dropdown, OnlineGroundPassTokenState[] candidates, string previous)
        {
            var labels = candidates.Select(token => $"{token.runtime.jerseyNumber}. {token.runtime.playerName}").ToList();
            if (!dropdown.options.Select(option => option.text).SequenceEqual(labels))
            {
                dropdown.ClearOptions();
                dropdown.AddOptions(labels);
            }
            dropdown.SetValueWithoutNotify(Math.Max(0, Array.FindIndex(candidates, token => token.id == previous)));
            dropdown.RefreshShownValue();
        }

        private void SubmitRosterChoice()
        {
            var selected = Selected(localRow.outgoingDropdown, outgoing);
            if (selected == null) return;
            if (Nomination) board.controls.NominateKeeper(selected.runtime.jerseyNumber);
            else if (Selected(localRow.incomingDropdown, incoming) is { } replacement)
                board.controls.Substitute(selected.runtime.jerseyNumber, replacement.runtime.jerseyNumber);
            CloseSubstitutionsOrSettings();
        }

        internal void SetWaitingForHost(bool waiting)
        {
            if (waitingForHost == waiting) return;
            waitingForHost = waiting;
            Refresh();
        }

        private void Update()
        {
            if (terminalMessage != null || !waitingForHost && state?.connectionHeld != true) return;
            string current = ConnectionRecoveryStatus();
            if (current == recoveryStatus) return;
            recoveryStatus = current;
            view.pauseSaveStatusText.text = current;
        }

        private string ConnectionRecoveryStatus()
        {
            string role = IsHome ? "guest" : "host";
            double? remaining = OnlineFrontendSession.Current?.RecoverySecondsRemaining;
            int seconds = remaining.HasValue ? (int)Math.Ceiling(remaining.Value) : 0;
            string waiting = remaining.HasValue ? $"Waiting for {role} · {seconds / 60}:{seconds % 60:00}" : $"Waiting for {role}";
            string point = RecoveryPoint == null
                ? (IsHome ? "No recovery checkpoint saved yet." : "No recovery checkpoint received yet.")
                : $"Recovery point: {RecoveryPoint.Label}";
            return $"{waiting}\n{point}";
        }

        private void Refresh()
        {
            bool paused = state?.isSharedPaused == true;
            bool reconnecting = waitingForHost || state?.connectionHeld == true;
            bool resuming = terminalMessage == null && state?.resumePending == true;
            bool reviewing = state?.substitutionReview != null && terminalMessage == null;
            if (!paused || reconnecting || terminalMessage != null || reviewing)
            {
                selectingPlayers = false;
                if (!allowDepartedCheckpoint)
                {
                    namingSave = false;
                    afterNamedSave = null;
                    saveMessage = null;
                    view.LeaveMatchConfirmation.TryClose();
                }
            }
            bool editing = paused && !reconnecting && terminalMessage == null && state.settingsOpen;
            if (editing && !view.editSettingsPanel.activeSelf)
            {
                view.editSettingsPanel.transform.SetAsLastSibling();
                view.LeaveMatchConfirmation.TryClose();
                view.QuitConfirmation?.TryClose();
            }
            if (substitutions != null) substitutions.gameObject.SetActive(!editing && (selectingPlayers || reviewing));
            bool showPause = (paused || reconnecting || resuming || terminalMessage != null) && !editing && !selectingPlayers && !reviewing && !namingSave;
            if (showPause && (!view.pausePanel.activeSelf || terminalMessage != null))
                view.pausePanel.transform.SetAsLastSibling();
            view.pausePanel.SetActive(showPause);
            if (view.onlineLobbyCode != null)
            {
                string code = OnlineFrontendSession.Current?.LobbyCode;
                view.onlineLobbyCode.gameObject.SetActive(showPause && !string.IsNullOrEmpty(code));
                if (view.onlineLobbyCode.text != code)
                    view.onlineLobbyCode.SetTextWithoutNotify(code ?? string.Empty);
            }
            if (namingSave && terminalMessage != null)
                view.saveAsOverlay.transform.SetAsLastSibling();
            view.saveAsOverlay.SetActive(namingSave && !editing);
            view.editSettingsPanel.SetActive(editing);
            string checkpointReason = saveUnavailable?.Invoke();
            bool canSave = showPause && saveUnavailable != null && checkpointReason == null && (terminalMessage == null || allowDepartedCheckpoint);
            view.saveMatchButton.interactable = canSave && (selectedSave.HasValue || allowDepartedCheckpoint);
            view.saveMatchAsButton.interactable = canSave;
            if (resumeLabel != null) resumeLabel.text = resuming ? "Ready" : normalResumeLabel;
            if (leaveLabel != null) leaveLabel.text = resuming ? "Cancel Resume" : normalLeaveLabel;
            foreach (var action in regularPauseActions) action.SetActive(!resuming);
            view.resumeButton.interactable = terminalMessage == null && !reconnecting && (resuming ? board.controls.CanConfirmResume : board.controls.CanResume);
            view.editSettings.interactable = terminalMessage == null && paused && !reconnecting && values != null;
            view.substitutionsButton.interactable = localRow != null && terminalMessage == null
                && (Nomination ? board.controls.CanNominateKeeper
                    : board.match.GetSubstitutionsRemaining(IsHome) > 0 && (state?.keeperActionBlocked == true
                        ? state.substitutionsAvailable && board.controls.CanManageSubstitutions
                        : board.controls.CanOpenSubstitutionReview));
            if (view.substitutionsButton.GetComponentInChildren<TMP_Text>(true) is { } label)
                label.text = Nomination ? "Nominate goalkeeper" : "Substitutions";
            view.RefreshPauseActionColors();
            view.pauseSaveStatusText.gameObject.SetActive(showPause);
            view.pauseSaveStatusText.color = new Color32(30, 69, 89, 255);
            view.pauseSaveStatusText.text = terminalMessage != null ? saveMessage ?? (checkpointReason == null ? terminalMessage : $"{terminalMessage}\n{checkpointReason}") : (reconnecting ? (recoveryStatus = ConnectionRecoveryStatus())
                : resuming ? ResumeStatus()
                : state?.keeperActionBlocked == true ? state.keeperActionReason
                : saveMessage ?? checkpointReason ?? (canSave ? "Checkpoint available. Select Save Match As." : null) ??
                (state?.pauseRequester == board.localTeam.ToString() ? "You paused the match."
                : "The other manager paused the match."));
            for (int i = 0; i < fields.Length; i++)
                fields[i].interactable = editing && board.controls.CanEditSettings
                    && OnlineRoomSettings.CanEdit(board.localTeam, (OnlineRoomSettings.Field)i) && options[i]?.Length > 1
                    && (i != (int)OnlineRoomSettings.Field.Tiebreaker || board.match.CanChangeTiebreaker());
        }

        private string ResumeStatus()
        {
            var settings = board.match.gameData.gameSettings;
            int clock = Mathf.Max(0, Mathf.FloorToInt(state.regulationSeconds));
            string score = $"{settings.homeTeamName} {state.homeStats?.totalGoals ?? 0}–{state.awayStats?.totalGoals ?? 0} {settings.awayTeamName}";
            bool ready = IsHome ? state.homeResumeReady : state.awayResumeReady;
            return $"{score} · Half {state.half}, {clock / 60:00}:{clock % 60:00}\n"
                + (ready ? "Waiting for the other manager." : "Review the restored board, then select Ready.");
        }
    }
}
