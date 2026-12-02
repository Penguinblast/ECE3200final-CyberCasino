using System;
using System.Collections.Generic;

namespace CyberCasino.GuestBehavior
{
    public sealed class GuestTableSession
    {
        private readonly HashSet<string> settledRounds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> observedActions = new HashSet<string>(StringComparer.Ordinal);
        private GuestState[] guests;
        private InspectionRequest pendingInspection;
        private TableFailure failure;

        public Guid SessionId { get; }
        public string TableId { get; }

        public GuestTableSession(string tableId)
        {
            RequireId(tableId, nameof(tableId));
            TableId = tableId;
            SessionId = Guid.NewGuid();
            guests = new[] { CreateGuest(GuestProfile.Tycoon), CreateGuest(GuestProfile.Novice) };
        }

        public GuestTableSnapshot GetSnapshot()
        {
            return new GuestTableSnapshot(SessionId, TableId, Array.AsReadOnly((GuestState[])guests.Clone()),
                pendingInspection, failure);
        }

        public IReadOnlyList<BetDecision> GetBetDecisions(int minimumBet)
        {
            if (minimumBet <= 0)
                throw new ArgumentOutOfRangeException(nameof(minimumBet));

            var decisions = new BetDecision[guests.Length];
            for (int i = 0; i < guests.Length; i++)
            {
                GuestState guest = guests[i];
                if (failure != null || guest.HasLeft || guest.Chips < minimumBet)
                {
                    decisions[i] = new BetDecision(guest, 0, null);
                    continue;
                }

                GuestProfile profile = guest.Profile;
                int amount = profile.RecommendBet(guest.BettingWillingness, guest.Chips, minimumBet);
                var reaction = new GuestReaction(GuestReactionType.ContinueBetting, guest, profile.ContinueLine);
                decisions[i] = new BetDecision(guest, amount, reaction);
            }
            return Array.AsReadOnly(decisions);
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
                    reactions.Add(new GuestReaction(GuestReactionType.LeftTable, updated, updated.Profile.LeaveLine));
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

                int alertness = (int)Math.Min(GuestProfile.MaxAlertness, (long)guest.Alertness + riskIncrease);
                if (alertness != guest.Alertness)
                {
                    guest = guest.WithAlertness(alertness);
                    guests[i] = guest;
                    reactions.Add(new GuestReaction(GuestReactionType.Suspicious, guest, guest.Profile.SuspiciousLine));
                }

                if (pendingInspection == null && initiator == null && alertness >= GuestProfile.InspectionThreshold)
                    initiator = guest;
            }

            InspectionRequest newInspection = null;
            if (initiator != null)
            {
                newInspection = new InspectionRequest(actionId, initiator.Id);
                pendingInspection = newInspection;
                reactions.Add(new GuestReaction(GuestReactionType.InspectionRequested, initiator,
                    initiator.Profile.InspectionLine));
            }

            return new ObservationResult(reactions.AsReadOnly(), newInspection);
        }

        // A completed distraction can calm observers, but never clears an existing inspection.
        public void CalmObservers(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (pendingInspection != null || failure != null) return;
            for (int i=0;i<guests.Length;i++)
                if (!guests[i].HasLeft) guests[i]=guests[i].WithAlertness(Math.Max(0,guests[i].Alertness-amount));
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
                    initiator.Profile.ConfirmedLine);
                return new InspectionResolution(InspectionStatus.Confirmed, confirmedReaction, failure);
            }

            GuestState updated = initiator.WithAlertness(GuestProfile.ClearedInspectionAlertness);
            guests[index] = updated;
            var clearedReaction = new GuestReaction(GuestReactionType.InspectionCleared, updated,
                updated.Profile.ClearedLine);
            return new InspectionResolution(InspectionStatus.Cleared, clearedReaction, null);
        }

        private static GuestState CreateGuest(GuestProfile profile)
        {
            return new GuestState(profile, profile.StartingChips, profile.StartingWillingness, 0, 0, false);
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
                return new GuestState(profile, (int)chips, guest.BettingWillingness, guest.Alertness, 0, false);

            int losses = (int)Math.Min(int.MaxValue, (long)guest.ConsecutiveLosses + 1);
            int willingness = Math.Max(profile.MinimumWillingness, guest.BettingWillingness - profile.WillingnessLoss);
            bool hasLeft = profile.LossStreakToLeave.HasValue && losses >= profile.LossStreakToLeave.Value;
            return new GuestState(profile, (int)chips, willingness, guest.Alertness, losses, hasLeft);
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
