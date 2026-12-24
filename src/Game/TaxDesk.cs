using System.Linq;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange;

/// <summary>The game side of the tax office: a line at breakfast, a reminder about the bill and memory of which verdict has already been read.</summary>
internal static class TaxDesk
{
    private const string SeenKey = "ValleyExchange.TaxVerdict";
    private static readonly string[] Verdicts = { "tax-clean", "tax-remarks", "tax-fine", "tax-crush" };

    /// <summary>A verdict the player hasn't seen yet. The mark travels in the save with the character: the core doesn't need it.</summary>
    public static Chronicle? Verdict(Market m) => m.Chronicle.FirstOrDefault(c => Verdicts.Contains(c.Key)) is { } last && last.Day > Seen ? last : null;
    public static void Acknowledge(Chronicle verdict) => Game1.player.modData[SeenKey] = verdict.Day.ToString();
    private static int Seen => Game1.player.modData.TryGetValue(SeenKey, out string text) && int.TryParse(text, out int day) ? day : -1;

    /// <summary>The inspector or a bill is waiting for the player: a reason for an exclamation mark on the tab.</summary>
    public static bool Waiting(Market m) => m.TaxOn && (m.Tax.Bill != null || m.Tax.Audit is { Moved: false } || Verdict(m) != null);

    /// <summary>No more than one line per morning. The bill matters more: what's sealed is visible on screen anyway, but a deadline runs out silently.</summary>
    public static string? Morning(Market m)
    {
        if (!m.TaxOn) return null; var t = m.Tax; int day = m.State.Day;
        if (t.Bill is { } bill && bill.Deadline - day is 0 or 1) return T.Get(bill.Deadline == day ? "taxui.morning.last" : "taxui.morning.bill", new { gold = T.Gold(bill.Due) });
        if (t.Audit is { } a) return T.Get("taxui.morning." + (a.Target == "" ? "trades" : a.Target), new { n = day - a.Start + 1, all = TaxCatalog.Days, plant = a.Plant == "" ? "" : T.Get($"plant.{a.Plant}.name") });
        return Verdict(m)?.Day == day ? T.Get("taxui.morning.verdict") : null;
    }
}
