using UnityEngine;
using static CasinoLanguage;

public sealed partial class CasinoConsole
{
    static readonly string[] endingZh =
    {
        "2027年，荒坂公司的数据中心。这里对外的说法一直是用于维护世界网络体系，抵御流窜AI攻击，没人知道他们在做多么可怕的东西——一个足以垄断全球网络的AI新王。",
        "可惜，智能再高，也怕战术核弹。荒坂引以为傲的人工智能、价值数千亿的服务器，以及他们统治世界的野心，在短短几秒内被恢复了出厂设置。",
        "那一天，全球都陷入了短暂的混乱。有人称你为恐怖分子，有人称你为传奇人物。而夜之城的赌客们，只是庆幸自己欠荒坂的筹码不用还了。",
        "「喂，V……哦，抱歉，叫错人了。」\n强尼点燃了一支烟。\n「怎么样，伙计？这把肯定够你的名字进来生酒吧了！」\n「对了，你的名字是什么来着？」"
    };
    static readonly string[] endingEn =
    {
        "2027. Arasaka Data Center. Officially, it kept the global Net running and rogue AIs at bay. Nobody knew what they were building inside. A new AI king powerful enough to claim the entire Net.",
        "Too bad even the smartest AI can't outwit a tactical nuke. In seconds, Arasaka's prized AI, hundreds of billions in servers and its dreams of world domination all got a factory reset.",
        "For a few moments that day, the whole world went haywire. Some called you a terrorist. Others called you a legend. The gamblers of Night City were just glad they didn't owe Arasaka another chip.",
        "“Hey, V… Oh, sorry. Wrong name.”\nJohnny lit a cigarette.\n“Hell of a play, choom. That'll get your name on the menu at the Afterlife!”\n“Remind me, what was your name again?”"
    };

    enum Finale { None, Flash, Comic, Signature, Done }
    Finale finale;
    int panelCount;
    float phaseAge;
    Texture2D endingArt;
    string legend = "";
    GUIStyle entryStyle;
    bool focusName;
    internal bool InEnding => finale != Finale.None;
    internal bool EndingDone => finale == Finale.Done;

    internal void BeginEnding(bool resume)
    {
        endingArt = Resources.Load<Texture2D>("EndingOne");
        finale = resume ? Finale.Comic : Finale.Flash;
        phaseAge = 0;
        panelCount = 1;
        // Keep Johnny's track running through the comic and signature.
        if (resume) CasinoAudioSettings.BeginConversation();
    }

    internal void TickEnding(float dt, bool advance)
    {
        phaseAge += dt;
        if (finale == Finale.Flash && phaseAge >= 2.6f)
        {
            finale = Finale.Comic;
            phaseAge = 0;
        }
        else if (finale == Finale.Comic && phaseAge >= .38f && (advance || (panelCount < 4 && phaseAge >= 6f)))
        {
            phaseAge = 0;
            if (panelCount < 4) panelCount++;
            else
            {
                finale = Finale.Signature;
                focusName = true;
                Input.imeCompositionMode = IMECompositionMode.On;
            }
        }
    }

    internal void DrawEnding(CasinoSession session)
    {
        EnsureStyles();
        Matrix4x4 original = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
        if (scale <= 0) return;
        Fill(new Rect(0, 0, Screen.width, Screen.height), Color.black);
        var offset = new Vector3((Screen.width - 1920*scale)/2, (Screen.height - 1080*scale)/2, 0);
        try
        {
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, Vector3.one * scale);
            if (finale == Finale.Flash)
            {
                float p = Mathf.Clamp01(phaseAge/2.1f);
                float dx = Mathf.Sin(phaseAge*103)*p*44;
                float dy = Mathf.Sin(phaseAge*83)*p*33;
                GUI.matrix = Matrix4x4.TRS(new Vector3(dx*scale,dy*scale,0), Quaternion.identity, Vector3.one*Scale);
                DrawJohnny(session, Screen.width/Scale, Screen.height/Scale, () => {});
                GUI.matrix = original;
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(1,1,1,Mathf.SmoothStep(0,1,p)));
                return;
            }
            for (int i = 0; i < panelCount; i++)
                DrawEndingPanel(i, i == panelCount-1 && finale == Finale.Comic ? Mathf.Clamp01(phaseAge/.36f) : 1f);
            if (finale == Finale.Comic)
            {
                Text(new Rect(0, 1043, 1920, 34), Chinese ? "点击继续" : "Click to continue", 18, Jade, false, TextAnchor.MiddleCenter);
                if (panelCount == 1 && phaseAge < .4f)
                {
                    GUI.matrix = original;
                    Fill(new Rect(0,0,Screen.width,Screen.height),new Color(1,1,1,1-phaseAge/.4f));
                }
                return;
            }
            Fill(new Rect(0,0,1920,1080),new Color(0,0,0,.84f));
            DrawSignature(session);
        }
        finally { GUI.matrix = original; }
    }

    void DrawEndingPanel(int index, float reveal)
    {
        int col = index % 2, row = index / 2;
        float x = 64 + 911*col, y = 40 + 513*row;
        Color edge = col == 0 ? new Color32(202,125,62,255) : new Color32(102,158,169,255);
        GUI.BeginGroup(new Rect(x,y,881,487*Mathf.SmoothStep(.03f,1,reveal)));
        Fill(new Rect(0,0,881,310),edge);
        if (endingArt)
            GUI.DrawTextureWithTexCoords(new Rect(2,2,877,306),endingArt,
                new Rect(col*.5f+.002f,(1-row)*.5f+.005f,.496f,.49f));
        Fill(new Rect(0,313,881,174),edge);
        Fill(new Rect(2,315,877,170),col == 0 ? new Color32(36,27,35,255) : new Color32(21,26,36,255));
        string caption = (Chinese ? endingZh : endingEn)[index];
        var area = new Rect(23,325,835,153);
        lettering.wordWrap = true;
        lettering.fontStyle = FontStyle.Normal;
        lettering.fontSize = Chinese ? 24 : 23;
        var content = new GUIContent(caption);
        while (lettering.fontSize > 16 && lettering.CalcHeight(content,area.width) > area.height) lettering.fontSize--;
        Text(area, caption, lettering.fontSize, Paper, false, TextAnchor.UpperLeft, true);
        for (int j=0; j<16; j++)
        {
            Fill(new Rect(0,j,16-j,1),Color.black);
            Fill(new Rect(865+j,309-j,16-j,1),Color.black);
            Fill(new Rect(0,313+j,16-j,1),Color.black);
            Fill(new Rect(865+j,486-j,16-j,1),Color.black);
        }
        if (reveal < 1)
        {
            for (int j=0;j<12;j++)
            {
                var color = j%3 == 0 ? Gold : Jade;
                color.a = (1-reveal)*.48f;
                float phase = Mathf.Floor(reveal*12)+j*13.73f;
                Fill(new Rect(Mathf.Repeat(phase*91,760),Mathf.Repeat(phase*71,486),215,3),color);
            }
        }
        GUI.EndGroup();
    }

    void DrawSignature(CasinoSession session)
    {
        var center = TextAnchor.MiddleCenter;
        Text(new Rect(60,202,1800,95),CasinoSession.EndingTitle,54,Gold,true,center);
        PixelCasinoSkin.Frame(new Rect(473,356,974,425),Slate);
        Text(new Rect(500,400,920,60),Chinese ? "敬夜之城的传奇：" : "To the legend of Night City:",36,Paper,true,center);
        var field = new Rect(567,494,786,81);
        Fill(field,Ink);
        Border(field,Jade);
        if (entryStyle == null)
        {
            entryStyle = new GUIStyle(GUI.skin.textField) { font = NameFont, fontSize = 36, alignment = center, richText = false };
            entryStyle.normal.background = entryStyle.focused.background = entryStyle.hover.background = null;
            entryStyle.normal.textColor = entryStyle.focused.textColor = entryStyle.hover.textColor = Color.white;
        }
        GUI.SetNextControlName("Legend");
        legend = GUI.TextField(field, legend, 16, entryStyle);
        if (focusName && Event.current.type == EventType.Repaint)
        {
            GUI.FocusControl("Legend");
            focusName = false;
        }
        var submit = new Rect(740,621,440,78);
        bool ready = !string.IsNullOrWhiteSpace(legend) && string.IsNullOrEmpty(Input.compositionString);
        Fill(submit, ready ? (submit.Contains(Event.current.mousePosition) ? Paper : Gold) : Rule);
        Text(submit,Chinese ? "提交" : "Submit",30,ready ? Ink : Mist,true,center);
        if (ready && finale == Finale.Signature && GUI.Button(submit,GUIContent.none,hitArea) && session.SignEnding(legend))
        {
            Input.imeCompositionMode = IMECompositionMode.Auto;
            finale = Finale.Done;
        }
        if (session.SaveWarning.Length > 0) Text(new Rect(500,710,920,36),session.SaveWarning,21,Rose,false,center);
    }
}
