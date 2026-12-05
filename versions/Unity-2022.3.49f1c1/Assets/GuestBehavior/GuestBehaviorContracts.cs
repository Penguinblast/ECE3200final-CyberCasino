using System;
using System.Collections.Generic;

namespace CyberCasino.GuestBehavior
{
    public enum GuestRole
    {
        CautiousTycoon,
        GamblingNovice
    }

    public enum GuestRoundOutcome
    {
        DidNotPlay,
        Win,
        Loss,
        Push
    }

    public enum GuestReactionType
    {
        Suspicious,
        InspectionRequested,
        ContinueBetting,
        LeftTable,
        InspectionCleared,
        InspectionConfirmed
    }

    public enum InspectionStatus
    {
        Ignored,
        Cleared,
        Confirmed
    }

    public enum TableFailureReason
    {
        CheatingConfirmed
    }

    public sealed class GuestState
    {
        internal GuestProfile Profile { get; }

        public string Id => Profile.Id;
        public GuestRole Role => Profile.Role;
        public string Identity => Profile.Identity;
        public string Personality => Profile.Personality;
        public int Chips { get; }
        public int BettingWillingness { get; }
        public int Alertness { get; }
        public int ConsecutiveLosses { get; }
        public bool HasLeft { get; }

        internal GuestState(GuestProfile profile, int chips, int bettingWillingness,
            int alertness, int consecutiveLosses, bool hasLeft)
        {
            Profile = profile;
            Chips = chips;
            BettingWillingness = bettingWillingness;
            Alertness = alertness;
            ConsecutiveLosses = consecutiveLosses;
            HasLeft = hasLeft;
        }

        internal GuestState WithAlertness(int alertness)
        {
            return new GuestState(Profile, Chips, BettingWillingness, alertness, ConsecutiveLosses, HasLeft);
        }
    }

    public sealed class RoundSettlement
    {
        public string GuestId { get; }
        public GuestRoundOutcome Outcome { get; }
        public int ChipDelta { get; }

        public RoundSettlement(string guestId, GuestRoundOutcome outcome, int chipDelta)
        {
            GuestId = guestId;
            Outcome = outcome;
            ChipDelta = chipDelta;
        }
    }

    public sealed class GuestReaction
    {
        public GuestReactionType Type { get; }
        public GuestState Guest { get; }
        public string Line { get; }

        internal GuestReaction(GuestReactionType type, GuestState guest, string line)
        {
            Type = type;
            Guest = guest;
            Line = line;
        }
    }

    public sealed class BetDecision
    {
        public GuestState Guest { get; }
        public int Amount { get; }
        public bool ShouldBet => Amount > 0;
        public GuestReaction Reaction { get; }

        internal BetDecision(GuestState guest, int amount, GuestReaction reaction)
        {
            Guest = guest;
            Amount = amount;
            Reaction = reaction;
        }
    }

    public sealed class InspectionRequest
    {
        public Guid Id { get; }
        public string ActionId { get; }
        public string InitiatorGuestId { get; }

        internal InspectionRequest(string actionId, string initiatorGuestId)
        {
            Id = Guid.NewGuid();
            ActionId = actionId;
            InitiatorGuestId = initiatorGuestId;
        }
    }

    public sealed class ObservationResult
    {
        public IReadOnlyList<GuestReaction> Reactions { get; }
        public InspectionRequest NewInspection { get; }

        internal ObservationResult(IReadOnlyList<GuestReaction> reactions, InspectionRequest newInspection)
        {
            Reactions = reactions;
            NewInspection = newInspection;
        }
    }

    public sealed class TableFailure
    {
        public TableFailureReason Reason => TableFailureReason.CheatingConfirmed;
        public InspectionRequest Inspection { get; }

        internal TableFailure(InspectionRequest inspection)
        {
            Inspection = inspection;
        }
    }

    public sealed class InspectionResolution
    {
        public InspectionStatus Status { get; }
        public GuestReaction Reaction { get; }
        public TableFailure Failure { get; }

        internal InspectionResolution(InspectionStatus status, GuestReaction reaction, TableFailure failure)
        {
            Status = status;
            Reaction = reaction;
            Failure = failure;
        }
    }

    public sealed class GuestTableSnapshot
    {
        public Guid SessionId { get; }
        public string TableId { get; }
        public IReadOnlyList<GuestState> Guests { get; }
        public InspectionRequest PendingInspection { get; }
        public TableFailure Failure { get; }

        internal GuestTableSnapshot(Guid sessionId, string tableId, IReadOnlyList<GuestState> guests,
            InspectionRequest pendingInspection, TableFailure failure)
        {
            SessionId = sessionId;
            TableId = tableId;
            Guests = guests;
            PendingInspection = pendingInspection;
            Failure = failure;
        }
    }
}
