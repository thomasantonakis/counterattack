using System;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Category("AudioVolumeSliders")]
public sealed class AudioVolumeSliderTests
{
    [TestCase(-1, 8)]
    [TestCase(0, 0)]
    [TestCase(1, 10)]
    public void ReadsLegacyToggleOrDefaultAndPersistsIndependentLevel(int legacy, int expected)
    {
        string prefix = "CounterAttack.Audio.Test." + Guid.NewGuid() + ".";
        const GameplayAudioCategory channel = GameplayAudioCategory.Game;
        string legacyKey = prefix + channel + ".Enabled";
        string levelKey = prefix + channel + ".Level";
        var preferences = new GameplayAudioPreferences(prefix);
        try
        {
            if (legacy >= 0) PlayerPrefs.SetInt(legacyKey, legacy);

            Assert.That(preferences.Level(channel), Is.EqualTo(expected));
            Assert.That(preferences.Gain(channel), Is.EqualTo(GameplayAudioConfig.CategoryVolume(channel) * (expected / 10f)));

            preferences.SetLevel(channel, 4);
            var reloaded = new GameplayAudioPreferences(prefix);
            Assert.That(reloaded.Level(channel), Is.EqualTo(4));
            Assert.That(reloaded.Gain(channel), Is.EqualTo(GameplayAudioConfig.CategoryVolume(channel) * 0.4f));
            Assert.That(reloaded.Level(GameplayAudioCategory.Music), Is.EqualTo(8));
            Assert.That(reloaded.Level(GameplayAudioCategory.Stadium), Is.EqualTo(8));
        }
        finally
        {
            PlayerPrefs.DeleteKey(levelKey);
            PlayerPrefs.DeleteKey(legacyKey);
            PlayerPrefs.Save();
        }
    }

    [Test]
    public void ChangingSliderUpdatesSharedGainAndBothViews()
    {
        const GameplayAudioCategory channel = GameplayAudioCategory.Music;
        using var musicLevel = new LocalAudioLevelScope(channel);
        var root = new GameObject("Isolated volume views");
        root.SetActive(false);
        var first = CreateView(root.transform, channel);
        var second = CreateView(root.transform, channel);
        var enable = typeof(GameplayAudioSettingsView).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
        var disable = typeof(GameplayAudioSettingsView).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
        var preferences = GameplayAudioPreferences.Local;
        int changes = 0;
        Action changed = () => changes++;
        preferences.Changed += changed;

        try
        {
            preferences.SetLevel(channel, 8);
            changes = 0;
            enable.Invoke(first, null);
            enable.Invoke(second, null);
            Assert.That(first.rows[0].valueText.text, Is.EqualTo("8"));
            Assert.That(changes, Is.Zero);

            first.rows[0].slider.value = 3;
            Assert.That(preferences.Gain(channel), Is.EqualTo(GameplayAudioConfig.CategoryVolume(channel) * 0.3f));
            Assert.That(first.rows[0].valueText.text, Is.EqualTo("3"));
            Assert.That(second.rows[0].valueText.text, Is.EqualTo("3"));
            Assert.That(second.rows[0].slider.value, Is.EqualTo(3));
            Assert.That(changes, Is.EqualTo(1));

            second.rows[0].slider.value = 0;
            Assert.That(preferences.Gain(channel), Is.Zero);
            Assert.That(first.rows[0].valueText.text, Is.EqualTo("0"));
            Assert.That(changes, Is.EqualTo(2));

            disable.Invoke(first, null);
            first.rows[0].slider.value = 10;
            Assert.That(preferences.Level(channel), Is.Zero);
        }
        finally
        {
            disable.Invoke(first, null);
            disable.Invoke(second, null);
            preferences.Changed -= changed;
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static GameplayAudioSettingsView CreateView(Transform parent, GameplayAudioCategory channel)
    {
        var sliderObject = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderObject.transform.SetParent(parent);
        var valueObject = new GameObject("Value", typeof(RectTransform), typeof(TextMeshProUGUI));
        valueObject.transform.SetParent(sliderObject.transform);
        var slider = sliderObject.GetComponent<Slider>();
        slider.maxValue = 10;
        slider.wholeNumbers = true;
        var view = sliderObject.AddComponent<GameplayAudioSettingsView>();
        view.rows = new[] { new GameplayAudioSettingsView.Row
        {
            category = channel,
            slider = slider,
            valueText = valueObject.GetComponent<TMP_Text>()
        } };
        return view;
    }
}
