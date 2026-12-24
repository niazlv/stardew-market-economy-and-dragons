using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>Tax office: an enemy you beat with paperwork. The player draws its attention themselves, by what they do.</summary>
public sealed class TaxState
{
    /// <summary>Tax office interest, 0–100. Below 30 there are only rare routine audits.</summary>
    public double Heat;
    /// <summary>Business profit since the season started, not yet declared.</summary>
    public double Profit;
    /// <summary>Tax hidden in past seasons: that's what the audit looks for.</summary>
    public double Hidden;
    public TaxBill? Bill;
    public AuditState? Audit;
    /// <summary>Accountant: a daily wage for deductions, tidy paperwork and less unwanted attention.</summary>
    public bool Accountant;
    /// <summary>The honest taxpayer badge is in effect until this day: tip-offs go back to the sender.</summary>
    public int BadgeUntil = -1;
    /// <summary>Fine in installments: taken as a share of daily profit.</summary>
    public int Debt;
    public int LastAudit = -999;
    public int LastGrowth = -999;
    public int Clean, Lost, PaidTotal;
    /// <summary>That the building is sealed by an audit, not a calamity.</summary>
    public List<string> Seals = new();
    /// <summary>If a seal coincides with a disaster, Down shows the maximum and both terms are here.</summary>
    public Dictionary<string, (int Seal, int Damage)> Overlap = new();
    public List<HeatNote> Reasons = new();
    /// <summary>Sums and days of the latest letters: they are reread even after the bill or audit is closed.</summary>
    public int BillGold, BillDay, NoticeDay, FineGold;
}

/// <summary>Deadline is the last day you can still answer.</summary>
public sealed class TaxBill { public int Profit; public int Due; public int Deadline; }

/// <summary>Why the attention changed. Text is tax.reason.{Key}.</summary>
public sealed class HeatNote { public int Day; public string Key = ""; public double Delta; public string Firm = ""; }

public sealed class AuditState
{
    public int Start;
    /// <summary>Verdict morning.</summary>
    public int End;
    /// <summary>The "case" against the player, 0–100: this boss's health.</summary>
    public double Case;
    /// <summary>What is being checked today and tomorrow: depot, plants, diner, trades, family.</summary>
    public string Target = "";
    public string Next = "";
    /// <summary>Which workshop is sealed for today.</summary>
    public string Plant = "";
    public bool Moved;
    public bool Invited;
    /// <summary>Paid up on their own: no fine for old stuff, but you can't call it clean anymore.</summary>
    public bool Confessed;
    public Dictionary<string, int> Used = new();
    public List<AuditTurn> Turns = new();
}

/// <summary>A turn: the player's move or the tax office's morning pressure (Move is empty).</summary>
public sealed class AuditTurn { public int Day; public string Move = ""; public string Target = ""; public double Delta; public bool Good; public string Firm = ""; }

/// <param name="Force">How much the case shrinks on average.</param>
/// <param name="Limit">How many times per audit.</param>
/// <param name="Best">Where the move is one and a half times stronger.</param>
/// <param name="Worst">Where it is nearly useless.</param>
public sealed record AuditMove(string Id, int Cost, double Force, int Limit, string[] Best, string[] Worst);

public static class TaxCatalog
{
    public const double Rate = .12;
    /// <summary>Season profit that isn't taxed yet.</summary>
    public const int Allowance = 5_000;
    public const int Term = 6, Days = 5, Pause = 28;
    public static readonly string[] Targets = { "depot", "plants", "diner", "trades", "family" };
    public static readonly AuditMove[] Moves =
    {
        new("papers", 0, 9, 5, new[] { "trades", "depot" }, new[] { "family", "diner" }), new("tour", 0, 9, 2, new[] { "plants", "depot" }, new[] { "trades" }),
        new("tea", 250, 9, 2, new[] { "diner", "family" }, new[] { "trades" }), new("expert", 1_800, 16, 2, new[] { "trades", "plants" }, new[] { "diner" }),
        new("lawyer", 5_000, 24, 1, new[] { "trades", "family" }, new[] { "plants" }), new("confess", 0, 14, 1, System.Array.Empty<string>(), System.Array.Empty<string>()),
        new("snitch", 0, 15, 1, System.Array.Empty<string>(), System.Array.Empty<string>()), new("bribe", 0, 35, 1, System.Array.Empty<string>(), System.Array.Empty<string>()),
    };
    public static AuditMove Move(string id) => Moves.First(m => m.Id == id);
    /// <summary>Share of profit declared honestly, "with optimization" and "in the shadows"; and how noticeable it is.</summary>
    public static readonly Dictionary<string, (double Pays, double Heat)> Filings = new() { ["honest"] = (1, -15), ["trim"] = (.6, 11), ["shadow"] = (.15, 26) };
}
