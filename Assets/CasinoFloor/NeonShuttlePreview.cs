using System;
using CyberCasino.GuestBehavior;
using UnityEngine;

internal enum NeonShuttleDemo { NaturalPass, Recoverable, TooLate }

public sealed class NeonShuttlePreview : MonoBehaviour
{
    static readonly BetOption[] Options = { new BetOption(NeonShuttleGame.BetOptionId, BetRisk.Standard) };

    NeonShuttleDemo demo;
    NeonShuttleDemo? demoRequest;
    bool primeInspection, primeRequest, suspended;
    bool focused = true;
    NeonShuttleTable table;

    internal NeonShuttleTable Table => table;

    void Awake() => OpenRound();

    void Update()
    {
        if (!focused || suspended) return;
        if (primeRequest || demoRequest.HasValue)
        {
            if (primeRequest) primeInspection = !primeInspection;
            if (demoRequest.HasValue) demo = demoRequest.Value;
            primeRequest = false;
            demoRequest = null;
            OpenRound();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape)) table.RequestPause();
        table.Tick(Time.unscaledDeltaTime);
    }

    void OnGUI() => table?.Draw(new Rect(0, 0, Screen.width, Screen.height), demo, primeInspection,
        RequestDemo, RequestPrime);
    void OnApplicationFocus(bool active)
    {
        focused = active;
        table?.SetAudioPaused(!focused || suspended);
    }

    void OnApplicationPause(bool paused)
    {
        suspended = paused;
        table?.SetAudioPaused(!focused || suspended);
    }

    void OnDestroy() => table?.Close();

    void RequestDemo(NeonShuttleDemo selection)
    {
        if (!table.State.Active && !table.State.HasInspection) demoRequest = selection;
    }

    void RequestPrime()
    {
        if (!table.State.Active && !table.State.HasInspection) primeRequest = true;
    }

#if UNITY_EDITOR
    internal void ResetForCapture(NeonShuttleDemo selection)
    {
        demo = selection;
        OpenRound();
    }
#endif

    void OpenRound()
    {
        table?.Close();
        var session = CasinoSession.CreatePractice();
        session.Run.active = true;
        table = new NeonShuttleTable(session, CreateGuests(primeInspection), CreateGame(demo));
    }

    internal static NeonShuttleGame CreateGame(NeonShuttleDemo demo)
    {
        var ticks = new int[NeonShuttleGame.GateCount];
        for (int i = 0; i < ticks.Length; i++) ticks[i] = NeonShuttleGame.NaturalPassTick;
        if (demo == NeonShuttleDemo.Recoverable) ticks[0] = NeonShuttleGame.RecoverableCloseTick;
        if (demo == NeonShuttleDemo.TooLate) ticks[0] = NeonShuttleGame.HardCloseTick;
        return new NeonShuttleGame(ticks);
    }

    internal static GuestTableSession CreateGuests(bool primeInspection)
    {
        var catalog = new GuestCatalog(new GuestCatalogData
        {
            names = new[] { "Lin", "Morgan", "Rui" },
            identities = new[]
            {
                Identity(1, 400, "谨慎", "知足"),
                Identity(2, 400, "随大流", "轻信"),
                Identity(3, 700, "好赌", "胆大")
            },
            relationships = Array.Empty<GuestCatalogData.Relationship>()
        });
        var guests = new GuestTableSession(NeonShuttleGame.AnchorId, catalog, NeonShuttleGame.GuestCount, Options, seed: 14);
        if (primeInspection)
        {
            GuestState observer = guests.GetSnapshot().Guests[0];
            var observers = new[] { observer.Id };
            // The preview places one observer just below the normal inspection threshold.
            guests.ObserveAction("preview-alertness", observers, (observer.WagerTraits & WagerTraits.Trusting) != 0 ? 118 : 59);
        }
        return guests;
    }

    static GuestCatalogData.Identity Identity(int id, int chips, string firstTrait, string secondTrait) =>
        new GuestCatalogData.Identity
        {
            id = id,
            name = "Preview " + id,
            startingChips = chips,
            traits = new[] { firstTrait, secondTrait },
            introductions = new[] { "First ride", "Second ride", "Third ride" }
        };
}
