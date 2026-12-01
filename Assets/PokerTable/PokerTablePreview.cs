using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CyberCasino.Poker
{
    [RequireComponent(typeof(PokerTableView))]
    public sealed class PokerTablePreview : MonoBehaviour
    {
        private const float TurnSeconds = 18f;
        private const float DealerSeconds = 8f;
        private const float TimeoutDisplaySeconds = 1.5f;
        private const string WindowClosedReason = "Dealer window closed";
        private static readonly PokerCard[] SampleBoard =
        {
            new PokerCard("A", PokerSuit.Spades),
            new PokerCard("7", PokerSuit.Hearts),
            new PokerCard("J", PokerSuit.Clubs),
            new PokerCard("K", PokerSuit.Diamonds),
            new PokerCard("2", PokerSuit.Clubs)
        };

        [SerializeField] private Sprite guestA;
        [SerializeField] private Sprite guestB;
        [SerializeField] private Sprite guestC;
        [SerializeField] private string lobbyScenePath;

        private PokerTableView view;
        private PokerTableState state;
        private float remaining = TurnSeconds;
        private float pausedSeatSeconds;
        private float advanceAfter;
        private int handNumber;
        private int actorIndex = 1;
        private int operationCount;
        private bool leaving;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private Text dealerWindowLabel;
        private Button dealHandsButton;
        private Button nextStreetButton;
#endif

        private void Start()
        {
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            view = GetComponent<PokerTableView>();
            if (!string.IsNullOrEmpty(lobbyScenePath))
                view.SetLobbyAction(ReturnToLobby);

            state = new PokerTableState
            {
                Seats = new[]
                {
                    new PokerSeatState { Id = "seat-01", Name = "Guest A", Portrait = guestA, Stack = 1250 },
                    new PokerSeatState { Id = "seat-02", Name = "Guest B", Portrait = guestB, Stack = 1840 },
                    new PokerSeatState { Id = "seat-03", Name = "Guest C", Portrait = guestC, Stack = 920 }
                },
                Skills = new[]
                {
                    new PokerSkillState { Id = "peek", Label = "Peek", DisabledReason = WindowClosedReason },
                    new PokerSkillState { Id = "swap", Label = "Swap", DisabledReason = WindowClosedReason },
                    new PokerSkillState { Id = "distract", Label = "Distract", DisabledReason = WindowClosedReason }
                }
            };

            view.SkillRequested += OnSkillRequested;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            (dealHandsButton, nextStreetButton, dealerWindowLabel) = view.AddPreviewToolbar(
                NextActor, () => ChangeTime(-5), ResetTime, () => ChangeTime(5), ToggleDealerWindow,
                TestReactionA, TestReactionB, DealHands, NextStreet, NewHand);
#endif
            NewHand();
        }

        private void Update()
        {
            if (leaving || state == null) return;

            if (Input.GetKeyDown(KeyCode.Escape) && !string.IsNullOrEmpty(lobbyScenePath))
            {
                ReturnToLobby();
                return;
            }

            if (state.TimerTarget == PokerTimerTarget.None) return;

            if (remaining > 0)
            {
                SetTime(remaining - Time.unscaledDeltaTime);
                return;
            }

            if (Time.unscaledTime < advanceAfter) return;
            if (DealerWindowOpen) CloseDealerWindow();
            else NextActor();
        }

        private void SetTime(float seconds)
        {
            int previousSeconds = state.RemainingSeconds;
            SetRemainingSeconds(seconds);
            if (state.RemainingSeconds == previousSeconds) return;

            UpdateSkillAvailability();
            view.Render(state);
        }

        private void SetRemainingSeconds(float seconds)
        {
            remaining = Mathf.Max(0, seconds);
            state.RemainingSeconds = Mathf.CeilToInt(remaining);
            if (remaining == 0) advanceAfter = Time.unscaledTime + TimeoutDisplaySeconds;
        }

        private void ReturnToLobby()
        {
            if (leaving) return;
            leaving = true;
            StartCoroutine(LoadLobby());
        }

        private IEnumerator LoadLobby()
        {
            float duration = view.ButtonClickDuration;
            if (duration > 0) yield return new WaitForSecondsRealtime(duration);
            SceneManager.LoadScene(lobbyScenePath);
        }

        private void DealHoleCards()
        {
            foreach (var seat in state.Seats)
                seat.HoleCards = new[] { PokerCard.FaceDown, PokerCard.FaceDown };
        }

        private void SetCommunityCards(int count)
        {
            var board = new PokerCard[count];
            Array.Copy(SampleBoard, board, count);
            state.CommunityCards = board;
        }

        private void SetBets(int first, int second, int third, int pot)
        {
            state.Seats[0].Bet = first;
            state.Seats[1].Bet = second;
            state.Seats[2].Bet = third;
            state.Pot = pot;
        }

        private bool HasHoleCards => state.Seats[0].HoleCards.Length > 0;
        private bool DealerWindowOpen => state.TimerTarget == PokerTimerTarget.Dealer;

        private void NewHand()
        {
            state.HandId = (++handNumber).ToString();
            state.Street = "PRE-FLOP";
            state.Settlement = null;
            operationCount = 0;
            state.CommunityCards = Array.Empty<PokerCard>();
            foreach (var seat in state.Seats)
                seat.HoleCards = Array.Empty<PokerCard>();
            SetBets(0, 0, 0, 0);
            actorIndex = 1;
            state.ActingSeatId = state.Seats[actorIndex].Id;
            SetTimer(PokerTimerTarget.Seat, state.ActingSeatId, TurnSeconds);
            RenderHand();
        }

        private void DealPracticeHand()
        {
            DealFlop();
            if (DealerWindowOpen) RenderHand();
            else OpenDealerWindow();
            PlayDealSound("board-3");
        }

        private void DealFlop()
        {
            if (!HasHoleCards) DealHoleCards();
            state.Street = "FLOP";
            SetCommunityCards(3);
            SetBets(100, 200, 100, 640);
        }

        private void PlayDealSound(string dealId)
        {
            view.PlaySound(PokerTableSound.Deal, state.HandId + ":" + dealId);
        }

        private void SettleHand()
        {
            state.Settlement = "Practice hand complete\n" + state.Pot.ToString("N0") + " chips in the pot";
            state.ActingSeatId = null;
            SetTimer(PokerTimerTarget.None, null, 0);
            RenderHand();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void DealHands()
        {
            if (HasHoleCards) return;
            DealHoleCards();
            SetBets(50, 100, 0, 150);
            RenderHand();
            PlayDealSound("hole");
        }

        private void NextStreet()
        {
            switch (state.CommunityCards.Length)
            {
                case 0:
                    DealFlop();
                    break;
                case 3:
                    state.Street = "TURN";
                    SetCommunityCards(4);
                    // This mock state deliberately leaves the turn card face down.
                    state.CommunityCards[3] = PokerCard.FaceDown;
                    SetBets(0, 350, 350, 1340);
                    break;
                case 4:
                    state.Street = "RIVER";
                    SetCommunityCards(5);
                    state.Seats[2].HoleCards = new[]
                    {
                        new PokerCard("Q", PokerSuit.Diamonds),
                        new PokerCard("10", PokerSuit.Hearts)
                    };
                    SetBets(200, 200, 0, 1740);
                    break;
                default:
                    return;
            }

            RenderHand();
            PlayDealSound("board-" + state.CommunityCards.Length);
        }
#endif

        private void RenderHand()
        {
            view.Render(state);
            UpdateHandAction();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            dealHandsButton.interactable = !HasHoleCards;
            nextStreetButton.interactable = state.CommunityCards.Length < SampleBoard.Length;
#endif
        }

        private void UpdateHandAction()
        {
            if (!string.IsNullOrEmpty(state.Settlement)) view.SetHandAction(null, null);
            else if (operationCount > 0) view.SetHandAction("Settle hand", SettleHand);
            else if (state.CommunityCards.Length == 0) view.SetHandAction("Deal cards", DealPracticeHand);
            else if (!DealerWindowOpen) view.SetHandAction("Open dealer window", OpenDealerWindow);
            else view.SetHandAction(null, null);
        }

        private void NextActor()
        {
            actorIndex = (actorIndex + 1) % state.Seats.Length;
            state.ActingSeatId = state.Seats[actorIndex].Id;
            if (DealerWindowOpen) pausedSeatSeconds = TurnSeconds;
            else SetTimer(PokerTimerTarget.Seat, state.ActingSeatId, TurnSeconds);
            view.Render(state);
        }

        private void OpenDealerWindow()
        {
            pausedSeatSeconds = remaining;
            SetTimer(PokerTimerTarget.Dealer, null, DealerSeconds);
            RenderHand();
        }

        private void CloseDealerWindow()
        {
            SetTimer(PokerTimerTarget.Seat, state.ActingSeatId, pausedSeatSeconds);
            RenderHand();
        }

        private void SetTimer(PokerTimerTarget target, string timedSeatId, float seconds)
        {
            state.TimerTarget = target;
            state.TimerSeatId = timedSeatId;
            SetRemainingSeconds(seconds);
            UpdateSkillAvailability();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            dealerWindowLabel.text = DealerWindowOpen ? "Close dealer window" : "Open dealer window";
#endif
        }

        private void UpdateSkillAvailability()
        {
            string windowReason = null;
            if (!DealerWindowOpen) windowReason = WindowClosedReason;
            else if (state.RemainingSeconds == 0) windowReason = "Dealer window expired";

            foreach (var skill in state.Skills)
            {
                skill.DisabledReason = windowReason ?? (skill.Id == "swap" ? "Not equipped" : null);
                skill.Available = skill.DisabledReason == null;
            }
        }

        private void OnSkillRequested(string id)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[Poker preview] Skill ID = " + id, this);
#endif
            if (!DealerWindowOpen || state.RemainingSeconds == 0 || leaving) return;

            string eventId = state.HandId + ":skill-" + (++operationCount);
            var reaction = id == "peek"
                ? new PokerTableReaction(eventId, "seat-02", "Peek → Seat 02 grew suspicious", "One hole card peeked at", 12)
                : new PokerTableReaction(eventId, "seat-03", "Distract → Seat 03 grew suspicious", "Attention diverted", 8);
            view.PlayReaction(reaction);
            UpdateHandAction();
        }

        private void OnDestroy()
        {
            if (view != null) view.SkillRequested -= OnSkillRequested;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void ToggleDealerWindow()
        {
            if (DealerWindowOpen) CloseDealerWindow();
            else OpenDealerWindow();
        }

        private void ResetTime()
        {
            SetTime(DealerWindowOpen ? DealerSeconds : TurnSeconds);
        }

        private void ChangeTime(int delta)
        {
            SetTime(state.RemainingSeconds + delta);
        }

        private void TestReactionA()
        {
            view.PlayReaction(new PokerTableReaction("preview-a-" + state.HandId, "seat-02",
                "技能 A → 2 号位起了疑心", "已偷看一张手牌", 12));
        }

        private void TestReactionB()
        {
            view.PlayReaction(new PokerTableReaction("preview-b-" + state.HandId, "seat-03",
                "技能 B → 3 号位放松了警惕", "注意力已转移", -7));
        }
#endif
    }
}
