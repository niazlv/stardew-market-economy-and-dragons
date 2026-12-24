using System;
using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>
/// The valley market. A good's price rests on stock: rivals and the player fill the warehouses, buyers eat them up.
/// A surplus pushes the price down, cheap goods sell faster, rivals cut output, and the price comes back.
/// The core knows nothing about the game: goods descriptions and the day go in, a multiplier to the base price comes out.
/// </summary>
public sealed partial class Market
{
    public const double MinPrice = .25, MaxPrice = 3.5;
    public const int HistoryDays = 56, FirmShares = 1000, MaxContracts = 4;
    /// <summary>Price slope: one extra day of demand in the warehouses knocks the price down about 6%.</summary>
    public const double Slope = .06;
    /// <summary>Demand spillover within an industry and overall price sensitivity of demand.</summary>
    private const double Substitution = 1.5, Elasticity = .9;
    /// <summary>How much of a demand jump shows in the price right away.</summary>
    private const double Instant = .5;
    private const double BaseDepth = 1000, BaseSupply = 1.08, MoodMemory = .94, UnitCost = .82, BrandBonus = .12, FlowDays = 14;

    private readonly Dictionary<string, GoodDef> defs;
    private readonly Dictionary<Sector, List<string>> bySector;
    private readonly Dictionary<string, FirmDef> firms = Catalog.Firms.ToDictionary(f => f.Id);
    private readonly Dictionary<string, Dictionary<string, double>> weights = new();
    private readonly Dictionary<string, double> firmScale = new();
    private readonly MarketSettings cfg;

    public MarketState State { get; private set; }
    /// <summary>The guest got the market anew: same object, new contents.</summary>
    public void Replace(MarketState state) { this.State = state; this.Repair(); }
    public IReadOnlyDictionary<string, GoodDef> Goods => this.defs;

    public Market(IEnumerable<GoodDef> goods, MarketState state, MarketSettings settings)
    {
        this.State = state; this.cfg = settings;
        this.defs = goods.ToDictionary(g => g.Id);
        this.bySector = this.defs.Values.GroupBy(g => g.Sector).ToDictionary(g => g.Key, g => g.Select(d => d.Id).ToList());
        foreach (var d in this.defs.Values) this.weights[d.Id] = SplitBetweenFirms(d);
        foreach (var f in Catalog.Firms)
        {
            double turnover = this.defs.Values.Sum(d => this.BaseDepthOf(d) * this.weights[d.Id].GetValueOrDefault(f.Id));
            this.firmScale[f.Id] = turnover <= 0 ? 0 : f.InitialCap / (turnover * (1 - UnitCost) * 336);
        }
        this.Repair();
        if (!this.cfg.Taxes) this.Each(_ => this.DisableTax());
    }

    /// <summary>New market: runs two months without the player so there are prices, charts and news.</summary>
    public static Market Create(IEnumerable<GoodDef> goods, int seed, int day, MarketSettings settings)
    {
        var m = new Market(goods, new MarketState { Seed = seed, Day = day - HistoryDays }, settings);
        while (m.State.Day < day) m.AdvanceDay(Array.Empty<string>());
        m.State.Player.RevenueHistory.Clear();
        return m;
    }

    /// <summary>Fills in state for goods and companies that weren't in the save (new mod, new version).</summary>
    private void Repair()
    {
        foreach (var id in this.defs.Keys) if (!this.State.Goods.ContainsKey(id)) this.State.Goods[id] = new GoodState();
        foreach (var f in Catalog.Firms)
            if (!this.State.Firms.ContainsKey(f.Id))
                this.State.Firms[f.Id] = new FirmState { SharePrice = f.InitialCap / FirmShares, ProfitEma = f.InitialCap / 336 };
        this.State.Events.RemoveAll(e => e.Good != null && !this.defs.ContainsKey(e.Good));
        foreach (var post in this.Board.Listings.Where(l => !this.defs.ContainsKey(l.Good)).ToList()) this.Return(post);
        if (this.Board.Deal is { } deal && !this.defs.ContainsKey(deal.Good)) this.Board.Deal = null;
        foreach (var player in this.Players) this.Repair(player);
    }

    private void Repair(PlayerState p)
    {
        p.Contracts.RemoveAll(c => !this.defs.ContainsKey(c.Good));
        // A disabled mod's good waits on the side and returns to the shelf along with the mod.
        foreach (string id in p.Depot.Keys.Where(id => !this.defs.ContainsKey(id)).ToList()) { if (p.Stranded.TryGetValue(id, out var old)) { old.Count += p.Depot[id].Count; old.Own += p.Depot[id].Own; old.Cost += p.Depot[id].Cost; } else p.Stranded[id] = p.Depot[id]; p.Depot.Remove(id); }
        foreach (string id in p.Stranded.Keys.Where(id => this.defs.ContainsKey(id) && !p.Depot.ContainsKey(id)).ToList()) { p.Depot[id] = p.Stranded[id]; p.Stranded.Remove(id); }
        p.Tips.RemoveAll(t => t.Event.Good != null && !this.defs.ContainsKey(t.Event.Good));
    }

    private static Dictionary<string, double> SplitBetweenFirms(GoodDef d)
    {
        var w = new Dictionary<string, double>();
        foreach (var f in Catalog.Firms)
            if (f.Weights.TryGetValue(d.Sector, out double share)) w[f.Id] = share * (.6 + .8 * Hash01(d.Id + f.Id));
        double sum = w.Values.Sum();
        return w.ToDictionary(p => p.Key, p => p.Value / sum);
    }

    /// <summary>Stable hash: string.GetHashCode in .NET changes from run to run.</summary>
    private static double Hash01(string s)
    {
        uint h = 2166136261;
        foreach (char c in s) h = (h ^ c) * 16777619;
        h ^= h >> 15; h *= 2246822519; h ^= h >> 13;
        return h / (double)uint.MaxValue;
    }

    public static int SeasonOf(int day) => (((day % 112) + 112) % 112) / 28;

    // ───── Prices ─────

    private double BaseDepthOf(GoodDef d) => BaseDepth * Catalog.SectorDepth[d.Sector] * Math.Pow(Math.Max(5, d.BasePrice) / 100.0, .6);

    /// <summary>Normal daily demand for a good in gold, counting open sales markets.</summary>
    public double DepthOf(string id) => this.BaseDepthOf(this.defs[id]) * Catalog.Levels[this.Me.Level].Depth * this.cfg.Depth * (1 + GuestDepth * this.State.Guests);

    public double PriceOf(string id)
    {
        var g = this.State.Goods[id];
        return Math.Clamp(Math.Exp(g.Bias - Slope * g.Stock), MinPrice, MaxPrice);
    }

    public double BrandFactor => 1 + BrandBonus * this.Me.Brand / 100;

    /// <summary>Average batch price: each next unit sells a bit cheaper than the one before.</summary>
    /// <param name="value">Batch value at the game's base prices.</param>
    public double SellFactor(string id, double value) => this.AveragePrice(id, value / this.DepthOf(id)) * this.BrandFactor;

    /// <summary>Overnight shipping price: all players' batches go out at once, so nobody sells first.</summary>
    /// <param name="units">How much everyone ships together, in days of demand.</param>
    public double NightFactor(string id, double units) => this.AveragePrice(id, units) * this.BrandFactor;

    private double AveragePrice(string id, double units)
    {
        if (units <= 1e-9) return this.PriceOf(id);
        var g = this.State.Goods[id]; return AverageFrom(g.Bias - Slope * g.Stock, units);
    }

    /// <summary>Average price over a stretch of demand that starts at price e^a and goes down.</summary>
    private static double AverageFrom(double a, double units)
    {
        double t1 = Math.Clamp((a - Math.Log(MaxPrice)) / Slope, 0, units);
        double t2 = Math.Clamp((a - Math.Log(MinPrice)) / Slope, t1, units);
        double sum = MaxPrice * t1 + (Math.Exp(a - Slope * t1) - Math.Exp(a - Slope * t2)) / Slope + MinPrice * (units - t2);
        return sum / units;
    }

    /// <summary>Carries out a player's sale: warehouses fill up, price falls, market share grows.</summary>
    /// <param name="value">Batch value at the game's base prices.</param>
    /// <param name="paid">How much the player got.</param>
    [Deal] public void RecordSale(string id, double value, double paid, double avgQuality)
    {
        this.Pour(id, value / this.DepthOf(id));
        this.Earn(id, paid); this.NoticeSale(id, value / this.DepthOf(id), (int)paid);
        // Regular quality keeps the brand around 25, gold around 60, iridium pulls toward a hundred. A cheap batch hurts the name slowly.
        double gap = 25 + 75 * Math.Clamp(avgQuality / 4, 0, 1) - this.Me.Brand;
        this.Me.Brand += gap * (gap > 0 ? .03 : .008) * Math.Min(1, value / 3000);
        this.ClampBrand();
    }

    [Deal] public void RecordBuyback(string id, double value, double paid)
    {
        this.Pour(id, -value / this.DepthOf(id));
        this.Earn(id, -paid);
    }

    private void Pour(string id, double units)
    {
        var g = this.State.Goods[id];
        g.Stock += units; g.SoldToday = Math.Max(0, g.SoldToday + units); if (this.Firm != 0) this.Me.Sold[id] = Math.Max(0, this.Me.Sold.GetValueOrDefault(id) + units);
    }

    private void Earn(string id, double paid)
    {
        var p = this.Me;
        p.RevenueToday += paid; p.RevenueTotal += paid;
        p.RevenueByGood[id] = Math.Max(0, p.RevenueByGood.GetValueOrDefault(id) + paid);
    }

    private void ClampBrand() => this.Me.Brand = Math.Clamp(this.Me.Brand, 0, 100);

    // ───── Supply and demand ─────

    private static bool Touches(ActiveEvent e, GoodDef d) => e.Firm == null && (e.Good != null ? e.Good == d.Id : e.Sector == null || e.Sector == d.Sector);

    private (double Demand, double Supply) Shocks(GoodDef d)
    {
        double demand = 1, supply = 1;
        foreach (var e in this.State.Events) if (Touches(e, d)) { demand *= e.Demand; supply *= e.Supply; }
        foreach (var p in this.Players) foreach (var ad in p.Ads) if (ad.Sector == d.Sector) demand *= Catalog.Ads[ad.Tier].Demand;
        return (demand, supply);
    }

    private static double SeasonSupply(GoodDef d, int season)
    {
        if (d.Seasons is 0 or 15) return 1;
        int months = System.Numerics.BitOperations.PopCount((uint)d.Seasons);
        return (d.Seasons & (1 << season)) != 0 ? months == 1 ? 1.25 : 1.15 : .74;
    }

    private double FirmOutput(GoodDef d, string firm, double seasonal, double shock)
    {
        var st = this.State.Firms[firm];
        double policy = st.Policy switch { FirmPolicy.Restrict => .5, FirmPolicy.Expand => 1.4, _ => 1 };
        foreach (var e in this.State.Events) if (e.Firm == firm) policy *= e.Supply;
        return BaseSupply * this.weights[d.Id].GetValueOrDefault(firm) * seasonal * shock * policy * Math.Exp(this.firms[firm].Reaction * this.State.Goods[d.Id].Plan);
    }

    private double InputCost(GoodDef d)
    {
        if (d.InputGood != null && this.defs.ContainsKey(d.InputGood)) return this.PriceOf(d.InputGood);
        return d.InputSector is { } s ? this.SectorPrice(s) : 1;
    }

    /// <summary>Average price across an industry, weighted by turnover.</summary>
    public double SectorPrice(Sector s)
    {
        if (!this.bySector.TryGetValue(s, out var ids)) return 1;
        double sum = 0, weight = 0;
        foreach (string id in ids) { double w = this.BaseDepthOf(this.defs[id]); sum += w * this.PriceOf(id); weight += w; }
        return sum / weight;
    }

    private double Consumption(GoodDef d, double demand, double sectorPrice) =>
        demand * Math.Pow(this.PriceOf(d.Id), -Substitution) * Math.Pow(sectorPrice, Substitution - Elasticity);

    /// <summary>Who sells how much right now: market shares, including the player (key "player") and other players' companies (key "neighbors").</summary>
    public List<(string Firm, double Share)> Shares(string id)
    {
        var d = this.defs[id]; var (_, shock) = this.Shocks(d); double seasonal = SeasonSupply(d, SeasonOf(this.State.Day));
        var list = this.weights[id].Keys.Select(f => (Firm: f, Share: this.FirmOutput(d, f, seasonal, shock))).ToList();
        double mine = this.FlowOf(id); list.Add(("player", mine)); if (this.Rivals) list.Add(("neighbors", Math.Max(0, this.State.Goods[id].PlayerFlow - mine)));
        double sum = list.Sum(p => p.Share);
        return list.Select(p => (p.Firm, p.Share / sum)).OrderByDescending(p => p.Item2).ToList();
    }

    /// <summary>Industry share of my company and of all players together: rivals react to the latter.</summary>
    public double PlayerShare(Sector s) => this.ShareOf(s, this.FlowOf);
    public double CrowdShare(Sector s) => this.ShareOf(s, id => this.State.Goods[id].PlayerFlow);
    private double ShareOf(Sector s, Func<string, double> flowOf)
    {
        double mine = 0, all = 0;
        foreach (string id in this.bySector.GetValueOrDefault(s) ?? new())
        {
            double w = this.BaseDepthOf(this.defs[id]), flow = flowOf(id);
            mine += w * flow; all += w * (this.State.Goods[id].PlayerFlow + this.RivalOutput(id));
        }
        return all <= 0 ? 0 : mine / all;
    }

    private double RivalOutput(string id)
    {
        var d = this.defs[id]; var (_, shock) = this.Shocks(d); double seasonal = SeasonSupply(d, SeasonOf(this.State.Day));
        return this.weights[id].Keys.Sum(f => this.FirmOutput(d, f, seasonal, shock));
    }

    /// <summary>Where the price will go in a week with no new events or sales: ratio to today's.</summary>
    public double Forecast(string id, int days = 7)
    {
        var d = this.defs[id]; var g = this.State.Goods[id];
        double stock = g.Stock, plan = g.Plan, start = this.PriceOf(id), price = start, sector = this.SectorPrice(d.Sector);
        for (int i = 1; i <= days; i++)
        {
            int day = this.State.Day + i; double demand = Math.Exp(g.Mood * Math.Pow(MoodMemory, i)), shock = 1;
            foreach (var e in this.State.Events) if (e.End >= day && Touches(e, d)) { demand *= e.Demand; shock *= e.Supply; }
            foreach (var p in this.Players) foreach (var ad in p.Ads) if (ad.End >= day && ad.Sector == d.Sector) demand *= Catalog.Ads[ad.Tier].Demand;
            plan += (Math.Log(price) - plan) / d.Lag;
            double supply = 0;
            foreach (string f in this.weights[id].Keys)
                supply += this.FirmOutput(d, f, SeasonSupply(d, SeasonOf(day)), shock) * Math.Exp(this.firms[f].Reaction * (plan - g.Plan));
            stock += supply - demand * Math.Pow(price, -Substitution) * Math.Pow(sector, Substitution - Elasticity);
            price = Math.Clamp(Math.Exp(Instant * Math.Log(demand / shock) - Slope * stock), MinPrice, MaxPrice);
        }
        return price / start;
    }

    // ───── New day ─────

    /// <param name="playerGoods">What the player can produce: orders come in based on this list.</param>
    /// <returns>The main company's report.</returns>
    public DayReport AdvanceDay(IReadOnlyCollection<string> playerGoods) => this.AdvanceDay(_ => playerGoods).Firms[0];

    /// <summary>The shared part (goods, rivals, the dragon) runs once, each company's own part runs company by company.</summary>
    /// <param name="playerGoods">What the company with this number produces.</param>
    /// <returns>Company reports and guests' family news.</returns>
    public (Dictionary<long, DayReport> Firms, Dictionary<long, List<FamilyNote>> Kin) AdvanceDay(Func<long, IReadOnlyCollection<string>> playerGoods)
    {
        var reports = this.Houses.ToDictionary(id => id, _ => new DayReport()); var main = reports[0];
        int day = ++this.State.Day, season = SeasonOf(day);
        var rng = new Random(unchecked(this.State.Seed * 486187739 + day * 16777619));

        this.Each(_ => { if (!this.cfg.Taxes) this.DisableTax(); if (this.cfg.Threats <= 0) this.DisableSaga(); });
        this.State.Events.RemoveAll(e => e.End < day);
        foreach (var p in this.Players) p.Ads.RemoveAll(a => a.End < day);
        if (this.cfg.Events) this.RollEvents(rng, day, season, main);
        this.MoveGoods(rng, season);
        this.MoveFirms(rng, day, reports);
        this.Each(id =>
        {
            var dice = id == 0 ? rng : this.OwnDice(day, 1); var report = reports[id];
            this.MovePlayer(dice, day, playerGoods(id), report);
            this.MoveBusiness(dice, day, report);
            this.MoveClub(dice, day, report);
        });
        if (this.cfg.Threats > 0) this.MoveSaga(day, reports);
        this.Each(_ => this.ExpireDowntime(day));
        this.Each(id => this.MoveFamily(day, reports[id]));
        var kin = this.MoveKin(day, reports);
        this.Each(id => this.MoveTax(day, reports[id]));
        this.MoveNeighbors(day, playerGoods, reports);
        // The news is shared, even though different companies started it.
        if (this.Rivals) { var news = reports.Values.SelectMany(r => r.NewEvents).Distinct().ToList(); foreach (var r in reports.Values) r.NewEvents = news; }
        return (reports, kin);
    }

    private void MoveGoods(Random rng, int season)
    {
        // First we count all industries and raw materials at yesterday's prices, then move them: goods order doesn't affect the result.
        var sector = this.bySector.Keys.ToDictionary(s => s, this.SectorPrice);
        var moves = new Dictionary<string, (double Supply, double Demand, double Bias)>();
        foreach (var d in this.defs.Values)
        {
            var g = this.State.Goods[d.Id]; var (demandShock, supplyShock) = this.Shocks(d);
            g.Plan += (Math.Log(this.PriceOf(d.Id)) - g.Plan) / Math.Max(1, d.Lag);
            g.Mood = g.Mood * MoodMemory + Gauss(rng) * .06 * this.cfg.Volatility;
            double demand = Math.Exp(g.Mood) * demandShock, costs = Math.Pow(this.InputCost(d), -.4), seasonal = SeasonSupply(d, season);
            double supply = this.weights[d.Id].Keys.Sum(f => this.FirmOutput(d, f, seasonal, supplyShock)) * costs;
            double bias = Instant * Math.Log(demand / supplyShock) + Gauss(rng) * .012 * this.cfg.Volatility;
            moves[d.Id] = (supply, this.Consumption(d, demand, sector[d.Sector]), bias);
        }
        foreach (var (id, m) in moves)
        {
            var g = this.State.Goods[id];
            g.Bias = m.Bias;
            // Warehouses aren't elastic: goods beyond this spoil and get hauled to the dump.
            double full = (g.Bias - Math.Log(MinPrice)) / Slope + 4, empty = (g.Bias - Math.Log(MaxPrice)) / Slope - 4;
            g.Stock = Math.Clamp(g.Stock + m.Supply - m.Demand, empty, full);
            g.PlayerFlow += (g.SoldToday - g.PlayerFlow) / FlowDays; g.SoldToday = 0;
            Push(g.History, (int)Math.Round(this.PriceOf(id) * 100));
        }
        this.MoveFlows();
    }

    private void RollEvents(Random rng, int day, int season, DayReport report)
    {
        var p = this.Me;
        if (day - p.LastPriceWar > 28 && rng.NextDouble() < .12)
        {
            var hot = this.bySector.Keys.Where(s => this.CrowdShare(s) > .35).ToList();
            if (hot.Count > 0) { p.LastPriceWar = day; this.Start(new ActiveEvent { Kind = "pricewar", Sector = hot[rng.Next(hot.Count)], Supply = 1.45, End = day + 7 }, day, report); return; }
        }
        if (this.State.Events.Count >= 4 || rng.NextDouble() > .27) return;
        var fits = Catalog.Events.Where(e => (e.Seasons & (1 << season)) != 0 && this.State.Events.All(a => a.Kind != e.Kind)
            && !(e.Everything && this.State.Events.Any(a => a.Good == null && a.Sector == null && a.Firm == null))
            && (e.Everything || e.Sectors.Any(this.bySector.ContainsKey))).ToList();
        double roll = rng.NextDouble() * fits.Sum(e => e.Weight);
        var def = fits.FirstOrDefault(e => (roll -= e.Weight) <= 0); if (def is null) return;
        if (this.Compose(def, rng, day, season) is { } ev) this.Start(ev, day, report);
    }

    /// <summary>Turns a template into news: picks the industry, good and duration. Null if there's no suitable good.</summary>
    private ActiveEvent? Compose(EventDef def, Random rng, int day, int season)
    {
        var ev = new ActiveEvent { Kind = def.Kind, Demand = def.Demand, Supply = def.Supply, End = day + rng.Next(def.MinDays, def.MaxDays + 1) };
        if (!def.Everything)
        {
            var sectors = def.Sectors.Where(this.bySector.ContainsKey).ToList(); ev.Sector = sectors[rng.Next(sectors.Count)];
            if (def.OneGood)
            {
                var ids = this.bySector[ev.Sector.Value].Where(id => def.Supply == 1 || this.defs[id].Seasons is 0 || (this.defs[id].Seasons & (1 << season)) != 0).ToList();
                if (ids.Count == 0) return null;
                ev.Good = ids[rng.Next(ids.Count)];
            }
        }
        return ev;
    }

    private void Start(ActiveEvent e, int day, DayReport report)
    {
        e.Id = this.State.NextId++; e.Start = day;
        this.State.Events.Add(e); this.State.Archive.Insert(0, e); report.NewEvents.Add(e);
        if (this.State.Archive.Count > 30) this.State.Archive.RemoveRange(30, this.State.Archive.Count - 30);
    }

    // ───── Companies and shares ─────

    /// <summary>The company's daily profit at today's prices.</summary>
    public double ProfitOf(string firm)
    {
        double sum = 0; int season = SeasonOf(this.State.Day);
        foreach (var d in this.defs.Values)
        {
            if (!this.weights[d.Id].ContainsKey(firm)) continue;
            double cost = UnitCost * (1 + .3 * (this.InputCost(d) - 1));
            sum += this.BaseDepthOf(d) * this.FirmOutput(d, firm, SeasonSupply(d, season), this.Shocks(d).Supply) * (this.PriceOf(d.Id) - cost);
        }
        return sum * this.firmScale[firm];
    }

    private void MoveFirms(Random rng, int day, Dictionary<long, DayReport> reports)
    {
        foreach (var f in Catalog.Firms)
        {
            var st = this.State.Firms[f.Id]; double profit = this.ProfitOf(f.Id);
            st.ProfitEma += (profit - st.ProfitEma) / 14; st.SeasonProfit += profit;
            double fair = Math.Max(f.InitialCap * .12, f.InitialCap * .3 + st.ProfitEma * 336 * .7) / FirmShares;
            st.SharePrice += (fair - st.SharePrice) * .08;
            st.SharePrice = Math.Max(20, st.SharePrice * Math.Exp(Gauss(rng) * .018 * this.cfg.Volatility));
            Push(st.History, (int)Math.Round(st.SharePrice));
            if (((day % 28) + 28) % 28 != 0) continue;
            if (st.SeasonProfit > 0) this.Each(id =>
            {
                int paid = (int)(st.SeasonProfit * (this.Controls(f.Id) ? .7 : .4) * this.Owned(f.Id) / FirmShares);
                if (paid > 0) { reports[id].Dividends.Add((f.Id, paid)); reports[id].Money += paid; }
            });
            st.SeasonProfit = 0;
        }
    }

    public bool Controls(string firm) => this.Owned(firm) > FirmShares / 2;

    /// <summary>Price of a block: buying up drives the rate up, selling off drops it. Exchange fee 1%.</summary>
    public int ShareCost(string firm, int count)
    {
        double p = this.State.Firms[firm].SharePrice, move = .8 * count / FirmShares;
        return count >= 0 ? (int)Math.Ceiling(p * count * (1 + move / 2) * 1.01) : (int)(p * -count * (1 + move / 2) * .99);
    }

    /// <summary>Share deal: count above zero means buying. Returns the wallet change or null if the deal is impossible.</summary>
    [Deal(Flow.Delta)] public int? TradeShares(string firm, int count, int wallet)
    {
        var st = this.State.Firms[firm]; int cost = this.ShareCost(firm, count), owned = this.Owned(firm); double spent = this.SpentOn(firm);
        if (count == 0 || owned + count < 0 || count > this.FreeShares(firm) || (count > 0 && cost > wallet)) return null;
        if (count < 0) spent *= (owned + count) / (double)owned; else spent += cost;
        bool ruled = this.Controls(firm); this.SetStake(firm, owned + count, spent); if (ruled != this.Controls(firm)) this.Gossip(ruled ? "control-lost" : "control", this.Person, firm: firm); st.SharePrice *= 1 + .8 * count / FirmShares;
        if (this.BossOf(firm) is null) st.Policy = FirmPolicy.Normal;
        return count > 0 ? -cost : cost;
    }

    [Deal] public bool SetPolicy(string firm, FirmPolicy policy)
    {
        if (!this.Controls(firm)) return false;
        this.State.Firms[firm].Policy = policy; return true;
    }

    // ───── The player's business ─────

    private void MovePlayer(Random rng, int day, IReadOnlyCollection<string> goods, DayReport report)
    {
        var p = this.Me;
        Push(p.RevenueHistory, (int)Math.Round(p.RevenueToday)); p.RevenueToday = 0;
        p.Brand *= .997; if (this.Absent) foreach (var c in p.Contracts) { if (c.Accepted) c.Due++; else c.OfferEnd++; }
        foreach (var c in p.Contracts.Where(c => c.Accepted && c.Due < day).ToList())
        {
            int penalty = (int)(c.Left * this.defs[c.Good].BasePrice * c.Factor * .15);
            p.Contracts.Remove(c); p.ContractsFailed++; p.Brand -= 6; this.ClampBrand();
            report.Failed.Add((c, penalty)); report.Money -= penalty;
        }
        p.Contracts.RemoveAll(c => !c.Accepted && c.OfferEnd < day);
        report.DueSoon.AddRange(p.Contracts.Where(c => c.Accepted && (c.Due == day || c.Due == day + 2)));
        if (goods.Count == 0 || this.Absent || p.Contracts.Count(c => !c.Accepted) >= 5 || rng.NextDouble() > .45) return;
        var offer = this.MakeOffer(rng, day, goods); p.Contracts.Add(offer); report.NewOffers.Add(offer);
    }

    private Contract MakeOffer(Random rng, int day, IReadOnlyCollection<string> goods)
    {
        var list = goods.Where(this.defs.ContainsKey).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var d = this.defs[list[rng.Next(list.Count)]]; int term = rng.Next(5, 9) + d.Lag;
        // Order size is from half a day to two days of the market: more than a shop eats without a discount, but doable.
        double value = this.DepthOf(d.Id) * (.5 + 1.5 * rng.NextDouble());
        int quantity = Math.Clamp((int)Math.Round(value / Math.Max(5, d.BasePrice)), 3, 999);
        quantity = quantity > 20 ? quantity / 5 * 5 : quantity;
        int quality = d.Sector is Sector.Minerals or Sector.Materials or Sector.Monster or Sector.Cooking ? 0 : rng.NextDouble() switch { < .6 => 0, < .88 => 1, _ => 2 };
        double premium = 1.08 + .2 * rng.NextDouble() + .05 * quality;
        return new Contract
        {
            Id = this.State.NextId++, Good = d.Id, Buyer = Catalog.Buyers[rng.Next(Catalog.Buyers.Length)], Quantity = quantity, MinQuality = quality,
            Factor = Math.Round(Math.Max(.95, this.PriceOf(d.Id)) * premium, 2), OfferEnd = day + rng.Next(3, 6), Term = term,
        };
    }

    [Deal] public bool Accept(int id)
    {
        var p = this.Me; var c = p.Contracts.FirstOrDefault(x => x.Id == id);
        if (c is null || c.Accepted || p.Contracts.Count(x => x.Accepted) >= MaxContracts) return false;
        c.Due = this.State.Day + c.Term; return true;
    }

    /// <summary>Handing in a batch for an order. The market sees only a third of the volume: the goods bypass the stalls.</summary>
    /// <param name="value">Batch value at the game's base prices.</param>
    /// <returns>How much the buyer paid.</returns>
    public int Deliver(int id, int count, double value)
    {
        var p = this.Me; var c = p.Contracts.First(x => x.Id == id && x.Accepted);
        if (count <= 0 || count > c.Left) throw new ArgumentOutOfRangeException(nameof(count));
        int paid = (int)Math.Round(value * c.Factor);
        c.Delivered += count; this.Pour(c.Good, value / this.DepthOf(c.Good) / 3); this.Earn(c.Good, paid);
        if (c.Left > 0) return paid;
        p.Contracts.Remove(c); p.ContractsDone++; p.Brand += 3; this.ClampBrand();
        return paid;
    }

    /// <summary>Starts a week of ads for an industry. Returns the price or null if not allowed.</summary>
    [Deal(Flow.Pay)] public int? Advertise(Sector sector, int tier, int wallet)
    {
        var ad = Catalog.Ads[tier]; var p = this.Me;
        if (wallet < ad.Cost || this.Players.Any(x => x.Ads.Any(a => a.Sector == sector))) return null;
        p.Ads.Add(new Campaign { Sector = sector, Tier = tier, End = this.State.Day + 6 }); p.Brand += ad.Brand; this.ClampBrand();
        // Demand shows right away, not from tomorrow morning.
        foreach (string id in this.bySector.GetValueOrDefault(sector) ?? new()) this.State.Goods[id].Bias += Instant * Math.Log(ad.Demand);
        return ad.Cost;
    }

    /// <summary>Entering the next sales market. Returns the price or null if not allowed.</summary>
    [Deal(Flow.Pay)] public int? Expand(int wallet)
    {
        var p = this.Me; if (p.Level + 1 >= Catalog.Levels.Length) return null;
        var next = Catalog.Levels[p.Level + 1]; if (wallet < next.Cost || p.Brand < next.Brand) return null;
        // The same surplus in units on a bigger market means fewer days of demand.
        double ratio = 1 - (1 - Catalog.Levels[p.Level].Depth / next.Depth) / this.Houses.Count; p.Level++;
        foreach (var g in this.State.Goods.Values) { if (g.Stock > 0) g.Stock *= ratio; g.PlayerFlow *= ratio; g.SoldToday *= ratio; }
        this.Gossip("expand", this.Person, count: p.Level); return next.Cost;
    }

    // ───── Purchases ─────

    /// <summary>The price of finished goods at the stall follows the market, so you can't buy cheap and resell right away.</summary>
    public double ShopFactor(string id) => Math.Max(.7, this.PriceOf(id));

    /// <summary>Seeds get pricier along with the crop, but more gently and with a delay.</summary>
    public double SeedFactor(string cropId)
    {
        var h = this.State.Goods[cropId].History; if (h.Count == 0) return 1;
        return Math.Clamp(.5 + .5 * h.Skip(Math.Max(0, h.Count - 14)).Average() / 100, .75, 1.6);
    }

    private static void Push(List<int> list, int value)
    {
        list.Add(value); if (list.Count > HistoryDays) list.RemoveAt(0);
    }

    private static double Gauss(Random rng) => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
}
