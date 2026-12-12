using System;
using UnityEngine;

internal sealed partial class NeonShuttleTable
{
    enum Cue { Launch, Motor, GateClear, Delay, GateClosed, Inspection, Purge, Void, Finish, Warning, Slide, Crash, Failure, Interference,
        ForceActivate, ForceLock, ForceWarning, Thump, Scrape, Stall }
    const int ForceWarningTick = NeonShuttleGame.CrossingTicks * 52 / 100;
    const int ApproachWarningTick = NeonShuttleGame.CrossingTicks * 55 / 100;

    GameObject audioHost;
    AudioSource effectsAudio, motorAudio, chimeAudio;
    AudioClip[] clips;
    bool audioSuspended, sourcesPaused, forceWarningPlayed;

    void EnsureAudio()
    {
        if (!Application.isPlaying || audioHost) return;

        audioHost = new GameObject("Neon Shuttle audio");
        effectsAudio = CreateAudioSource();
        motorAudio = CreateAudioSource();
        chimeAudio = CreateAudioSource();
        motorAudio.loop = true;
        var names = Enum.GetNames(typeof(Cue));
        clips = new AudioClip[names.Length];
        for (int i = 0; i < names.Length; i++)
            clips[i] = Resources.Load<AudioClip>("NeonShuttle/" + names[i]);
        motorAudio.clip = clips[(int)Cue.Motor];
    }

    AudioSource CreateAudioSource()
    {
        var source = audioHost.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }

    void PlayCue(Cue cue)
    {
        if (audioSuspended || paused) return;
        EnsureAudio();
        if (!effectsAudio || !clips[(int)cue]) return;

        ApplyAudioPause();
        if (cue == Cue.Inspection || cue == Cue.Purge || cue == Cue.Void) effectsAudio.Stop();
        float gain = cue == Cue.Crash || (int)cue >= (int)Cue.Thump ? ImpactGain :
            cue == Cue.GateClosed ? .54f : 1;
        effectsAudio.PlayOneShot(clips[(int)cue], gain);
    }

    void PlayStepAudio(NeonShuttlePhase previousPhase, int clearedGates)
    {
        if (previousPhase == NeonShuttlePhase.Preparing && game.Phase == NeonShuttlePhase.Running)
        {
            PlayCue(Cue.Launch);
            return;
        }

        if (previousPhase != NeonShuttlePhase.Running) return;

        if (game.Phase == NeonShuttlePhase.Running)
        {
            if (game.IsGateForcedClosed(game.CurrentGateNumber))
            {
                PlayForceWarningIfDue();
            }
            else if (game.PhaseTicks == ApproachWarningTick) PlayCue(Cue.Warning);
        }
        if (game.ClearedGateCount <= clearedGates) return;

        if (chimeAudio && clips[(int)Cue.GateClear] && !audioSuspended && !sourcesPaused)
        {
            chimeAudio.pitch = Mathf.Pow(2, (game.ClearedGateCount - 1) * 2 / 12f);
            chimeAudio.PlayOneShot(clips[(int)Cue.GateClear]);
        }
        if (game.Phase == NeonShuttlePhase.Completed) PlayCue(Cue.Finish);
    }

    void PlayForceWarningIfDue()
    {
        if (forceWarningPlayed || game.PhaseTicks < ForceWarningTick) return;
        forceWarningPlayed = true;
        PlayCue(Cue.ForceWarning);
    }

    float motorGain;
    bool motorStarted;

    void UpdateMotor()
    {
        if (State == null || paused || audioSuspended) return;
        bool finished = State.Phase == NeonShuttlePhase.Completed;
        if (feedback.Hit || State.HasInspection || State.Phase == NeonShuttlePhase.Voided ||
            (finished && feedback.PassAge >= .27f))
        {
            StopMotor();
            return;
        }
        EnsureAudio();
        if (!motorAudio || !motorAudio.clip) return;
        float rev = Driving ? 1 : Mathf.Max(Mathf.SmoothStep(0, .84f, Charge),
            feedback.Passed == 0 ? 0 : 1 - Mathf.SmoothStep(0, 1, feedback.PassAge / .27f));
        float pulse = Boost;
        float release = finished ? Mathf.Clamp01(1 - feedback.PassAge / .27f) : 1;
        motorGain = (.14f + rev * .4f + pulse * .14f) * release;
        motorAudio.pitch = .68f + rev * .60f + Launch * .10f + pulse * .18f +
            .018f * Mathf.Sin(DriveClock * 12);
        ApplyAudioPause();
        if (motorStarted || sourcesPaused) return;
        motorAudio.Play();
        motorStarted = true;
    }

    void StopMotor()
    {
        if (motorAudio && motorStarted) motorAudio.Stop();
        motorStarted = false;
    }

    internal void SetAudioPaused(bool suspended)
    {
        audioSuspended = suspended;
        ApplyAudioPause();
    }

    void ApplyAudioPause()
    {
        if (!audioHost) return;

        float volume = CasinoAudioSettings.Effects;
        effectsAudio.volume = .85f * volume;
        chimeAudio.volume = .70f * volume;
        motorAudio.volume = motorGain * volume;
        bool shouldPause = audioSuspended || paused;
        if (sourcesPaused == shouldPause) return;

        sourcesPaused = shouldPause;
        if (sourcesPaused)
        {
            effectsAudio.Pause();
            motorAudio.Pause();
            chimeAudio.Pause();
        }
        else
        {
            effectsAudio.UnPause();
            motorAudio.UnPause();
            chimeAudio.UnPause();
        }
    }

    bool musicDucked;
    void SetCrashMusic(float gain)
    {
        musicDucked = gain < 1;
        CasinoAudioSettings.SetMusicGain(gain);
    }

    void StopRoundAudio()
    {
        if (musicDucked) SetCrashMusic(1);
        if (effectsAudio) effectsAudio.Stop();
        if (chimeAudio) chimeAudio.Stop();
        StopMotor();
        sourcesPaused = false;
        forceWarningPlayed = false;
    }

    void CloseAudio()
    {
        StopRoundAudio();
        if (audioHost) UnityEngine.Object.Destroy(audioHost);
        audioHost = null;
        effectsAudio = motorAudio = chimeAudio = null;
        clips = null;
        audioSuspended = false;
    }
}
