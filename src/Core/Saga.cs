using System;
using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>
/// The "Dragon's Debt" story. Once a season a creditor comes to a rich household: omen, three raids, demand, lair, reckoning.
/// The core decides when and how much it hurts; the game shows the fights and trampled beds and reports the result back here.
/// </summary>
public sealed partial class Market
{
    /// <summary>There is one story per farm, but damage, insurance and chronicle are per company.</summary>
    public SagaState Saga => this.State.Player.Saga;
    /// <summary>What is broken or sealed in my company and until which day: workshop id or "diner".</summary>
    public Dictionary<string, int> Down => this.Me.Saga.Down;
    public List<Chronicle> Chronicle => this.Me.Saga.Chronicle;
    /// <summary>The company's money: the core doesn't store it, the game reports it every morning before the day is calculated.</summary>
    public int Wallet { get => this.State.Purses.GetValueOrDefault(this.Firm); set => this.State.Purses[this.Firm] = value; }
    /// <summary>Festivals and weddings: no raids on these days.</summary>
    public Func<int, bool> IsBusy { get; set; } = _ => false;

    private const double AutoCap = .85, SmallAttention = 8_000;

    // ───── Wealth and strength ─────

    public double DepotValue => this.Me.Depot.Sum(l => (double)l.Value.Count * this.defs[l.Key].BasePrice * this.PriceOf(l.Key));
    private double Invested => this.Me.Plants.Sum(this.PlantInvested) + BusinessCatalog.Diners.Take(this.Me.Diner.Level + 1).Sum(d => (double)d.Cost);
    private double PlantInvested(PlantState p) => BusinessCatalog.Plant(p.Id).Cost * (double)BusinessCatalog.PlantScale.Take(p.Level + 1).Sum();
    public double NetWorth => this.Wallet + this.DepotValue + .4 * this.Invested + .25 * Catalog.Firms.Sum(f => this.Owned(f.Id) * this.State.Firms[f.Id].SharePrice);
    /// <summary>Creditors only notice those who have something to take.</summary>
    public bool Noticed => this.Me.RevenueTotal >= SmallAttention || this.Me.DepotLevel > 0 || this.Me.Plants.Count > 0 || this.Me.Diner.Level > 0;

    private bool AnyNoticed => this.Sum(() => this.Noticed, (a, b) => a || b);

    public double ThreatScale => Math.Max(10, 12 + 9 * Math.Log10(Math.Max(1, this.Estate / 10_000))) * (this.Saga.Ending == "slain" ? .8 : 1);

    public int DefenseLevel(string id) => this.Saga.Defense.GetValueOrDefault(id);
    public bool DefenseOn(string id) => this.DefenseLevel(id) > 0 && !this.Saga.Off.Contains(id);
    public double DefenseAgainst(Threat t) => Math.Max(0, SagaCatalog.Defenses.Where(d => this.DefenseOn(d.Id)).Sum(d => d.Against(t) * this.DefenseLevel(d.Id)) + (this.Saga.Ending == "partner" ? 15 : 0));
    public int DefenseCost(string id) { int level = this.DefenseLevel(id); var costs = SagaCatalog.Defense(id).Costs; return level >= costs.Length ? 0 : costs[level]; }
    public int DefenseUpkeep(string id) => this.DefenseOn(id) ? SagaCatalog.Defense(id).Upkeep[this.DefenseLevel(id) - 1] : 0;
    public int DefenseBill => SagaCatalog.Defenses.Sum(d => this.DefenseUpkeep(d.Id));
    /// <summary>My share of the defense upkeep and my insurance premium.</summary>
    public int TotalUpkeep => (int)Math.Round(this.DefenseBill * this.Part) + this.Premium;

    [Deal(Flow.Pay)] public int? UpgradeDefense(string id, int wallet)
    {
        int cost = this.DefenseCost(id); if (cost == 0 || wallet < cost) return null;
        this.Saga.Defense[id] = this.DefenseLevel(id) + 1; this.Saga.Off.Remove(id); return cost;
    }
    [Deal] public bool ToggleDefense(string id) { if (this.DefenseLevel(id) == 0) return false; if (!this.Saga.Off.Remove(id)) this.Saga.Off.Add(id); return true; }

    // ───── Insurance ─────

    public double InsuredValue => this.DepotValue + .5 * this.Invested;
    public int PremiumOf(string id) => id == "" ? 0 : (int)Math.Ceiling(this.InsuredValue * SagaCatalog.Insurances.First(i => i.Id == id).Rate * (1 + .3 * this.Me.Saga.Claims));
    public int Premium => this.PremiumOf(this.Me.Saga.Insurance);
    /// <summary>No policies are sold the day before a raid: the insurance agent reads the papers too.</summary>
    public bool CanInsure => this.NextRaid is not { } r || r.Day - this.State.Day > 1;
    [Deal] public bool SetInsurance(string id) { if (id != "" && (!this.CanInsure || !SagaCatalog.Insurances.Any(i => i.Id == id))) return false; this.Me.Saga.Insurance = id; return true; }

    // ───── Chapter ─────

    public RaidPlan? NextRaid => this.Saga.Arc?.Raids.FirstOrDefault(r => !r.Done);
    /// <summary>Tonight's raid that you can still go out to.</summary>
    public RaidPlan? RaidTonight => this.NextRaid is { } r && r.Day == this.State.Day && r.Firm is null && r.Fought is null ? r : null;
    public int FinaleDay => this.Saga.Arc?.Raids[^1].Day ?? -1;
    public bool LairOpen => this.Saga.Arc is { } a && this.State.Day >= a.LairFrom && this.State.Day <= this.FinaleDay;
    /// <summary>Boss health multiplier: experience from past encounters against hired help.</summary>
    public double BossPower => this.Saga.Arc is not { } a ? 1 : (1 + .25 * this.Record(a.Boss).Slain) * (a.Edges.Contains("marlon") ? .8 : 1) * (this.Saga.Ending == "slain" ? .85 : 1) * (a.Boss == SagaCatalog.Last ? 1.5 : 1);
    public BossRecord Record(string boss) { if (!this.Saga.Records.TryGetValue(boss, out var r)) this.Saga.Records[boss] = r = new BossRecord(); return r; }

    public RaidForecast ForecastRaid(RaidPlan plan)
    {
        double def = this.DefenseAgainst(plan.Threat), leak = this.Leak(plan), repelled = 1 - leak; var (depot, gold, crops, days) = Shares(plan.Threat, plan.Final, leak);
        depot *= 1 - SagaCatalog.VaultShare * (this.DefenseOn("vault") ? this.DefenseLevel("vault") : 0);
        double atRisk = plan.Threat == Threat.Frost ? this.Me.Depot.Where(l => this.Spoilage(l.Key) > 0).Sum(l => (double)l.Value.Count * this.defs[l.Key].BasePrice * this.PriceOf(l.Key)) : this.DepotValue; // Frost spoils only perishables.
        return new(def, plan.Strength, repelled, depot, (int)(atRisk * depot), (int)Math.Min(400_000, this.Wallet * gold), crops, days);
    }

    /// <summary>What breaks through: past the defense, the player and the spouse.</summary>
    private double Leak(RaidPlan plan) => (1 - this.AutoRepel(plan.Threat, plan.Strength)) * (1 - Math.Clamp(plan.Fought ?? 0, 0, 1)) * (1 - plan.Kin);
    private double AutoRepel(Threat t, double strength) => AutoCap * Math.Min(1, this.DefenseAgainst(t) / Math.Max(1, strength));

    /// <summary>Loss shares: depot, wallet, beds, days of workshop downtime.</summary>
    private static (double Depot, double Gold, double Crops, int Days) Shares(Threat t, bool final, double leak) => t switch
    {
        Threat.Crops => (final ? .15 * leak : 0, 0, leak * (final ? .5 : .25), 0),
        Threat.Fire => (leak * (final ? .45 : .2), 0, 0, leak > .3 ? (int)Math.Round(leak * (final ? 6 : 3)) : 0),
        Threat.Theft => (leak * (final ? .25 : .12), leak * (final ? .07 : .02), 0, 0),
        _ => (leak * (final ? .3 : .12), 0, 0, (int)Math.Round(leak * (final ? 7 : 3))),
    };

    private void Tell(DayReport? report, string key, string boss = "", string firm = "", int gold = 0, double share = 0, int days = 0)
    {
        var line = new Chronicle { Day = this.State.Day, Key = key, Boss = boss, Firm = firm, Gold = gold, Share = share, Days = days };
        this.Chronicle.Insert(0, line); if (this.Chronicle.Count > 60) this.Chronicle.RemoveAt(60); report?.Saga.Add(line);
    }
    /// <summary>Things that concern everyone: into every company's chronicle.</summary>
    private void TellAll(Dictionary<long, DayReport>? reports, string key, string boss = "", string firm = "", int gold = 0) => this.Each(id => this.Tell(reports?.GetValueOrDefault(id), key, boss, firm, gold));
    private static void Post(Dictionary<long, DayReport> reports, string letter) { foreach (var r in reports.Values) r.Letters.Add(letter); }

    private Hoard HoardIn(Hoard main, Dictionary<long, Hoard> rest) => this.Firm is var id && id == 0 ? main : rest.TryGetValue(id, out var own) ? own : rest[id] = new Hoard();
    /// <summary>What was taken from my company this chapter.</summary>
    public Hoard HoardOf(ArcState arc) => this.HoardIn(arc.Hoard, arc.Hoards);
    public Hoard HoardOf(BossRecord record) => this.HoardIn(record.Hoard, record.Hoards);

    // When the story is turned off we don't leave overdue raids for the morning it's turned back on.
    private void DisableSaga()
    {
        if (this.Saga.Arc is { } arc)
        {
            this.Keep(arc); this.Saga.Arc = null; foreach (var (who, gold) in arc.Chips) this.Owe(who, gold, 0);
        }
        // Things sealed by the tax office don't count as calamities.
        foreach (var (id, dates) in this.Tax.Overlap) this.Down[id] = dates.Seal;
        this.Tax.Overlap.Clear();
        foreach (string id in this.Down.Keys.Where(k => !this.Tax.Seals.Contains(k)).ToList()) this.Down.Remove(id);
        this.State.Events.RemoveAll(e => e.Kind.StartsWith("saga-", StringComparison.Ordinal));
    }

    /// <summary>The chapter ended without a victory: the boss keeps the loot until the next meeting.</summary>
    private void Keep(ArcState arc) { var record = this.Record(arc.Boss); (record.Hoard, record.Hoards) = (arc.Hoard, arc.Hoards); }

    private void MoveSaga(int day, Dictionary<long, DayReport> reports)
    {
        var s = this.Saga; var rng = new Random(unchecked(this.State.Seed * 92821 + day * 6151)); int season = SeasonOf(day), index = ((day % 28) + 28) % 28, number = day / 28;
        var bills = this.Houses.ToDictionary(id => id, id => this.As(id, () => this.TotalUpkeep)); // We count shares before anyone has paid.
        this.Each(id => { var r = reports[id]; r.Upkeep = bills[id]; r.Money -= r.Upkeep; this.Me.Saga.Claims *= .985; }); if (index == 0) s.CalamitiesThisSeason = 0;

        if (s.Arc is { } arc) { this.MoveArc(arc, rng, day, reports); return; }
        if (!this.AnyNoticed) return;
        if (index is >= 4 and <= 9 && s.DecidedSeason != number && (index == 9 || rng.NextDouble() < .3))
        {
            s.DecidedSeason = number; var boss = s.Seals.Count >= 4 && s.Ending == "" ? SagaCatalog.Boss(SagaCatalog.Last) : SagaCatalog.Bosses.First(b => b.Season == season);
            double chance = s.Ending != "" ? .4 : s.Seals.Contains(boss.Id) ? .45 : 1; if (rng.NextDouble() < chance * this.cfg.Threats) { this.BeginArc(boss.Id, day, reports); return; }
        }
        if (index >= 2 && day - s.LastCalamity >= 8 && s.CalamitiesThisSeason < 2 && !this.IsBusy(day) && rng.NextDouble() < .06 * this.cfg.Threats) this.StrikeCalamity(rng, day, season, reports);
    }

    /// <summary>Starts a chapter. Exposed for the debug command and tests.</summary>
    public void BeginArc(string bossId, int day, DayReport report) => this.BeginArc(bossId, day, new Dictionary<long, DayReport> { [0] = report });
    private void BeginArc(string bossId, int day, Dictionary<long, DayReport> reports)
    {
        var boss = SagaCatalog.Boss(bossId); var record = this.Record(bossId); record.Met++; int season = SeasonOf(day); double scale = this.ThreatScale * (1 + .15 * (record.Met - 1)); bool last = bossId == SagaCatalog.Last;
        int Free(int d) { while (this.IsBusy(d)) d++; return d; }
        var arc = new ArcState { Boss = bossId, Start = day, LairFrom = day + 5, Hoard = record.Hoard, Hoards = record.Hoards }; (record.Hoard, record.Hoards) = (new Hoard(), new()); int prev = day;
        foreach (var (offset, factor) in new[] { (3, 1.0), (6, 1.15), (9, 1.3), (13, 1.7) })
        {
            int when = Math.Max(prev + 1, Free(day + offset)); when = Free(when); prev = when; bool final = offset == 13;
            // The Treasurer strikes from different sides; there are no beds in winter, so frost takes their place.
            var threat = !last ? boss.Threat : offset switch { 3 => Threat.Theft, 6 => season == 3 ? Threat.Frost : Threat.Crops, _ => Threat.Fire };
            arc.Raids.Add(new RaidPlan { Day = when, Threat = threat, Strength = Math.Round(scale * factor * (last ? 1.2 : 1)), Final = final });
        }
        this.Saga.Arc = arc; this.Start(new ActiveEvent { Kind = "saga-" + bossId, Sector = boss.Market, Supply = boss.Supply, End = arc.Raids[^1].Day }, day, reports[0]);
        this.TellAll(reports, "omen", bossId); Post(reports, $"{bossId}.omen");
    }

    private void MoveArc(ArcState arc, Random rng, int day, Dictionary<long, DayReport> reports)
    {
        var boss = SagaCatalog.Boss(arc.Boss); arc.Health = Math.Min(1, arc.Health + .12);
        foreach (var plan in arc.Raids.Where(r => !r.Done && r.Day < day).ToList()) this.ResolveRaid(arc, plan, rng, reports);
        if (arc.Raids.All(r => r.Done)) { this.EndArc(this.HeldOut(arc) ? "stood" : "fled", reports); return; }
        if (arc.Demand == 0 && day >= arc.Start + 4)
        {
            bool last = arc.Boss == SagaCatalog.Last;
            // For ordinary collectors the base sum is capped, the surcharge for past tributes goes on top.
            double price = last ? this.Estate * .25 : Math.Min(50_000, this.Estate * .10);
            price *= Math.Pow(1.5, this.Record(arc.Boss).Paid) * (this.Saga.Ending == "buyout" ? .5 : 1);
            arc.Demand = (int)(Math.Round(Math.Clamp(price, last ? 100_000 : 2_500, 3_000_000) / 100) * 100);
            arc.DemandDay = day; this.Record(arc.Boss).Demand = arc.Demand; this.Record(arc.Boss).Finale = this.FinaleDay;
            this.TellAll(reports, "demand", arc.Boss, gold: arc.Demand); Post(reports, $"{arc.Boss}.demand");
        }
        if (day == arc.LairFrom) this.TellAll(reports, "lair", arc.Boss);
        if (this.NextRaid is { } next && next.Day == day) this.TellAll(reports, next.Final ? "tonight-final" : "tonight", arc.Boss);
        if (this.FinaleDay - day == 2) Post(reports, $"{arc.Boss}.last");
    }

    /// <summary>Held out: the reckoning was repelled and on average little got through this chapter.</summary>
    private bool HeldOut(ArcState arc) => arc.Raids[^1].Repelled >= .6 && arc.Raids.Average(r => r.Repelled) >= .65;

    private void ResolveRaid(ArcState arc, RaidPlan plan, Random rng, Dictionary<long, DayReport> reports)
    {
        plan.Done = true;
        if (plan.Firm != null)
        {
            plan.Repelled = 1; foreach (var r in reports.Values) r.Raid = new RaidResult { Source = arc.Boss, Threat = plan.Threat, Final = plan.Final, Repelled = 1, Firm = plan.Firm }; this.State.Firms[plan.Firm].SharePrice *= .88;
            this.Start(new ActiveEvent { Kind = "saga-rival", Firm = plan.Firm, Supply = .5, End = this.State.Day + 9 }, this.State.Day, reports[0]); this.TellAll(reports, "raid-rival", arc.Boss, plan.Firm); return;
        }
        double leak = this.Leak(plan); bool decoyed = plan.Decoy && rng.NextDouble() < .6; if (decoyed) leak *= .35; plan.Repelled = 1 - leak;
        // We fought together, but each one's own stuff burns.
        this.Each(id =>
        {
            var report = reports[id]; var result = report.Raid = new RaidResult { Source = arc.Boss, Threat = plan.Threat, Final = plan.Final, Decoyed = decoyed, Guards = plan.Guards.ToList() };
            this.Damage(result, leak, 1, id == 0 ? rng : this.OwnDice(this.State.Day, 2), this.HoardOf(arc)); report.Money += result.Insurance - result.GoldLost;
            this.Tell(report, leak < .15 ? "raid-held" : leak < .5 ? "raid-partly" : "raid-lost", arc.Boss, gold: result.GoldLost + result.GoodsValue, share: plan.Repelled, days: result.PlantDays);
        });
    }

    private void StrikeCalamity(Random rng, int day, int season, Dictionary<long, DayReport> reports)
    {
        var pool = SagaCatalog.Calamities.Where(c => c.Season == season).ToList(); var def = pool[rng.Next(pool.Count)]; this.Saga.LastCalamity = day; this.Saga.CalamitiesThisSeason++;
        double leak = 1 - this.AutoRepel(def.Threat, this.ThreatScale * def.Strength);
        this.Each(id =>
        {
            var report = reports[id]; var result = report.Raid = new RaidResult { Source = def.Id, Threat = def.Threat, Repelled = 1 - leak }; this.Damage(result, leak, def.Scale, id == 0 ? rng : this.OwnDice(day, 2), null); report.Money += result.Insurance - result.GoldLost;
            this.Tell(report, "calamity-" + def.Id, gold: result.GoldLost + result.GoodsValue, share: 1 - leak, days: result.PlantDays);
        });
    }

    /// <summary>Works out the loss and writes it off. What was carried off, eaten ahead and frozen lies in the lair, what burned goes up in smoke, but the dragon picks up part of it in gold.</summary>
    private void Damage(RaidResult result, double leak, double scale, Random rng, Hoard? hoard)
    {
        var p = this.Me; var (depot, gold, crops, days) = Shares(result.Threat, result.Final, leak); result.Repelled = 1 - leak; result.CropShare = crops * scale; days = (int)Math.Round(days * scale);
        depot *= scale * (1 - SagaCatalog.VaultShare * (this.DefenseOn("vault") ? this.DefenseLevel("vault") : 0)); double lost = 0;
        if (depot > 0) foreach (string id in p.Depot.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            // Frost spoils only what can spoil; other calamities don't care.
            if (result.Threat == Threat.Frost && this.Spoilage(id) == 0) continue; double part = p.Depot[id].Count * depot; int n = Math.Min(p.Depot[id].Count, (int)part + (rng.NextDouble() < part - (int)part ? 1 : 0)); if (n <= 0) continue;
            double value = n * this.defs[id].BasePrice * this.PriceOf(id); lost += value; result.Goods[id] = n; this.Take(id, n); if (result.Threat != Threat.Fire && hoard != null) hoard.Goods[id] = hoard.Goods.GetValueOrDefault(id) + n;
        }
        result.GoodsValue = (int)lost; if (result.Threat == Threat.Fire && hoard != null) hoard.Gold += (int)(lost * .35);
        result.GoldLost = (int)Math.Min(400_000, Math.Max(0, this.Wallet) * gold * scale); if (hoard != null) hoard.Gold += result.GoldLost;

        if (days > 0)
        {   // Fire hits one or two workshops, frost hits all of them and the restaurant.
            var targets = p.Plants.Select(x => x.Id).ToList(); if (result.Threat == Threat.Fire) targets = targets.OrderBy(_ => rng.Next()).Take(result.Final ? 2 : 1).ToList(); else if (p.Diner.Level > 0) targets.Add("diner");
            foreach (string id in targets) { this.BreakBuilding(id, this.State.Day + days); result.Broken.Add(id); } if (targets.Count > 0) result.PlantDays = days;
        }
        // The wallet limit is shared for the whole calamity. We insure only repairs actually charged.
        int limit = (int)Math.Min(400_000, Math.Max(0, this.Wallet) * .18);
        int repair = result.Threat == Threat.Fire
            ? (int)p.Plants.Where(st => result.Broken.Contains(st.Id)).Sum(st => .04 * this.PlantInvested(st)) : 0;
        repair = Math.Min(repair, limit - result.GoldLost);
        result.GoldLost += repair;
        if (this.Me.Saga.Insurance != "" && lost + repair > 0) { var def = SagaCatalog.Insurances.First(i => i.Id == this.Me.Saga.Insurance); result.Insurance = (int)((lost + repair) * def.Pays); this.Me.Saga.Claims++; }
    }

    private void EndArc(string how, Dictionary<long, DayReport>? reports)
    {
        var arc = this.Saga.Arc!; var record = this.Record(arc.Boss); this.Saga.Arc = null; this.State.Events.RemoveAll(e => e.Kind == "saga-" + arc.Boss); bool last = arc.Boss == SagaCatalog.Last, won = how is "slain" or "stood"; int houses = this.Houses.Count;
        if (won)
        {
            if (how == "slain") record.Slain++; else record.Stood++; if (!last && !this.Saga.Seals.Contains(arc.Boss)) this.Saga.Seals.Add(arc.Boss);
            this.Start(new ActiveEvent { Kind = "saga-victory", Demand = 1.12, End = this.State.Day + 6 }, this.State.Day, reports?[0] ?? new DayReport());
            if (last && how == "slain") this.Saga.Ending = "slain";
        }
        else if (how == "fled") this.Keep(arc);
        else if (how == "paid") record.Paid++;
        this.Each(id =>
        {
            int gold = 0; if (won) { gold = this.ReturnHoard(this.HoardOf(arc), how == "slain" ? 1 : .5) + (how == "slain" ? (int)(Math.Max(arc.Demand, 2_500) * .25 / houses) : 0); this.Me.Brand += how == "slain" ? 8 : 5; this.ClampBrand(); }
            this.Tell(reports?.GetValueOrDefault(id), "end-" + how, arc.Boss, gold: gold); this.Letters.Add($"{arc.Boss}.{how}");
            // The buyout wasn't needed: contributions are returned.
            if (how is not ("paid" or "buyout")) gold += arc.Chips.GetValueOrDefault(id);
            if (reports?.GetValueOrDefault(id) is { } report) { report.Money += gold; report.Letters.AddRange(this.Letters); this.Letters.Clear(); } else this.pendingGold[id] = this.pendingGold.GetValueOrDefault(id) + gold;
        });
    }

    private readonly Dictionary<long, List<string>> pendingLetters = new(); private readonly Dictionary<long, int> pendingGold = new();
    private List<string> Letters => this.pendingLetters.TryGetValue(this.Firm, out var list) ? list : this.pendingLetters[this.Firm] = new();
    public bool HasSpoils => this.pendingGold.Values.Any(g => g != 0) || this.pendingLetters.Values.Any(l => l.Count > 0);
    /// <summary>Reward and letters for what happened during the day: victory, buyout, ending. The game collects them right after the call, for each company.</summary>
    public (int Gold, List<string> Letters) CollectSpoils() { var got = (this.pendingGold.GetValueOrDefault(this.Firm), this.Letters.ToList()); this.pendingGold.Remove(this.Firm); this.Letters.Clear(); return got; }

    /// <summary>Returns the loot: goods to the depot, what didn't fit as money. Gives back the sum.</summary>
    private int ReturnHoard(Hoard hoard, double part)
    {
        double gold = hoard.Gold * part;
        foreach (var (id, count) in hoard.Goods) { if (!this.defs.TryGetValue(id, out var d)) continue; int n = (int)(count * part), fit = Math.Min(n, this.DepotFree); if (fit > 0) this.Put(id, fit, own: true); gold += (n - fit) * d.BasePrice * .8; }
        return (int)gold;
    }

    // ───── Player's answers ─────

    /// <summary>How much is still missing for the buyout: neighbors may have put in part.</summary>
    public int DemandLeft => this.Saga.Arc is { } a ? Math.Max(0, a.Demand - a.Chips.Values.Sum()) : 0;
    [Deal(Flow.Pay)] public int? PayTribute(int wallet) { if (this.Saga.Arc is not { Demand: > 0 } arc || arc.Boss == SagaCatalog.Last || wallet < this.DemandLeft) return null; int cost = this.DemandLeft; this.EndArc("paid", null); return cost; }
    /// <summary>A contribution to the pooled buyout. Once it's raised, the boss leaves; the Treasurer wants more, you still have to sign a contract with him.</summary>
    [Deal(Flow.Pay)] public int? Chip(int gold, int wallet)
    {
        if (this.Saga.Arc is not { Demand: > 0 } arc) return null; int n = Math.Min(gold, this.DemandLeft); if (n <= 0 || wallet < n) return null;
        arc.Chips[this.Firm] = arc.Chips.GetValueOrDefault(this.Firm) + n; if (this.DemandLeft == 0 && arc.Boss != SagaCatalog.Last) this.EndArc("paid", null); return n;
    }

    /// <summary>What the boss will value the depot goods to his taste at.</summary>
    public int TributeGoods => this.Saga.Arc is not { } arc ? 0 : (int)this.Me.Depot.Where(l => SagaCatalog.Boss(arc.Boss).Appetite.Contains(this.defs[l.Key].Sector)).Sum(l => l.Value.Count * this.defs[l.Key].BasePrice * this.PriceOf(l.Key) * 1.25);
    [Deal] public bool PayTributeInGoods()
    {
        if (this.Saga.Arc is not { Demand: > 0 } arc || arc.Boss == SagaCatalog.Last || this.TributeGoods < this.DemandLeft) return false; double left = this.DemandLeft; var likes = SagaCatalog.Boss(arc.Boss).Appetite;
        foreach (string id in this.Me.Depot.Keys.Where(k => likes.Contains(this.defs[k].Sector)).OrderBy(k => this.PriceOf(k)).ToList()) { double unit = this.defs[id].BasePrice * this.PriceOf(id) * 1.25; int n = Math.Min(this.Me.Depot[id].Count, (int)Math.Ceiling(left / unit)); this.Me.BusinessToday -= this.Take(id, n); left -= n * unit; if (left <= 0) break; }
        this.EndArc("paid", null); return true;
    }

    public double HaggleChance => .35 + .4 * this.Me.Brand / 100;
    /// <summary>Once per chapter and before the first contribution: if lucky, minus 30%, if not, plus 15% and the next raid is nastier.</summary>
    [Deal] public bool? Haggle()
    {
        if (this.Saga.Arc is not { Demand: > 0, Haggled: false, Chips.Count: 0 } arc) return null; arc.Haggled = true; bool ok = this.DealDice("haggle").NextDouble() < this.HaggleChance; arc.Demand = (int)(Math.Round(arc.Demand * (ok ? .7 : 1.15) / 100) * 100);
        if (!ok && this.NextRaid is { } next) next.Strength = Math.Round(next.Strength * 1.1); return ok;
    }

    public int DecoyCost => this.ClubPrice(1_500);
    [Deal(Flow.Pay)] public int? SetDecoy(int wallet) { if (this.NextRaid is not { Decoy: false, Firm: null } next || wallet < this.DecoyCost) return null; next.Decoy = true; return this.DecoyCost; }

    public int RedirectCost => this.ClubPrice(6_000);
    /// <summary>False tip-off: the next raid goes to a rival. Once per chapter, the reckoning can't be redirected.</summary>
    [Deal(Flow.Pay)] public (int Cost, bool Caught)? Redirect(string firm, int wallet)
    {
        if (string.IsNullOrEmpty(firm) || !this.State.Firms.ContainsKey(firm) || this.Saga.Arc is not { Redirected: false } arc || this.NextRaid is not { Final: false, Firm: null } next || wallet < this.RedirectCost) return null; int cost = this.RedirectCost; arc.Redirected = true; next.Firm = firm;
        this.Me.LastUsed["redirect"] = this.State.Day; if (this.DealDice("redirect").NextDouble() >= .3) return (cost, false); this.Me.Brand -= 10; this.ClampBrand(); this.AddHeat("redirect", 8, firm); return (cost, true);
    }

    public int EdgeCost(string id) => this.ClubPrice(SagaCatalog.Edges[id]);
    [Deal(Flow.Pay)] public int? BuyEdge(string id, int wallet) { int cost = this.EdgeCost(id); if (this.Saga.Arc is not { } arc || arc.Edges.Contains(id) || wallet < cost) return null; arc.Edges.Add(id); return cost; }

    /// <summary>The player went out to the raid: what share they repelled themselves.</summary>
    public void ReportScene(double repelled) { if (this.RaidTonight is { } plan) plan.Fought = Math.Clamp(repelled, 0, 1); }

    /// <summary>The fight in the lair is over. Wounds stay until tomorrow and heal little by little.</summary>
    public void ReportFight(double healthLeft) { if (!this.LairOpen || this.Saga.Arc is not { } arc) return; arc.Fights++; arc.Health = Math.Clamp(healthLeft, 0, 1); if (healthLeft <= 0) this.EndArc("slain", null); }

    /// <summary>Ending with the Treasurer without a fight: buy the contract back or take him on as a partner.</summary>
    public bool CanPartner => this.Me.Brand >= 55 && Catalog.Firms.Any(f => this.Controls(f.Id));
    [Deal(Flow.Pay)] public int? Settle(string how, int wallet)
    {
        if (this.Saga.Arc is not { Boss: SagaCatalog.Last, Demand: > 0 } arc) return null; int cost = how == "buyout" ? this.DemandLeft : 0; if (how is not ("buyout" or "partner") || wallet < cost || (how == "partner" && !this.CanPartner)) return null;
        this.Saga.Ending = how; this.EndArc(how, null); return cost;
    }
}
