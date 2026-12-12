using UnityEngine;

internal sealed class CasinoSoundtrack
{
    readonly AudioClip[] tracks = new AudioClip[3];
    readonly AudioSource hall, market, office, pulse, dialogue;
    readonly AudioLowPassFilter wall;
    int index;
    float roomBlend, officeBlend, tension, muffled, dialogueBlend, tableBlend;
    bool talking;

    internal CasinoSoundtrack(GameObject host)
    {
        tracks[0] = Load("SpyGroove");
        tracks[1] = Load("AcidJazz");
        tracks[2] = Load("AcesHigh");
        hall = Source(host, "Hall", tracks[0], false);
        wall = hall.gameObject.AddComponent<AudioLowPassFilter>();
        wall.cutoffFrequency = 22000;
        market = Source(host, "Street", Load("Market"), true);
        office = Source(host, "Office", Load("Office"), true);
        pulse = Source(host, "Heartbeat", Load("Pulse"), true);
        dialogue = Source(host, "Conversation", Resources.Load<AudioClip>("JohnnyDialogue"), true);
        hall.Play();
    }

    static AudioClip Load(string name) => Resources.Load<AudioClip>("LobbyMusic/" + name);

    static AudioSource Source(GameObject host, string name, AudioClip clip, bool loop)
    {
        var child = new GameObject(name);
        child.transform.SetParent(host.transform, false);
        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = clip;
        source.loop = loop;
        source.volume = 0;
        return source;
    }

    internal void Conversation(bool enabled)
    {
        if (!dialogue || !dialogue.clip || talking == enabled) return;
        talking = enabled;
        if (enabled) dialogue.Play();
    }

    static void Layer(AudioSource source, float gain)
    {
        source.volume = gain * CasinoAudioSettings.Music;
        if (gain > 0 && !source.isPlaying && source.clip) source.Play();
        if (gain == 0 && source.isPlaying) source.Stop();
    }

    public void Mix(string zone, bool seated, bool danger)
    {
        if (!hall.isPlaying && !AudioListener.pause && Application.isFocused)
        {
            index = (index + 1) % tracks.Length;
            hall.clip = tracks[index];
            if (hall.clip) hall.Play();
        }
        float dt = Time.unscaledDeltaTime;
        float Fade(float value, bool on, float seconds) =>
            Mathf.MoveTowards(value, on ? 1f : 0f, dt / seconds);
        roomBlend = Fade(roomBlend, zone == CasinoNetwork.MarketZone, .85f);
        officeBlend = Fade(officeBlend, zone == "office", .85f);
        muffled = Fade(muffled, zone == "restroom", .55f);
        tableBlend = Fade(tableBlend, seated, .45f);
        tension = Fade(tension, danger, .45f);
        dialogueBlend = Fade(dialogueBlend, talking, .35f);
        float ambience = 1f - dialogueBlend;
        wall.cutoffFrequency = 22000f * Mathf.Pow(.027f, muffled);
        hall.volume = CasinoAudioSettings.Music * ambience * Mathf.Clamp01(1 - roomBlend - officeBlend)
            * (1 - .46f * tableBlend) * (1 - .5f * muffled) * (1 - .35f * tension);
        Layer(market, roomBlend * ambience * .8f);
        Layer(office, officeBlend * ambience * .75f);
        Layer(pulse, tension * ambience);
        Layer(dialogue, dialogueBlend);
    }
}
