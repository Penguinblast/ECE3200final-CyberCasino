using UnityEngine;

internal static class CasinoAudioSettings
{
    const string EffectsKey = "casino.audio.effects";
    const string MusicKey = "casino.audio.music";
    static AudioSource musicSource;
    static AudioClip previousMusic;
    static int previousSample;

    internal static float Effects
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1f));
        set
        {
            if (value != Effects) PlayerPrefs.SetFloat(EffectsKey, value);
        }
    }

    internal static float Music
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, .15f));
        set
        {
            if (value != Music) PlayerPrefs.SetFloat(MusicKey, value);
            if (musicSource) musicSource.volume = value;
        }
    }

    internal static void StartMusic(GameObject host, string resourceName = "CasinoAmbience")
    {
        var clip = Resources.Load<AudioClip>(resourceName);
        if (!clip) return;
        previousMusic = null;
        musicSource = host.AddComponent<AudioSource>();
        musicSource.clip = clip;
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.volume = Music;
        musicSource.Play();
    }

    internal static void BeginConversation()
    {
        if (!musicSource || previousMusic) return;
        var clip = Resources.Load<AudioClip>("JohnnyDialogue");
        if (!clip) return;
        previousMusic = musicSource.clip;
        previousSample = musicSource.timeSamples;
        musicSource.Stop();
        musicSource.clip = clip;
        musicSource.Play();
    }

    internal static void EndConversation()
    {
        if (!musicSource || !previousMusic) return;
        musicSource.Stop();
        musicSource.clip = previousMusic;
        previousMusic = null;
        musicSource.timeSamples = Mathf.Clamp(previousSample, 0, musicSource.clip.samples - 1);
        musicSource.Play();
    }

    internal static void Save() => PlayerPrefs.Save();
}
