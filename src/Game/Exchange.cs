using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using ValleyExchange.Core;
using SObject = StardewValley.Object;

namespace ValleyExchange;

/// <summary>Connects the market to the game: prices items, carries out sales, runs the nightly shipping bin calculation.</summary>
internal sealed class Exchange
{
    public Market Market { get; }
    /// <summary>The story of the same save: screens need letters, whims and settings.</summary>
    public Saga.SagaHost? Host { get; set; }
    private readonly IMonitor log;
    /// <summary>Deals go only through the ledger: when playing together the farm host carries them out.</summary>
    public Net.Ledger Ledger { get; }
    public Net.Link Link { get; }

    /// <summary>Nightly calculation prices. The game asks for the price twice, on payout and on the shipping screen, and the answer must match.</summary>
    private Dictionary<(long Firm, string Good), double>? night;
    /// <summary>While above zero, items show the base price without the market.</summary>
    private int plain;

    public Exchange(Market market, Net.Link link, IMonitor log) { this.Market = market; this.Link = link; this.log = log; this.Ledger = new Net.Ledger(market, link); link.Hear<Night>("market-night", (from, night) => { if (Net.Link.FromHost(from)) this.Hush(night); }); }

    /// <summary>Base price of one unit: quality and skills counted, market not.</summary>
    /// <param name="owner">Whose goods: skills are taken from them. -1 means this player.</param>
    public int PlainPrice(ISalable item, long owner = -1L)
    {
        this.plain++;
        try { return item.sellToStorePrice(owner); } finally { this.plain--; }
    }

    /// <summary>Market price of one unit if the whole stack is sold at once.</summary>
    public int Apply(SObject item, int price, long owner = -1L)
    {
        if (this.plain > 0 || price <= 0 || GoodCatalog.KeyOf(item, this.Market) is not { } key) return price;
        double factor = this.night != null
            ? this.night.TryGetValue((this.HouseOf(owner), key), out double f) ? f : this.Market.PriceOf(key) * this.Market.BrandFactor
            : this.Market.SellFactor(key, (double)price * Math.Max(1, item.Stack));
        return Math.Max(1, (int)Math.Round(price * factor));
    }

    public void OnShopSale(ISalable item, int unitPrice, int count)
    {
        if (GoodCatalog.KeyOf(item, this.Market) is not { } key) return;
        double value = (double)this.PlainPrice(item) * count, paid = (double)unitPrice * count; if (!Net.Link.Leads) this.Market.RecordSale(key, value, paid, item.Quality); // The guest sees the new price right away, and the host will confirm.
        this.Ledger.Tell(nameof(Core.Market.RecordSale), key, value, paid, (double)item.Quality);
    }

    public void OnBuyback(ISalable item, int unitPrice, int count)
    {
        if (GoodCatalog.KeyOf(item, this.Market) is not { } key) return;
        double value = (double)this.PlainPrice(item) * count, paid = (double)unitPrice * count; if (!Net.Link.Leads) this.Market.RecordBuyback(key, value, paid);
        this.Ledger.Tell(nameof(Core.Market.RecordBuyback), key, value, paid);
    }

    /// <summary>The goods owner's company: 0 is the main one.</summary>
    private long HouseOf(long owner) => this.Market.As(owner == -1L ? Game1.player.UniqueMultiplayerID : owner, () => this.Market.Firm);
    /// <summary>The company's people: with shared money, the whole farm.</summary>
    private IEnumerable<Farmer> PeopleOf(long firm) => !this.Market.Rivals ? Game1.getAllFarmers() : new[] { firm == 0 ? Game1.MasterPlayer : Game1.GetPlayer(firm) }.OfType<Farmer>();

    /// <summary>In the evening fixes the price of each good in all players' bins as one batch. Every machine calculates on its own, the host records the sale.</summary>
    public void CloseDay()
    {
        var market = this.Market; bool own = Game1.player.team.useSeparateWallets.Value; var lots = new Dictionary<(long Firm, string Good), (double Value, double Quality, int Count)>(); var seen = new HashSet<Item>();
        void Add(Item? item, Farmer owner)
        {
            if (item is null || !seen.Add(item) || GoodCatalog.KeyOf(item, market) is not { } good) return; var key = (this.HouseOf(owner.UniqueMultiplayerID), good);
            var (v, q, n) = lots.GetValueOrDefault(key); lots[key] = (v + (double)this.PlainPrice(item, own ? owner.UniqueMultiplayerID : -1L) * item.Stack, q + item.Quality * item.Stack, n + item.Stack);
        }

        var owners = own ? Game1.getAllFarmers().ToList() : new List<Farmer> { Game1.player };
        foreach (var who in owners) foreach (var item in Game1.getFarm().getShippingBin(who)) Add(item, who);
        Utility.ForEachLocation(place =>
        {
            foreach (var o in place.objects.Values)
                if (o is Chest { SpecialChestType: Chest.SpecialChestTypes.MiniShippingBin } chest)
                    foreach (var who in owners) foreach (var item in own ? chest.GetItemsForPlayer(who.UniqueMultiplayerID) : chest.Items) Add(item, who);
            return true;
        });

        var units = lots.GroupBy(l => l.Key.Good).ToDictionary(g => g.Key, g => g.Sum(l => market.As(l.Key.Firm, () => l.Value.Value / market.DepthOf(g.Key))));
        // A guest doesn't see every building, so the host has the last word: its prices arrive before the game starts counting the bins.
        if (!Net.Link.Leads && this.told == market.State.Day) return;
        this.night = lots.Keys.ToDictionary(k => k, k => market.As(k.Firm, () => market.NightFactor(k.Good, units[k.Good])));
        if (!Net.Link.Leads) return;
        this.Link.Send("market-night", new Night(market.State.Day, this.night.Select(n => new NightPrice(n.Key.Firm, n.Key.Good, n.Value)).ToList()));
        foreach (var (key, lot) in lots) market.As<object?>(key.Firm, () => { market.RecordSale(key.Good, lot.Value, lot.Value * this.night[key], lot.Quality / lot.Count); return null; });
        if (lots.Count > 0) this.log.Log("Shipping: " + string.Join(", ", lots.Select(l => $"{l.Key.Good} ×{l.Value.Count} at {this.night[l.Key]:0.00}")), LogLevel.Trace);
    }

    private sealed record Night(int Day, List<NightPrice> Prices); private sealed record NightPrice(long Firm, string Good, double Factor);
    /// <summary>The day the host has already sent night prices for.</summary>
    private int told = -1;
    private void Hush(Night night) { if (Net.Link.Leads || night.Day != this.Market.State.Day) return; this.told = night.Day; this.night = night.Prices.ToDictionary(p => (p.Firm, p.Good), p => p.Factor); }

    public void Wake() => this.night = null;

    /// <summary>Refreshes what the core can't see itself: money, recipes and who's playing today. Host only.</summary>
    public void Census()
    {
        var market = this.Market; foreach (long id in market.Houses) market.As<object?>(id, () => { market.Wallet = Purse.Of(id == 0 ? Net.Link.Me : id); market.SetDishes(Kitchen.Dishes(market)); return null; });
    }
    /// <summary>Who's missing right now: left the game or plays without the mod.</summary>
    public void CountPeople() { this.Market.Away.Clear(); foreach (long id in this.Market.State.Kin.Keys) if (id != Net.Link.Me && !this.Link.Trades(id)) this.Market.Away.Add(id); }

    /// <summary>A new day for the host: reports for every company and family news for the guests.</summary>
    public (Dictionary<long, DayReport> Firms, Dictionary<long, List<FamilyNote>> Kin)? OpenDay(int today)
    {
        this.Wake(); (Dictionary<long, DayReport> Firms, Dictionary<long, List<FamilyNote>> Kin)? sum = null; this.Census();
        // Skipped days (debug commands, another mod) get caught up, but no more than a month at once.
        if (today - this.Market.State.Day > 28) this.Market.State.Day = today - 28;
        while (this.Market.State.Day < today)
        {
            var next = this.Market.AdvanceDay(this.PlayerGoods); foreach (var (id, report) in next.Firms) this.Market.As<object?>(id, () => { this.Market.Wallet = Math.Max(0, this.Market.Wallet + report.Money); return null; });
            if (sum is not { } all) { sum = next; continue; }
            foreach (var (id, report) in next.Firms) if (all.Firms.TryGetValue(id, out var first)) Append(first, report); foreach (var (id, notes) in next.Kin) if (all.Kin.TryGetValue(id, out var first)) first.AddRange(notes); else all.Kin[id] = notes;
        }
        return sum;
    }

    private static void Append(DayReport report, DayReport next)
    {
        report.NewEvents.AddRange(next.NewEvents); report.Dividends.AddRange(next.Dividends); report.Failed.AddRange(next.Failed); report.NewOffers.AddRange(next.NewOffers); report.DueSoon = next.DueSoon; report.Money += next.Money;
        report.Ventures.AddRange(next.Ventures); report.Auction = next.Auction; report.Business += next.Business; report.Returned += next.Returned; report.Upkeep += next.Upkeep; report.Saga.AddRange(next.Saga); report.Letters.AddRange(next.Letters); report.Family.AddRange(next.Family); report.Raid = next.Raid ?? report.Raid;
    }

    /// <summary>What's worth ordering: everything the player has already shipped, plus manageable crops of the season.</summary>
    private HashSet<string> PlayerGoods(long firm)
    {
        var goods = this.PeopleOf(firm).SelectMany(p => p.basicShipped.Keys).Where(this.Market.Goods.ContainsKey).Where(id => this.Market.Goods[id].Sector is not Sector.Cooking and not Sector.Monster).ToHashSet();
        int season = Market.SeasonOf(this.Market.State.Day), left = 28 - Game1.dayOfMonth;
        foreach (string id in GoodCatalog.SeedToCrop.Values)
            if (this.Market.Goods[id] is { Sector: Sector.Vegetables or Sector.Fruit } d && (d.Seasons & (1 << season)) != 0 && d.Lag + 3 <= left && d.BasePrice <= 120) goods.Add(id);
        // Last season's crops can't be grown without a greenhouse: such orders would be a trap.
        bool greenhouse = Game1.getFarm()?.greenhouseUnlocked.Value == true;
        if (!greenhouse) goods.RemoveWhere(id => this.Market.Goods[id].Seasons is not 0 and not 15 && (this.Market.Goods[id].Seasons & (1 << season)) == 0);
        return goods;
    }

    /// <summary>How much of a suitable good is in the bag.</summary>
    public int CountInBag(string good, int minQuality = 0) =>
        Game1.player.Items.Where(i => i is SObject && i.Quality >= minQuality && GoodCatalog.KeyOf(i, this.Market) == good).Sum(i => i.Stack);

    /// <summary>A deal with the market: the only way the screen changes anything. then gets the method's answer; for a guest, when the host replies.</summary>
    public void Do<T>(string name, Action<T?> then, params object?[] args) => this.Ledger.Do(name, then, args);

    /// <summary>Puts goods from the bag into the depot. They leave the bag at once, and what isn't accepted comes back. then: how many went in.</summary>
    public void Deposit(string id, int count, Action<int> then)
    {
        if (this.Ledger.Busy) { then(0); return; } // The ledger is busy: don't touch the items in the bag, or they'll be lost.
        var held = Purse.Pull(this.Market, id, count); int n = held.Sum(i => i.Stack); if (n == 0) { then(0); return; }
        this.Do<int>(nameof(Core.Market.Deposit), put => { Purse.Back(held, n - put); then(put); }, id, n);
    }

    /// <summary>Hands over everything in the bag that fits the order, worst quality first. then: item count and payment, zeros if refused.</summary>
    public void DeliverFromBag(Contract contract, Action<int, int> then) => this.HandOver(contract.Good, contract.Left, contract.MinQuality, nameof(Core.Market.DeliverBag), contract.Id, then);
    /// <summary>Same for the joint contract and the tender.</summary>
    public void GiveFromBag(JointDeal deal, Action<int, int> then) => this.HandOver(deal.Good, this.Market.DealRoom, 0, nameof(Core.Market.GiveToDeal), deal.Id, then);

    private void HandOver(string good, int limit, int quality, string how, int id, Action<int, int> then)
    {
        if (this.Ledger.Busy) { then(0, 0); return; }
        var held = Purse.Pull(this.Market, good, limit, i => i.Quality >= quality); int count = held.Sum(i => i.Stack); if (count == 0) { then(0, 0); return; }
        this.Do<int?>(how, paid =>
        {
            if (paid is not { } gold) { Purse.Back(held, count); then(0, 0); return; }
            foreach (var item in held) if (((SObject)item).countsForShippedCollection()) Game1.player.shippedBasic(item.ItemId, item.Stack); then(count, gold);
        }, id, count, held.Sum(i => (double)this.PlainPrice(i) * i.Stack));
    }
}
