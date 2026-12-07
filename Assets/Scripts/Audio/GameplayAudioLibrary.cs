using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Counter Attack/Gameplay Audio Library")]
public sealed class GameplayAudioLibrary : ScriptableObject
{
    [Serializable]
    public sealed class Pool
    {
        public GameplayAudioPool kind;
        public AudioClip[] clips = Array.Empty<AudioClip>();
    }

    [Tooltip("Assign cleared/licensed clips here. Empty pools intentionally stay silent.")]
    public Pool[] pools = Array.Empty<Pool>();

    [Serializable]
    public sealed class ClipLevel
    {
        public AudioClip clip;
        public float gain = 1f;
    }

    public ClipLevel[] crowdClipLevels = Array.Empty<ClipLevel>();

    public float CrowdClipGain(AudioClip clip)
    {
        foreach (ClipLevel level in crowdClipLevels)
            if (level != null && level.clip == clip) return level.gain;
        return 1f;
    }

    public AudioClip[] Get(GameplayAudioPool kind)
    {
        foreach (Pool pool in pools)
            if (pool != null && pool.kind == kind)
                return pool.clips ?? Array.Empty<AudioClip>();
        return Array.Empty<AudioClip>();
    }
}
