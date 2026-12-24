using System;
using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>Club: villager startups, auction, the man in the cloak. Money is spent here for the thrill and the stories.</summary>
public sealed partial class Market
{
    /// <summary>Club prices grow along with the player's business so they don't become pocket change.</summary>
    public int ClubPrice(double basePrice) => (int)(Math.Round(basePrice * new[] { 1, 1.6, 2.6, 4.5, 7 }[this.Me.Level] / 100) * 100);

    // ───── Startups ─────

    [Deal(Flow.Pay)] public int? Invest(string id, int wallet)
    {
        var p = this.Me; var def = BusinessCatalog.Venture(id); int stake = this.ClubPrice(def.Cost);
        if (!p.VentureOffers.Contains(id) || wallet < stake || p.Ventures.Count(v => v.Outcome == 0) >= 3) return null;
        p.VentureOffers.Remove(id); p.Ventures.Insert(0, new Venture { Id = id, Stake = stake, Start = this.State.Day, End = this.State.Day + def.Days }); return stake;
    }

    // ───── Auction: on Fridays ─────

    public static bool IsAuctionDay(int day) => ((day % 7) + 7) % 7 == 4;

    /// <summary>The room's hand: the player's bid raises the price, rivals answer or drop out. A price jump scares off the weak ones.</summary>
    /// <returns>How much to charge if the player won the lot; 0 while bidding goes on.</returns>
    public int? Bid(AuctionLot lot, bool jump, int wallet)
    {
        int offer = this.NextBid(lot, jump); if (lot.Done || lot.Leader == "player" || wallet < offer) return null;
        var rng = this.LotDice(lot); lot.Price = offer; lot.Leader = "player";
        var active = lot.Limits.Keys.Where(b => !lot.Out.Contains(b)).OrderBy(_ => rng.Next()).ToList();
        foreach (string b in active) if (lot.Limits[b] < offer * 1.05 || (jump && rng.NextDouble() < .3)) { lot.Out.Add(b); Say(lot, b, "out", rng); }
        var left = active.Where(b => !lot.Out.Contains(b)).ToList(); if (left.Count == 0) { lot.Done = true; return lot.Price; }
        string next = left[rng.Next(left.Count)]; lot.Price = Math.Min(lot.Limits[next], Round(offer * (1.06 + .1 * rng.NextDouble()))); lot.Leader = next; Say(lot, next, "bid", rng); return 0;
    }

    /// <summary>Same by lot number: this way a bid can be sent as a message.</summary>
    [Deal(Flow.Pay)] public int? BidOn(int lot, bool jump, int wallet) => this.Me.Auction is { } a && lot >= 0 && lot < a.Lots.Count ? this.Bid(a.Lots[lot], jump, wallet) : null;
    [Deal] public bool PassOn(int lot) { if (this.Me.Auction is not { } a || lot < 0 || lot >= a.Lots.Count || a.Lots[lot].Done) return false; this.Pass(a.Lots[lot]); return true; }

    public int NextBid(AuctionLot lot, bool jump) => Round(lot.Leader == "" ? lot.Price : lot.Price * (jump ? 1.4 : 1.1));
    public void Pass(AuctionLot lot) { var rng = this.LotDice(lot); lot.Done = true; if (lot.Leader is "" or "player") lot.Leader = lot.Limits.OrderByDescending(l => l.Value).First().Key; Say(lot, lot.Leader, "won", rng); }

    private Random LotDice(AuctionLot lot) => new(unchecked(this.State.Seed * 31 + this.State.Day * 7907 + lot.Value * 13 + ++lot.Moves + this.Salt));
    private static void Say(AuctionLot lot, string who, string what, Random rng) { lot.Speaker = who; lot.Said = $"{what}.{rng.Next(2)}"; }
    private static int Round(double v) => (int)(Math.Ceiling(v / 50) * 50);

    private void OpenAuction(Random rng, int day)
    {
        var lots = BusinessCatalog.Lots.OrderBy(_ => rng.Next()).Take(3).ToList(); var auction = new AuctionState { Day = day };
        foreach (var item in lots)
        {
            var lot = new AuctionLot { Item = item.Item, Count = item.Count, Value = item.Value, Price = Round(item.Value * .3) };
            foreach (string b in BusinessCatalog.Bidders.OrderBy(_ => rng.Next()).Take(3)) lot.Limits[b] = Round(item.Value * (.45 + .75 * rng.NextDouble()));
            auction.Lots.Add(lot);
        }
        this.Me.Auction = auction;
    }

    // ───── The man in the cloak and whims ─────

    public int DealCost(string id) => this.ClubPrice(BusinessCatalog.Deals[id].Cost);
    public int DealWait(string id) => this.Me.LastUsed.TryGetValue(id, out int day) ? Math.Max(0, day + BusinessCatalog.Deals[id].Pause - this.State.Day) : 0;

    private int? Pay(string id, int wallet) { int cost = this.DealCost(id); if (wallet < cost || this.DealWait(id) > 0) return null; this.Me.LastUsed[id] = this.State.Day; return cost; }

    /// <summary>The game carries out the whim, the core only works out the price and cooldown.</summary>
    [Deal(Flow.Pay)] public int? Whim(string id, int wallet) => this.Pay(id, wallet);

    /// <summary>Tip: news in 2–3 days. Right four times out of five.</summary>
    [Deal(Flow.Pay)] public int? BuyTip(int wallet)
    {
        if (this.Pay("tip", wallet) is not { } cost) return null; var rng = this.DealDice("tip"); int day = this.State.Day + rng.Next(2, 4), season = SeasonOf(day);
        var pool = Catalog.Events.Where(e => !e.Everything && (e.Seasons & (1 << season)) != 0 && this.State.Events.All(a => a.Kind != e.Kind) && this.Me.Tips.All(t => t.Event.Kind != e.Kind) && e.Sectors.Any(this.bySector.ContainsKey)).ToList();
        ActiveEvent? ev = null; for (int i = 0; i < 10 && ev is null; i++) ev = this.Compose(pool[rng.Next(pool.Count)], rng, day, season); if (ev is null) { this.Me.LastUsed.Remove("tip"); return null; }
        this.Me.Tips.Insert(0, new Tipoff { Event = ev, Day = day, True = rng.NextDouble() < .8 }); return cost;
    }

    /// <summary>Smear campaign against an industry: demand drops for a week, you can stock up cheap.</summary>
    [Deal(Flow.Pay)] public (int Cost, bool Caught)? Smear(Sector sector, int wallet)
    {
        if (this.Pay("smear", wallet) is not { } cost) return null; this.Start(new ActiveEvent { Kind = "smear", Sector = sector, Demand = .72, End = this.State.Day + 6 }, this.State.Day, new DayReport());
        foreach (string id in this.bySector.GetValueOrDefault(sector) ?? new()) this.State.Goods[id].Bias += Instant * Math.Log(.72); return this.Expose("smear", cost, 8);
    }

    /// <summary>Sabotage: a company's output is halved, profit and shares follow.</summary>
    [Deal(Flow.Pay)] public (int Cost, bool Caught)? Sabotage(string firm, int wallet)
    {
        if (this.Pay("sabotage", wallet) is not { } cost) return null; this.Start(new ActiveEvent { Kind = "sabotage", Firm = firm, Supply = .45, End = this.State.Day + 9 }, this.State.Day, new DayReport());
        this.State.Firms[firm].SharePrice *= .88; return this.Expose("sabotage", cost, 14);
    }

    private (int, bool) Expose(string id, int cost, double shame)
    {
        // And a successful shady deed leaves a trace: the tax office reads between the lines.
        bool caught = this.DealDice(id).NextDouble() < BusinessCatalog.Deals[id].Risk; this.AddHeat(caught ? id + "-caught" : id, caught ? shame * 1.4 : 3); if (!caught) return (cost, false);
        this.Me.Brand -= shame; this.ClampBrand(); return (cost, true);
    }
    private Random DealDice(string id) => new(unchecked(this.State.Seed * 17 + this.State.Day * 104729 + (int)(Hash01(id) * 1e6) + this.Salt));

    private void MoveClub(Random rng, int day, DayReport report)
    {
        var p = this.Me;
        foreach (var v in p.Ventures.Where(v => v.Outcome == 0 && v.End <= day))
        {
            var def = BusinessCatalog.Venture(v.Id); double roll = rng.NextDouble();
            v.Outcome = roll < def.Fail ? 1 : roll < 1 - def.Win ? 2 : 3; v.Payout = (int)(v.Stake * v.Outcome switch { 1 => .15 * rng.NextDouble(), 2 => .85 + .4 * rng.NextDouble(), _ => def.WinPays * (.9 + .2 * rng.NextDouble()) });
            report.Ventures.Add(v); report.Money += v.Payout; p.BusinessToday += v.Payout - v.Stake;
        }
        while (p.Ventures.Count(v => v.Outcome != 0) > 6) p.Ventures.Remove(p.Ventures.Last(v => v.Outcome != 0));
        if (day % 7 == 0 || (p.VentureOffers.Count == 0 && p.Ventures.Count == 0)) p.VentureOffers = BusinessCatalog.Ventures.Where(v => p.Ventures.All(x => x.Id != v.Id || x.Outcome != 0)).OrderBy(_ => rng.Next()).Take(3).Select(v => v.Id).ToList();

        foreach (var tip in p.Tips.Where(t => t.Day == day && t.True)) this.Start(tip.Event, day, report);
        p.Tips.RemoveAll(t => t.Day < day - 3);
        if (p.Auction != null && p.Auction.Day != day) p.Auction = null; if (IsAuctionDay(day)) { this.OpenAuction(rng, day); report.Auction = true; }
    }
}
