using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ValleyExchange.Core;

static partial class TaxTests
{
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    static Market Load(List<GoodDef> goods, string save, bool taxes = true)
    {
        var m = new Market(goods, JsonSerializer.Deserialize<MarketState>(save, Json)!, new MarketSettings { Taxes = taxes }); m.SetDishes(BusinessTests.Dishes(m.Goods.Keys.ToHashSet())); return m;
    }

    public static bool Run(string part, List<GoodDef> goods, Action<string, bool, string> check)
    {
        if (part == "tax") Rules(goods, check); else if (part == "taxbots") Bots(goods, check); else return false; return true;
    }

    record Style(string Name, string File, bool Fight, bool Dirty = false, bool Accountant = false, bool Invite = false, bool Free = false);
    static readonly Style[] Styles =
    {
        new("honest, argues", "honest", true), new("honest, silent", "honest", false), new("honest, accountant", "honest", true, Accountant: true), new("honest, invites", "honest", true, Invite: true),
        new("cheats, argues", "trim", true), new("cheats, silent", "trim", false), new("in the shadows, argues", "shadow", true), new("in the shadows, silent", "shadow", false),
        new("honest, plays dirty", "honest", true, Dirty: true), new("cheats, free", "trim", true, Free: true), new("in the shadows, free", "shadow", true, Free: true), new("doesn't answer", "", false),
    };
    record Life(double Taxes, double Profit, int Audits, int Clean, int Remarks, int Fine, int Crush, int MaxGap, double Moves);

    /// <summary>The best move for today: how much case it removes on average, converted to fine, minus the price.</summary>
    static (int Cost, bool Good)? Fight(Market m, int wallet, bool free)
    {
        double point = m.FineFor("crush") / 60.0; var firm = Catalog.Firms[0].Id;
        var best = TaxCatalog.Moves.Where(x => m.MovesLeft(x.Id) > 0 && m.MoveCost(x.Id) <= (free ? 300 : wallet) && !(free && x.Id == "confess")).Select(x => (x.Id, Worth: (m.MoveForce(x.Id) * (1 - m.MoveRisk(x.Id)) - m.MoveRisk(x.Id) * (x.Id == "bribe" ? 40 : 8)) * point - (x.Id == "confess" ? 0 : m.MoveCost(x.Id)))).OrderByDescending(x => x.Worth).First();
        return m.Answer(best.Id, wallet, firm);
    }

    static Life Live(Market m, Style st)
    {
        double profit = 0, wallet = 120_000; int audits = 0, moves = 0, last = 0, gap = 0; var end = new Dictionary<string, int>(); m.Tax.Accountant = st.Accountant; double spent = 0; m.State.Player.DepotLevel = 3; m.State.Player.Brand = 45;
        foreach (string id in new[] { "dairy", "atelier", "bakery" }) m.BuildPlant(id, 1_000_000); m.UpgradeDiner(1_000_000); foreach (string id in new[] { "194", "206", "221" }) m.ToggleDish(id);
        for (int d = 0; d < 336; d++)
        {
            m.Wallet = (int)wallet; var r = m.AdvanceDay(Array.Empty<string>()); wallet += r.Money; profit += r.Business; m.State.Player.Brand = Math.Clamp(m.State.Player.Brand, 30, 60);
            foreach (var c in r.Saga) if (c.Key == "tax-audit") { audits++; gap = Math.Max(gap, m.State.Day - last); last = m.State.Day; } else if (c.Key is "tax-clean" or "tax-remarks" or "tax-fine" or "tax-crush") end[c.Key] = end.GetValueOrDefault(c.Key) + 1;
            if (st.File != "" && m.File(st.File, (int)wallet) is { } tax) { wallet -= tax; }
            if (st.Dirty && m.State.Day % 28 == 10) m.Smear(Sector.Vegetables, 1_000_000); if (st.Dirty && m.State.Day % 28 == 20) m.Sabotage(Catalog.Firms[1].Id, 1_000_000);
            if (st.Invite && m.CanInvite && m.Tax.Hidden < 1 && !m.Badge) { m.InviteAudit(); audits++; }
            if (st.Fight && m.Tax.Audit is { Moved: false } && Fight(m, (int)wallet, st.Free) is { } a) { wallet -= a.Cost; spent += a.Cost; moves++; }
        }
        return new(120_000 + profit - wallet + m.Tax.Debt, profit, audits, end.GetValueOrDefault("tax-clean"), end.GetValueOrDefault("tax-remarks"), end.GetValueOrDefault("tax-fine"), end.GetValueOrDefault("tax-crush"), gap, moves);
    }

    static void Bots(List<GoodDef> goods, Action<string, bool, string> check)
    {
        int seeds = 5; var saves = Enumerable.Range(1, seeds).AsParallel().Select(s => JsonSerializer.Serialize(Market.Create(goods, s * 11, 0, new MarketSettings()).State, Json)).ToArray();
        var free = new double[seeds]; var all = new Life[Styles.Length, seeds];
        Parallel.For(0, (Styles.Length + 1) * seeds, new ParallelOptions { MaxDegreeOfParallelism = 5 }, i => { int st = i / seeds - 1, s = i % seeds; if (st < 0) free[s] = Live(Load(goods, saves[s], false), Styles[1]).Profit; else all[st, s] = Live(Load(goods, saves[s]), Styles[st]); });
        Console.WriteLine("3 years. Cost = taxes, fines, accountant, tricks and downtime, as a share of profit without taxes.");
        Console.WriteLine("style                price  audits  clean/remarks/fine/shutdown"); var cost = new Dictionary<string, double>(); var audits = new Dictionary<string, double>(); var crush = new Dictionary<string, double>();
        for (int st = 0; st < Styles.Length; st++)
        {
            var l = Enumerable.Range(0, seeds).Select(s => all[st, s]).ToList(); string n = Styles[st].Name; cost[n] = Enumerable.Range(0, seeds).Average(s => (free[s] - all[st, s].Profit + all[st, s].Taxes) / free[s]); audits[n] = l.Average(x => x.Audits); crush[n] = l.Average(x => x.Crush);
            Console.WriteLine($"{n,-18} {cost[n],6:P1} {audits[n],7:0.0}   {l.Average(x => x.Clean):0.0} / {l.Average(x => x.Remarks):0.0} / {l.Average(x => x.Fine):0.0} / {l.Average(x => x.Crush):0.0}");
        }
        Console.WriteLine($"business profit without taxes: {free.Average() / 336:0} g./day");
        check("the honest one pays moderately", cost["honest, argues"] is > .05 and < .16, $"{cost["honest, argues"]:P1}");
        check("arguing pays better than silence", cost["cheats, argues"] < cost["cheats, silent"] && cost["in the shadows, argues"] < cost["in the shadows, silent"], "");
        check("the shadows don't pay better than honesty", cost["in the shadows, argues"] > cost["honest, argues"], $"{cost["in the shadows, argues"]:P1}");
        check("cheating is a risky draw, not a win", Math.Abs(cost["cheats, argues"] - cost["honest, argues"]) < .06, $"{cost["cheats, argues"]:P1}");
        check("the honest one is rarely visited", audits["honest, argues"] is > .3 and <= 3, $"{audits["honest, argues"]:0.0} over 3 years"); check("the shady one more often", audits["honest, plays dirty"] > audits["honest, argues"] + 1 && audits["in the shadows, silent"] > audits["honest, argues"], "");
        check("outcomes differ", Enumerable.Range(0, Styles.Length).Sum(i => Enumerable.Range(0, seeds).Sum(s => all[i, s].Remarks)) > 5 && Enumerable.Range(0, Styles.Length).Sum(i => Enumerable.Range(0, seeds).Sum(s => all[i, s].Fine)) > 5, "");
        check("shutdown happens, but doesn't ruin", crush["in the shadows, silent"] + crush["cheats, silent"] > 0 && cost.Values.Max() < .6, $"{cost.Values.Max():P1}");
    }
}
