using System;
using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>Tax office. Once a season it sends a bill on business profit; shady deeds, tricky returns and rivals' tip-offs
/// build up attention, and one day an inspector comes for five days. His "health" is the case he has gathered: each day the player
/// answers with one move, and the inspector seals whatever he is looking at. You can also set him on a rival yourself.</summary>
public sealed partial class Market
{
    public TaxState Tax => this.Me.Tax;
    public bool TaxOn => this.cfg.Taxes;
    /// <summary>The depot is sealed: no buying or selling until tomorrow. You can take your own stuff.</summary>
    public bool DepotSealed => this.cfg.Taxes && this.Tax.Audit is { Target: "depot" };
    public int AccountantCost => (int)(20 + .015 * Math.Max(0, this.Me.BusinessHistory.TakeLast(28).DefaultIfEmpty().Average()));
    public bool Badge => this.cfg.Taxes && this.State.Day < this.Tax.BadgeUntil;

    private void AddHeat(string key, double delta, string firm = "")
    {
        if (!this.cfg.Taxes) return; var t = this.Tax; if (delta > 0 && this.Badge) delta *= .5; if (delta > 0 && t.Accountant) delta *= .8;
        t.Heat = Math.Clamp(t.Heat + delta, 0, 100); t.Reasons.Insert(0, new HeatNote { Day = this.State.Day, Key = key, Delta = delta, Firm = firm }); if (t.Reasons.Count > 16) t.Reasons.RemoveAt(16);
    }

    // ───── Season bill ─────

    public int FilingCost(string how) => this.Tax.Bill is { } b ? (int)(b.Due * TaxCatalog.Filings[how].Pays) : 0;
    /// <summary>File a tax return: honest, trim or shadow. Returns how much to charge.</summary>
    [Deal(Flow.Pay)] public int? File(string how, int wallet)
    {
        if (!this.cfg.Taxes || this.Tax.Bill is not { } bill || string.IsNullOrEmpty(how) || !TaxCatalog.Filings.TryGetValue(how, out var f)) return null; int cost = this.FilingCost(how); if (wallet < cost) return null;
        this.Tax.Hidden += bill.Due - cost; this.Tax.PaidTotal += cost; this.Tax.Bill = null; this.AddHeat("file-" + how, f.Heat); return cost;
    }

    [Deal] public bool SetAccountant(bool on) { this.Tax.Accountant = on; return on; }

    // ───── Tip-off and invitation ─────

    /// <summary>An anonymous letter about a rival. Whoever has something to hide gets visited sooner; but your handwriting may be recognized.</summary>
    [Deal(Flow.Pay)] public (int Cost, bool Worked, bool Caught)? Denounce(string firm, int wallet)
    {
        if (!this.cfg.Taxes || string.IsNullOrEmpty(firm) || !this.State.Firms.ContainsKey(firm) || this.State.Events.Any(e => e.Kind == "audit-firm" && e.Firm == firm) || this.Pay("denounce", wallet) is not { } cost) return null;
        var rng = this.DealDice("denounce" + firm); bool worked = rng.NextDouble() < this.DenounceChance(firm), caught = rng.NextDouble() < BusinessCatalog.Deals["denounce"].Risk;
        if (worked) this.AuditFirm(firm, null); this.AddHeat(caught ? "denounce-caught" : "denounce", caught ? 15 : 2, firm); if (caught) { this.Me.Brand -= 5; this.ClampBrand(); } return (cost, worked, caught);
    }
    public double DenounceChance(string firm) => .45 + .4 * Hash01(firm + "guilt");

    private void AuditFirm(string firm, DayReport? report)
    {
        this.Start(new ActiveEvent { Kind = "audit-firm", Firm = firm, Supply = .6, End = this.State.Day + 9 }, this.State.Day, report ?? new DayReport()); this.State.Firms[firm].SharePrice *= .86;
    }

    /// <summary>You can show clean hands on purpose: an invited audit is milder and the reward for it bigger.</summary>
    public bool CanInvite => this.cfg.Taxes && this.Tax.Audit is null && this.Tax.Bill is null && this.State.Day - this.Tax.LastAudit >= TaxCatalog.Pause && this.TaxTargets().Count > 0;
    [Deal] public bool InviteAudit() { if (!this.CanInvite) return false; this.OpenAudit(this.State.Day, true, null); return true; }

    // ───── Audit ─────

    public List<string> TaxTargets()
    {
        var p = this.Me; var list = new List<string>(); if (p.DepotLevel > 0) list.Add("depot"); if (p.Plants.Count > 0) list.Add("plants"); if (p.Diner.Level > 0) list.Add("diner");
        if (this.State.Firms.Keys.Any(f => this.Owned(f) > 0) || p.DepotLevel > 0) list.Add("trades"); if (this.Family.Shops.Any(s => s.Level > 0 && s.Share > 0)) list.Add("family"); return list;
    }

    private void OpenAudit(int day, bool invited, DayReport? report)
    {
        var t = this.Tax; var rng = this.TaxDice(day); var targets = this.TaxTargets(); double dirt = Math.Min(1, t.Hidden / Math.Max(1_500, .015 * this.NetWorth));
        t.Audit = new AuditState { Start = day, End = day + TaxCatalog.Days, Invited = invited, Case = Math.Clamp(18 + .3 * t.Heat + 32 * dirt - (t.Accountant ? 8 : 0) - (invited ? 6 : 0), 14, 90), Next = targets[rng.Next(targets.Count)] };
        t.NoticeDay = day + TaxCatalog.Days; this.NextTarget(rng, day); this.Tell(report, "tax-audit", days: TaxCatalog.Days); report?.Letters.Add("inspector.notice");
        // Mr. Tithe and the inspector couldn't agree who does the collecting here: the thieves had a hard evening.
        if (this.Saga.Arc is { Boss: "mytar" } && this.NextRaid is { } raid) { raid.Strength *= .6; this.Tell(report, "tax-mytar", "mytar"); }
    }

    private Random TaxDice(int salt) => new(unchecked(this.State.Seed * 7919 + this.State.Day * 32452843 + salt * 17 + this.Salt));

    /// <summary>The inspector moves on to the next one and seals it for a day.</summary>
    private void NextTarget(Random rng, int day)
    {
        var a = this.Tax.Audit!; var targets = this.TaxTargets(); a.Target = targets.Contains(a.Next) ? a.Next : targets.FirstOrDefault() ?? ""; a.Moved = false; a.Plant = "";
        var others = targets.Where(x => x != a.Target).ToList(); a.Next = day + 1 >= a.End ? "" : others.Count > 0 ? others[rng.Next(others.Count)] : a.Target;
        if (a.Target == "plants") { a.Plant = this.Me.Plants.OrderByDescending(x => x.History.TakeLast(7).DefaultIfEmpty().Average()).ThenBy(x => x.Id, StringComparer.Ordinal).First().Id; this.Seal(a.Plant, day + 1); }
        else if (a.Target == "diner") this.Seal("diner", day + 1);
    }

    private void Seal(string id, int until)
    {
        var t = this.Tax;
        int damage = t.Seals.Contains(id) ? t.Overlap.GetValueOrDefault(id).Damage : this.Down.GetValueOrDefault(id);
        if (damage > this.State.Day) t.Overlap[id] = (until, damage);
        this.Down[id] = Math.Max(until, damage);
        if (!t.Seals.Contains(id)) t.Seals.Add(id);
    }

    private void BreakBuilding(string id, int until)
    {
        var t = this.Tax;
        int down = this.Down.GetValueOrDefault(id);
        if (t.Seals.Contains(id))
        {
            var (seal, damage) = t.Overlap.GetValueOrDefault(id, (down, 0));
            t.Overlap[id] = (seal, Math.Max(damage, until));
        }
        this.Down[id] = Math.Max(down, until);
    }

    // After the night's work and raids we lift only the restriction that has expired.
    private void ExpireDowntime(int day)
    {
        foreach (var (id, dates) in this.Tax.Overlap.ToList())
        {
            if (dates.Seal > day && dates.Damage > day) continue;
            if (dates.Seal <= day) this.Tax.Seals.Remove(id);
            this.Tax.Overlap.Remove(id);
        }
        foreach (string id in this.Down.Where(d => d.Value <= day).Select(d => d.Key).ToList())
        {
            this.Down.Remove(id);
            this.Tax.Seals.Remove(id);
        }
    }

    /// <summary>How it ends if the case stays like this. It comes out clean only when there's nothing to hide.</summary>
    public string Verdict(double strength) => strength <= 15 && this.Tax.Hidden <= 0 && this.Tax.Audit is not { Confessed: true } ? "clean" : strength <= 40 ? "remarks" : strength <= 70 ? "fine" : "crush";
    public int FineFor(string verdict) => (int)Math.Clamp(verdict switch
    {
        "clean" => 0,
        "remarks" => this.Tax.Hidden * 1.2,
        "fine" => this.Tax.Hidden * 1.5 + Math.Min(60_000, .012 * Math.Max(0, this.NetWorth)),
        _ => this.Tax.Hidden * 2 + Math.Min(250_000, .035 * Math.Max(0, this.NetWorth)),
    }, 0, int.MaxValue);

    public int MoveCost(string id) => id switch
    {
        "bribe" => (int)(Math.Round(Math.Max(1_500, .3 * this.FineFor("crush")) / 100) * 100),
        "confess" => (int)Math.Min(int.MaxValue, this.Tax.Hidden * 1.35),
        _ => this.ClubPrice(TaxCatalog.Move(id).Cost) * (1 + this.Tax.Audit?.Used.GetValueOrDefault(id) ?? 1),
    };
    /// <summary>Uses left; a move can also be out of place: nothing to repent, nobody to report.</summary>
    public int MovesLeft(string id) => this.Tax.Audit is not { } a || (id == "confess" && this.Tax.Hidden <= 0) ? 0 : TaxCatalog.Move(id).Limit - a.Used.GetValueOrDefault(id);
    /// <summary>Chance that the move backfires.</summary>
    public double MoveRisk(string id) => id switch { "papers" or "tour" => this.Tax.Hidden <= 0 ? 0 : id == "papers" ? .4 : .25, "bribe" => .45, "snitch" => .3, _ => 0 };
    /// <summary>How much the case shrinks today on average if the move works.</summary>
    public double MoveForce(string id) { var m = TaxCatalog.Move(id); string at = this.Tax.Audit?.Target ?? ""; return m.Force * (m.Best.Contains(at) ? 1.5 : m.Worst.Contains(at) ? .4 : 1); }

    /// <summary>One answer a day. firm is only needed for snitch.</summary>
    [Deal(Flow.Pay)] public (int Cost, bool Good)? Answer(string id, int wallet, string firm = "")
    {
        var t = this.Tax; if (!this.cfg.Taxes || t.Audit is not { Moved: false } a || TaxCatalog.Moves.All(m => m.Id != id) || this.MovesLeft(id) <= 0) return null; int cost = this.MoveCost(id); if (wallet < cost || (id == "snitch" && (string.IsNullOrEmpty(firm) || !this.State.Firms.ContainsKey(firm)))) return null;
        var rng = this.TaxDice(a.Turns.Count + 101); bool good = rng.NextDouble() >= this.MoveRisk(id); double delta = this.MoveForce(id) * (.85 + .3 * rng.NextDouble());
        if (good) { a.Case -= delta; if (id == "confess") { t.PaidTotal += cost; t.Hidden = 0; a.Confessed = true; } if (id == "snitch") this.AuditFirm(firm, null); }
        else { delta = id switch { "bribe" => -26, "snitch" => -10, _ => -7 }; a.Case -= delta; if (id == "bribe") { this.AddHeat("bribe", 15); this.Me.Brand -= 5; this.ClampBrand(); } }
        a.Case = Math.Clamp(a.Case, 0, 100); a.Moved = true; a.Used[id] = a.Used.GetValueOrDefault(id) + 1; a.Turns.Add(new AuditTurn { Day = this.State.Day, Move = id, Target = a.Target, Delta = -delta, Good = good, Firm = firm }); return (cost, good);
    }

    private void CloseAudit(AuditState a, int day, DayReport report)
    {
        var t = this.Tax; string verdict = this.Verdict(a.Case); int fine = this.FineFor(verdict), now = Math.Min(fine, (int)(Math.Max(0, this.Wallet) * .25)); t.Audit = null; t.LastAudit = day; t.Heat = Math.Min(t.Heat * .3, 20); t.Hidden = 0;
        t.Debt = (int)Math.Min(int.MaxValue, (long)t.Debt + fine - now); t.PaidTotal += now; report.Money -= now; t.FineGold = fine; if (verdict is "clean" or "remarks") t.Clean++; else t.Lost++;
        if (verdict == "clean") { t.Heat = 0; t.BadgeUntil = day + (a.Invited ? 84 : 56); this.Me.Brand += a.Invited ? 8 : 5; }
        else if (verdict == "crush")
        {
            this.Me.Brand -= 8; if (this.Me.Plants.OrderByDescending(x => this.PlantInvested(x)).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault() is { } plant) this.Seal(plant.Id, day + 10); if (this.Me.Diner.Level > 0) this.Seal("diner", day + 4);
        }
        this.ClampBrand(); this.Tell(report, "tax-" + verdict, gold: fine, days: verdict == "crush" ? 10 : 0); report.Letters.Add("inspector." + verdict);
    }

    // ───── Every day ─────

    private void DisableTax()
    {
        var t = this.Tax;
        t.Audit = null;
        t.Bill = null;
        t.Profit = 0;
        foreach (string id in t.Seals)
        {
            if (t.Overlap.TryGetValue(id, out var dates)) this.Down[id] = dates.Damage;
            else this.Down.Remove(id);
        }
        t.Overlap.Clear();
        t.Seals.Clear();
    }

    private void MoveTax(int day, DayReport report)
    {
        if (!this.cfg.Taxes) return;
        var t = this.Tax;
        var p = this.Me; var rng = this.TaxDice(7); int index = ((day % 28) + 28) % 28; double earned = p.BusinessHistory.Count > 0 ? p.BusinessHistory[^1] : 0; t.Profit += earned;
        if (t.Accountant) { report.Upkeep += this.AccountantCost; report.Money -= this.AccountantCost; } t.Heat = Math.Max(0, t.Heat - (t.Accountant ? .45 : .25));
        if (t.Debt > 0 && report.Business > 0) { int part = Math.Min(t.Debt, (int)(report.Business * .3)); t.Debt -= part; t.PaidTotal += part; report.Money -= part; if (t.Debt == 0) this.Tell(report, "tax-debt-done"); }
        if (day % 7 == 3 && this.State.Firms.Any(f => f.Value.Policy == FirmPolicy.Restrict)) this.AddHeat("cartel", 4);
        // Sudden wealth catches the eye, but no more than once a month.
        if (day - t.LastGrowth >= 28 && p.BusinessHistory.Count >= 28) { double week = p.BusinessHistory.TakeLast(7).Average(), month = p.BusinessHistory.TakeLast(28).Average(); if (week > 400 && week > 1.8 * month) { t.LastGrowth = day; this.AddHeat("growth", 7); } }

        if (index == 0)
        {
            t.Hidden *= .95; int profit = (int)Math.Max(0, t.Profit), due = (int)(Math.Round(Math.Max(0, profit - TaxCatalog.Allowance) * TaxCatalog.Rate * (t.Accountant ? .92 : 1) / 10) * 10); t.Profit = 0;
            if (due >= 200) { t.Bill = new TaxBill { Profit = profit, Due = due, Deadline = day + TaxCatalog.Term - 1 }; t.BillGold = due; t.BillDay = t.Bill.Deadline; this.Tell(report, "tax-bill", gold: due); report.Letters.Add("inspector.bill"); }
        }
        // With no answer the money won't be charged by itself: the bill becomes hidden tax with a penalty.
        // The company owner isn't in the game: the bill and audit wait for them to return.
        if (this.Absent) { if (t.Bill is { } wait) t.BillDay = ++wait.Deadline; if (t.Audit is { } pause) pause.End++; return; }
        if (t.Bill is { } bill && day > bill.Deadline) { t.Hidden += bill.Due * 1.15; t.Bill = null; this.AddHeat("late", 12); this.Tell(report, "tax-late", gold: bill.Due); }

        if (t.Audit is { } audit)
        {
            double push = (4 + (t.Hidden > 0 ? 3 : 0) + (audit.Moved ? 0 : t.Hidden > 0 ? 4 : 2)) * (.4 + 1.2 * rng.NextDouble()); audit.Case = Math.Min(100, audit.Case + push); audit.Turns.Add(new AuditTurn { Day = day, Target = audit.Target, Delta = push });
            if (day >= audit.End) this.CloseAudit(audit, day, report); else { this.NextTarget(rng, day); this.Tell(report, "tax-day", share: audit.Case / 100, days: audit.End - day); } return;
        }
        if (day % 7 != 0) return; bool noticed = this.TaxTargets().Count > 0 && this.Noticed;
        // Rivals can write anonymous letters too, especially offended ones.
        bool grudge = new[] { "smear", "sabotage", "denounce", "redirect" }.Any(k => day - p.LastUsed.GetValueOrDefault(k, -999) <= 28);
        if (noticed && rng.NextDouble() < .05 + (p.Brand > 50 ? .03 : 0) + (grudge ? .12 : 0))
        {
            var rivals = Catalog.Firms.Select(f => f.Id).Where(f => !this.Controls(f)).ToList();
            if (rivals.Count > 0) { string firm = rivals[rng.Next(rivals.Count)]; if (this.Badge) { this.AuditFirm(firm, report); this.Tell(report, "tax-bounce", firm: firm); } else { this.AddHeat("snitch", 12, firm); this.Tell(report, "tax-snitch", firm: firm); } }
        }
        // A routine audit now and then comes even to the honest, to the noticeable almost certainly.
        if (noticed && t.Bill is null && this.Saga.Arc is null && day - t.LastAudit >= TaxCatalog.Pause && rng.NextDouble() < (t.Heat >= 30 ? (t.Heat - 10) / 80 : this.Badge ? 0 : .035)) this.OpenAudit(day, false, report);
    }
}
