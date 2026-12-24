using System;
using System.Collections.Generic;
using System.Linq;

namespace ValleyExchange.Core;

/// <summary>Where to put money: depot and resale, workshops, restaurant.</summary>
public sealed partial class Market
{
    /// <summary>Exchange fees and retail markup. Retail has to be higher than any player bonus (skills up to +50%, brand +12%),
    /// otherwise you could resell bought goods through the shipping bin forever.</summary>
    public const double BuyFee = 1.02, SellFee = .99, Retail = 1.0;
    private const double WageShare = .2, MealMarkup = 1.95;
    /// <summary>Workshops take raw materials and deliver output on contracts: the stall shows only part of the volume.</summary>
    private const double QuietBuy = .3, QuietSell = .5;

    /// <summary>Dishes the player can cook. The game updates this every morning.</summary>
    public IReadOnlyDictionary<string, Dish> Dishes => this.menus.GetValueOrDefault(this.Firm) ?? NoDishes;
    private static readonly Dictionary<string, Dish> NoDishes = new(); private readonly Dictionary<long, Dictionary<string, Dish>> menus = new();
    public void SetDishes(IEnumerable<Dish> dishes) { this.menus[this.Firm] = dishes.ToDictionary(d => d.Id); foreach (string id in this.Me.Diner.Menu.Keys.Where(id => !this.Dishes.ContainsKey(id)).ToList()) this.Me.Diner.Menu.Remove(id); }

    // ───── Depot ─────

    public int DepotUsed => this.Me.Depot.Values.Sum(l => l.Count);
    public int DepotSize => BusinessCatalog.Depots[this.Me.DepotLevel].Size;
    /// <summary>What was paid for everything now in the depot.</summary>
    private double DepotBook => this.Me.Depot.Values.Sum(l => l.Cost);
    public int DepotFree => Math.Max(0, this.DepotSize - this.DepotUsed);
    public DepotLot? Lot(string id) => this.Me.Depot.GetValueOrDefault(id);

    [Deal(Flow.Pay)] public int? UpgradeDepot(int wallet)
    {
        var p = this.Me; if (p.DepotLevel + 1 >= BusinessCatalog.Depots.Length) return null;
        int cost = BusinessCatalog.Depots[p.DepotLevel + 1].Cost; if (wallet < cost) return null;
        p.DepotLevel++; return cost;
    }

    /// <summary>Average purchase price: each next unit costs more than the one before.</summary>
    private double BuyFactor(string id, double value)
    {
        double units = value / this.DepthOf(id); if (units <= 1e-9) return this.PriceOf(id) * BuyFee;
        var g = this.State.Goods[id]; return AverageFrom(g.Bias - Slope * (g.Stock - units), units) * BuyFee;
    }

    private double DepotSellFactor(string id, double value) => this.AveragePrice(id, value / this.DepthOf(id)) * SellFee;

    public int BuyCost(string id, int count) { double v = (double)count * this.defs[id].BasePrice; return (int)Math.Ceiling(v * this.BuyFactor(id, v)); }
    public int SellValue(string id, int count) { double v = (double)count * this.defs[id].BasePrice; return (int)(v * this.DepotSellFactor(id, v)); }

    [Deal(Flow.Pay)] public int? Buy(string id, int count, int wallet)
    {
        int cost = this.BuyCost(id, count); if (this.DepotSealed || count <= 0 || count > this.DepotFree || cost > wallet) return null;
        this.State.Goods[id].Stock -= (double)count * this.defs[id].BasePrice / this.DepthOf(id);
        var lot = this.Put(id, count); lot.Cost += cost; this.NoticeSale(id, -(double)count * this.defs[id].BasePrice / this.DepthOf(id), cost); return cost;
    }

    /// <summary>Sells from the depot at market price. Brand and skills don't help: it's a resale. Returns revenue and profit.</summary>
    [Deal(Flow.Earn)] public (int Paid, int Profit)? Sell(string id, int count)
    {
        if (this.DepotSealed || this.Lot(id) is not { } lot || count <= 0 || count > lot.Count) return null;
        int paid = this.SellValue(id, count); this.State.Goods[id].Stock += (double)count * this.defs[id].BasePrice / this.DepthOf(id);
        int profit = (int)Math.Round(paid - this.Take(id, count)); this.Me.BusinessToday += profit; this.NoticeSale(id, (double)count * this.defs[id].BasePrice / this.DepthOf(id), paid); return (paid, profit);
    }

    private DepotLot Put(string id, int count, bool own = false)
    {
        if (!this.Me.Depot.TryGetValue(id, out var lot)) this.Me.Depot[id] = lot = new DepotLot();
        lot.Count += count; if (own) lot.Own += count; return lot;
    }

    /// <summary>Takes goods out of the depot, bought ones first. Returns how much was paid for them.</summary>
    private double Take(string id, int count)
    {
        var lot = this.Me.Depot[id]; int bought = lot.Count - lot.Own, fromBought = Math.Min(bought, count); double cost = bought == 0 ? 0 : lot.Cost * fromBought / bought;
        lot.Cost -= cost; lot.Own -= count - fromBought; lot.Count -= count; if (lot.Count == 0) this.Me.Depot.Remove(id); return cost;
    }

    [Deal] public int Deposit(string id, int count) { count = Math.Min(count, this.DepotFree); if (count > 0 && !this.defs[id].Flavored) { this.Put(id, count, own: true); return count; } return 0; }

    /// <summary>Delivery from the depot to the bag. Your own is free, bought goods carry the retail markup. Returns the extra charge or null.</summary>
    [Deal(Flow.Pay)] public int? Withdraw(string id, int count, int wallet)
    {
        if (this.Lot(id) is not { } lot || count <= 0 || count > lot.Count || this.defs[id].Flavored) return null;
        int fee = this.WithdrawFee(id, count); if (fee > wallet) return null;
        int own = Math.Min(lot.Own, count); lot.Own -= own; lot.Count -= own; if (count > own) this.Take(id, count - own); else if (lot.Count == 0) this.Me.Depot.Remove(id);
        return fee;
    }
    public int WithdrawFee(string id, int count) => (int)Math.Ceiling(Math.Max(0, count - (this.Lot(id)?.Own ?? 0)) * this.defs[id].BasePrice * Math.Max(1, this.PriceOf(id)) * Retail);

    /// <summary>Share that spoils per day. A big depot has an ice house.</summary>
    public double Spoilage(string id) => (this.defs[id].Sector switch { Sector.Cooking => .06, Sector.Fish => .05, Sector.Animal => .03, Sector.Vegetables or Sector.Fruit or Sector.Flowers or Sector.Forage => .02, _ => 0 }) * (this.Me.DepotLevel >= 3 ? .5 : 1);

    /// <summary>Fills an order from the depot if the buyer doesn't care about quality.</summary>
    public int DeliverFromDepot(int contractId)
    {
        var c = this.Me.Contracts.First(x => x.Id == contractId); int count = c.MinQuality > 0 ? 0 : Math.Min(c.Left, this.Lot(c.Good)?.Count ?? 0); if (count == 0) return 0;
        this.Me.BusinessToday -= this.Take(c.Good, count); return this.Deliver(contractId, count, (double)count * this.defs[c.Good].BasePrice);
    }

    /// <summary>Same, plus profit: the bought stuff was already paid for earlier.</summary>
    [Deal(Flow.Earn)] public (int Paid, int Profit)? DeliverStored(int contractId)
    {
        if (this.Me.Contracts.All(c => c.Id != contractId || !c.Accepted)) return null; double before = this.Me.BusinessToday; int paid = this.DeliverFromDepot(contractId); return paid == 0 ? null : (paid, paid - (int)Math.Round(before - this.Me.BusinessToday));
    }
    /// <summary>Hand-in from the bag that can be refused: while the message was on its way, a neighbor may have closed the order.</summary>
    [Deal(Flow.Earn)] public int? DeliverBag(int contractId, int count, double value) => this.Me.Contracts.FirstOrDefault(c => c.Id == contractId && c.Accepted) is { } c && count > 0 && count <= c.Left ? this.Deliver(contractId, count, value) : null;

    // ───── Workshops ─────

    public PlantState? PlantOf(string id) => this.Me.Plants.FirstOrDefault(p => p.Id == id);
    public int PlantCost(string id) { int next = (this.PlantOf(id)?.Level ?? 0) + 1; return next >= BusinessCatalog.PlantScale.Length ? 0 : BusinessCatalog.Plant(id).Cost * BusinessCatalog.PlantScale[next]; }
    public bool PlantAvailable(string id) => BusinessCatalog.Plant(id).Lines.Any(this.LineWorks);
    public bool LineWorks(PlantLine line) => this.defs.ContainsKey(line.Output) && line.Inputs.All(i => this.defs.ContainsKey(i.Id));

    /// <summary>Builds or expands a workshop. It can't outgrow the market: level is at most open sales markets plus one.</summary>
    [Deal(Flow.Pay)] public int? BuildPlant(string id, int wallet)
    {
        var st = this.PlantOf(id); int next = (st?.Level ?? 0) + 1, cost = this.PlantCost(id); if (next >= BusinessCatalog.PlantScale.Length || next > this.Me.Level + 1 || wallet < cost || !this.PlantAvailable(id)) return null;
        if (st is null) this.Me.Plants.Add(st = new PlantState { Id = id, Line = Array.FindIndex(BusinessCatalog.Plant(id).Lines, this.LineWorks) }); st.Level = next; return cost;
    }

    /// <summary>Workshop levers: line is the line number, the rest are 0 or 1.</summary>
    [Deal] public bool SetPlant(string id, string lever, int value)
    {
        if (this.PlantOf(id) is not { } st) return false; bool on = value != 0;
        switch (lever) { case "line": if (value < 0 || value >= BusinessCatalog.Plant(id).Lines.Length || !this.LineWorks(BusinessCatalog.Plant(id).Lines[value])) return false; st.Line = value; return true; case "pause": st.Paused = on; return true; case "depotonly": st.DepotOnly = on; return true; case "store": st.Store = on; return true; default: return false; }
    }

    public int PlantOutput(PlantDef def, PlantLine line, int level) => Math.Max(1, (int)Math.Round((double)def.Gold * BusinessCatalog.PlantScale[level] / this.defs[line.Output].BasePrice));

    /// <summary>Line profit per day at today's prices if all raw materials are bought on the market.</summary>
    public int LineProfit(PlantDef def, PlantLine line, int level)
    {
        int n = this.PlantOutput(def, line, level); double outValue = (double)n * this.defs[line.Output].BasePrice;
        return (int)(outValue * this.SellFactor(line.Output, outValue * QuietSell) - line.Inputs.Sum(i => this.QuietCost(i.Id, i.Count * n)) - outValue * WageShare);
    }

    /// <param name="purse">How much money the player has left for this night: putting output in the depot means paying for the shift out of pocket.</param>
    private double RunPlant(PlantState st, double purse)
    {
        var def = BusinessCatalog.Plant(st.Id); if (this.Down.ContainsKey(st.Id) || st.Paused || st.Line < 0 || st.Line >= def.Lines.Length || !this.LineWorks(def.Lines[st.Line])) { st.LastMade = 0; return 0; }
        var line = def.Lines[st.Line]; int n = this.PlantOutput(def, line, st.Level); double wages = n * this.defs[line.Output].BasePrice * WageShare, cost = wages;
        if (st.DepotOnly) n = Math.Min(n, line.Inputs.Min(i => (this.Lot(i.Id)?.Count ?? 0) / i.Count));
        if (st.Store) n = Math.Min(n, this.DepotFree + line.Inputs.Sum(i => Math.Min(this.Lot(i.Id)?.Count ?? 0, i.Count * n)));
        st.LastMade = n; if (n <= 0) return -wages * .5; // Idle workers get half.
        double book = this.DepotBook; foreach (var (id, count) in line.Inputs) cost += this.Supply(id, count * n); double paid = book - this.DepotBook;
        double value = (double)n * this.defs[line.Output].BasePrice;
        // Not enough money: the output goes to the market and pays for the shift itself.
        if (st.Store && n <= this.DepotFree && cost - paid <= purse) { this.Put(line.Output, n).Cost += cost; return 0; }
        double income = value * this.SellFactor(line.Output, value * QuietSell); this.Pour(line.Output, value * QuietSell / this.DepthOf(line.Output)); return income - cost;
    }

    /// <summary>Takes raw materials from the depot, buys the missing ones on the market. Returns the costs.</summary>
    private double Supply(string id, int count)
    {
        int stored = Math.Min(count, this.Lot(id)?.Count ?? 0); double cost = stored > 0 ? this.Take(id, stored) : 0; int rest = count - stored; if (rest == 0) return cost;
        cost += this.QuietCost(id, rest); this.State.Goods[id].Stock -= (double)rest * this.defs[id].BasePrice * QuietBuy / this.DepthOf(id); return cost;
    }

    private double QuietCost(string id, int count) { double v = (double)count * this.defs[id].BasePrice; return v * this.BuyFactor(id, v * QuietBuy); }

    // ───── Restaurant ─────

    [Deal(Flow.Pay)] public int? UpgradeDiner(int wallet)
    {
        var d = this.Me.Diner; if (d.Level + 1 >= BusinessCatalog.Diners.Length) return null;
        int cost = BusinessCatalog.Diners[d.Level + 1].Cost; if (wallet < cost) return null; d.Level++; return cost;
    }

    /// <summary>Menu for opening: the most profitable dishes, as many as fit.</summary>
    [Deal] public bool FillMenu() { var d = this.Me.Diner; int slots = BusinessCatalog.Diners[d.Level].Slots; foreach (var dish in this.Dishes.Values.Where(x => !d.Menu.ContainsKey(x.Id)).OrderByDescending(x => this.DishPrice(x) - this.DishCost(x)).Take(slots - d.Menu.Count).ToList()) this.ToggleDish(dish.Id); return true; }

    [Deal] public bool ToggleDish(string id)
    {
        var d = this.Me.Diner; int since = this.ServedSince(id); if (d.Menu.Remove(id)) { d.Rest[id] = this.State.Day + Math.Min(34, this.State.Day - since); return true; }
        if (!this.Dishes.ContainsKey(id) || d.Menu.Count >= BusinessCatalog.Diners[d.Level].Slots) return false;
        d.Menu[id] = since; return true;
    }

    /// <summary>Day from which guests have been eating the dish. A removed one rests: it takes as long to be forgotten as it was served.
    /// Without this you could remove it and put it right back to make it new again.</summary>
    private int ServedSince(string dish) { var d = this.Me.Diner; return d.Menu.TryGetValue(dish, out int since) ? since : this.State.Day - Math.Max(0, d.Rest.GetValueOrDefault(dish, int.MinValue / 2) - this.State.Day); }

    public double DishCost(Dish dish) => dish.Parts.Sum(p => p.Count * (p.Good != null ? this.defs[p.Good].BasePrice * this.PriceOf(p.Good) * BuyFee : p.Price * (p.Any is { } s ? this.SectorPrice(s) : 1)));
    public double DishPrice(Dish dish) => dish.BasePrice * MealMarkup * (this.defs.ContainsKey(dish.Id) ? Math.Pow(this.PriceOf(dish.Id), .4) : 1);
    /// <summary>People tire of it: for two weeks a dish is at full strength, then guests get bored.</summary>
    public double Freshness(string dish) => Math.Clamp(1 - .025 * (this.State.Day - this.ServedSince(dish) - 14), .5, 1);

    private double RunDiner(Random rng, int day)
    {
        var d = this.Me.Diner; if (day % 7 == 0) { var other = BusinessCatalog.Cravings.Where(c => c != d.Craving).ToList(); d.Craving = other[rng.Next(other.Count)]; }
        d.Orders.Clear(); d.Guests = 0; if (d.Level == 0) return 0; if (this.Down.ContainsKey("diner")) { d.Popularity *= .98; return 0; }
        var (seats, slots, _, upkeep) = BusinessCatalog.Diners[d.Level]; var menu = d.Menu.Keys.Where(this.Dishes.ContainsKey).Select(id => this.Dishes[id]).ToList();
        if (menu.Count == 0) { d.Rating = 0; d.Popularity *= .95; return -upkeep * .5; }

        bool hit = menu.Any(m => m.Tags.Contains(d.Craving)); double fresh = menu.Average(m => this.Freshness(m.Id)), variety = menu.SelectMany(m => m.Tags).Distinct().Count();
        d.Rating = Math.Clamp(1.4 + 1.2 * menu.Count / slots + Math.Min(1.0, variety * .25) + (hit ? .8 : 0) + Math.Min(.6, menu.Average(m => m.BasePrice) / 400.0) - (1 - fresh) * 2.4 + Gauss(rng) * .15, 1, 5);
        d.Popularity = Math.Clamp(d.Popularity + ((d.Rating - 1) / 4 * 100 - d.Popularity) * .1, 0, 100);
        double mood = 1; foreach (var e in this.State.Events) if (e.Firm == null && e.Good == null && e.Sector is null or Sector.Cooking) mood *= e.Demand;
        d.Guests = Math.Max(0, (int)Math.Round(seats * (.3 + .7 * d.Popularity / 100) * mood * (1 + Gauss(rng) * .08)));

        var pull = menu.Select(m => (Dish: m, Weight: (m.Tags.Contains(d.Craving) ? 1.8 : 1) * this.Freshness(m.Id))).ToList(); double sum = pull.Sum(p => p.Weight), money = -upkeep;
        for (int i = 0; i < d.Guests; i++)
        {
            double roll = rng.NextDouble() * sum; var dish = pull[^1].Dish; foreach (var p in pull) if ((roll -= p.Weight) <= 0) { dish = p.Dish; break; }
            d.Orders[dish.Id] = d.Orders.GetValueOrDefault(dish.Id) + 1;
        }
        foreach (var (id, n) in d.Orders)
        {
            var dish = this.Dishes[id]; money += this.DishPrice(dish) * n;
            foreach (var part in dish.Parts) money -= part.Good != null ? this.Supply(part.Good, part.Count * n) : part.Price * part.Count * n * (part.Any is { } s ? this.SectorPrice(s) : 1);
        }
        if (rng.NextDouble() < .55)
        {
            var talk = d.Orders.Keys.ToList(); if (talk.Count > 0) d.Reviews.Insert(0, new Review { Who = BusinessCatalog.Critics[rng.Next(BusinessCatalog.Critics.Length)], Dish = talk[rng.Next(talk.Count)], Stars = (int)Math.Clamp(Math.Round(d.Rating + Gauss(rng) * .5), 1, 5), Day = day, Text = rng.Next(3) });
            if (d.Reviews.Count > 8) d.Reviews.RemoveRange(8, d.Reviews.Count - 8);
        }
        return money;
    }

    // ───── Night ─────

    private void MoveBusiness(Random rng, int day, DayReport report)
    {
        var p = this.Me; double sum = 0, book = this.DepotBook, purse = this.Wallet + report.Money;
        double cut = this.Saga.Ending == "partner" ? .94 : 1; // The Treasurer's share.
        foreach (var st in p.Plants) { double had = this.DepotBook, got = this.RunPlant(st, purse); purse += got + had - this.DepotBook; if (got > 0) got *= cut; st.Total += got; Push(st.History, (int)Math.Round(got)); sum += got; }
        double meals = this.RunDiner(rng, day); if (meals > 0) meals *= cut; if (p.Diner.Level > 0) { p.Diner.Total += meals; Push(p.Diner.History, (int)Math.Round(meals)); } sum += meals;
        // Profit isn't the same as money: bought materials from the depot are already paid for, while stored output we are only paying for now.
        double cash = sum - (this.DepotBook - book);
        foreach (string id in p.Depot.Keys.ToList())
        {
            var lot = p.Depot[id]; double lost = lot.Count * this.Spoilage(id); int gone = (int)lost + (rng.NextDouble() < lost - (int)lost ? 1 : 0); if (gone <= 0) continue;
            // Spoilage hits your own and bought goods equally; no money back for what spoiled.
            lot.Own -= Math.Min(lot.Own, (int)Math.Round(gone * lot.Own / (double)lot.Count)); lot.Count -= gone; lot.Own = Math.Min(lot.Own, lot.Count); if (lot.Count <= 0) p.Depot.Remove(id);
        }
        report.Business = (int)Math.Round(sum); report.Money += (int)Math.Round(cash); report.Returned = Math.Max(0, (int)Math.Round(cash - sum)); Push(p.BusinessHistory, (int)Math.Round(p.BusinessToday + sum)); p.BusinessToday = 0;
    }
}
