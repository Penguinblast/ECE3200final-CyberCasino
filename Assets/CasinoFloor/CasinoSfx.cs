using UnityEngine;

internal enum CasinoCue
{
    KeyHit, KeyCharge, KeyRelease, QteSuccess, QteMiss,
    CardDeal, CardDealAlt, CardFlip, CardCut, CardShuffle, CardSwap,
    DiceShake, DiceShakeAlt, DiceRoll, DiceSwap,
    ChipTap, Switch, Mechanism, Magnet,
    RaceStart, RaceCheer, MarbleLaunch, MarblePin, MarbleRail, MarbleLand,
    SlotPull, SlotSpring, SlotRoll, SlotLatch, SlotMiss, SlotReturn, SlotWin, SlotBigWin, SlotJackpot,
    SlotPrint, SlotPower, SlotSecret, SlotSecretFirst
}

internal static class CasinoSfx
{
    static readonly AudioClip[] Clips = new AudioClip[System.Enum.GetValues(typeof(CasinoCue)).Length];
    static AudioSource source;
    static bool alternateCard;

    internal static void DealCard()
    {
        alternateCard = !alternateCard;
        Play(alternateCard ? CasinoCue.CardDeal : CasinoCue.CardDealAlt, .56f);
    }

    internal static AudioClip Clip(CasinoCue cue)
    {
        int index = (int)cue;
        if (!Clips[index]) Clips[index] = Resources.Load<AudioClip>("CasinoSfx/" + cue);
        return Clips[index];
    }

    internal static void Play(CasinoCue cue, float gain)
    {
        if (!Application.isPlaying) return;
        float volume = gain * CasinoAudioSettings.Effects;
        if (volume <= 0) return;

        var clip = Clip(cue);
        if (!clip) return;

        if (!source)
        {
            source = new GameObject("Casino sound effects").AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
        }
        source.PlayOneShot(clip, volume);
    }
}
