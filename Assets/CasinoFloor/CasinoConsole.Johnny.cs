using System;
using UnityEngine;
using static CasinoLanguage;

public sealed partial class CasinoConsole
{
    static readonly (bool player, string zh, string en)[] conversation =
    {
        (false, "总算舍得从监控里抬头了？这赌场还没挂招牌，我就盯上了。",
            "Finally looked up from those cameras, huh? I had eyes on this place before the sign went up."),
        (true, "强尼·银手？你也来赌一把？",
            "Johnny Silverhand? Here to try your luck?"),
        (false, "看那边穿灰衣服的。刚输了半个月工资。你猜荒坂最宝贝他什么？",
            "See the guy in gray? Just blew half a month's pay. Guess what Arasaka wants most from him."),
        (true, "剩下那半个月？", "The other half?"),
        (false, "哈。是他按下加注之前，犹豫的那两秒。",
            "Ha. Those two seconds he hesitated before he raised."),
        (false, "每次跟注、弃牌、翻本的冲动，全记着呢。赌客掏钱，顺便教荒坂的 AI 怎么读懂人。",
            "Every call, every fold, every itch to win it back. People pay for the privilege of teaching Arasaka's AI how to read them."),
        (false, "DataKrash 把全球网络撕成了碎片。荒坂想再造个够狠的 AI，把碎片全攥在自己手里。",
            "DataKrash tore the global Net to shreds. Arasaka's building an AI mean enough to grab every last piece."),
        (false, "到时候，全世界想上网都得找荒坂拿号。猜猜谁能排第一？",
            "Then the whole world gets to ask Arasaka for a place in line. Guess who goes first."),
        (true, "那就把队伍解散。你想干什么？",
            "Let's cancel the line. What's the play?"),
        (false, "咱俩一起，把荒坂的数据中心炸上天。你出一万筹码，我出一个绝妙的名字。",
            "You and me, we blow Arasaka's data center sky-high. You bring ten thousand chips. I'll bring a hell of a name."),
        (false, "「出厂设置」。怎么样？他们最爱让人点同意了。",
            "Factory Reset. Catchy, right? They love making people click Accept.")
    };

    int johnnyLine;
    float lineAge;
    bool returning, purchaseFailed;
    Sprite johnnyPortrait;

    internal void BeginJohnny(CasinoSession session)
    {
        coverAge = -1f;
        returning = session.MetJohnny;
        johnnyLine = returning ? conversation.Length - 1 : 0;
        lineAge = 0;
        purchaseFailed = false;
        if (!johnnyPortrait) johnnyPortrait = Resources.Load<Sprite>("JohnnySilverhand");
    }

    internal void TickJohnny(CasinoSession session, float dt, bool advance)
    {
        if (coverAge >= 0) coverAge += dt;
        lineAge += dt;
        if (johnnyLine >= conversation.Length - 1) return;
        var line = conversation[johnnyLine];
        float duration = Chinese ? line.zh.Length * .115f : line.en.Length * .044f;
        float interval = Input.GetKey(KeyCode.Space) ? .28f : Mathf.Clamp(duration + .6f, 2.2f, 7f);
        if (!advance && lineAge < interval) return;
        johnnyLine++;
        lineAge = 0;
        if (johnnyLine == conversation.Length - 1) session.FinishJohnnyIntro();
    }

    void DrawJohnny(CasinoSession session, float width, float height, Action back)
    {
        const float w = 1000, h = 518;
        GUI.BeginGroup(new Rect((width - w) / 2, (height - h) / 2 + 5, w, h));
        try
        {
            PixelCasinoSkin.Frame(new Rect(0, 0, w - 4, h - 5), Slate);
            Fill(new Rect(0, 0, w - 4, 3), Rose);
            Text(new Rect(28, 13, 320, 21), T("Black Market").ToUpperInvariant(), 12, Rose, true);
            Text(new Rect(26, 35, 610, 45), "Johnny Silverhand", 32, Paper, true);
            if (Button(new Rect(838, 25, 130, 38), "Disconnect", Mist)) { back(); return; }
            Fill(new Rect(1, 91, w - 6, 1), Rule);
            var portrait = new Rect(24, 110, 242, 372);
            Fill(portrait, Ink);
            for (int i = 0; i < 6; i++)
                Fill(new Rect(39, 152 + i * 8, 210, 4), Rule);
            CasinoCharacterArt.DrawPortrait(new Rect(49, 121, 192, 361), johnnyPortrait);
            Border(portrait, Rule);
            Fill(new Rect(24, 110, 4, 45), Rose);

            if (johnnyLine == conversation.Length - 1)
            {
                DrawOffer(session);
                return;
            }
            int first = Mathf.Max(0, johnnyLine - 2);
            for (int i = first; i <= johnnyLine; ++i)
            {
                var entry = conversation[i];
                bool latest = i == johnnyLine;
                float y = 107 + 98 * (i - first) + (latest ? 8 * (1 - Mathf.Clamp01(lineAge / .15f)) : 0);
                Color accent = entry.player ? Jade : Rose;
                Fill(new Rect(293, y + 4, 3, 78), latest ? accent : Rule);
                string who = entry.player ? (Chinese ? "你" : "YOU") : T("Johnny Silverhand");
                Text(new Rect(310, y, 645, 21), who, 14, accent, true);
                string message = Chinese ? entry.zh : entry.en;
                Text(new Rect(310, y + 22, 652, 70), message, Chinese ? 20 : 18, latest ? Paper : Mist,
                    false, TextAnchor.UpperLeft, true);
            }
            Fill(new Rect(293, 405, 674, 1), Rule);
            if (Button(new Rect(293, 429, 219, 48), Chinese ? "下一句  [空格]" : "Next  [Space]", Jade))
                TickJohnny(session, 0, true);
        }
        finally { GUI.EndGroup(); }
    }

    Texture2D itemArt;
    float coverAge = -1f;

    void DrawOffer(CasinoSession session)
    {
        var last = conversation[conversation.Length - 1];
        string quote = Chinese ? last.zh : last.en;
        if (returning) quote = Chinese ? "一万筹码。今天打算让荒坂买单了？" : "Ten grand. Ready to stick Arasaka with the bill?";
        if (session.OwnsFactoryReset) quote = Chinese ? "成交。现在你也是荒坂的股东了。持有的是反对票。" :
            "Deal. You're an Arasaka shareholder now. That's your vote against management.";
        Text(new Rect(300, 104, 655, 67), quote, 21, Paper, false, TextAnchor.MiddleLeft, true);
        if (session.OwnsFactoryReset)
        {
            DrawFinalButton(session);
            return;
        }
        if (!itemArt) itemArt = Resources.Load<Texture2D>("FactoryReset");
        var item = new Rect(294, 183, 672, 174);
        Fill(item, Ink);
        Border(item, Rule);
        if (itemArt) GUI.DrawTexture(new Rect(300, 187, 248, 165), itemArt, ScaleMode.ScaleToFit);
        Fill(new Rect(563, 210, 2, 120), Rule);
        Text(new Rect(593, 224, 350, 27), Chinese ? "传奇" : "LEGENDARY", 17, Gold, true);
        Text(new Rect(592, 251, 369, 61), Chinese ? "核弹：【出厂设置】" : "Nuke: Factory Reset", 31, Paper, true);
        var offer = new Rect(294, 379, 672, 86);
        bool enough = session.Credits >= CasinoSession.FactoryResetPrice;
        bool hover = offer.Contains(Event.current.mousePosition);
        Fill(offer, enough ? (hover ? Paper : Gold) : Rule);
        string label = enough ? (Chinese ? "购买  /  10,000 筹码" : "BUY  /  10,000 CHIPS")
            : (Chinese ? "筹码不足  /  10,000" : "Need 10,000 chips");
        Text(offer, label, 27, enough ? Ink : Paper, true, TextAnchor.MiddleCenter);
        if (enough && lineAge > .25f && GUI.Button(offer, GUIContent.none, hitArea))
        {
            purchaseFailed = !session.BuyFactoryReset();
            if (!purchaseFailed) { returning = true; lineAge = 0; }
        }
        if (purchaseFailed) Text(new Rect(294, 470, 660, 23), session.SaveWarning, 15, Rose);
    }

    void DrawFinalButton(CasinoSession session)
    {
        var surface = new Rect(356, 231, 546, 194);
        PixelCasinoSkin.Frame(new Rect(320, 197, 618, 262), Ink);
        for (int i = 0; i < 25; i++)
        {
            Fill(new Rect(343 + 23*i, 212, 12, 7), Gold);
            Fill(new Rect(343 + 23*i, 438, 12, 7), Gold);
        }
        Fill(surface, new Color32(125, 24, 38, 255));
        bool open = coverAge >= .44f;
        var red = open && surface.Contains(Event.current.mousePosition) ? new Color32(255, 65, 60, 255) :
            new Color32(214, 38, 47, 255);
        float press = InEnding ? Mathf.Clamp01(phaseAge/.15f)*14 : 0;
        surface.y += press;
        Fill(new Rect(360, 234 + press, 538, 175), red);
        Fill(new Rect(367, 237 + press, 524, 6), Rose);
        Text(surface, Chinese ? "核弹发射" : "LAUNCH", 54, Color.white, true, TextAnchor.MiddleCenter);

        float angle = Mathf.SmoothStep(0, 1, Mathf.Clamp01(coverAge / .44f)) * 1.735f;
        float h = 212 * Mathf.Cos(angle);
        var glass = new Rect(346, 222 + Mathf.Min(h, 0), 566, Mathf.Abs(h));
        Fill(glass, new Color(.42f, .85f, .97f, .21f));
        Border(glass, Jade);
        for (int i = 0; i < 26; i++)
        {
            float x = 411 - 2*i;
            Fill(new Rect(x, glass.y + i * glass.height/26, 45, glass.height/26), new Color(.88f,1,1,.19f));
            Fill(new Rect(x+418, glass.y + i * glass.height/26, 17, glass.height/26), new Color(.88f,1,1,.21f));
        }
        Fill(new Rect(367, 219, 524, 6), Mist);
        if (!InEnding && lineAge > .3f && (coverAge < 0 || open) && GUI.Button(surface, GUIContent.none, hitArea))
        {
            if (!open) coverAge = 0;
            else if (session.StartEnding()) BeginEnding(false);
        }
        if (session.SaveWarning.Length > 0) Text(new Rect(320,465,600,25), session.SaveWarning, 15, Rose);
    }
}
