using System;
using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>Things that only happen when playing together. People are recorded as numbers: 0 is the farm host.</summary>
public sealed class BoardState
{
    public JointDeal? Deal;
    public int LastDeal = -99;
    /// <summary>Trophies for those who dropped out before the victory: which bosses, by player number.</summary>
    public Dictionary<long, List<string>> Prizes = new();
    public List<Listing> Listings = new();
    public List<NeighborNote> Feed = new();
}

/// <summary>A big shared order: a joint job (filled together) or a tender (who delivers more and faster).</summary>
public sealed class JointDeal
{
    public int Id; public bool Tender;
    public string Good = "", Buyer = "";
    /// <summary>Joint job: how much to gather all together. Tender: how much to hand in to win early.</summary>
    public int Quantity;
    public double Factor;
    public int Start, Due;
    /// <summary>How many people it's sized for.</summary>
    public int Crew;
    public Dictionary<long, int> Given = new();
    public int Total => this.Given.Values.Sum();
}

/// <summary>A listing: the goods or money are already held by the exchange.</summary>
public sealed class Listing
{
    public int Id; public long Who; public bool Sell; public string Good = "";
    public int Count, Price, End;
    /// <summary>How much of the goods is your own and how much was paid for the bought part: needed to put it back as it was.</summary>
    public int Own; public double Cost;
}

public sealed class NeighborNote { public int Day; public string Key = ""; public long Who; public long Other; public string Good = "", Firm = ""; public int Gold, Count; public double Share; }

/// <summary>A row of the neighbors table.</summary>
public sealed record Standing(long Firm, double Worth, int Week, double Brand, int Level, int Plants, int Diner, int Controls, bool Away);

public sealed partial class Market
{
    public const int MaxListings = 4, ListingDays = 7; private const double ListingFee = .02;
    public BoardState Board => this.State.Board;
    /// <summary>There are guests on the farm: time to show the "Neighbors" tab.</summary>
    public bool Company => this.State.Kin.Count > 0;
    /// <summary>How many people are playing today.</summary>
    public int Crew => 1 + this.State.Kin.Keys.Count(id => !this.Away.Contains(id));
    /// <summary>The number the neighbors know me by: 0 is the farm host.</summary>
    public long MyName => this.Person;
    private long HouseOf(long person) => this.State.Partners.ContainsKey(person) ? person : 0;

    /// <summary>Money owed to other people from a deal. The ledger hands it out right after.</summary>
    private readonly List<(long Who, int Gold, int Profit)> payouts = new();
    public List<(long Who, int Gold, int Profit)> TakePayouts() { var all = this.payouts.ToList(); this.payouts.Clear(); return all; }
    private void Owe(long who, int gold, int profit) { if (gold > 0) this.payouts.Add((who, gold, Math.Clamp(profit, 0, gold))); }

    private void Gossip(string key, long who, string good = "", string firm = "", int gold = 0, int count = 0, double share = 0, long other = 0)
    {
        if (!this.Company) return; this.Board.Feed.Insert(0, new NeighborNote { Day = this.State.Day, Key = key, Who = who, Other = other, Good = good, Firm = firm, Gold = gold, Count = count, Share = share });
        if (this.Board.Feed.Count > 40) this.Board.Feed.RemoveAt(40);
    }
    /// <summary>Neighbors learn about a big batch from the price.</summary>
    private void NoticeSale(string id, double units, int gold)
    {
        if (!this.Company || Math.Abs(units) < .8) return; string key = units > 0 ? "sale" : "buy"; double drop = 1 - Math.Exp(-Slope * units);
        if (this.Board.Feed.FirstOrDefault(n => n.Day == this.State.Day && n.Key == key && n.Who == this.Person && n.Good == id) is { } same) { same.Gold += gold; same.Share = 1 - (1 - same.Share) * (1 - drop); return; }
        this.Gossip(key, this.Person, id, gold: gold, share: drop);
    }

    /// <summary>Players' companies, the rich ones first.</summary>
    public List<Standing> Standings() => this.Houses.Select(id => this.As(id, () => new Standing(id, this.NetWorth, this.Me.RevenueHistory.TakeLast(7).Sum() + this.Me.BusinessHistory.TakeLast(7).Sum(), this.Me.Brand, this.Me.Level, this.Me.Plants.Count, this.Me.Diner.Level, Catalog.Firms.Count(f => this.Controls(f.Id)), this.Away.Contains(id)))).OrderByDescending(s => s.Worth).ToList();

    // ───── Joint job and tender ─────

    /// <summary>The share at which a job counts as joint for a person: half of an even split.</summary>
    public int FairPart(JointDeal d) => Math.Max(1, d.Quantity / Math.Max(1, d.Crew) / 2);
    public double DealValue(JointDeal d) => d.Quantity * (double)this.defs[d.Good].BasePrice * d.Factor;
    /// <summary>A bonus on top of the pay for goods: in a joint job it's bigger if everyone pitched in.</summary>
    public int DealPrize(JointDeal d, bool everyone) => (int)(this.DealValue(d) * (d.Tender ? .3 : everyone ? .4 : .25) / 10) * 10;
    /// <summary>How much more they'll still accept from me.</summary>
    public int DealRoom => this.Board.Deal is not { } d ? 0 : Math.Max(0, d.Quantity - (d.Tender ? d.Given.GetValueOrDefault(this.Person) : d.Total));

    /// <summary>Hand in a batch from the bag to a shared order. Pay right away, bonus when it's filled.</summary>
    /// <param name="value">Batch value at the game's base prices.</param>
    [Deal(Flow.Earn)] public int? GiveToDeal(int id, int count, double value)
    {
        if (this.Board.Deal is not { } d || d.Id != id || count <= 0 || count > this.DealRoom) return null; int paid = (int)Math.Round(value * d.Factor);
        d.Given[this.Person] = d.Given.GetValueOrDefault(this.Person) + count; this.Pour(d.Good, value / this.DepthOf(d.Good) / 3); this.Earn(d.Good, paid); if (this.DealRoom == 0) this.CloseDeal(d.Tender ? this.Person : null); return paid;
    }
    /// <summary>Same from the depot. Returns pay and profit.</summary>
    [Deal(Flow.Earn)] public (int Paid, int Profit)? GiveStored(int id)
    {
        if (this.Board.Deal is not { } d || d.Id != id || this.DepotSealed) return null; int count = Math.Min(this.DealRoom, this.Lot(d.Good)?.Count ?? 0); if (count == 0) return null;
        double cost = this.Take(d.Good, count); this.Me.BusinessToday -= cost; return this.GiveToDeal(id, count, (double)count * this.defs[d.Good].BasePrice) is { } paid ? (paid, (int)Math.Round(paid - cost)) : null;
    }

    /// <param name="winner">Who won the tender; null means the joint job is filled.</param>
    private void CloseDeal(long? winner)
    {
        var d = this.Board.Deal!; this.Board.Deal = null; this.Board.LastDeal = this.State.Day;
        if (d.Tender) { if (winner is { } who) { int prize = this.DealPrize(d, false); this.Owe(who, prize, prize); this.Gossip("tender-win", who, d.Good, gold: prize, count: d.Given.GetValueOrDefault(who)); } else this.Gossip("tender-none", 0, d.Good); return; }
        bool everyone = d.Given.Count >= d.Crew && d.Given.Values.All(n => n >= this.FairPart(d)); int sum = this.DealPrize(d, everyone);
        foreach (var (who, n) in d.Given.OrderBy(g => g.Key)) { int part = (int)((double)sum * n / d.Total); this.Owe(who, part, part); this.As<object?>(who, () => { this.Me.Brand += 3; this.ClampBrand(); return null; }); }
        this.Gossip(everyone ? "deal-all" : "deal-done", 0, d.Good, gold: sum, count: d.Quantity);
    }

    private void MoveNeighbors(int day, Func<long, IReadOnlyCollection<string>> goods, Dictionary<long, DayReport> reports)
    {
        void Hand() { foreach (var (who, gold, profit) in this.TakePayouts()) { var r = reports[this.HouseOf(who)]; r.Money += gold; r.Returned += gold - profit; } }
        if (!this.Company) { Hand(); return; } var rng = new Random(unchecked(this.State.Seed * 15731 + day * 789221));
        if (this.Board.Deal is { } d && d.Due < day)
        {   // The tender goes to whoever delivered the most, but at least half.
            var best = d.Given.OrderByDescending(g => g.Value).ThenBy(g => g.Key).FirstOrDefault();
            if (d.Tender) this.CloseDeal(best.Value * 2 >= d.Quantity ? best.Key : null); else { this.Board.Deal = null; this.Board.LastDeal = day; this.Gossip("deal-failed", 0, d.Good, count: d.Quantity - d.Total); }
        }
        foreach (var old in this.Board.Listings.Where(l => l.End < day).ToList()) this.Return(old);
        int wait = day - this.Board.LastDeal;
        if (this.Board.Deal is null && this.Crew > 1 && wait >= 5 && rng.NextDouble() < (wait >= 12 ? 1 : .22)) this.OpenDeal(rng, day, this.Houses.SelectMany(goods).ToHashSet());
        Hand();
    }

    private void OpenDeal(Random rng, int day, IReadOnlyCollection<string> goods)
    {
        var list = goods.Where(this.defs.ContainsKey).OrderBy(id => id, StringComparer.Ordinal).ToList(); if (list.Count == 0) return; var d = this.defs[list[rng.Next(list.Count)]]; bool tender = this.Rivals && rng.NextDouble() < .4;
        // A joint job is two or three market days per person, a tender one and a half: you pull it alone.
        double value = this.As(0, () => this.DepthOf(d.Id)) * (tender ? 1.2 + .6 * rng.NextDouble() : this.Crew * (2 + rng.NextDouble())); int n = Math.Clamp((int)Math.Round(value / Math.Max(5, d.BasePrice)), 4 * this.Crew, 999 * this.Crew); if (n > 20) n = n / 5 * 5;
        this.Board.Deal = new JointDeal { Id = this.State.NextId++, Tender = tender, Good = d.Id, Buyer = Catalog.Buyers[rng.Next(Catalog.Buyers.Length)], Quantity = n, Factor = Math.Round(Math.Max(1, this.PriceOf(d.Id)) * (1.1 + .15 * rng.NextDouble()), 2), Start = day, Due = day + d.Lag + rng.Next(6, 10), Crew = this.Crew };
        this.Gossip(tender ? "tender-new" : "deal-new", 0, d.Id, count: n);
    }

    // ───── Listings ─────

    /// <summary>Post a listing: goods come from your depot, money for a purchase from your wallet. Returns the deposit in money.</summary>
    [Deal(Flow.Pay)] public int? PostListing(bool sell, string good, int count, int price, int wallet)
    {
        if (!this.Rivals || this.Me.DepotLevel == 0 || this.DepotSealed || !this.defs.TryGetValue(good, out var d) || d.Flavored || count <= 0 || price <= 0 || price > d.BasePrice * 10 || (long)count * price > 100_000_000 || this.Board.Listings.Count(l => l.Who == this.Person) >= MaxListings) return null;
        var post = new Listing { Id = 0, Who = this.Person, Sell = sell, Good = good, Count = count, Price = price, End = this.State.Day + ListingDays }; int pledge = 0;
        if (sell) { if (this.Lot(good) is not { } lot || lot.Count < count) return null; int own = lot.Own; post.Cost = this.Take(good, count); post.Own = own - (this.Lot(good)?.Own ?? 0); }
        else { pledge = count * price; if (wallet < pledge) return null; }
        post.Id = this.State.NextId++; this.Board.Listings.Insert(0, post); this.Gossip(sell ? "list-sell" : "list-buy", this.Person, good, gold: price, count: count); return pledge;
    }

    /// <summary>Answer someone else's listing. Returns how much the wallet will change.</summary>
    [Deal(Flow.Delta)] public int? TakeListing(int id, int count, int wallet)
    {
        if (this.Board.Listings.FirstOrDefault(l => l.Id == id) is not { } post || post.Who == this.Person || this.DepotSealed || count <= 0 || count > post.Count) return null; int gold = count * post.Price, net = gold - (int)Math.Ceiling(gold * ListingFee), delta;
        if (post.Sell)
        {
            if (count > this.DepotFree || wallet < gold) return null; double cost = post.Cost * count / post.Count; post.Own -= (int)Math.Round((double)post.Own * count / post.Count); post.Cost -= cost; this.Put(post.Good, count).Cost += gold; this.Owe(post.Who, net, (int)(net - cost)); delta = -gold;
            this.As<object?>(post.Who, () => { this.Me.BusinessToday += net - cost; return null; });
        }
        else
        {
            if ((this.Lot(post.Good)?.Count ?? 0) < count || !this.As(post.Who, () => count <= this.DepotFree)) return null; this.Me.BusinessToday += net - this.Take(post.Good, count);
            this.As<object?>(post.Who, () => { this.Put(post.Good, count).Cost += gold; return null; }); delta = net;
        }
        post.Count -= count; if (post.Count == 0) this.Board.Listings.Remove(post); this.Gossip("list-done", this.Person, post.Good, gold: gold, count: count, other: post.Who); return delta;
    }

    /// <summary>Take down your listing: the deposit comes back.</summary>
    [Deal(Flow.Delta)] public int? DropListing(int id)
    {
        if (this.Board.Listings.FirstOrDefault(l => l.Id == id && l.Who == this.Person) is not { } post || (post.Sell && post.Count > this.DepotFree)) return null;
        this.Return(post); return this.TakePayouts().Sum(p => p.Gold);
    }

    private void Return(Listing post)
    {
        this.Board.Listings.Remove(post); if (!post.Sell) { this.Owe(post.Who, post.Count * post.Price, 0); return; }
        this.As<object?>(post.Who, () => { var lot = this.Put(post.Good, post.Count); lot.Own += Math.Min(post.Own, post.Count); lot.Cost += post.Cost; return null; });
    }

    // ───── Tip-off on a neighbor ─────

    public double NeighborGuilt(long who) => this.As(who, () => Math.Clamp(.35 + (this.Tax.Hidden > 0 ? .35 : 0) + this.Tax.Heat / 250, 0, .9));
    public bool CanSnitch(long who) => this.cfg.Taxes && this.cfg.Grudges && this.Rivals && this.Houses.Contains(who) && who != this.Firm;
    /// <summary>An anonymous letter against another player's company. With the honest taxpayer badge it goes back to the sender.</summary>
    [Deal(Flow.Pay)] public (int Cost, bool Worked, bool Caught)? Snitch(long who, int wallet)
    {
        if (!this.CanSnitch(who) || this.Pay("denounce", wallet) is not { } cost) return null; var rng = this.DealDice("snitch" + who); bool worked = rng.NextDouble() < this.NeighborGuilt(who), caught = rng.NextDouble() < BusinessCatalog.Deals["denounce"].Risk;
        if (this.As(who, () => this.Badge)) { worked = false; caught = true; }
        if (worked) this.As<object?>(who, () => { this.AddHeat("snitch", 18); return null; }); this.AddHeat(caught ? "denounce-caught" : "denounce", caught ? 12 : 2);
        if (caught) { this.Me.Brand -= 5; this.ClampBrand(); this.Gossip("snitch-known", this.Person, other: who); } else if (worked) this.Gossip("snitch-secret", who); return (cost, worked, caught);
    }
}
