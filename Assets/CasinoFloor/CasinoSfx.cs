using UnityEngine;

internal enum CasinoCue
{
    KeyHit, KeyCharge, KeyRelease, QteSuccess, QteMiss,
    CardDeal, CardDealAlt, CardFlip, CardCut, CardShuffle, CardSwap,
    DiceShake, DiceShakeAlt, DiceRoll, DiceSwap,
    ChipTap, Switch, Mechanism, Magnet,
    RaceStart, RaceCheer, MarbleLaunch, MarblePin, MarbleRail, MarbleLand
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

    internal static void Play(CasinoCue cue, float gain)
    {
        if (!Application.isPlaying) return;
        float volume = gain * CasinoAudioSettings.Effects;
        if (volume <= 0) return;

        int index = (int)cue;
        var clip = Clips[index];
        if (!clip) Clips[index] = clip = Resources.Load<AudioClip>("CasinoSfx/" + cue);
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
