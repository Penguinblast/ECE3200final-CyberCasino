using System;
using System.Collections.Generic;

namespace CyberCasino.GuestBehavior
{
    public enum BetRisk
    {
        Standard,
        High
    }

    public sealed class BetOption
    {
        public string Id { get; }
        public BetRisk Risk { get; }

        public BetOption(string id, BetRisk risk)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A bet option needs an ID.", nameof(id));
            if (risk != BetRisk.Standard && risk != BetRisk.High)
                throw new ArgumentOutOfRangeException(nameof(risk));
            Id = id;
            Risk = risk;
        }
    }

    public sealed class PublicBet
    {
        public string BettorId { get; }
        public string OptionId { get; }

        public PublicBet(string bettorId, string optionId)
        {
            if (string.IsNullOrWhiteSpace(bettorId) || string.IsNullOrWhiteSpace(optionId))
                throw new ArgumentException("A public bet needs a bettor and option ID.");
            BettorId = bettorId;
            OptionId = optionId;
        }
    }

    public sealed class BetContext
    {
        public int MinimumBet { get; }
        public IReadOnlyList<BetOption> Options { get; }
        public IReadOnlyList<PublicBet> PublicBets { get; }

        public BetContext(int minimumBet, IReadOnlyList<BetOption> options, IReadOnlyList<PublicBet> publicBets = null)
        {
            if (minimumBet <= 0)
                throw new ArgumentOutOfRangeException(nameof(minimumBet));

            MinimumBet = minimumBet;
            Options = CopyOptions(options);
            var bets = publicBets == null ? new List<PublicBet>() : new List<PublicBet>(publicBets);
            var bettorIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (PublicBet bet in bets)
            {
                if (bet == null || !bettorIds.Add(bet.BettorId))
                    throw new ArgumentException("Supply at most one confirmed option per bettor.", nameof(publicBets));
            }
            PublicBets = bets.AsReadOnly();
        }

        internal static IReadOnlyList<BetOption> CopyOptions(IReadOnlyList<BetOption> options)
        {
            if (options == null || options.Count == 0)
                throw new ArgumentException("Provide at least one legal bet option.", nameof(options));

            var copy = new List<BetOption>(options);
            var optionIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (BetOption option in copy)
            {
                if (option == null || !optionIds.Add(option.Id))
                    throw new ArgumentException("Bet options must have unique IDs.", nameof(options));
            }
            return copy.AsReadOnly();
        }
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
        public int IdentityId => Profile.IdentityId;
        public string Identity => Profile.Identity;
        public string Name => Profile.Name;
        public string Introduction => Profile.Introduction;
        public string Personality => Profile.Personality;
        public int Seat => Profile.Seat;
        public int? LuckySeat => Profile.LuckySeat;
        public string LuckyOptionId => Profile.LuckyOptionId;
        public int StartingChips => Profile.StartingChips;
        public WagerTraits WagerTraits => Profile.PolicyTraits;
        public int Chips { get; }
        public int NetProfit => Chips - StartingChips;
        public int BettingWillingness { get; }
        public decimal Alertness { get; }
        public int ConsecutiveLosses { get; }
        public int Wins { get; }
        public int ConsecutiveWins { get; }
        public bool HasLeft { get; }

        internal GuestState(GuestProfile profile, int chips, int bettingWillingness,
            decimal alertness, int consecutiveLosses, int wins, bool hasLeft, int consecutiveWins=0)
        {
            Profile = profile;
            Chips = chips;
            BettingWillingness = bettingWillingness;
            Alertness = alertness;
            ConsecutiveLosses = consecutiveLosses;
            Wins = wins;
            ConsecutiveWins = consecutiveWins;
            HasLeft = hasLeft;
        }

        internal GuestState WithAlertness(decimal alertness)
        {
            return new GuestState(Profile, Chips, BettingWillingness, alertness, ConsecutiveLosses, Wins, HasLeft, ConsecutiveWins);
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
        public string OptionId { get; }
        public bool ShouldBet => Amount > 0;
        public GuestReaction Reaction { get; }

        internal BetDecision(GuestState guest, int amount, string optionId, GuestReaction reaction)
        {
            Guest = guest;
            Amount = amount;
            OptionId = optionId;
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
