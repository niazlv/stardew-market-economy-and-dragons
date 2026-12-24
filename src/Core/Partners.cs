using System;
using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>
/// Players' companies. There is one market but there can be several companies: the main one is in State.Player, as in single player,
/// the rest are in State.Partners by player number. All other code asks Me: the company the call is made on behalf of.
/// With a shared wallet there is one company for all, and a guest keeps only a family of their own (State.Kin).
/// </summary>
public sealed partial class Market
{
    /// <summary>How much deeper the market gets with each guest. Guests produce more, so it's easier to flood it together.</summary>
    private const double GuestDepth = .15;

    /// <summary>On whose behalf the call is made. An unknown number means the main company.</summary>
    public long Actor { get; private set; }
    public void As(long player) => this.Actor = player;
    /// <summary>Does something on behalf of another player and switches back.</summary>
    public T As<T>(long player, Func<T> act) { long was = this.Actor; this.Actor = player; try { return act(); } finally { this.Actor = was; } }

    public PlayerState Me => this.State.Partners.Count > 0 && this.State.Partners.TryGetValue(this.Actor, out var p) ? p : this.State.Player;
    /// <summary>Company number: 0 is the main one.</summary>
    public long Firm => this.State.Partners.ContainsKey(this.Actor) ? this.Actor : 0;
    /// <summary>Players have separate companies.</summary>
    public bool Rivals => this.State.Partners.Count > 0;
    /// <summary>All players' companies: the main one first, then by number, so every machine has the same order.</summary>
    public List<long> Houses => this.State.Partners.Keys.OrderBy(k => k).Prepend(0L).ToList();
    private IEnumerable<PlayerState> Players => this.State.Partners.OrderBy(p => p.Key).Select(p => p.Value).Prepend(this.State.Player);
    private void Each(Action<long> act) { long was = this.Actor; try { foreach (long id in this.Houses) { this.Actor = id; act(id); } } finally { this.Actor = was; } }
    private T Sum<T>(Func<T> of, Func<T, T, T> add) { long was = this.Actor; try { var sum = default(T)!; foreach (long id in this.Houses) { this.Actor = id; sum = add(sum, of()); } return sum; } finally { this.Actor = was; } }

    /// <summary>The main company's offset is zero: single player rolls the same dice as before.</summary>
    private int Salt => this.Firm is var id && id == 0 ? 0 : unchecked((int)(id ^ (id >> 32)) * 486187739 | 1);
    private Random OwnDice(int day, int salt) => new(unchecked(this.State.Seed * 486187739 + day * 16777619 + this.Salt + salt * 7919));

    /// <summary>Players who are away today: their business runs under management, and deadlines wait.</summary>
    public HashSet<long> Away { get; } = new();
    private bool Absent => this.Firm != 0 && this.Away.Contains(this.Firm);

    // ───── Total wealth ─────

    /// <summary>Everything the household has: the dragon measures strength and price by it.</summary>
    public double Estate => this.Rivals ? this.Sum(() => this.NetWorth, (a, b) => a + b) : this.NetWorth;
    /// <summary>The company's share of the common defense costs.</summary>
    public double Part => !this.Rivals ? 1 : Math.Max(1, this.NetWorth) / Math.Max(1, this.Sum(() => Math.Max(1, this.NetWorth), (a, b) => a + b));

    // ───── Shares with several owners ─────

    /// <summary>How many shares of the rival company I hold.</summary>
    public int Owned(string firm) => this.Firm == 0 ? this.State.Firms[firm].Owned : this.Me.Stakes.GetValueOrDefault(firm)?.Owned ?? 0;
    public double SpentOn(string firm) => this.Firm == 0 ? this.State.Firms[firm].Spent : this.Me.Stakes.GetValueOrDefault(firm)?.Spent ?? 0;
    /// <summary>How many more can be bought: the neighbors already have the rest.</summary>
    public int FreeShares(string firm) => FirmShares - this.State.Firms[firm].Owned - this.State.Partners.Values.Sum(p => p.Stakes.GetValueOrDefault(firm)?.Owned ?? 0);
    /// <summary>Who owns the plant: the number of the player company holding more than half, or null.</summary>
    public long? BossOf(string firm) { if (this.State.Firms[firm].Owned > FirmShares / 2) return 0; foreach (var (id, p) in this.State.Partners) if (p.Stakes.GetValueOrDefault(firm)?.Owned > FirmShares / 2) return id; return null; }
    private void SetStake(string firm, int owned, double spent)
    {
        if (this.Firm == 0) { var st = this.State.Firms[firm]; st.Owned = owned; st.Spent = spent; }
        else if (owned == 0) this.Me.Stakes.Remove(firm); else this.Me.Stakes[firm] = new Stake { Owned = owned, Spent = spent };
    }

    // ───── Market share ─────

    /// <summary>My daily sales of a good in days of demand. The shared counter is old, so the main company gets the remainder.</summary>
    public double FlowOf(string id) => this.Firm != 0 ? this.Me.Flow.GetValueOrDefault(id) : Math.Max(0, this.State.Goods[id].PlayerFlow - this.State.Partners.Values.Sum(p => p.Flow.GetValueOrDefault(id)));
    private void MoveFlows()
    {
        foreach (var p in this.State.Partners.Values)
        {
            foreach (string id in p.Sold.Keys.Union(p.Flow.Keys).ToList()) { double was = p.Flow.GetValueOrDefault(id), now = was + (p.Sold.GetValueOrDefault(id) - was) / FlowDays; if (now < 1e-4) p.Flow.Remove(id); else p.Flow[id] = now; }
            p.Sold.Clear();
        }
    }

    // ───── Open and merge ─────

    /// <summary>Sets a player up with their own: a family always, a company only with separate wallets. Merges the extra.</summary>
    /// <param name="own">Everyone has their own wallet.</param>
    /// <param name="known">Everyone who lives on the farm, even those not trading now: whatever they already have stays.</param>
    public void Enlist(IEnumerable<long> guests, bool own, IEnumerable<long>? known = null)
    {
        var all = guests.ToHashSet(); foreach (long id in all) { this.State.Kin.TryAdd(id, new FamilyState()); if (own && this.State.Partners.TryAdd(id, new PlayerState())) { } }
        all.UnionWith(known ?? all.ToList()); foreach (long id in this.State.Partners.Keys.Where(id => !own || !all.Contains(id)).OrderBy(k => k).ToList()) this.Merge(id);
        foreach (long id in this.State.Kin.Keys.Where(id => !all.Contains(id)).ToList()) this.State.Kin.Remove(id);
        if (this.Rivals) return; if (this.Board.Deal is { Tender: true }) this.CloseDeal(null); // Nobody left to race against or trade with.
        foreach (var post in this.Board.Listings.ToList()) this.Return(post);
    }

    /// <summary>A guest's company merges into the main one: the wallet became shared or the player left for good. What can't be combined is returned as money.</summary>
    private void Merge(long id)
    {
        var from = this.State.Partners[id]; double gold = 0; long was = this.Actor; this.State.Partners.Remove(id); this.Actor = 0; var to = this.State.Player;
        try
        {
            if (from.DepotLevel > to.DepotLevel) (from.DepotLevel, to.DepotLevel) = (to.DepotLevel, from.DepotLevel);
            gold += BusinessCatalog.Depots.Skip(1).Take(from.DepotLevel).Sum(d => (double)d.Cost);
            foreach (var (good, lot) in from.Depot)
            {
                int fit = Math.Min(lot.Count, this.DepotFree); if (fit > 0) { var mine = this.Put(good, fit); mine.Own += Math.Min(lot.Own, fit); mine.Cost += lot.Cost * fit / lot.Count; }
                gold += (lot.Count - fit) * this.defs[good].BasePrice * .8;
            }
            foreach (var (good, lot) in from.Stranded) if (!to.Stranded.TryAdd(good, lot)) { to.Stranded[good].Count += lot.Count; to.Stranded[good].Own += lot.Own; to.Stranded[good].Cost += lot.Cost; }
            foreach (var plant in from.Plants) if (this.PlantOf(plant.Id) is not { } mine) to.Plants.Add(plant); else { if (plant.Level > mine.Level) (plant.Level, mine.Level) = (mine.Level, plant.Level); gold += this.PlantInvested(plant); }
            if (from.Diner.Level > to.Diner.Level) (from.Diner, to.Diner) = (to.Diner, from.Diner); gold += BusinessCatalog.Diners.Take(from.Diner.Level + 1).Sum(d => (double)d.Cost);
            foreach (var (firm, stake) in from.Stakes) { var st = this.State.Firms[firm]; st.Owned += stake.Owned; st.Spent += stake.Spent; }
            to.Brand = Math.Max(to.Brand, from.Brand); to.Level = Math.Max(to.Level, from.Level); to.RevenueTotal += from.RevenueTotal; to.ContractsDone += from.ContractsDone; to.ContractsFailed += from.ContractsFailed;
            foreach (var (good, sum) in from.RevenueByGood) to.RevenueByGood[good] = to.RevenueByGood.GetValueOrDefault(good) + sum;
            to.Contracts.AddRange(from.Contracts.Where(c => c.Accepted)); to.Ads.AddRange(from.Ads); to.Ventures.AddRange(from.Ventures); to.Tips.AddRange(from.Tips.Where(t => to.Tips.All(x => x.Event.Kind != t.Event.Kind)));
            to.Tax.Heat = Math.Max(to.Tax.Heat, from.Tax.Heat); to.Tax.Hidden += from.Tax.Hidden; to.Tax.Profit += from.Tax.Profit; to.Tax.Debt += from.Tax.Debt; if (from.Tax.Bill is { } bill) to.Tax.Hidden += bill.Due;
            if (this.Saga.Arc is { } arc) { Pour(arc.Hoards, arc.Hoard); if (arc.Chips.Remove(id, out int paid)) arc.Chips[0] = arc.Chips.GetValueOrDefault(0) + paid; }
            foreach (var record in this.Saga.Records.Values) Pour(record.Hoards, record.Hoard);
            void Pour(Dictionary<long, Hoard> all, Hoard main) { if (!all.Remove(id, out var part)) return; main.Gold += part.Gold; foreach (var (good, n) in part.Goods) main.Goods[good] = main.Goods.GetValueOrDefault(good) + n; }
            foreach (var post in this.Board.Listings.Where(l => l.Who == id).ToList()) this.Return(post);
            for (int i = 0; i < this.payouts.Count; i++) if (this.payouts[i].Who == id) this.payouts[i] = this.payouts[i] with { Who = 0 };
            this.pendingGold[0] = this.pendingGold.GetValueOrDefault(0) + this.pendingGold.GetValueOrDefault(id) + (int)Math.Min(int.MaxValue / 4, gold); this.pendingGold.Remove(id); this.pendingLetters.Remove(id); this.State.Purses.Remove(id); this.menus.Remove(id);
        }
        finally { this.Actor = was; }
    }
}
