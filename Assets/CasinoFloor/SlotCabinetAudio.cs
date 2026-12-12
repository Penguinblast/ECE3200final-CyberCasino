using UnityEngine;
using Feedback = SlotCabinetLights.Feedback;

// One instance per floor. Only these sources are ever stopped or pitch shifted here.
internal sealed class SlotCabinetAudio
{
    const float MechanicalGain = .58f, RollGain = .31f, ResultGain = .51f;
    const float FadeIn = .065f, FadeOut = .075f, StepFade = .075f;
    const float BusinessGain = .32f, BusinessInterval = 8f;
    const float PrintGain = .085f, PrintInterval = .65f;
    const float TransmissionGain = .24f, RelayGain = .31f;
    readonly AudioSource circuit;
    float circuitGain;
    static readonly float[] LatchPitch = { .94f, 1f, 1.07f };

    readonly SlotCabinetAnimation animation;
    readonly AudioSource mechanism, roller, result, printer;
    float nextPrintTime;
    float gain, nextBusinessTime, level, target;
    bool armed, rolling;

    internal SlotCabinetAudio(GameObject host, SlotCabinetLights lights, SlotPanelCircuits circuits = null)
    {
        var child = new GameObject("Slot cabinet audio");
        child.transform.SetParent(host.transform, false);
        mechanism = Channel(child);
        roller = Channel(child);
        result = Channel(child);
        printer = Channel(child);
        printer.clip = CasinoSfx.Clip(CasinoCue.SlotPrint);
        if (circuits != null)
        {
            circuit = Channel(child);
            CasinoSfx.Clip(CasinoCue.SlotPower);
            circuits.Transmission += () => CircuitSound(CasinoCue.SlotPower, TransmissionGain, 1);
            circuits.Relay += () => CircuitSound(CasinoCue.SlotLatch, RelayGain, 1.15f);
            circuits.Cancelled += circuit.Stop;
        }
        roller.loop = true;
        for (var cue = CasinoCue.SlotPull; cue <= CasinoCue.SlotJackpot; cue++)
            CasinoSfx.Clip(cue);
        roller.clip = CasinoSfx.Clip(CasinoCue.SlotRoll);

        animation = lights.Animation;
        animation.PlaybackStarted += BeginPlayback;
        animation.LeverStarted += () => { if (armed) Play(mechanism, CasinoCue.SlotPull); };
        animation.LeverReturning += Spring;
        animation.ReelsStarted += Roll;
        animation.ReelStopped += Latch;
        animation.AllReelsStopped += StopRoll;
        lights.ResultStarted += PlayResult;
        CasinoSfx.Clip(CasinoCue.SlotSecret);
        CasinoSfx.Clip(CasinoCue.SlotSecretFirst);
        lights.SecretStarted += first =>
        {
            StopRoll();
            gain = 1;
            Tick(0);
            armed = false;
            Play(result, first ? CasinoCue.SlotSecretFirst : CasinoCue.SlotSecret);
        };
    }

    static AudioSource Channel(GameObject host)
    {
        var source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        return source;
    }

    void CircuitSound(CasinoCue cue, float volume, float pitch)
    {
        circuit.Stop();
        circuitGain = volume;
        circuit.volume = volume * CasinoAudioSettings.Effects;
        Play(circuit, cue, pitch);
    }

    void BeginPlayback()
    {
        StopSpin();
        bool business = animation.Mode == SlotCabinetAnimation.Playback.BusinessDisplay;
        if (business && Time.unscaledTime < nextBusinessTime) return;
        if (business) nextBusinessTime = Time.unscaledTime + BusinessInterval;
        gain = business ? BusinessGain : 1;
        armed = true;
        Tick(0);
    }

    static void Play(AudioSource source, CasinoCue cue, float pitch = 1)
    {
        source.pitch = pitch;
        source.clip = CasinoSfx.Clip(cue);
        if (source.clip && source.volume > 0) source.Play();
    }

    void Spring()
    {
        if (armed) Play(mechanism, CasinoCue.SlotSpring);
    }

    void Roll()
    {
        if (!armed || !roller.clip) return;
        rolling = true;
        target = 1;
        roller.volume = 0;
        roller.Play();
    }

    void Latch(int index)
    {
        if (!armed) return;
        target = (2 - index) / 3f;
        Play(mechanism, CasinoCue.SlotLatch, LatchPitch[index]);
    }

    void PlayResult(Feedback feedback)
    {
        if (!armed) return;
        armed = false;
        switch (feedback)
        {
            case Feedback.Miss: Play(result, CasinoCue.SlotMiss); break;
            case Feedback.Return: Play(result, CasinoCue.SlotReturn); break;
            case Feedback.Win: Play(result, CasinoCue.SlotWin); break;
            case Feedback.BigWin: Play(result, CasinoCue.SlotBigWin); break;
            case Feedback.Jackpot: Play(result, CasinoCue.SlotJackpot); break;
        }
    }

    internal void Print()
    {
        if (Time.unscaledTime < nextPrintTime || !printer.clip) return;
        printer.volume = PrintGain * CasinoAudioSettings.Effects;
        if (printer.volume <= 0) return;
        nextPrintTime = Time.unscaledTime + PrintInterval;
        printer.Play();
    }

    internal void Tick(float dt)
    {
        if (printer.isPlaying) printer.volume = PrintGain * CasinoAudioSettings.Effects;
        if (circuit && circuit.isPlaying) circuit.volume = circuitGain * CasinoAudioSettings.Effects;
        if (gain == 0) return;
        float master = gain * CasinoAudioSettings.Effects;
        mechanism.volume = master * MechanicalGain;
        result.volume = master * ResultGain;
        if (!rolling) return;
        level = Mathf.MoveTowards(level, target, dt / (target > level ? FadeIn : 3 * StepFade));
        float release = Mathf.Clamp01(animation.RollSecondsLeft / FadeOut);
        roller.volume = master * RollGain * level * release;
    }

    void StopRoll()
    {
        rolling = false;
        level = target = 0;
        if (roller) roller.Stop();
    }

    void StopSpin()
    {
        armed = false;
        gain = 0;
        StopRoll();
        if (mechanism) mechanism.Stop();
        if (result) result.Stop();
    }

    internal void Stop()
    {
        StopSpin();
        if (printer) printer.Stop();
        if (circuit) circuit.Stop();
        nextPrintTime = 0;
    }
}
