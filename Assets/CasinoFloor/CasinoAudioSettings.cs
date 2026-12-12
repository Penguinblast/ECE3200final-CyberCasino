using UnityEngine;

internal static class CasinoAudioSettings
{
    const string EffectsKey = "casino.audio.effects";
    const string MusicKey = "casino.audio.music";
    static AudioSource musicSource;
    static CasinoSoundtrack soundtrack;

    internal static void Attach(CasinoSoundtrack current)
    {
        musicSource = null;
        soundtrack = current;
    }

    internal static float Effects
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1f));
        set
        {
            if (value != Effects) PlayerPrefs.SetFloat(EffectsKey, value);
        }
    }

    static float musicGain = 1;
    internal static void SetMusicGain(float gain)
    {
        musicGain = Mathf.Clamp01(gain);
        if (musicSource) musicSource.volume = Music * musicGain;
    }

    internal static float Music
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, .15f));
        set
        {
            if (value != Music) PlayerPrefs.SetFloat(MusicKey, value);
            if (musicSource) musicSource.volume = value * musicGain;
        }
    }

    internal static void StartMusic(GameObject host, string resourceName = "CasinoAmbience")
    {
        var clip = Resources.Load<AudioClip>(resourceName);
        if (!clip) return;
        soundtrack = null;
        musicSource = host.AddComponent<AudioSource>();
        musicSource.clip = clip;
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.volume = Music;
        musicSource.Play();
    }

    internal static void BeginConversation() => soundtrack?.Conversation(true);
    internal static void EndConversation() => soundtrack?.Conversation(false);

    internal static void Save() => PlayerPrefs.Save();
}
