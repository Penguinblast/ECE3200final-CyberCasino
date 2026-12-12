using System;
using UnityEngine;

namespace CyberCasino.Poker
{
    [Serializable]
    public sealed class PokerTableState
    {
        public string StageName,StageHint,LastSkill;public bool TimerRunning;public float LastTimeCost;
        // Seats are in physical order, from the dealer's left to right.
        public PokerSeatState[] Seats = Array.Empty<PokerSeatState>();
        public PokerCard[] CommunityCards = Array.Empty<PokerCard>();
        public PokerSkillState[] Skills = Array.Empty<PokerSkillState>();
        // Change this ID when a new hand begins to clear transient reactions.
        public PokerCard[] TopDeck = Array.Empty<PokerCard>();
        public PokerCard[] BottomDeck = Array.Empty<PokerCard>();
        public string Operation;
        public string ActiveOperation;
        public bool Guided;
        public string TableTip;
        public const int DealDepth = 2;
        public bool CanDealFromDeck;
        public bool CanOperate,Preparing,StashPresent,PartnerAvailable;
        public PokerCard StashCard;public string Tracking,PartnerIntent;public float CoverSeconds;public int NextDealSeat = -1;
        public float ActionProgress;
        public int ActiveIndex,DistractionsLeft,CompletedActions;
        public float DistractionRemaining;
        public string HandId;
        public string Street;
        // Phase describes the next hand action. Street describes the visible board.
        public PokerHandPhase Phase;
        public int PendingDealCount;
        public PokerHoleCardTarget[] HoleCardTargets = Array.Empty<PokerHoleCardTarget>();
        public int DealerWindowId;
        public int Pot;
        public string ActingSeatId;
        public PokerTimerTarget TimerTarget;
        // Only used when TimerTarget is Seat. It can differ from ActingSeatId.
        public string TimerSeatId;
        public int RemainingSeconds;
        public bool Resolving;public float PayoutProgress;public int[] PayoutAwards;public string ResultTitle,ActionLog;
        public string Settlement;
    }

    public enum PokerHandPhase { HoleCards, Flop, Turn, River, Settlement, Complete }
    public enum PokerTimerTarget { Unspecified, Seat, Dealer, None }
    public enum PokerTableSound { Deal, ButtonClick, Suspicion }

    public readonly struct PokerHoleCardTarget
    {
        public string SeatId { get; }
        public int CardIndex { get; }

        public PokerHoleCardTarget(string seatId, int cardIndex)
        {
            SeatId = seatId;
            CardIndex = cardIndex;
        }
    }

    [Serializable]
    public sealed class PokerSeatState
    {
        public string Id;
        public string Name;
        public string PositionLabel;public bool Folded,IsWinner,SplitWinner,HasLost;public string LastAction;public int NetGain;
        public string Traits;
        public float Alertness;
        public bool IsPartner;
        public bool IsEscortTarget;
        public Sprite Portrait;
        public int Stack;
        // Chips wagered by this seat in the current betting round.
        public int Bet;
        public PokerCard[] HoleCards = Array.Empty<PokerCard>();
    }

    public enum PokerSuit { Clubs, Diamonds, Hearts, Spades }
    public enum PokerCardVisibility { FaceUp, FaceDown, Empty }

    [Serializable]
    public struct PokerCard
    {
        public string Rank;
        public PokerSuit Suit;
        public PokerCardVisibility Visibility;

        public static PokerCard FaceDown => new PokerCard(null, default, PokerCardVisibility.FaceDown);

        public PokerCard(string rank, PokerSuit suit, PokerCardVisibility visibility = PokerCardVisibility.FaceUp)
        {
            Rank = rank;
            Suit = suit;
            Visibility = visibility;
        }
    }

    [Serializable]
    public sealed class PokerSkillState
    {
        public string Id;
        public string Label;
        public bool Available;
        public string DisabledReason;
        internal string TargetSeatId;
        internal int? TargetCardIndex;
    }

    internal readonly struct PokerSkillRequest
    {
        internal string SkillId { get; }
        internal string HandId { get; }
        internal int WindowId { get; }
        internal PokerHandPhase Phase { get; }
        internal string SeatId { get; }
        internal int? CardIndex { get; }

        internal PokerSkillRequest(PokerSkillState skill, PokerTableState state)
        {
            SkillId = skill.Id;
            HandId = state.HandId;
            WindowId = state.DealerWindowId;
            Phase = state.Phase;
            SeatId = skill.TargetSeatId;
            CardIndex = skill.TargetCardIndex;
        }
    }

    public readonly struct PokerTableReaction
    {
        public string EventId { get; }
        public string SeatId { get; }
        public string Message { get; }
        public string Effect { get; }
        public int? SuspicionDelta { get; }
        public AudioClip Sound { get; }

        public PokerTableReaction(string seatId, string message, AudioClip sound = null)
            : this(null, seatId, message, null, null, sound)
        {
        }

        public PokerTableReaction(string eventId, string seatId, string message, string effect,
            int? suspicionDelta, AudioClip sound = null)
        {
            EventId = eventId;
            SeatId = seatId;
            Message = message;
            Effect = effect;
            SuspicionDelta = suspicionDelta;
            Sound = sound;
        }
    }
}
