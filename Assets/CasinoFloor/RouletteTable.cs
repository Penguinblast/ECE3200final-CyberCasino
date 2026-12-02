using System;
using System.Linq;
using CyberCasino.GuestBehavior;
using UnityEngine;
using static CasinoLanguage;

internal sealed class RouletteTable
{
    static GuestCatalog catalog;
    RouletteGame game;
    CasinoSession session;
    string visitId;
    string loadError;
    Vector2 scroll;

    internal static GuestCatalog Catalog
    {
        get
        {
            if (catalog != null) return catalog;
            var asset = Resources.Load<TextAsset>("GuestCatalog");
            if (!asset) throw new InvalidOperationException("GuestCatalog.json is missing from Resources.");
            return catalog = new GuestCatalog(JsonUtility.FromJson<GuestCatalogData>(asset.text));
        }
    }

    internal void Open(CasinoSession ledger)
    {
        session = ledger;
        visitId = "roulette-" + Guid.NewGuid().ToString("N");
        scroll = Vector2.zero;
        try
        {
            game = new RouletteGame(Catalog);
        }
        catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
        {
            Debug.LogException(exception);
            loadError = "Guest catalog unavailable. Check the Console.";
        }
    }

    internal void Close()
    {
        game = null;
        session = null;
        loadError = null;
    }

    internal void Draw(Rect area, Action back)
    {
        Font previousFont = GUI.skin.font;
        GUI.skin.font = UiFont;
        GUILayout.BeginArea(area, GUI.skin.box);
        Action command = null;
        try
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Live roulette"));
            bool close = GUILayout.Button(T("Return to roulette controls"), GUILayout.Width(220));
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll);
            command = game != null ? DrawTable() : null;
            if (game == null) GUILayout.Label(T(loadError));
            GUILayout.EndScrollView();

            if (close) command = back;
        }
        finally
        {
            GUILayout.EndArea();
            GUI.skin.font = previousFont;
        }
        command?.Invoke();
    }

    Action DrawTable()
    {
        var label = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 16 };
        string round = game.LastNumber.HasValue
            ? F("Round {0}: {1} ({2})", game.RoundNumber - 1, game.LastNumber, NumberColor(game.LastNumber.Value))
            : F("Round {0}", game.RoundNumber);
        GUILayout.Label(F("{0}   |   Minimum {1}   |   Red 1:1 / Zero 35:1", round, RouletteGame.MinimumBet), label);

        foreach (GuestState guest in game.Snapshot.Guests)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(F("Seat {0}   {1} · {2} ({3})", guest.Seat, guest.Name, GuestIdentity(guest.Identity), GuestTraits(guest.Personality)), label);
            if (Chinese) GUILayout.Label(guest.Introduction, label);
            string status = guest.HasLeft ? "Left table" : guest.Chips < RouletteGame.MinimumBet ? "Insufficient chips" : "Seated";
            GUILayout.Label(F("{0}   |   Chips {1}   |   Willingness {2}   |   Alertness {3:0.#}   |   Wins {4}   |   Consecutive losses {5}",
                T(status), guest.Chips, guest.BettingWillingness, guest.Alertness, guest.Wins, guest.ConsecutiveLosses), label);
            if (guest.LuckySeat.HasValue)
                GUILayout.Label(F("Lucky seat {0} · Lucky bet {1}", guest.LuckySeat, OptionName(guest.LuckyOptionId)), label);
            foreach (BetDecision bet in game.ConfirmedBets)
                if (bet.Guest.Id == guest.Id)
                    GUILayout.Label(F("Public bet: {0} {1}", OptionName(bet.OptionId), bet.Amount), label);
            foreach (RoundSettlement result in game.LastSettlements)
                if (result.GuestId == guest.Id)
                    GUILayout.Label(result.Outcome == GuestRoundOutcome.Win ? F("Won {0}", result.ChipDelta) : F("Lost {0}", -result.ChipDelta), label);
            GUILayout.EndVertical();
        }

        foreach (GuestReaction reaction in game.Reactions)
            GUILayout.Label(Chinese ? reaction.Guest.Name + "：" + reaction.Line
                : reaction.Guest.Name + ": " + GuestReactionLabel(reaction.Type), label);

        if (game.Snapshot.Failure != null)
        {
            GUILayout.Label(T("Tampering confirmed. This table session has ended."), label);
            return null;
        }

        if (game.Snapshot.PendingInspection != null)
            return GUILayout.Button(T("Review last dealer action")) ? (Action)game.ResolveInspection : null;

        return DrawControls();
    }

    Action DrawControls()
    {
        Action command = null;
        GUILayout.BeginHorizontal();
        if (game.CanConfirmBet && GUILayout.Button(T("Confirm next guest bet")))
            command = game.ConfirmNextBet;
        if (game.CanSpin && GUILayout.Button(T("Spin and settle")))
            command = Spin;
        GUILayout.EndHorizontal();

        if (!game.CanConfirmBet && !game.CanSpin)
        {
            GUILayout.Label(T("No guests can bet. Reenter the table for a new session."));
            return null;
        }

        GUILayout.Label(T("Dealer actions"));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(T("Check wheel early (both seats see)")))
            command = () => game.ObserveAction(cheating: false, firstSeatOnly: false);
        if (GUILayout.Button(T("Try touching the ball (seat 1 sees)")))
            command = () => game.ObserveAction(cheating: true, firstSeatOnly: true);
        GUILayout.EndHorizontal();
        return command;
    }

    void Spin()
    {
        if (!game.CanSpin) return;
        int round = game.RoundNumber;
        game.Spin();
        session.RecordRouletteSpin(visitId + "-" + round, -game.LastSettlements.Sum(result => result.ChipDelta),
            game.LastSettlements.Any(result => result.Outcome == GuestRoundOutcome.Win), game.LastNumber.Value);
    }

    static string OptionName(string optionId) => T(optionId == RouletteGame.Zero ? "Zero" : "Red");
    static string NumberColor(int number) => T(number == 0 ? "Zero" : RouletteGame.IsRed(number) ? "Red" : "Black");

    static string GuestReactionLabel(GuestReactionType type)
    {
        switch (type)
        {
            case GuestReactionType.Suspicious: return "noticed unusual activity";
            case GuestReactionType.InspectionRequested: return "requested an inspection";
            case GuestReactionType.InspectionCleared: return "cleared the inspection";
            case GuestReactionType.InspectionConfirmed: return "confirmed tampering";
            case GuestReactionType.LeftTable: return "left the table";
            default: return "continues betting";
        }
    }
}
