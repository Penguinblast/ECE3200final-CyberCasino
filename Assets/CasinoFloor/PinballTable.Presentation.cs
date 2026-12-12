using System;
using System.Linq;
using CyberCasino.GuestBehavior;
using UnityEngine;
using static CasinoFeedOverlay;
using static CasinoLanguage;

internal sealed partial class PinballTable
{
    static readonly Color Ink = PixelCasinoSkin.Ink;
    static readonly Color Slate = PixelCasinoSkin.Slate;
    static readonly Color Rail = PixelCasinoSkin.Rule;
    static readonly Color Paper = PixelCasinoSkin.Paper;
    static readonly Color Mist = PixelCasinoSkin.Muted;
    static readonly Color Mint = PixelCasinoSkin.Mint;
    static readonly Color Gold = PixelCasinoSkin.Gold;
    static readonly Color Rose = PixelCasinoSkin.Alert;
    static readonly string[] RegionKeys = { "Left zone", "Center zone", "Right zone" };
    static readonly Color[] RegionColors = { Mint, Gold, new Color32(144, 184, 247, 255) };

    GUIStyle title, heading, body, button, slotLabel;
    PinballSkill? selectedTool;

    internal readonly struct Layout
    {
        readonly Rect readouts;
        internal Rect Bounds { get; }
        internal Rect Panel { get; }
        internal float Scale { get; }
        internal bool Stacked { get; }
        internal Rect Cabinet { get; }
        internal Rect Status { get; }
        internal Rect Round { get; }
        internal Rect Exit => new Rect(Bounds.width - 214, 19, 190, 34);
        internal Rect Action => new Rect(readouts.x, Bounds.height - 57, readouts.width, 37);
        internal Rect ActionStatus => new Rect(readouts.x, readouts.y + 332, readouts.width, 26);
        internal Rect InspectionNotice => new Rect(readouts.x, ActionStatus.y + 37, readouts.width, 24);
        internal Matrix4x4 ToConsole => Matrix4x4.TRS(Panel.position, Quaternion.identity, new Vector3(Scale, Scale, 1));

        internal Layout(Rect available)
        {
            Stacked = available.height >= 1000;
            var size = Stacked ? new Vector2(560, 990) : new Vector2(1000, 574);
            Bounds = new Rect(Vector2.zero, size);
            Scale = Mathf.Min(available.width / size.x, available.height / size.y);
            Vector2 panelSize = size * Scale;
            Panel = new Rect(available.center - panelSize * .5f, panelSize);

            Cabinet = Stacked ? new Rect(24, 97, 512, 400) : new Rect(24, 97, 460, 450);
            readouts = Stacked ? new Rect(24, 513, 512, 0) : new Rect(508, 97, 468, 0);
            Status = new Rect(24, 60, Stacked ? 368 : 460, 25);
            Round = Stacked ? new Rect(404, 60, 132, 25) : new Rect(508, 60, 468, 25);
        }

        internal Rect Felt => new Rect(readouts.x - 6, readouts.y + 92, readouts.width + 12, 226);

        internal Rect Region(int index)
        {
            const float inset = 42, gap = 8;
            float width = (Felt.width - 2 * inset - 2 * gap) / 3f;
            return new Rect(Felt.x + inset + index * (width + gap), Felt.y + 96, width, 65);
        }

        internal Rect Guest(int index)
        {
            float width = (readouts.width - 8) * .5f;
            return new Rect(readouts.x + index * (width + 8), readouts.y + 3, width, 140);
        }

        internal Rect InspectionButton(bool purge)
        {
            Rect action = Action;
            float purgeWidth = Mathf.Round(action.width * .55f);
            return purge ? new Rect(action.x, action.y, purgeWidth, action.height)
                : new Rect(action.x + purgeWidth + 12, action.y, action.width - purgeWidth - 12, action.height);
        }

        internal Rect SkillButton(PinballSkill skill, PinballSide side)
        {
            float y = Action.y - (skill == PinballSkill.Deflector ? 42 : 0);
            return new Rect(Action.xMax - (side == PinballSide.Left ? 200 : 94), y, 94, 34);
        }
    }

    internal void Draw(Rect area, Action leave)
    {
        EnsureStyles();
        var layout = new Layout(area);
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = previous * layout.ToConsole;
        try
        {
            Fill(layout.Bounds, Ink);
            Fill(new Rect(0, 0, layout.Bounds.width, 2), Mint);
            DrawLabel(new Rect(24, 14, layout.Exit.xMin - 36, 42), T("Pinball"), title);
            if (DrawButton(layout.Exit, "Return to lobby", CanLeave && session?.Run.HasOffer != true))
            {
                leave();
                return;
            }

            if (game == null)
            {
                DrawLabel(layout.Status, T("Guest catalog unavailable. Check the Console."), body);
                return;
            }

            DrawLabel(layout.Status, StatusLabel(), heading);
            DrawLabel(layout.Round, F("Round {0}", roundNumber), heading);
            if (Event.current.type == EventType.Repaint) DrawBoard(layout.Cabinet);
            PixelCasinoSkin.Draw(layout.Felt, "PokerFelt", ScaleMode.StretchToFill);
            DrawRegions(layout);
            DrawGuests(layout);
            bool inputEnabled = GUI.enabled;
            GUI.enabled = inputEnabled && !technique.Active;
            DrawControls(layout);
            GUI.enabled = inputEnabled;
            DealerQteArt.Draw(new Rect(layout.Bounds.width * .5f - 195, layout.Bounds.height * .5f - 72, 390, 145), technique);
        }
        finally { GUI.matrix = previous; }
    }

    string StatusLabel()
    {
        if (HasInspection) return T("Inspection pending · ball paused");

        switch (game.Phase)
        {
            case PinballPhase.Betting:
                return T(game.Bets.Count > 0 ? "Guests have placed their wagers" : "No eligible wagers");
            case PinballPhase.BetsLocked: return T("Wagers locked");
            case PinballPhase.BallInPlay: return T("Ball in play");
            case PinballPhase.Voided: return T(snapshot.Failure == null ? "Machine fault · round void" : "Tampering confirmed · ball voided");
            default: return F("Slot {0} · {1}", game.LandedSlot, RegionName(game.LandedRegion.Value));
        }
    }

    void DrawRegions(Layout layout)
    {
        for (int i = 0; i < RegionKeys.Length; i++)
        {
            var region = (PinballRegion)i;
            Rect card = layout.Region(i);
            Color accent = RegionColors[i];
            bool landed = game.LandedRegion == region;
            Fill(card, landed ? Color.Lerp(Slate, accent, .19f) : Slate);
            Fill(new Rect(card.x, card.y, 3, card.height), accent);
            DrawLabel(new Rect(card.x + 12, card.y + 4, card.width - 24, 23), F("{0} · {1}× return", RegionName(region), PinballGame.PayoutNumerator(region) / 10m), heading);
            DrawLabel(new Rect(card.x + 12, card.y + 27, card.width - 24, 23),
                    F("House net if hit: {0}", Signed(game.GetProjectedHouseNet(region))), body);
        }
    }

    void DrawGuests(Layout layout)
    {
        for (int i = 0; i < snapshot.Guests.Count; i++)
        {
            GuestState guest = snapshot.Guests[i];
            Rect card = layout.Guest(i);
            float x = card.x + 12, y = card.y, width = card.width - 24;
            Fill(card, Slate);
            var portrait = new Rect(x, y + 5, 44, 51);
            if (guest.Name == session.SeatName(PinballGame.AnchorId)) CasinoCharacterArt.DrawPortrait(portrait, CasinoCharacterArt.SpriteFor(session.SeatLook), true);
            else CasinoCharacterArt.DrawGuestPortrait(portrait, guest.IdentityId);
            DrawLabel(new Rect(x + 48, y + 7, width - 48, 23), guest.Name, heading);
            DrawLabel(new Rect(x + 48, y + 32, width - 48, 21), F("Chip balance: {0}", guest.Chips), body);
            PinballBet bet = game.Bets.FirstOrDefault(wager => wager.GuestId == guest.Id);
            DrawLabel(new Rect(x, y + 56, width, 21),
                bet == null ? T("No wager") : F("{0} · {1} chips wagered", RegionName(bet.Region), bet.Amount), body);
            decimal change = alertnessChanges[i];
            string alertness = F("Alertness {0}/100", guest.Alertness.ToString("0.#"));
            if (change != 0m) alertness += "  (" + change.ToString("+0.#;-0.#") + ")";
            Color previous = GUI.contentColor;
            if (change != 0m) GUI.contentColor = change > 0m ? Rose : Mint;
            DrawLabel(new Rect(x, y + 79, width, 21), alertness, body);
            GUI.contentColor = previous;
            var settlement = game.Settlements.FirstOrDefault(result => result.GuestId == guest.Id);
            if (settlement != null)
            {
                long returned = settlement.Outcome == GuestRoundOutcome.Win ? (long)bet.Amount + settlement.ChipDelta : 0;
                DrawLabel(new Rect(x, y + 102, width, 22), F("Received {0} · Net {1}", returned, Signed(settlement.ChipDelta)), body);
            }
        }
    }

    void DrawControls(Layout layout)
    {
        Rect action = layout.Action;
        if (HasInspection)
        {
            DrawSkillStatus(layout.ActionStatus);
            bool canPurge = session.Credits >= PurgeCost;
            if (!canPurge) DrawLabel(layout.InspectionNotice, T("Not enough credits to purge"), body);
            if (DrawButton(layout.InspectionButton(true), F("Purge trace ({0} cr)", PurgeCost), canPurge)) TryPurgeInspection();
            if (DrawButton(layout.InspectionButton(false), "Confirm tampering")) TryConfirmTampering();
            return;
        }

        switch (game.Phase)
        {
            case PinballPhase.Betting:
                DrawLabel(layout.ActionStatus, F("Minimum wager: {0}", PinballGame.MinimumBet), body);
                if (DrawButton(action, "Lock wagers", game.Bets.Count != 0)) LockBets();
                break;
            case PinballPhase.BetsLocked:
                if (DrawButton(action, "Launch ball", !launchRequested)) RequestLaunch();
                break;
            case PinballPhase.BallInPlay:
                DrawSkillStatus(layout.ActionStatus);
                if (!SkillUsed) DrawIntervention(layout);
                break;
            case PinballPhase.Settled:
                DrawLabel(layout.ActionStatus, F("House net: {0} chips", Signed(game.HouseNetChips)), heading);
                if (DrawButton(action, "Choose an upgrade", recorded)) ShowUpgrades();
                break;
            case PinballPhase.Voided:
                if (session.Run.active && DrawButton(action, "Next round")) RetryVoidedRound();
                break;
        }
    }

    void DrawSkillStatus(Rect area)
    {
        string status = board.ActiveSkill is { } active
            ? F("{0} · {1} · {2:0.0} s left", T(SkillName(active.Skill)), T(active.Side == PinballSide.Left ? "Left" : "Right"),
                Mathf.Ceil(board.SkillSecondsRemaining * 10f) / 10f)
            : T(SkillUsed ? "Intervention used" : "Intervention ready");
        DrawLabel(area, status, heading);
    }

    void DrawIntervention(Layout layout)
    {
        var row = layout.Action;
        row.width = (row.width - 10) * .5f;
        var second = new Rect(row.xMax + 10, row.y, row.width, row.height);
        if (selectedTool == null)
        {
            if (DrawButton(row, SkillName(PinballSkill.Deflector))) selectedTool = PinballSkill.Deflector;
            if (DrawButton(second, SkillName(PinballSkill.Magnet))) selectedTool = PinballSkill.Magnet;
            return;
        }

        var skill = selectedTool.Value;
        var tool = new Rect(row.x, row.y - 44, row.width * 2 + 10, 36);
        string name = T(SkillName(skill)) + F(" · exposure +{0}", SkillExposure(skill, session.Run));
        if (DrawButton(tool, name + (Chinese ? "  ·  更换" : "  ·  Change"))) selectedTool = null;
        if (DrawButton(row, "Left")) StartTechnique(PinballSide.Left);
        if (DrawButton(second, "Right")) StartTechnique(PinballSide.Right);

        void StartTechnique(PinballSide side)
        {
            technique.Start(T(SkillName(skill)), skill == PinballSkill.Magnet ? QtePattern.Balance : QtePattern.Tap,
                session.Run.WorkMultiplier, (result, _) => result == QteResult.Success && TryUseSkill(skill, side));
        }
    }

    static string SkillName(PinballSkill skill) => skill == PinballSkill.Deflector ? "Deflector" : "Magnet pulse";

    void DrawBoard(Rect cabinet)
    {
        Rect field = PlayfieldRect(cabinet);
        Rect skin = new Rect(field.x - 9, field.y - 6, field.width + 18, field.height + 12);
        PixelCasinoSkin.Draw(skin, "PinballCabinet", ScaleMode.StretchToFill);
        float scale = field.height / PinballBoard.VisibleBounds.height;
        DrawMagnet(field);

        for (int slot = 1; slot <= PinballGame.SlotCount; slot++)
        {
            Color accent = RegionColors[(int)PinballGame.RegionForSlot(slot)];
            Rect mouth = SlotMouth(slot, field, scale);
            Fill(mouth, Color.Lerp(Slate, accent, game.LandedSlot == slot ? .65f : .16f));
            Fill(new Rect(mouth.x, mouth.yMax - 3, mouth.width, 3), accent);
            float rowHeight = (mouth.height - 3) / 2;
            var row = new Rect(mouth.x, mouth.y, mouth.width, rowHeight);
            DrawLabel(row, slot.ToString(), slotLabel);
            row.y += rowHeight;
            decimal payout = PinballGame.PayoutNumerator(PinballGame.RegionForSlot(slot)) / 10m;
            DrawLabel(row, payout.ToString("0.0") + "×", slotLabel);
        }

        foreach (BoxCollider2D rail in board.Rails)
            DrawRail(rail, field, scale, Rail);

        foreach (CircleCollider2D pin in board.Pins)
        {
            float size = Mathf.Max(4, pin.radius * scale * 2);
            Vector2 point = ToCanvas(pin.transform.position, field, scale);
            Fill(new Rect(point.x - size / 2, point.y - size / 2 + 1, size, size), PixelCasinoSkin.Rule);
            Fill(new Rect(point.x - size / 2 + 1, point.y - size / 2, size - 2, size - 2), Gold);
        }

        if (board.Deflector.enabled) DrawRail(board.Deflector, field, scale, Gold);
        else Disc(ToCanvas(board.Deflector.transform.position, field, scale), .08f * scale, Rail);

        bool ready = game.Phase == PinballPhase.Betting || game.Phase == PinballPhase.BetsLocked;
        if (game.Phase == PinballPhase.Voided) return;
        Vector2 ball = ToCanvas(ready ? PinballBoard.LaunchPosition : DisplayedBallPosition(), field, scale);
        float ballSize = PinballBoard.BallRadius * scale * 2;
        PixelCasinoSkin.Draw(new Rect(ball - Vector2.one * ballSize / 2, Vector2.one * ballSize), "RouletteBall");
    }

    void DrawMagnet(Rect field)
    {
        if (board.ActiveSkill is not { } active || active.Skill != PinballSkill.Magnet) return;

        Fill(field, Color.Lerp(Ink, Mint, .16f));
        const float edgeWidth = 5;
        float edge = active.Side == PinballSide.Left ? field.xMin : field.xMax - edgeWidth;
        Fill(new Rect(edge, field.y, edgeWidth, field.height), Mint);
    }

    static void DrawRail(BoxCollider2D rail, Rect field, float scale, Color color)
    {
        Vector2 center = ToCanvas(rail.transform.TransformPoint(rail.offset), field, scale);
        Vector2 size = rail.size * scale;
        Matrix4x4 matrix = GUI.matrix;
        GUI.matrix = matrix * RailTransform(center, rail.transform.eulerAngles.z);
        Fill(new Rect(-size * .5f, size), color);
        GUI.matrix = matrix;
    }

    internal static Matrix4x4 RailTransform(Vector2 center, float angle) =>
        Matrix4x4.TRS(center, Quaternion.Euler(0, 0, -angle), Vector3.one);

    internal static Rect PlayfieldRect(Rect cabinet)
    {
        Rect bounds = PinballBoard.VisibleBounds;
        float scale = Mathf.Min(cabinet.width / bounds.width, cabinet.height / bounds.height);
        Vector2 size = bounds.size * scale;
        return new Rect(cabinet.center - size * .5f, size);
    }

    internal static Rect SlotMouth(int slot, Rect field, float scale)
    {
        Vector2 center = ToCanvas(new Vector2(PinballBoard.SlotCenter(slot), -4.38f), field, scale);
        var size = new Vector2(PinballBoard.SlotWidth(slot) * scale - 6, 1.35f * scale);
        return new Rect(center - size * .5f, size);
    }

    internal static Vector2 ToCanvas(Vector2 position, Rect field, float scale)
    {
        Vector2 relative = position - PinballBoard.VisibleBounds.center;
        return field.center + new Vector2(relative.x, -relative.y) * scale;
    }

    static void Disc(Vector2 center, float radius, Color color)
    {
        var size = Vector2.one * (radius * 2);
        GUI.DrawTexture(new Rect(center - size * .5f, size), Texture2D.whiteTexture, ScaleMode.StretchToFill,
            true, 0, color, 0f, radius);
    }

    bool DrawButton(Rect area, string label, bool enabled = true)
    {
        bool previous = GUI.enabled;
        GUI.enabled = previous && enabled;
        var kind = label == "Return to lobby" ? CasinoControls.Kind.Back :
            label == "Confirm tampering" ? CasinoControls.Kind.Danger :
            label == "Lock wagers" || label == "Launch ball" || label == "Choose an upgrade" ? CasinoControls.Kind.Primary : CasinoControls.Kind.Normal;
        bool clicked = GUI.Button(area, T(label), CasinoControls.Button(16, kind));
        GUI.enabled = previous;
        return clicked;
    }

    static string RegionName(PinballRegion region) => T(RegionKeys[(int)region]);
    static string Signed(long chips) => chips.ToString("+0;-0;0");

    static void DrawLabel(Rect area, string text, GUIStyle style)
    {
        var content = new GUIContent(text);
        int originalSize = style.fontSize;
        try
        {
            while (style.fontSize > 1 && style.CalcSize(content).x > area.width)
                style.fontSize--;

            // Allow for CJK font ascenders and descenders while keeping the row center fixed.
            float height = Mathf.Max(area.height, style.CalcSize(content).y + 2);
            area.y -= (height - area.height) * .5f;
            area.height = height;
            GUI.Label(area, content, style);
        }
        finally
        {
            style.fontSize = originalSize;
        }
    }

    void EnsureStyles()
    {
        if (title != null) return;
        body = new GUIStyle
        {
            font = UiFont,
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            normal = { textColor = Mist }
        };
        heading = new GUIStyle(body) { fontSize = 18, normal = { textColor = Paper } };
        title = new GUIStyle(heading) { fontSize = 31, fontStyle = FontStyle.Bold };
        slotLabel = new GUIStyle(body) { fontSize = 13, alignment = TextAnchor.MiddleCenter, normal = { textColor = Paper } };
        button = PixelCasinoSkin.Button(16);
    }
}
