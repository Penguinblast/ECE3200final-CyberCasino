using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static CasinoLanguage;

namespace CyberCasino.Poker
{
    [RequireComponent(typeof(PokerTableView))]
    public sealed class PokerTablePreview : MonoBehaviour
    {
        private const float TurnSeconds = 18f;
        private const float DealerSeconds = 8f;
        private const float TimeoutDisplaySeconds = 1.5f;
        private const string StackSkill = "stack";
        private const string PeekSkill = "peek";
        private const string SwapSkill = "swap";
        private const string DistractSkill = "distract";

        [SerializeField] private Sprite guestA;
        [SerializeField] private Sprite guestB;
        [SerializeField] private Sprite guestC;
        [SerializeField] private string lobbyScenePath;
        [SerializeField] private bool useFixedDeckOrder;

        private readonly CasinoPauseMenu pauseMenu = new CasinoPauseMenu();
        private PokerTableView view;
        private PokerTableState state;
        private PokerHand hand;
        private float remaining;
        private float pausedSeatSeconds;
        private float advanceAfter;
        private float pauseStarted;
        private int handNumber;
        private int windowNumber;
        private int actorIndex;
        private bool leaving;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private Button dealHoleCardButton;
        private Button nextStreetButton;
#endif

        private bool DealerWindowOpen => state.TimerTarget == PokerTimerTarget.Dealer;

        private void Start()
        {
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            view = GetComponent<PokerTableView>();
            CasinoAudioSettings.StartMusic(gameObject);
            if (!string.IsNullOrEmpty(lobbyScenePath))
                view.SetLobbyAction(ReturnToLobby, CasinoStartupMenu.PracticeOpenedFromMenu);

            state = new PokerTableState
            {
                Seats = new[]
                {
                    new PokerSeatState { Id = "seat-01", Name = "Guest A", Portrait = CasinoCharacterArt.Guest(3) ?? guestA, Stack = 1250 },
                    new PokerSeatState { Id = "seat-02", Name = "Guest B", Portrait = CasinoCharacterArt.Guest(13) ?? guestB, Stack = 1840 },
                    new PokerSeatState { Id = "seat-03", Name = "Guest C", Portrait = CasinoCharacterArt.Guest(10) ?? guestC, Stack = 920 }
                },
                Skills = new[]
                {
                    new PokerSkillState { Id = PeekSkill, Label = "Peek" },
                    new PokerSkillState { Id = SwapSkill, Label = "Swap" },
                    new PokerSkillState { Id = DistractSkill, Label = "Distract" },
                    new PokerSkillState { Id = StackSkill, Label = "Stack Deck" }
                }
            };

            view.ContextualSkillRequested += OnSkillRequested;
            view.LanguageChanged += RenderHand;
            view.SetNextHand(NewHand);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            (dealHoleCardButton, nextStreetButton) = view.AddPreviewToolbar(
                NextActor, () => ChangeTime(-5), ResetTime, () => ChangeTime(5),
                TestReactionA, TestReactionB, DealNext, DealNext, NewHand);
#endif
            NewHand();
            view.RulesRequested += OpenPracticeRules;
            if (PlayerPrefs.GetInt("Casino.PracticeRules.Read", 0) == 0) OpenPracticeRules();
        }

        private void OpenPracticeRules()
        {
            if (pauseMenu.IsOpen || leaving) return;
            pauseStarted = Time.unscaledTime;
            view.SetPausedByMenu(true);
            pauseMenu.OpenRules("table.poker-practice", () => {
                PlayerPrefs.SetInt("Casino.PracticeRules.Read", 1);
                PlayerPrefs.Save();
            });
        }

        private void Update()
        {
            if (leaving || state == null) return;

            if (Input.GetKeyDown(KeyCode.F1) && !pauseMenu.IsOpen) { OpenPracticeRules(); return; }
            if (Input.GetKeyDown(KeyCode.Escape) || (Input.GetKeyDown(KeyCode.F1) && pauseMenu.ShowingRules))
            {
                if (pauseMenu.IsOpen)
                {
                    pauseMenu.Back();
                    if (!pauseMenu.IsOpen) ResumePractice();
                }
                else
                {
                    pauseStarted = Time.unscaledTime;
                    pauseMenu.Open("table.poker-practice");
                    view.SetPausedByMenu(true);
                }
                return;
            }
            if (pauseMenu.IsOpen) return;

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

        private void OnGUI()
        {
            if (!pauseMenu.IsOpen) return;
            pauseMenu.Draw(leavePractice: ReturnToLobby);
            if (!pauseMenu.IsOpen) ResumePractice();
        }

        private void ResumePractice()
        {
            if (advanceAfter > pauseStarted) advanceAfter += Time.unscaledTime - pauseStarted;
            view.SetPausedByMenu(false);
        }

        private void SetTime(float seconds)
        {
            int previousSeconds = state.RemainingSeconds;
            SetRemainingSeconds(seconds);
            if (state.RemainingSeconds != previousSeconds) RenderHand();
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
            string destination = CasinoStartupMenu.PracticeOpenedFromMenu ? CasinoStartupMenu.MenuScene : lobbyScenePath;
            CasinoStartupMenu.ClearPracticeEntry();
            SceneManager.LoadScene(destination);
        }

        private void NewHand()
        {
            hand = new PokerHand((++handNumber).ToString(), state.Seats.Length, useFixedDeckOrder);
            state.HandId = hand.Id;
            state.Street = "PRE-FLOP";
            state.Settlement = null;
            SetBets(0, 0, 0, 0);
            actorIndex = 1;
            state.ActingSeatId = state.Seats[actorIndex].Id;
            SetTimer(PokerTimerTarget.Seat, state.ActingSeatId, TurnSeconds);
            PublishCards();
            RenderHand();
        }

        private void DealNext()
        {
            if (leaving) return;
            PokerHandPhase dealtPhase = hand.Phase;
            if (!hand.Deal()) return;

            // A request from before the deal belongs to a different opportunity.
            // Keep the running countdown when advancing within an open window.
            if (DealerWindowOpen) state.DealerWindowId = ++windowNumber;

            switch (dealtPhase)
            {
                case PokerHandPhase.HoleCards:
                    if (hand.Phase == PokerHandPhase.Flop) SetBets(50, 100, 0, 150);
                    break;
                case PokerHandPhase.Flop:
                    state.Street = "FLOP";
                    SetBets(100, 200, 100, 640);
                    break;
                case PokerHandPhase.Turn:
                    state.Street = "TURN";
                    SetBets(0, 350, 350, 1340);
                    break;
                case PokerHandPhase.River:
                    state.Street = "RIVER";
                    SetBets(200, 200, 0, 1740);
                    break;
            }

            PublishCards();
            RenderHand();
            view.PlaySound(PokerTableSound.Deal, hand.Id + ":deal-" + hand.CardsDealt);
        }

        private void PublishCards()
        {
            state.Phase = hand.Phase;
            state.PendingDealCount = hand.PendingDealCount;
            state.CommunityCards = hand.PublicBoard();

            var targets = new List<PokerHoleCardTarget>();
            for (int i = 0; i < state.Seats.Length; i++)
            {
                var seat = state.Seats[i];
                seat.HoleCards = hand.PublicHoleCards(i);
                if (hand.Phase == PokerHandPhase.Complete) continue;
                for (int card = 0; card < seat.HoleCards.Length; card++)
                    targets.Add(new PokerHoleCardTarget(seat.Id, card));
            }

            state.HoleCardTargets = targets.ToArray();
        }

        private void SetBets(int first, int second, int third, int pot)
        {
            state.Seats[0].Bet = first;
            state.Seats[1].Bet = second;
            state.Seats[2].Bet = third;
            state.Pot = pot;
        }

        private void SettleHand()
        {
            if (leaving || !hand.Settle()) return;

            state.ActingSeatId = null;
            SetTimer(PokerTimerTarget.None, null, 0);
            PublishCards();
            RenderHand();
        }

        private void RenderHand()
        {
            UpdateSkillAvailability();
            if (hand.Phase == PokerHandPhase.Complete)
                state.Settlement = T("Practice hand complete") + "\n" + F("{0} chips in the pot", state.Pot.ToString("N0"));
            view.SetLinkStatus(T("Poker practice"), T("Practice results do not affect the casino ledger."));
            view.Render(state);

            switch (hand.Phase)
            {
                case PokerHandPhase.HoleCards:
                    view.SetHandAction("Deal next card", DealNext);
                    break;
                case PokerHandPhase.Flop:
                    view.SetHandAction("Deal flop", DealNext);
                    break;
                case PokerHandPhase.Turn:
                    view.SetHandAction("Deal turn", DealNext);
                    break;
                case PokerHandPhase.River:
                    view.SetHandAction("Deal river", DealNext);
                    break;
                case PokerHandPhase.Settlement:
                    view.SetHandAction("Settle hand", SettleHand);
                    break;
                case PokerHandPhase.Complete:
                    view.SetHandAction(null, null);
                    break;
            }

            if (hand.Phase == PokerHandPhase.Complete) view.SetDealerWindowAction(null, null);
            else if (DealerWindowOpen) view.SetDealerWindowAction("Close dealer window", CloseDealerWindow);
            else view.SetDealerWindowAction("Open dealer window", OpenDealerWindow);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            dealHoleCardButton.interactable = hand.Phase == PokerHandPhase.HoleCards;
            nextStreetButton.interactable = hand.Phase != PokerHandPhase.HoleCards && hand.PendingDealCount > 0;
#endif
        }

        private void NextActor()
        {
            if (leaving || hand.Phase == PokerHandPhase.Complete) return;

            actorIndex = (actorIndex + 1) % state.Seats.Length;
            state.ActingSeatId = state.Seats[actorIndex].Id;
            if (DealerWindowOpen) pausedSeatSeconds = TurnSeconds;
            else SetTimer(PokerTimerTarget.Seat, state.ActingSeatId, TurnSeconds);
            RenderHand();
        }

        private void OpenDealerWindow()
        {
            if (leaving || DealerWindowOpen || hand.Phase == PokerHandPhase.Complete) return;

            pausedSeatSeconds = remaining;
            state.DealerWindowId = ++windowNumber;
            SetTimer(PokerTimerTarget.Dealer, null, DealerSeconds);
            RenderHand();
        }

        private void CloseDealerWindow()
        {
            if (leaving || !DealerWindowOpen) return;

            SetTimer(PokerTimerTarget.Seat, state.ActingSeatId, pausedSeatSeconds);
            RenderHand();
        }

        private void SetTimer(PokerTimerTarget target, string timedSeatId, float seconds)
        {
            state.TimerTarget = target;
            state.TimerSeatId = timedSeatId;
            if (target != PokerTimerTarget.Dealer) state.DealerWindowId = 0;
            SetRemainingSeconds(seconds);
        }

        private void UpdateSkillAvailability()
        {
            PokerHoleCardTarget? holeTarget = null;
            foreach (var target in state.HoleCardTargets)
            {
                if (!holeTarget.HasValue) holeTarget = target;
                if (target.SeatId != state.ActingSeatId) continue;
                holeTarget = target;
                break;
            }

            foreach (var skill in state.Skills)
            {
                skill.TargetSeatId = skill.Id == DistractSkill ? state.ActingSeatId : null;
                skill.TargetCardIndex = null;
                if (skill.Id == PeekSkill || skill.Id == SwapSkill)
                {
                    skill.TargetSeatId = holeTarget?.SeatId;
                    skill.TargetCardIndex = holeTarget?.CardIndex;
                }

                skill.DisabledReason = GetSkillDisabledReason(new PokerSkillRequest(skill, state));
                skill.Available = skill.DisabledReason == null;
            }
        }

        private string GetSkillDisabledReason(PokerSkillRequest request)
        {
            if (hand == null || leaving || request.HandId != hand.Id) return "Hand unavailable";
            if (hand.Phase == PokerHandPhase.Complete) return "Hand settled";
            if (!DealerWindowOpen || request.WindowId != state.DealerWindowId) return "Dealer window closed";
            if (request.Phase != hand.Phase) return "Hand phase changed";
            if (remaining <= 0) return "Dealer window expired";

            switch (request.SkillId)
            {
                case StackSkill:
                    if (hand.PendingDealCount == 0) return "No upcoming deal";
                    return request.SeatId == null && !request.CardIndex.HasValue ? null : "Invalid deal target";
                case PeekSkill:
                case SwapSkill:
                    int seat = Array.FindIndex(state.Seats, player => player.Id == request.SeatId);
                    return seat >= 0 && request.CardIndex is int index && index >= 0 && index < hand.HoleCardCount(seat)
                        ? null : "No valid hole card";
                case DistractSkill:
                    return !request.CardIndex.HasValue && Array.Exists(state.Seats, player => player.Id == request.SeatId)
                        ? null : "No valid seat";
                default:
                    return "Unknown skill";
            }
        }

        internal bool TryRequestSkill(PokerSkillRequest request)
        {
            // Future effects can use this same validation before touching the hand.
            return GetSkillDisabledReason(request) == null;
        }

        private void OnSkillRequested(PokerSkillRequest request)
        {
            if (!TryRequestSkill(request)) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[Poker preview] Validated skill: " + request.SkillId, this);
#endif
        }

        private void OnDestroy()
        {
            if (view == null) return;
            view.ContextualSkillRequested -= OnSkillRequested;
            view.LanguageChanged -= RenderHand;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void ResetTime()
        {
            if (state.TimerTarget != PokerTimerTarget.None)
                SetTime(DealerWindowOpen ? DealerSeconds : TurnSeconds);
        }

        private void ChangeTime(int delta)
        {
            if (state.TimerTarget != PokerTimerTarget.None)
                SetTime(state.RemainingSeconds + delta);
        }

        private void TestReactionA()
        {
            view.PlayReaction(new PokerTableReaction("preview-a-" + state.HandId, "seat-02",
                "Skill A raised seat 2's suspicion.", "One hole card was peeked.", 12));
        }

        private void TestReactionB()
        {
            view.PlayReaction(new PokerTableReaction("preview-b-" + state.HandId, "seat-03",
                "Skill B lowered seat 3's suspicion.", "Attention was diverted.", -7));
        }
#endif
    }
}
