using System;
using System.Globalization;
using System.IO;
using System.Text;
using Card = DealerPrototype.Card;

internal sealed class BlackjackHitStrategy
{
    const string Header = "blackjack-hit-v1";
    const int PointTotals = 22;
    const int DealerValues = 10;
    internal const int StateCount = 2 * PointTotals * DealerValues;

    // Uppercase cells have a preferred action. Lowercase cells also allow a personality tie-break.
    readonly char[] choices = new char[StateCount];

    internal static int Key(BlackjackHandValue hand, Card upcard)
    {
        int dealerValue = upcard.Rank == 14 ? 1 : Math.Min(upcard.Rank, 10);
        return ((hand.IsSoft ? PointTotals : 0) + hand.Total) * DealerValues + dealerValue - 1;
    }

    internal static string Describe(int key)
    {
        int dealer = key % DealerValues + 1;
        int total = key / DealerValues;
        return string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}",
            total >= PointTotals ? "soft" : "hard", total % PointTotals, dealer == 1 ? "A" : dealer.ToString());
    }

    internal bool TryChooseHit(BlackjackHandValue hand, Card upcard, int risk, out bool hit)
    {
        hit = false;
        if (hand.Total >= 21) return false;
        char choice = choices[Key(hand, upcard)];
        if (choice == '\0') return false;
        hit = char.IsLower(choice) && risk != 0 ? risk > 0 : char.ToUpperInvariant(choice) == 'H';
        return true;
    }

    internal void Set(int key, char choice) => choices[key] = choice;
    internal char Choice(int key) => choices[key];

    internal string Serialize()
    {
        var text = new StringBuilder(Header).Append('\n');
        for (int key = 0; key < choices.Length; key++)
            if (choices[key] != '\0')
                text.Append(key.ToString(CultureInfo.InvariantCulture)).Append(',').Append(choices[key]).Append('\n');
        return text.ToString();
    }

    internal static BlackjackHitStrategy Parse(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        using (var reader = new StringReader(text))
        {
            if (reader.ReadLine() != Header) return null;
            var strategy = new BlackjackHitStrategy();
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string[] fields = line.Split(',');
                if (fields.Length != 2 ||
                    !int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out int key) ||
                    key >= StateCount || strategy.Choice(key) != '\0' ||
                    fields[1].Length != 1 || "HShs".IndexOf(fields[1][0]) < 0)
                    return null;
                strategy.Set(key, fields[1][0]);
            }
            return strategy;
        }
    }
}
