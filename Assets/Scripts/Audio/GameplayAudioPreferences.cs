using System;
using UnityEngine;

/// <summary>Device-local preferences only; never serialized into a match save.</summary>
public sealed class GameplayAudioPreferences
{
    public static GameplayAudioPreferences Local { get; } = new GameplayAudioPreferences();
    public event Action Changed;
    private readonly string prefix;

    public GameplayAudioPreferences(string keyPrefix = "CounterAttack.Audio.") => prefix = keyPrefix;
    private string Key(GameplayAudioCategory category, string suffix) => prefix + category + suffix;
    public const int MaximumLevel = 10;
    public const int DefaultLevel = 8;

    public int Level(GameplayAudioCategory category)
    {
        string levelKey = Key(category, ".Level");
        if (PlayerPrefs.HasKey(levelKey))
            return Mathf.Clamp(PlayerPrefs.GetInt(levelKey), 0, MaximumLevel);

        string enabledKey = Key(category, ".Enabled");
        if (!PlayerPrefs.HasKey(enabledKey)) return DefaultLevel;
        return PlayerPrefs.GetInt(enabledKey) == 0 ? 0 : MaximumLevel;
    }

    public bool Enabled(GameplayAudioCategory category) => Level(category) > 0;

    public float Gain(GameplayAudioCategory category) =>
        GameplayAudioConfig.CategoryVolume(category) * (Level(category) / (float)MaximumLevel);

    public void SetLevel(GameplayAudioCategory category, int level)
    {
        PlayerPrefs.SetInt(Key(category, ".Level"), Mathf.Clamp(level, 0, MaximumLevel));
        Save();
    }

    public void SetEnabled(GameplayAudioCategory category, bool enabled) =>
        SetLevel(category, enabled ? MaximumLevel : 0);

    private void Save()
    {
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
