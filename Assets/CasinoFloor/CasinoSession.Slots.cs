using System;
using System.IO;
using UnityEngine;

public sealed partial class CasinoSession
{
    internal const int SlotCount = 3;
    static int activeSlot = 1;

    internal enum SlotState { Empty, Saved, Unreadable, Completed }
    internal static string EndingTitle => CasinoLanguage.Chinese
        ? "结局1：真男人从不回头看爆炸" : "Ending 1: Real Men Don't Look Back at Explosions";
    internal bool EndingPending => state.endingStarted && string.IsNullOrEmpty(state.legendName);

    internal bool StartEnding()
    {
        if (IsPractice || !OwnsFactoryReset || state.endingStarted) return false;
        state.endingStarted = true;
        if (WriteSave(false)) return true;
        state.endingStarted = false;
        return false;
    }

    internal bool SignEnding(string name)
    {
        name = name?.Trim();
        if (!EndingPending || string.IsNullOrWhiteSpace(name) || name.Length > 16 ||
            Array.Exists(name.ToCharArray(), char.IsControl)) return false;
        state.legendName = name;
        if (WriteSave(false)) return true;
        state.legendName = null;
        return false;
    }

    internal readonly struct SlotInfo
    {
        internal readonly SlotState State;
        internal readonly int Credits;
        internal readonly int Level;
        internal readonly DateTime? SavedAt;
        internal readonly string Legend;

        internal SlotInfo(SlotState state, int credits = 0, int level = 0, DateTime? savedAt = null, string legend = null)
        {
            State = state;
            Credits = credits;
            Level = level;
            SavedAt = savedAt;
            Legend = legend;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSlotSelection() => activeSlot = 1;

    static string SlotPath(int slot)
    {
        if (slot < 1 || slot > SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
        // Keep the original ledger in slot 1 so existing games retain their progress.
        string filename = slot == 1 ? "casino-hacker-v1.json" : $"casino-hacker-slot-{slot}.json";
        return Path.Combine(Application.persistentDataPath, filename);
    }

    internal static SlotInfo InspectSlot(int slot)
    {
        string primary = SlotPath(slot);
        string validPath = primary;
        Ledger ledger = LoadLedger(validPath);
        if (ledger == null)
        {
            validPath = primary + ".bak";
            ledger = LoadLedger(validPath);
        }
        if (ledger == null)
            return new SlotInfo(File.Exists(primary) || File.Exists(validPath) ? SlotState.Unreadable : SlotState.Empty);

        DateTime? updated = File.Exists(validPath) ? File.GetLastWriteTime(validPath) : (DateTime?)null;
        var status = string.IsNullOrEmpty(ledger.legendName) ? SlotState.Saved : SlotState.Completed;
        return new SlotInfo(status, ledger.credits, 1 + ledger.experience / ExperiencePerLevel, updated, ledger.legendName);
    }

    internal static bool TryClearSlot(int slot)
    {
        string primary = SlotPath(slot);
        try
        {
            // Remove the recovery copy first so an emptied slot cannot reappear on reload.
            File.Delete(primary + ".bak");
            File.Delete(primary);
            return InspectSlot(slot).State == SlotState.Empty;
        }
        catch (DirectoryNotFoundException) { return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal static bool TryOpenSlot(int slot, bool createIfEmpty)
    {
        SlotState status = InspectSlot(slot).State;
        if (status == SlotState.Unreadable || status == SlotState.Completed) return false;
        if (status == SlotState.Empty)
        {
            if (!createIfEmpty) return false;
            var session = new CasinoSession(SlotPath(slot));
            session.state.tutorialStage = 1;
            if (!session.WriteSave(createOnly: true)) return false;
        }
        activeSlot = slot;
        return true;
    }
}
