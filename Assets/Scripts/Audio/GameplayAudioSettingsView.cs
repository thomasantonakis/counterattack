using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class GameplayAudioSettingsView : MonoBehaviour
{
    [Serializable]
    public sealed class Row
    {
        public GameplayAudioCategory category;
        public Slider slider;
        public TMP_Text valueText;
    }

    public Row[] rows = Array.Empty<Row>();
    private UnityAction<float>[] sliderActions;

    private void OnEnable()
    {
        sliderActions = new UnityAction<float>[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            Row row = rows[i];
            sliderActions[i] = value => GameplayAudioPreferences.Local.SetLevel(row.category, Mathf.RoundToInt(value));
            if (row.slider != null) row.slider.onValueChanged.AddListener(sliderActions[i]);
        }

        GameplayAudioPreferences.Local.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        GameplayAudioPreferences.Local.Changed -= Refresh;
        if (sliderActions == null) return;

        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].slider != null) rows[i].slider.onValueChanged.RemoveListener(sliderActions[i]);
        }

        sliderActions = null;
    }

    public void Refresh()
    {
        foreach (Row row in rows)
        {
            int level = GameplayAudioPreferences.Local.Level(row.category);
            if (row.slider != null) row.slider.SetValueWithoutNotify(level);
            if (row.valueText != null) row.valueText.text = level.ToString();
        }
    }
}
