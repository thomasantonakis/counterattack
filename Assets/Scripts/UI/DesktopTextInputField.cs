using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Desktop editing shortcuts and multi-click selection for game text fields.</summary>
public class DesktopTextInputField : TMP_InputField
{
    private readonly Event processingEvent = new Event();
    private bool wasComposing;

    // TMP's KeyPressed is non-virtual, so dispatch here and leave editing, clipboard,
    // submission and cancellation to that handler.
    public override void OnUpdateSelected(BaseEventData eventData)
    {
        if (!isFocused) return;
        var currentInput = EventSystem.current != null && EventSystem.current.currentInputModule != null
            ? EventSystem.current.currentInputModule.input : null;
        bool composing = !string.IsNullOrEmpty(currentInput != null
            ? currentInput.compositionString : Input.compositionString);
        bool mac = SystemInfo.operatingSystemFamily == OperatingSystemFamily.MacOSX;
        bool consumed = false;
        while (Event.PopEvent(processingEvent))
        {
            if (processingEvent.rawType == EventType.KeyDown)
            {
                consumed = true;
                if (wasComposing && !composing && processingEvent.character == 0
                    && processingEvent.modifiers == EventModifiers.None) continue;

                bool handled = !composing && HandleDesktopShortcut(processingEvent, mac);
                if (!handled && KeyPressed(processingEvent) == EditState.Finish)
                {
                    if (!wasCanceled) SendOnSubmit();
                    DeactivateInputField();
                    break;
                }
                ForceLabelUpdate();
                // TMP normally sets a private mesh-dirty flag here. Keep text info
                // current for a second queued key before the next canvas update.
                if (textComponent != null) textComponent.ForceMeshUpdate();
            }
            else if ((processingEvent.rawType == EventType.ValidateCommand
                || processingEvent.rawType == EventType.ExecuteCommand)
                && processingEvent.commandName == "SelectAll")
            {
                SelectAll();
                consumed = true;
            }
        }
        wasComposing = composing;
        if (consumed || composing)
        {
            ForceLabelUpdate();
            eventData.Use();
        }
    }

    public override void OnPointerClick(PointerEventData eventData)
    {
        base.OnPointerClick(eventData);
        if (eventData.button != PointerEventData.InputButton.Left || !IsActive() || !IsInteractable()
            || textComponent == null || string.IsNullOrEmpty(text)) return;

        if (eventData.clickCount == 3)
        {
            SelectAll();
        }
        else if (eventData.clickCount == 2)
        {
            var info = textComponent.textInfo;
            int index = TMP_TextUtilities.FindIntersectingWord(textComponent, eventData.position, eventData.pressEventCamera);
            if (index < 0) return;

            var word = info.wordInfo[index];
            var last = info.characterInfo[word.lastCharacterIndex];
            caretPositionInternal = word.firstCharacterIndex;
            caretSelectPositionInternal = word.lastCharacterIndex + 1;
            stringPositionInternal = info.characterInfo[word.firstCharacterIndex].index;
            stringSelectPositionInternal = last.index + last.stringLength;
            m_isSelectAll = false;
        }
        else return;

        ForceLabelUpdate();
    }

    public bool HandleDesktopShortcut(Event key, bool mac)
    {
        bool primaryModifier = mac ? key.command : key.control;
        if (primaryModifier && !key.shift && !key.alt && (!mac || !key.control) && key.keyCode == KeyCode.A)
        {
            SelectAll();
            return true;
        }

        bool backward = key.keyCode == KeyCode.Backspace;
        bool deleting = backward || key.keyCode == KeyCode.Delete;
        bool deleteWord = mac ? key.alt && !key.command && !key.control : key.control && !key.alt;
        bool deleteToLineStart = mac && key.command && !key.alt && !key.control && backward;
        if (deleting && (deleteWord || deleteToLineStart))
        {
            if (readOnly) return true;
            if (stringPositionInternal == stringSelectPositionInternal)
            {
                var movement = new Event
                {
                    keyCode = backward ? KeyCode.LeftArrow : KeyCode.RightArrow,
                    modifiers = EventModifiers.Shift | (key.modifiers &
                        (EventModifiers.Command | EventModifiers.Control | EventModifiers.Alt))
                };
                HandleNavigation(movement, mac);
                // At a boundary, there's no range to remove. A plain Delete could
                // otherwise remove the newline when deleting to the line start.
                if (stringPositionInternal == stringSelectPositionInternal) return true;
            }

            KeyPressed(key);
            return true;
        }

        return HandleNavigation(key, mac);
    }

    /// <summary>Returns false for keys which should use normal TMP editing.</summary>
    public bool HandleNavigation(Event key, bool mac)
    {
        bool shift = key.shift;
        bool command = mac && key.command;
        bool word = mac ? key.alt || key.control : key.control && !key.alt;
        bool left = key.keyCode == KeyCode.LeftArrow;
        bool right = key.keyCode == KeyCode.RightArrow;
        bool home = key.keyCode == KeyCode.Home;
        bool end = key.keyCode == KeyCode.End;

        if (command && (key.keyCode == KeyCode.UpArrow || key.keyCode == KeyCode.DownArrow))
        {
            if (key.keyCode == KeyCode.UpArrow) MoveTextStart(shift);
            else MoveTextEnd(shift);
            return true;
        }

        // macOS also supports the Emacs-style Control+A/E line shortcuts.
        if (mac && key.control && !key.command && !key.alt)
        {
            home |= key.keyCode == KeyCode.A;
            end |= key.keyCode == KeyCode.E;
        }
        if (home || end || (command && (left || right)))
        {
            bool document = (home || end) && (mac ? key.command : key.control);
            if (document)
            {
                if (home) MoveTextStart(shift); else MoveTextEnd(shift);
            }
            else
            {
                // TMP's line methods consult the anchor; repeated Shift navigation
                // must instead start from the moving end of the selection.
                int anchor = stringPositionInternal;
                int caretAnchor = caretPositionInternal;
                caretPositionInternal = caretSelectPositionInternal;
                if (home || left) MoveToStartOfLine(shift, false);
                else MoveToEndOfLine(shift, false);
                if (shift)
                {
                    stringPositionInternal = anchor;
                    caretPositionInternal = caretAnchor;
                }
            }
            return true;
        }
        if (word && (left || right))
        {
            int position = stringSelectPositionInternal;
            if (stringPositionInternal != position && !shift)
                position = left ? Mathf.Min(stringPositionInternal, position) : Mathf.Max(stringPositionInternal, position);
            else if (left)
            {
                while (position > 0 && !IsWordCharacter(text[position - 1])) position--;
                while (position > 0 && IsWordCharacter(text[position - 1])) position--;
            }
            else
            {
                if (mac)
                    while (position < text.Length && !IsWordCharacter(text[position])) position++;
                while (position < text.Length && IsWordCharacter(text[position])) position++;
                if (!mac)
                    while (position < text.Length && !IsWordCharacter(text[position])) position++;
            }
            int anchor = stringPositionInternal;
            int caretAnchor = caretPositionInternal;
            stringPosition = position;
            if (shift)
            {
                stringPositionInternal = anchor;
                caretPositionInternal = caretAnchor;
            }
            return true;
        }
        return false;
    }

    private static bool IsWordCharacter(char character)
    {
        var category = char.GetUnicodeCategory(character);
        return char.IsLetterOrDigit(character) || character == '_'
            || category == System.Globalization.UnicodeCategory.NonSpacingMark
            || category == System.Globalization.UnicodeCategory.SpacingCombiningMark;
    }
}
