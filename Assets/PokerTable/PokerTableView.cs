using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static CasinoLanguage;

namespace CyberCasino.Poker
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed partial class PokerTableView : MonoBehaviour
    {
        public event Action<string> SkillRequested;
        internal event Action LanguageChanged;
        internal event Action<PokerSkillRequest> ContextualSkillRequested;

        private static readonly string[] SuitSymbols = { "♣", "♦", "♥", "♠" };
        private const float ReactionDuration = 3f;
        private readonly SeatDisplay[] seats = new SeatDisplay[3];
        private readonly CardDisplay[] cards = new CardDisplay[5];
        private readonly SkillDisplay[] skills = new SkillDisplay[4];
        private readonly HashSet<string> shownReactionIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<(PokerTableSound, string)> playedSounds = new HashSet<(PokerTableSound, string)>();
        [SerializeField] private AudioClip dealSound;
        [SerializeField] private AudioClip buttonClickSound;
        [SerializeField] private AudioClip suspicionSound;
        private int clickNumber;
        private Text streetText;
        private GameObject potChips;
        private Text potText;
        private Text actorText;
        private Text timerHeading;
        private Text timerTargetText;
        private Text secondsText;
        private GameObject reactionNotice;
        private Text reactionSummary;
        private Text reactionEffect;
        private Text reactionSuspicion;
        private string handId;
        private PokerTableReaction latestReaction;
        private string latestReactionSeat;

        internal float ButtonClickDuration => buttonClickSound ? buttonClickSound.length : 0;

        public void Render(PokerTableState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));

            EnsureLayout();
            RefreshLanguage();
            bool newHand = handId != state.HandId;
            handId = state.HandId;
            if (newHand)
            {
                reactionNotice.SetActive(false);
                GetComponent<AudioSource>().Stop();
            }

            string actor = null;
            for (int i = 0; i < seats.Length; i++)
            {
                var seat = At(state.Seats, i);
                bool acting = (!string.IsNullOrEmpty(seat?.Id) && seat.Id == state.ActingSeatId) || (!state.Preparing && state.NextDealSeat==i);
                RenderSeat(seats[i], seat, acting, newHand);
                if (acting) actor = "SEAT " + (i+1).ToString("00");
            }

            for (int i = 0; i < cards.Length; i++)
                RenderCard(cards[i], At(state.CommunityCards, i));

            for (int i = 0; i < skills.Length; i++)
            {
                var skill = At(state.Skills, i);
                var display = skills[i];
                display.Request = skill == null ? default : new PokerSkillRequest(skill, state);
                display.Button.gameObject.SetActive(!string.IsNullOrEmpty(display.Request.SkillId));
                bool available = skill?.Available ?? false;
                display.Button.interactable = available;
                display.Label.text = T(skill?.Label) ?? string.Empty;
                bool primary = available && (skill.Id == "start" || skill.Id == "deal" || skill.Id == "continue");
                var colors = display.Button.colors;
                colors.normalColor = primary ? (Color)Gold : Rgb(0x41333A);
                colors.highlightedColor = primary ? Rgb(0xF3CF8C) : Rgb(0x634640);
                colors.selectedColor = colors.highlightedColor;
                display.Button.colors = colors;
                display.Label.color = primary ? PixelCasinoSkin.TicketInk : available ? Ink : Muted;
                display.DisabledReason.text = available ? string.Empty : T(skill?.DisabledReason) ?? string.Empty;
            }

            RenderDeckWindow(state);
            if (state.TopDeck != null && state.TopDeck.Length > 0) RenderResults(state);
            streetText.text = T(string.IsNullOrEmpty(state.Street) ? "COMMUNITY CARDS" : state.Street);
            potChips.SetActive(state.Pot > 0);
            potText.text = state.Pot.ToString("N0");
            actorText.text = T(string.IsNullOrEmpty(actor) ? "Waiting" : actor);
            RenderTimer(state);
            bool settled = !string.IsNullOrEmpty(state.Settlement);
            settlementOverlay.SetActive(settled);
            if (settled)
            {
                settlementText.text = state.Settlement;
                settlementOverlay.transform.SetAsLastSibling();
            }
            languageButton.transform.SetAsLastSibling();
        }

        private void RenderTimer(PokerTableState state)
        {
            int seconds = Mathf.Max(0, state.RemainingSeconds);
            bool running = state.TimerTarget != PokerTimerTarget.None;
            timerHeading.text = T(running && seconds == 0 ? "DEALER LOCKED" : "TIME LEFT");
            secondsText.text = running ? F("{0} s", seconds.ToString("00")) : "—";
            secondsText.color = !running ? Muted : seconds <= 5 ? Alert : Ink;
            timerTargetText.color = Ink;
            switch (state.TimerTarget)
            {
                case PokerTimerTarget.Seat:
                    string seatId = state.TimerSeatId;
                    PokerSeatState timedSeat = null;
                    if (!string.IsNullOrEmpty(seatId) && state.Seats != null)
                        timedSeat = Array.Find(state.Seats, seat => seat?.Id == seatId);
                    timerTargetText.text = T(!string.IsNullOrEmpty(timedSeat?.Name)
                        ? timedSeat.Name
                        : string.IsNullOrEmpty(seatId) ? "Unknown seat" : seatId);
                    break;
                case PokerTimerTarget.Dealer:
                    timerTargetText.text = T(seconds == 0 ? "Table continues" : "Remote link");
                    timerTargetText.color = Gold;
                    break;
                case PokerTimerTarget.None:
                    timerTargetText.text = T("No timer");
                    timerTargetText.color = Muted;
                    break;
                default:
                    timerTargetText.text = "—";
                    timerTargetText.color = Muted;
                    break;
            }
        }

        public void PlayReaction(PokerTableReaction reaction)
        {
            if (string.IsNullOrEmpty(reaction.SeatId) || layout == null || !isActiveAndEnabled) return;

            foreach (var seat in seats)
            {
                if (seat.Id != reaction.SeatId) continue;
                if (!string.IsNullOrEmpty(reaction.EventId) && !shownReactionIds.Add(reaction.EventId)) return;

                seat.ReactionHighlight.SetActive(true);
                seat.ReactionUntil = Time.unscaledTime + ReactionDuration;
                latestReaction = reaction;
                latestReactionSeat = string.IsNullOrEmpty(seat.RawName) ? seat.Id : seat.RawName;
                RenderLatestReaction();
                reactionNotice.SetActive(true);
                if (reaction.Sound || reaction.SuspicionDelta.GetValueOrDefault() > 0)
                    PlaySound(PokerTableSound.Suspicion, reaction.EventId, reaction.Sound);
                return;
            }
        }

        private void RenderLatestReaction()
        {
            reactionSummary.text = string.IsNullOrWhiteSpace(latestReaction.Message)
                ? F("{0} reacted", T(latestReactionSeat)) : ReactionSummary(latestReaction.Message);
            reactionEffect.text = ReactionEffect(latestReaction.Effect);
            reactionSuspicion.text = latestReaction.SuspicionDelta.HasValue
                ? F("Suspicion {0}", latestReaction.SuspicionDelta.Value.ToString("+0;-0;0"))
                : string.Empty;
        }

        public bool PlaySound(PokerTableSound sound, string eventId)
        {
            return !string.IsNullOrEmpty(eventId) && PlaySound(sound, eventId, null);
        }

        private bool PlaySound(PokerTableSound sound, string eventId, AudioClip clip)
        {
            if (!isActiveAndEnabled) return false;
            float gain = 0.78f;
            switch (sound)
            {
                case PokerTableSound.Deal:
                    if (!clip) clip = dealSound;
                    break;
                case PokerTableSound.ButtonClick:
                    if (!clip) clip = buttonClickSound;
                    gain = 0.48f;
                    break;
                case PokerTableSound.Suspicion:
                    if (!clip) clip = suspicionSound;
                    break;
            }

            if (!clip || (!string.IsNullOrEmpty(eventId) && !playedSounds.Add((sound, eventId)))) return false;
            GetComponent<AudioSource>().PlayOneShot(clip, gain);
            return true;
        }

        private void PlayButtonClick()
        {
            PlaySound(PokerTableSound.ButtonClick, "table-ui-click-" + (++clickNumber));
        }

        private void Update()
        {
            if (layout == null) return;
            AnimateTransfers();

            foreach (var seat in seats)
            {
                AnimateSeat(seat);
                if (seat.ReactionHighlight.activeSelf && Time.unscaledTime >= seat.ReactionUntil)
                    seat.ReactionHighlight.SetActive(false);
            }
        }

        private static T At<T>(T[] items, int index)
        {
            return items != null && index >= 0 && index < items.Length ? items[index] : default;
        }

        private static void RenderSeat(SeatDisplay display, PokerSeatState seat, bool acting, bool newHand)
        {
            if (newHand || display.Id != seat?.Id)
                display.ReactionHighlight.SetActive(false);

            display.Position.text=seat?.PositionLabel??"";
            display.Winner=seat?.IsWinner??false;display.Loser=seat?.HasLost??false;display.Folded=seat?.Folded??false;
            display.Outcome.text=display.Winner?(seat.SplitWinner?"SPLIT":"WINNER"):display.Loser?"LOSS":"";
            display.Emotion.text=display.Winner?"Ha ha!":display.Loser?"...":"";
            display.Action.text=seat?.LastAction??"";
            if(display.Folded)display.Action.text="FOLD";
            display.Id = seat?.Id;
            display.Turn.SetActive(acting);
            display.Portrait.sprite = seat?.Portrait;
            display.Portrait.enabled = display.Portrait.sprite != null;
            display.RawName = seat == null ? "Open seat" : seat.Name;
            display.Name.text = T(display.RawName);
            display.Traits.text = T(seat?.Traits) ?? "";
            int amount = Mathf.Max(0, seat?.Stack ?? 0);
            if (newHand || !display.Initialized) { display.DisplayedStack=amount; display.PreviousStack=amount; display.Initialized=true; }
            if (display.TargetStack != amount) {
                display.LastDelta=amount-display.PreviousStack;
                display.PreviousStack=amount;
                display.ChangeUntil=Time.unscaledTime+2f;
            }
            display.TargetStack=amount;
            display.TargetAlert=Mathf.Clamp(seat?.Alertness ?? 0,0,100);
            if (newHand) display.DisplayedAlert=display.TargetAlert;
            display.Partner.SetActive(seat?.IsPartner ?? false);
            display.Escort.SetActive(seat?.IsEscortTarget ?? false);
            display.Bet.text = seat != null && seat.Bet>0 ? F("BET {0}", seat.Bet.ToString("N0")) : "";
            for (int i = 0; i < display.HoleCards.Length; i++)
                RenderCard(display.HoleCards[i], At(seat?.HoleCards, i));
        }

        private static void RenderCard(CardDisplay display, PokerCard card)
        {
            bool faceUp = card.Visibility == PokerCardVisibility.FaceUp && !string.IsNullOrEmpty(card.Rank);
            if(faceUp && display.WasHidden) {
                var motion=display.Root.GetComponent<DealerCardReveal>();if(motion==null)motion=display.Root.AddComponent<DealerCardReveal>();motion.Flip();
            }
            display.WasHidden=card.Visibility==PokerCardVisibility.FaceDown;
            bool faceDown = card.Visibility == PokerCardVisibility.FaceDown;
            bool hasCard = faceUp || faceDown;
            display.Root.SetActive(hasCard || display.SlotMark != null);
            Sprite art = faceUp ? PixelCasinoSkin.Card(card.Rank, (int)card.Suit) : null;
            display.Face.sprite = art;
            display.FaceTint = art ? Color.white : hasCard ? Paper : EmptyCard;
            display.Face.color = display.FaceTint;
            display.Back.SetActive(faceDown);
            var red = card.Suit == PokerSuit.Diamonds || card.Suit == PokerSuit.Hearts;
            display.Rank.color = display.Suit.color = red ? RedSuit : DarkSuit;
            display.Rank.text = faceUp && !art ? card.Rank : string.Empty;
            display.Suit.text = faceUp && !art ? At(SuitSymbols, (int)card.Suit) ?? string.Empty : string.Empty;
            if (display.SlotMark != null) display.SlotMark.SetActive(!hasCard);
        }

        private sealed class SeatDisplay
        {
            public string Id;
            public string RawName;
            public RectTransform Root, MoneyRect, AlertFill;
            public Image Portrait;
            public bool Winner,Loser,Folded,Celebrating;
            public Text Position,Outcome,Emotion,Action;
            public Text Name, Traits, Stack, Delta, Bet;
            public GameObject Turn, Info, MoneyInfo, Partner, Escort;
            public GameObject[] ChipPieces;
            public float DisplayedStack, TargetStack, DisplayedAlert, TargetAlert, ChangeUntil;
            public int PreviousStack, LastDelta;
            public bool Initialized;
            public CardDisplay[] HoleCards;
            public GameObject ReactionHighlight;
            public float ReactionUntil;
        }

        private sealed class CardDisplay
        {
            public GameObject Root;
            public Image Face, BackGraphic;
            public Color FaceTint;
            public GameObject Back;
            public Text Rank;
            public Text Suit;
            public GameObject SlotMark;
            public bool WasHidden;
        }

        private sealed class SkillDisplay
        {
            public PokerSkillRequest Request;
            public Button Button;
            public Text Label;
            public Text DisabledReason;
        }
    }
}
