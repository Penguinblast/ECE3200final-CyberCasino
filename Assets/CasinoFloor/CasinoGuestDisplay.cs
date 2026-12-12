using CyberCasino.GuestBehavior;
using UnityEngine;

// IMGUI counterpart of PokerTableView.AnimateSeat. Keep each seat's animation local
// to its table. Some tables already animate balances in sync with chip flights.
internal struct CasinoGuestDisplay
{
    internal static Sprite Actor(CasinoSession session, string table, GuestState guest) =>
        guest.Name == session.SeatName(table) ? CasinoCharacterArt.SpriteFor(session.SeatLook)
            : CasinoCharacterArt.Guest(guest.IdentityId);

    internal static string Description(GuestState guest) =>
        CasinoLanguage.GuestIdentity(guest.Identity) + " · " + CasinoLanguage.GuestTraits(guest.Personality);

    internal static string DisplayName(string name, bool wish) =>
        CasinoLanguage.T(name) + (wish ? " · " + CasinoLanguage.T("Wish guest") : "");

    string occupant;
    float alert, lift;
    int frame, previous, delta;
    float changeUntil;

    internal void Draw(Rect portrait, Sprite actor, GuestState guest, Vector2 money, float scale,
        Vector2 infoCenter, string label = null, int? balance = null)
    {
        Draw(portrait, actor, guest.Id, (float)guest.Alertness, money, guest.Chips, scale, balance);
        if (GUI.color.a >= 1 && portrait.Contains(Event.current.mousePosition))
            Info(infoCenter, label ?? CasinoLanguage.T(guest.Name),
                Description(guest));
    }

    internal void Draw(Rect portrait, Sprite actor, string id, float value, Vector2 money, int amount, float scale, int? animatedAmount = null)
    {
        CasinoCharacterArt.DrawPortrait(portrait, actor);
        var hot = new Rect(money.x - 4, money.y - 47 * scale, 80 * scale, 63 * scale);
        bool hovered = hot.Contains(Event.current.mousePosition);
        if (Event.current.type != EventType.Repaint) return;
        if (occupant != id || frame + 1 < Time.frameCount)
        {
            occupant = id;
            alert = value;
            lift = 0;
            previous = amount;
            delta = 0;
        }
        if (amount != previous)
        {
            delta = amount - previous;
            previous = amount;
            changeUntil = Time.unscaledTime + 2f;
        }
        if (frame != Time.frameCount)
        {
            frame = Time.frameCount;
            float blend = CasinoGuestFeedback.Blend(Time.unscaledDeltaTime);
            alert = Mathf.Lerp(alert, value, blend);
            lift = Mathf.Lerp(lift, hovered ? 6 * scale : 0, blend);
        }

        Rect track = CasinoTableLayout.AlertTrack(portrait);
        Color border = PixelCasinoSkin.Rule, bar = PixelCasinoSkin.Alert;
        border.a = bar.a = GUI.color.a;
        CasinoFeedOverlay.Fill(track, border);
        Rect fill = CasinoTableLayout.AlertFill(track, alert);
        if (fill.height > 0) CasinoFeedOverlay.Fill(fill, bar);
        int shown = animatedAmount ?? amount;
        CasinoChipStack.DrawWallet(money - Vector2.up * lift, shown, scale);
        if (!hovered || GUI.color.a < 1) return;
        float width = Mathf.Clamp(123 * scale, 88, 123);
        // Leave the bottom of the alert bar visible even at low suspicion.
        var box = portrait.height < CasinoTableLayout.Portrait.height
            ? new Rect(portrait.center.x - width * .5f, portrait.y - 42, width, 38)
            : new Rect(track.xMax + 5, hot.y - 41, width, 38);
        Panel(box);
        bool changing = delta != 0 && Time.unscaledTime < changeUntil;
        Caption(new Rect(box.x, box.y + 1, width, 19), shown.ToString("N0"), 16, PixelCasinoSkin.Paper, TextAnchor.MiddleCenter);
        Caption(new Rect(box.x, box.y + 19, width, 17), changing ? delta.ToString("+0;-0;0") : CasinoLanguage.T("CHIPS"),
            12, changing ? (delta > 0 ? PixelCasinoSkin.Gold : PixelCasinoSkin.Alert) : PixelCasinoSkin.Muted, TextAnchor.MiddleCenter);
    }

    internal static void Info(Vector2 center, string name, string traits)
    {
        var size = new Vector2(CasinoTableLayout.InfoWidth, CasinoTableLayout.InfoHeight);
        var panel = new Rect(center - size * .5f, size);
        Panel(panel);
        Caption(new Rect(panel.x + 8, panel.y + 3, panel.width - 16, 24), name, 20, PixelCasinoSkin.Paper);
        Caption(new Rect(panel.x + 8, panel.y + 27, panel.width - 16, 30), traits, 13, PixelCasinoSkin.Muted);
    }

    static void Panel(Rect bounds)
    {
        CasinoFeedOverlay.Fill(bounds, PixelCasinoSkin.Rule);
        CasinoFeedOverlay.Fill(new Rect(bounds.x + 1, bounds.y + 1, bounds.width - 2, bounds.height - 2), PixelCasinoSkin.Slate);
    }

    static void Caption(Rect bounds, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var style = new GUIStyle
        {
            font = CasinoLanguage.UiFont, fontSize = size, alignment = align,
            fontStyle = size >= 18 ? FontStyle.Bold : FontStyle.Normal,
            clipping = TextClipping.Clip, normal = { textColor = color }
        };
        var content = new GUIContent(text);
        float width = style.CalcSize(content).x;
        if (width > bounds.width)
        {
            style.fontSize = Mathf.Max(10, Mathf.FloorToInt(size * bounds.width / width));
            style.wordWrap = bounds.height >= 30 && style.CalcSize(content).x > bounds.width;
        }
        GUI.Label(bounds, content, style);
    }
}
