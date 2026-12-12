using UnityEngine;
using UnityEngine.UI;
using static CasinoLanguage;

internal sealed partial class CasinoRewardView
{
    RectTransform payoutRoot, rewardPanel;
    readonly RectTransform[] tokens = new RectTransform[36];
    Text payoutTitle, payoutValue, breakdown, wallet;
    AudioSource coinSource;
    static AudioClip coinSound;
    static Sprite chip;
    float payoutStart;
    int amount, balance, count, lastTick;

    void InitPayout(RectTransform panel)
    {
        rewardPanel = panel;
        payoutRoot = Place((RectTransform)canvas.transform, "Settlement", 0, 0, 1280, 720);
        payoutRoot.anchorMin = payoutRoot.anchorMax = payoutRoot.pivot = Vector2.one * .5f;
        var center = Fill(payoutRoot, "Receipt", 140, 190, 1000, 340, Ink).rectTransform;
        Fill(center, "Receipt rail", 0, 0, 1000, 4, Gold);
        payoutTitle = Label(center, "Personal income", 20, 26, 960, 46, 23, Jade, TextAnchor.MiddleCenter);
        payoutValue = Label(center, "Payout", 20, 78, 960, 114, 82, Gold, TextAnchor.MiddleCenter);
        payoutValue.rectTransform.pivot = Vector2.one * .5f;
        payoutValue.rectTransform.anchoredPosition = new Vector2(500, -135);
        breakdown = Label(center, "Sources", 20, 263, 960, 60, 19, Paper, TextAnchor.MiddleCenter);
        breakdown.resizeTextForBestFit = true;
        breakdown.resizeTextMinSize = 14;
        breakdown.resizeTextMaxSize = 19;
        var account = Fill(payoutRoot, "Balance", 983, 24, 265, 58, Slate).rectTransform;
        Fill(account, "Balance accent", 0, 0, 4, 58, Gold);
        wallet = Label(account, "Credits", 8, 0, 250, 58, 22, Gold, TextAnchor.MiddleCenter);
        if (!chip) chip = ChipSprite();
        for (int i = 0; i < tokens.Length; i++)
        {
            var token = Fill(payoutRoot, "Chip", 0, 0, 32, 32, Color.white);
            token.sprite = chip;
            tokens[i] = token.rectTransform;
            tokens[i].pivot = Vector2.one * .5f;
        }
        coinSource = payoutRoot.gameObject.AddComponent<AudioSource>();
        coinSource.playOnAwake = false;
        if (!coinSound) coinSound = Chime();
        payoutRoot.gameObject.SetActive(false);
    }

    void BeginPayout(CasinoSession session)
    {
        amount = session.PayoutAmount;
        if (amount <= 0) return;
        balance = session.Credits;
        count = amount >= 1000 ? 36 : amount >= 500 ? 26 : amount >= 200 ? 18 :
            amount >= 100 ? 12 : amount >= 50 ? 8 : 4;
        payoutTitle.text = amount >= 1000 ? (Chinese ? "大满贯" : "JACKPOT") :
            (Chinese ? "本局入账" : "YOUR PAYOUT");
        payoutValue.text = "+" + amount.ToString("N0");
        breakdown.text = session.PayoutBreakdown + "\n" + (Chinese ? "赌场净收益  " : "House net  ") +
            session.PayoutHouse.ToString("+#,0;-#,0;0");
        lastTick = -1;
        payoutStart = Time.unscaledTime;
        previousRun = null;
        rewardPanel.gameObject.SetActive(false);
        payoutRoot.gameObject.SetActive(true);
        for (int i = 0; i < tokens.Length; i++) tokens[i].gameObject.SetActive(i < count);
    }

    void EndPayout()
    {
        if (!payoutRoot.gameObject.activeSelf) return;
        payoutRoot.gameObject.SetActive(false);
        rewardPanel.gameObject.SetActive(true);
    }

    bool AnimatePayout()
    {
        float t = Time.unscaledTime - payoutStart;
        if (t >= 2.05f || (t > .12f && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space))))
        {
            EndPayout();
            return false;
        }
        float impact = Mathf.Clamp01(1f - t * 3f);
        payoutValue.rectTransform.localScale = Vector3.one * (1f + impact * .24f);
        payoutRoot.anchoredPosition = amount >= 500 ? new Vector2(Mathf.Sin(t * 83f), Mathf.Sin(t * 64f)) * impact * 5f : Vector2.zero;
        int landed = 0;
        for (int i = 0; i < count; i++)
        {
            float order = (float)i / (count - 1);
            float drop = Mathf.Clamp01((t - order * .32f) / .28f);
            float fly = Mathf.Clamp01((t - .71f - order * .55f) / .47f);
            var token = tokens[i];
            if (fly >= 1f)
            {
                token.gameObject.SetActive(false);
                landed++;
                continue;
            }
            int stacks = Mathf.Min(count, 9);
            float x = 640f + (i % stacks - (stacks - 1) * .5f) * 36f;
            float y = -423f + i / stacks * 8f + (1f - drop * drop) * (count >= 18 ? 480 : 55);
            var pos = Vector2.Lerp(new Vector2(x, y), new Vector2(1014, -53), fly);
            pos.y += 4f * fly * (1f - fly) * (80f + i % 5 * 10f);
            token.anchoredPosition = pos;
            token.localRotation = Quaternion.Euler(0, 0, 360 * fly + 180 * drop);
            token.localScale = Vector3.one * Mathf.Min(1f, drop * 4f) * (1f - .45f * fly);
        }
        if (landed != lastTick)
        {
            int tick = landed * 6 / count;
            if (lastTick < 0 || tick > lastTick * 6 / count)
            {
                coinSource.pitch = .84f + tick * .09f;
                coinSource.PlayOneShot(coinSound, CasinoAudioSettings.Effects * .22f);
            }
            lastTick = landed;
            long value = balance - (long)amount + (long)amount * landed / count;
            wallet.text = F("CREDITS  {0}", value.ToString("N0"));
        }
        return true;
    }

    static Sprite ChipSprite()
    {
        var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
        {
            float dx = Mathf.Abs(x - 7.5f), dy = Mathf.Abs(y - 7.5f);
            float r = dx * dx + dy * dy;
            bool stripe = dx < 1 || dy < 1 || Mathf.Abs(dx - dy) < 1;
            texture.SetPixel(x, y, r > 62 ? Color.clear : r > 47 || (r > 15 && r < 24) ? Ink :
                r > 15 && stripe ? Paper : y < 5 ? new Color32(196, 106, 25, 255) : Gold);
        }
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, 16, 16), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
    }

    static AudioClip Chime()
    {
        const int rate = 24000;
        var samples = new float[rate / 5];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / rate;
            float phase = 2 * Mathf.PI * t * 1100f;
            samples[i] = Mathf.Min(1f, t * 450f) * Mathf.Exp(-27f * t) *
                (.6f * Mathf.Sin(phase) + .25f * Mathf.Sin(phase * 2.41f) + .15f * Mathf.Sin(phase * 3.12f));
        }
        var clip = AudioClip.Create("Casino chips", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
