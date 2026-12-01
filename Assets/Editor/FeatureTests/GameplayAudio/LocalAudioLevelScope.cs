using System;
using UnityEngine;

internal sealed class LocalAudioLevelScope : IDisposable
{
    private readonly GameplayAudioCategory category;
    private readonly string key;
    private readonly bool hadKey;
    private readonly int original;

    public LocalAudioLevelScope(GameplayAudioCategory category)
    {
        this.category = category;
        key = $"CounterAttack.Audio.{category}.Level";
        hadKey = PlayerPrefs.HasKey(key);
        original = GameplayAudioPreferences.Local.Level(category);
    }

    public void Dispose()
    {
        GameplayAudioPreferences.Local.SetLevel(category, original);
        if (!hadKey)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
