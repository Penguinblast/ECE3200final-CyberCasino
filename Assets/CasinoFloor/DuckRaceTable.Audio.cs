using UnityEngine;

internal sealed partial class DuckRaceTable
{
    AudioClip startSound, raceSound, winSound;
    AudioSource effectsAudio, raceAudio;
    GameObject audioHost;
    bool interactionPaused, raceSoundPaused;

    void EnsureAudio()
    {
        if (!Application.isPlaying || audioHost != null) return;

        audioHost = new GameObject("Duck race audio");
        effectsAudio = audioHost.AddComponent<AudioSource>();
        effectsAudio.playOnAwake = false;
        effectsAudio.spatialBlend = 0f;
        effectsAudio.volume = 1f;

        raceAudio = audioHost.AddComponent<AudioSource>();
        raceAudio.playOnAwake = false;
        raceAudio.spatialBlend = 0f;
        raceAudio.loop = true;
        raceAudio.volume = .58f * CasinoAudioSettings.Effects;

        startSound = Resources.Load<AudioClip>("DuckRace/DuckRaceStart");
        raceSound = Resources.Load<AudioClip>("DuckRace/DuckRaceRun");
        winSound = Resources.Load<AudioClip>("DuckRace/DuckRaceWin");
        raceAudio.clip = raceSound;
    }

    void PlayStartSound()
    {
        EnsureAudio();
        if (effectsAudio && startSound)
            effectsAudio.PlayOneShot(startSound, .8f * CasinoAudioSettings.Effects);
    }

    void StartRaceSound()
    {
        EnsureAudio();
        if (!raceAudio || !raceSound) return;

        StopRaceSound();
        raceAudio.clip = raceSound;
        raceAudio.volume = .58f * CasinoAudioSettings.Effects;
        raceAudio.Play();
        ApplyRaceAudioPause();
    }

    void StopRaceSound()
    {
        raceSoundPaused = false;
        if (raceAudio) raceAudio.Stop();
    }

    void PlayWinSound()
    {
        StopRaceSound();
        EnsureAudio();
        if (effectsAudio && winSound)
            effectsAudio.PlayOneShot(winSound, .85f * CasinoAudioSettings.Effects);
    }

    internal void SetAudioPaused(bool paused)
    {
        interactionPaused = paused;
        ApplyRaceAudioPause();
    }

    void ApplyRaceAudioPause()
    {
        if (!raceAudio) return;

        raceAudio.volume = .58f * CasinoAudioSettings.Effects;
        if (interactionPaused || HasInspection)
        {
            if (!raceSoundPaused && raceAudio.isPlaying)
            {
                raceAudio.Pause();
                raceSoundPaused = true;
            }
        }
        else if (raceSoundPaused)
        {
            raceAudio.UnPause();
            raceSoundPaused = false;
        }
    }

    void CloseAudio()
    {
        interactionPaused = false;
        raceSoundPaused = false;
        if (audioHost) Object.Destroy(audioHost);
        audioHost = null;
        effectsAudio = null;
        raceAudio = null;
        startSound = raceSound = winSound = null;
    }
}
