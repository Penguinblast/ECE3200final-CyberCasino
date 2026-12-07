using System;
using System.Collections.Generic;

namespace CyberCasino.GuestBehavior
{
    public sealed class GuestTableSession
    {
        private static readonly BetOption[] OrdinaryBet = { new BetOption("default", BetRisk.Standard) };

        private readonly HashSet<string> settledRounds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> observedActions = new HashSet<string>(StringComparer.Ordinal);
        private readonly int inspectionThreshold;
        private GuestState[] guests;
        private InspectionRequest pendingInspection;
        private TableFailure failure;

        public Guid SessionId { get; }
        public string TableId { get; }

        public GuestTableSession(string tableId, GuestCatalog catalog, int seatCount,
            IReadOnlyList<BetOption> options, int? seed = null)
            : this(tableId, catalog, seatCount, options, seed, GuestProfile.InspectionThreshold)
        {
        }

        public GuestTableSession(string tableId, GuestCatalog catalog, int seatCount,
            IReadOnlyList<BetOption> options, int? seed, int inspectionThreshold)
            : this(tableId, catalog, seatCount, options, seed, inspectionThreshold, null)
        {
        }

        public GuestTableSession(string tableId, GuestCatalog catalog, int seatCount,
            IReadOnlyList<BetOption> options, int? seed, string firstGuestName)
            : this(tableId, catalog, seatCount, options, seed, GuestProfile.InspectionThreshold, firstGuestName)
        {
        }

        private GuestTableSession(string tableId, GuestCatalog catalog, int seatCount,
            IReadOnlyList<BetOption> options, int? seed, int inspectionThreshold, string firstGuestName)
        {
            RequireId(tableId, nameof(tableId));
            if (catalog == null)
                throw new ArgumentNullException(nameof(catalog));
            if (inspectionThreshold <= 0 || inspectionThreshold > GuestProfile.MaxAlertness)
                throw new ArgumentOutOfRangeException(nameof(inspectionThreshold));

            TableId = tableId;
            this.inspectionThreshold = inspectionThreshold;
            SessionId = Guid.NewGuid();
            guests = catalog.Draw(SessionId, seatCount, BetContext.CopyOptions(options),
                new Random(seed ?? SessionId.GetHashCode()), firstGuestName);
        }

        public GuestTableSnapshot GetSnapshot()
        {
            return new GuestTableSnapshot(SessionId, TableId, Array.AsReadOnly((GuestState[])guests.Clone()),
                pendingInspection, failure);
        }

        public IReadOnlyList<BetDecision> GetBetDecisions(int minimumBet)
        {
            return GetBetDecisions(new BetContext(minimumBet, OrdinaryBet));
        }

        public IReadOnlyList<BetDecision> GetBetDecisions(BetContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            var decisions = new BetDecision[guests.Length];
            for (int i = 0; i < guests.Length; i++)
                decisions[i] = DecideBet(guests[i], context);
            return Array.AsReadOnly(decisions);
        }

        public BetDecision GetBetDecision(string guestId, BetContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            return DecideBet(guests[FindGuestIndex(guestId, nameof(guestId))], context);
        }

        private BetDecision DecideBet(GuestState guest, BetContext context)
        {
            if (failure != null || guest.HasLeft || guest.Chips < context.MinimumBet)
                return new BetDecision(guest, 0, null, null);

            GuestProfile profile = guest.Profile;
            string optionId = profile.Has(GuestTrait.Follower) ? FindMajorityOption(guest.Id, context) : null;
            if (optionId == null && profile.Has(GuestTrait.Bold))
            {
                foreach (BetOption option in context.Options)
                {
                    if (option.Risk != BetRisk.High)
                        continue;
                    optionId = option.Id;
                    break;
                }
            }

            optionId = optionId ?? context.Options[0].Id;
            int amount = profile.RecommendBet(guest, context.MinimumBet, optionId);
            var reaction = new GuestReaction(GuestReactionType.ContinueBetting, guest, GuestProfile.ContinueLine);
            return new BetDecision(guest, amount, optionId, reaction);
        }

        private static string FindMajorityOption(string guestId, BetContext context)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (BetOption option in context.Options)
                counts.Add(option.Id, 0);

            int total = 0;
            foreach (PublicBet bet in context.PublicBets)
            {
                if (bet.BettorId == guestId || !counts.TryGetValue(bet.OptionId, out int count))
                    continue;
                counts[bet.OptionId] = count + 1;
                total++;
            }
            foreach (BetOption option in context.Options)
            {
                if (counts[option.Id] > total / 2)
                    return option.Id;
            }
            return null;
        }

        public bool Encourage(string guestId,int amount=12){
            if(failure!=null||pendingInspection!=null||amount<=0)return false;
            int i=FindGuestIndex(guestId,nameof(guestId));var guest=guests[i];if(guest.HasLeft)return false;
            guests[i]=new GuestState(guest.Profile,guest.Chips,Math.Min(100,guest.BettingWillingness+amount),guest.Alertness,guest.ConsecutiveLosses,guest.Wins,guest.HasLeft,guest.ConsecutiveWins);
            return true;
        }

        public IReadOnlyList<GuestReaction> SettleRound(string roundId, IReadOnlyList<RoundSettlement> settlements)
        {
            RequireId(roundId, nameof(roundId));
            if (failure != null || settledRounds.Contains(roundId))
                return Array.Empty<GuestReaction>();
            if (settlements == null)
                throw new ArgumentNullException(nameof(settlements));

            var nextGuests = (GuestState[])guests.Clone();
            var seenGuests = new bool[guests.Length];
            var reactions = new List<GuestReaction>();
            foreach (RoundSettlement settlement in settlements)
            {
                if (settlement == null)
                    throw new ArgumentException("A round settlement cannot contain null entries.", nameof(settlements));

                int index = FindGuestIndex(settlement.GuestId, nameof(settlements));
                if (seenGuests[index])
                    throw new ArgumentException("A guest can appear only once per round.", nameof(settlements));
                seenGuests[index] = true;

                GuestState guest = guests[index];
                GuestState updated = ApplySettlement(guest, settlement);
                nextGuests[index] = updated;
                if (!guest.HasLeft && updated.HasLeft)
                {
                    string line = updated.ConsecutiveLosses >= 2 ? "连输两把，今天就到这里。" : "赢得够多了，我先走了。";
                    reactions.Add(new GuestReaction(GuestReactionType.LeftTable, updated, line));
                }
            }

            // Commit and remember the ID only after validating every guest's result.
            guests = nextGuests;
            settledRounds.Add(roundId);
            return reactions.AsReadOnly();
        }

        public ObservationResult ObserveAction(string actionId, IReadOnlyList<string> observerGuestIds, int riskIncrease)
        {
            RequireId(actionId, nameof(actionId));
            if (failure != null || observedActions.Contains(actionId))
                return new ObservationResult(Array.Empty<GuestReaction>(), null);
            if (observerGuestIds == null)
                throw new ArgumentNullException(nameof(observerGuestIds));
            if (riskIncrease < 0)
                throw new ArgumentOutOfRangeException(nameof(riskIncrease));

            var observers = new bool[guests.Length];
            foreach (string guestId in observerGuestIds)
                observers[FindGuestIndex(guestId, nameof(observerGuestIds))] = true;

            observedActions.Add(actionId);
            var reactions = new List<GuestReaction>();
            GuestState initiator = null;
            for (int i = 0; i < guests.Length; i++)
            {
                GuestState guest = guests[i];
                if (!observers[i] || guest.HasLeft || riskIncrease == 0)
                    continue;

                decimal alertness = Math.Min(GuestProfile.MaxAlertness,
                    guest.Alertness + guest.Profile.ObserveRisk(riskIncrease));
                if (alertness != guest.Alertness)
                {
                    guest = guest.WithAlertness(alertness);
                    guests[i] = guest;
                    reactions.Add(new GuestReaction(GuestReactionType.Suspicious, guest, GuestProfile.SuspiciousLine));
                }

                if (pendingInspection == null && initiator == null && alertness >= inspectionThreshold)
                    initiator = guest;
            }

            InspectionRequest newInspection = null;
            if (initiator != null)
            {
                newInspection = new InspectionRequest(actionId, initiator.Id);
                pendingInspection = newInspection;
                reactions.Add(new GuestReaction(GuestReactionType.InspectionRequested, initiator,
                    GuestProfile.InspectionLine));
            }

            return new ObservationResult(reactions.AsReadOnly(), newInspection);
        }

        // A completed distraction can calm observers, but never clears an existing inspection.
        public void CalmObservers(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (pendingInspection != null || failure != null) return;
            for (int i = 0; i < guests.Length; i++)
                if (!guests[i].HasLeft)
                    guests[i] = guests[i].WithAlertness(Math.Max(0m, guests[i].Alertness - amount));
        }

        public InspectionResolution ResolveInspection(Guid inspectionId, bool confirmed)
        {
            if (pendingInspection == null || pendingInspection.Id != inspectionId)
                return new InspectionResolution(InspectionStatus.Ignored, null, null);

            InspectionRequest inspection = pendingInspection;
            int index = FindGuestIndex(inspection.InitiatorGuestId, nameof(inspectionId));
            GuestState initiator = guests[index];
            pendingInspection = null;

            if (confirmed)
            {
                failure = new TableFailure(inspection);
                var confirmedReaction = new GuestReaction(GuestReactionType.InspectionConfirmed, initiator,
                    GuestProfile.ConfirmedLine);
                return new InspectionResolution(InspectionStatus.Confirmed, confirmedReaction, failure);
            }

            GuestState updated = initiator.WithAlertness(GuestProfile.ClearedInspectionAlertness);
            guests[index] = updated;
            var clearedReaction = new GuestReaction(GuestReactionType.InspectionCleared, updated,
                GuestProfile.ClearedLine);
            return new InspectionResolution(InspectionStatus.Cleared, clearedReaction, null);
        }

        private static GuestState ApplySettlement(GuestState guest, RoundSettlement settlement)
        {
            GuestRoundOutcome outcome = settlement.Outcome;
            int delta = settlement.ChipDelta;
            switch (outcome)
            {
                case GuestRoundOutcome.DidNotPlay:
                case GuestRoundOutcome.Push:
                    if (delta != 0)
                        throw new ArgumentException("A push or skipped round requires a zero chip delta.", nameof(settlement));
                    break;
                case GuestRoundOutcome.Win:
                    if (delta < 0)
                        throw new ArgumentException("A win cannot have a negative chip delta.", nameof(settlement));
                    break;
                case GuestRoundOutcome.Loss:
                    if (delta > 0)
                        throw new ArgumentException("A loss cannot have a positive chip delta.", nameof(settlement));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(settlement), "Unknown round outcome.");
            }

            if (outcome == GuestRoundOutcome.DidNotPlay)
                return guest;
            if (guest.HasLeft)
                throw new ArgumentException("A guest who has left cannot participate in a new round.", nameof(settlement));
            if (outcome == GuestRoundOutcome.Push)
                return guest;

            long chips = (long)guest.Chips + delta;
            if (chips < 0 || chips > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(settlement), "The new chip balance must fit in a non-negative int.");

            GuestProfile profile = guest.Profile;
            if (outcome == GuestRoundOutcome.Win)
            {
                int wins = (int)Math.Min(int.MaxValue, (long)guest.Wins + 1);
                bool content = GuestWagerEconomy.ShouldLeave(profile.StartingChips,(int)chips,0,wins,profile.PolicyTraits);
                return new GuestState(profile, (int)chips, GuestWagerEconomy.AfterWin(guest.BettingWillingness,profile.PolicyTraits), guest.Alertness, 0, wins, content, guest.ConsecutiveWins+1);
            }

            int losses = (int)Math.Min(int.MaxValue, (long)guest.ConsecutiveLosses + 1);
            int willingness = Math.Max(profile.MinimumWillingness, guest.BettingWillingness - profile.WillingnessLoss);
            bool cautious = GuestWagerEconomy.ShouldLeave(profile.StartingChips,(int)chips,losses,guest.Wins,profile.PolicyTraits);
            return new GuestState(profile, (int)chips, willingness, guest.Alertness, losses, guest.Wins, cautious);
        }

        private int FindGuestIndex(string guestId, string parameterName)
        {
            RequireId(guestId, parameterName);
            for (int i = 0; i < guests.Length; i++)
            {
                if (string.Equals(guests[i].Id, guestId, StringComparison.Ordinal))
                    return i;
            }
            throw new ArgumentException("Unknown guest ID: " + guestId, parameterName);
        }

        private static void RequireId(string id, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("An ID must contain a non-whitespace character.", parameterName);
        }
    }
}
