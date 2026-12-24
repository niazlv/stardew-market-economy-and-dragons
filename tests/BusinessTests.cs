// Investment checks: depot, workshops, restaurant, club. The main thing is that money can't be printed.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ValleyExchange.Core;

static class BusinessTests
{
    private static readonly MarketSettings Calm = new() { Events = false, Volatility = 0 };
    private static readonly string[] None = Array.Empty<string>();

    /// <summary>Recipes from Data/CookingRecipes; flour, sugar, vinegar and rice at Pierre's shop prices.</summary>
    public static List<Dish> Dishes(IReadOnlyCollection<string> goods)
    {
        (string?, Sector?, int, int) G(string id, int n = 1) => goods.Contains(id) ? (id, null, 0, n) : (null, null, 100, n);
        (string?, Sector?, int, int) S(int price, int n = 1) => (null, null, price, n);
        (string?, Sector?, int, int) Any(Sector s, int price, int n = 1) => (null, s, price, n);
        Dish D(string id, int price, string tags, params (string?, Sector?, int, int)[] parts) => new(id, price, tags.Split(' '), parts);
        return new()
        {
            D("194", 35, "homely", Any(Sector.Animal, 50)), D("196", 110, "veggie", G("20"), G("18"), S(200)), D("206", 300, "homely", S(100), G("256"), G("424")), D("236", 300, "soup veggie", G("276"), Any(Sector.Animal, 125)),
            D("224", 120, "homely", S(100), G("256")), D("221", 480, "sweet", G("254"), S(100), S(100), Any(Sector.Animal, 50)), D("220", 200, "sweet", S(100), S(100), Any(Sector.Animal, 50)), D("227", 75, "fish", Any(Sector.Fish, 60)), D("199", 100, "soup veggie", G("256"), G("258")),
        };
    }

    /// <summary>Independent parts: run.sh runs them at the same time.</summary>
    public static bool Run(string part, List<GoodDef> goods, Action<string, bool, string> check)
    {
        switch (part) { case "trade": Trade(goods, check); break; case "bots": Bots(goods, check); break; case "plants": Plants(goods, check); break; case "diner": Diner(goods, check); break; case "club": Club(goods, check); break; default: return false; }
        return true;
    }

    /// <summary>The warmed-up market is computed once per seed, then its copy is taken.</summary>
    private static readonly Dictionary<(int, int, bool), string> Warm = new();
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    private static Market Fresh(List<GoodDef> goods, int seed, MarketSettings cfg)
    {
        var key = (goods.Count, seed, cfg.Events); if (!Warm.TryGetValue(key, out var text)) Warm[key] = text = JsonSerializer.Serialize(Market.Create(goods, seed, 0, cfg).State, Json);
        return new Market(goods, JsonSerializer.Deserialize<MarketState>(text, Json)!, cfg);
    }

    private static Market Rich(List<GoodDef> goods, int seed, MarketSettings cfg, int level = 0, int depot = 4) { var m = Fresh(goods, seed, cfg); m.State.Player.Level = level; m.State.Player.DepotLevel = depot; m.SetDishes(Dishes(m.Goods.Keys.ToHashSet())); return m; }

    private static void Trade(List<GoodDef> goods, Action<string, bool, string> check)
    {
        int worse = 0, n = 0; var one = Rich(goods, 5, Calm); foreach (var d in goods) foreach (int count in new[] { 1, 30, 400 })
        {   // Selling back returns the market to where it was, so one market is enough for all goods.
            int cost = one.Buy(d.Id, count, int.MaxValue) ?? 0; var got = one.Sell(d.Id, count)!.Value; n++; if (cost == 0 || got.Paid >= cost || got.Profit != got.Paid - cost) worse++;
        }
        check("bought and sold right away is always a loss", worse == 0, $"{n} deals");

        {   // In lots or all at once, the price is the same; buying raises the market, selling returns it.
            var a = Rich(goods, 5, Calm); var b = Rich(goods, 5, Calm); string id = goods.First(g => g.Sector == Sector.Artisan).Id; double p0 = a.PriceOf(id);
            int whole = a.Buy(id, 300, int.MaxValue)!.Value, parts = 0; for (int i = 0; i < 30; i++) parts += b.Buy(id, 10, int.MaxValue)!.Value; check("buying up at once or in parts costs the same", Math.Abs(whole - parts) <= 31, $"{whole} and {parts}"); check("buying up a good raises its price", a.PriceOf(id) > p0 * 1.05, $"{p0:0.00} → {a.PriceOf(id):0.00}");
            a.Sell(id, 300); check("selling it back restores the price", Math.Abs(a.PriceOf(id) - p0) < 1e-6, "");
        }
        {   // Depot → bag → shipping bin with all the player's bonuses.
            var m = Rich(goods, 8, new MarketSettings()); m.State.Player.Brand = 100; int holes = 0; double best = 0;
            foreach (var d in goods.Where(g => !g.Flavored))
            {
                int cost = m.Buy(d.Id, 5, int.MaxValue)!.Value;
                int fee = m.Withdraw(d.Id, 5, int.MaxValue)!.Value; double bonus = d.Sector switch { Sector.Artisan => 1.4, Sector.Minerals => 1.3, Sector.Animal => 1.2, Sector.Fish or Sector.Materials => 1.5, _ => 1.1 }, back = 5 * d.BasePrice * bonus * m.SellFactor(d.Id, 5 * d.BasePrice * bonus);
                best = Math.Max(best, back / (cost + fee)); if (back >= cost + fee) holes++;
            }
            check("bought goods can't be run through the shipping bin at a profit", holes == 0, $"best return {best:P0}");
        }
        {
            var m = Rich(goods, 6, Calm, depot: 1); string id = goods.First(g => g.Sector == Sector.Materials && !g.Flavored).Id; check("doesn't fit into a full depot", m.Buy(id, 151, int.MaxValue) is null && m.Buy(id, 150, int.MaxValue) != null && m.Buy(id, 1, int.MaxValue) is null, "");
            m = Rich(goods, 6, Calm, depot: 1); m.Deposit(id, 40); m.Buy(id, 60, int.MaxValue); check("own goods from the depot are free, bought ones cost extra", m.WithdrawFee(id, 40) == 0 && m.WithdrawFee(id, 41) > 0 && m.Withdraw(id, 40, 0) == 0 && m.Withdraw(id, 1, 0) is null, "");
            for (int i = 0; i < 60; i++) m.AdvanceDay(None); check("metal does not spoil", m.Lot(id)!.Count == 60, "");
            string milk = goods.First(g => g.Sector == Sector.Animal).Id; m = Rich(goods, 6, Calm, depot: 2); m.Buy(milk, 200, int.MaxValue); for (int i = 0; i < 28; i++) m.AdvanceDay(None); int left = m.Lot(milk)?.Count ?? 0; check("milk spoils by more than half in a month", left is > 50 and < 110, $"remaining out of 200 {left}");
        }
    }

    /// <summary>A speculator with perfect discipline: checks all goods every day. This is the upper bound, a human can't click that much.</summary>
    private static void Bots(List<GoodDef> goods, Action<string, bool, string> check)
    {
        Console.WriteLine("\nSpeculator over a year (upper bound, all goods every day):"); double low = 9, high = 0;
        foreach (var (level, depot, start, few) in new[] { (0, 1, 10_000, 5), (0, 1, 10_000, 999), (1, 2, 50_000, 999), (2, 3, 250_000, 999), (4, 4, 2_000_000, 999) })
        {
            double sum = 0; const int seeds = 4; for (int s = 0; s < seeds; s++) sum += Speculate(goods, 300 + s, level, depot, start, few) / seeds;
            double perDay = sum / 112; Console.WriteLine($"  market {level + 1}, depot {depot}, {start / 1000}k g.{(few < 99 ? ", 5 deals a day" : "")}: profit {sum / 1000:0}k ({sum / start:0.0}× capital, {perDay:0} g./day)"); low = Math.Min(low, sum / start); high = Math.Max(high, sum / start);
        }
        check("speculation yields 25–200% on capital a year", low > .25 && high < 2, $"{low:P0}…{high:P0}");
    }

    private static double Speculate(List<GoodDef> goods, int seed, int level, int depot, int start, int few)
    {
        var m = Rich(goods, seed, new MarketSettings(), level, depot); int wallet = start;
        for (int day = 0; day < 112; day++)
        {
            foreach (string id in m.State.Player.Depot.Keys.ToList())
            {
                double f = m.Forecast(id); var lot = m.Lot(id)!; double unit = lot.Cost / Math.Max(1, lot.Count - lot.Own) / m.Goods[id].BasePrice; if (day < 111 && f > 1.02 && m.PriceOf(id) < 1.4 && m.Spoilage(id) < .04) continue;
                int part = day == 111 ? lot.Count : Math.Max(1, Math.Min(lot.Count, (int)(m.DepthOf(id) * .6 / m.Goods[id].BasePrice))); wallet += m.Sell(id, part)!.Value.Paid;
            }
            int deals = 0; if (day < 100) foreach (var d in goods.Where(d => m.Spoilage(d.Id) < .025 && m.PriceOf(d.Id) < .85).Select(d => (d, f: m.Forecast(d.Id, 14))).Where(x => x.f > 1.15).OrderByDescending(x => x.f * x.d.BasePrice).Take(few))
            {
                int n = Math.Min(m.DepotFree, (int)(m.DepthOf(d.d.Id) * .6 / d.d.BasePrice)); while (n > 0 && m.BuyCost(d.d.Id, n) > wallet / 3) n /= 2; if (n > 0 && m.Buy(d.d.Id, n, wallet) is { } cost) { wallet -= cost; deals++; }
            }
            m.AdvanceDay(None);
        }
        return wallet - start;
    }

    private static void Plants(List<GoodDef> goods, Action<string, bool, string> check)
    {
        Console.WriteLine("\nWorkshops: average daily profit over a year and payback:"); bool sane = true; var pays = new List<double>();
        foreach (var def in BusinessCatalog.Plants)
        {
            var row = new List<string>(); int total = 0;
            for (int level = 1; level <= 5; level++)
            {
                total += def.Cost * BusinessCatalog.PlantScale[level]; double sum = 0; const int seeds = 3; int lines = 0;
                for (int s = 0; s < seeds; s++)
                {
                    var m = Rich(goods, 500 + s, new MarketSettings(), level - 1, 0); if (!m.PlantAvailable(def.Id)) { lines = -1; break; } for (int i = 0; i < level; i++) m.BuildPlant(def.Id, int.MaxValue); var st = m.PlantOf(def.Id)!;
                    // Once a week the host sets the most profitable line.
                    for (int day = 0; day < 112; day++) { if (day % 7 == 0) st.Line = Enumerable.Range(0, def.Lines.Length).Where(i => m.LineWorks(def.Lines[i])).OrderByDescending(i => m.LineProfit(def, def.Lines[i], level)).First(); m.AdvanceDay(None); }
                    sum += st.Total / 112 / seeds;
                }
                if (lines < 0) { row.Add("no goods"); break; }
                double back = total / sum; pays.Add(back); row.Add($"{sum:0} ({back:0} days)"); if (sum <= 0 || back is < 25 or > 200) sane = false;
            }
            Console.WriteLine($"  {def.Id,-9} {string.Join("  ", row)}");
        }
        check("every workshop pays off in 25–200 days", sane, $"{pays.Min():0}…{pays.Max():0}");
        {   // Input from the depot, output to the depot, idling.
            var def = BusinessCatalog.Plant("smelter"); if (!def.Lines.All(l => l.Inputs.All(i => goods.Any(g => g.Id == i.Id)))) return; var m = Rich(goods, 4, Calm, 0, 2); m.Wallet = 100_000; m.BuildPlant("smelter", int.MaxValue); var st = m.PlantOf("smelter")!; st.DepotOnly = st.Store = true;
            m.AdvanceDay(None); check("without raw materials the workshop stands idle", st.LastMade == 0 && st.Total < 0, $"{st.Total:0}"); m.Deposit("378", 100); m.Deposit("382", 20); m.AdvanceDay(None); m.AdvanceDay(None);
            check("the workshop runs on its own raw materials and stores the output", m.Lot("334")?.Count == 20 && m.Lot("378") is null, $"bars {m.Lot("334")?.Count}"); check("the second level waits for a new market", m.BuildPlant("smelter", int.MaxValue) is null, "");
            // Money and profit differ by exactly what's sitting in the depot.
            m = Rich(goods, 4, Calm, 0, 2); m.BuildPlant("smelter", int.MaxValue); st = m.PlantOf("smelter")!; st.DepotOnly = true; int paid = m.Buy("378", 100, int.MaxValue)!.Value + m.Buy("382", 20, int.MaxValue)!.Value; int used = st.Level * m.PlantOutput(def, def.Lines[0], 1); var day = m.AdvanceDay(None);
            check("raw materials from the depot are not paid for twice", used == 15 && Math.Abs(day.Money - day.Business - paid * .75) <= 2 && Math.Abs(day.Returned - paid * .75) <= 2, $"bought for {paid}, used {used} batches out of 20, profit {day.Business}, to the wallet {day.Money}");
            m = Rich(goods, 4, Calm, 0, 2); m.Wallet = 100_000; m.BuildPlant("smelter", int.MaxValue); m.PlantOf("smelter")!.Store = true; day = m.AdvanceDay(None); check("goods put into the depot don't come free", day.Business == 0 && Math.Abs(day.Money + m.Lot("334")!.Cost) <= 1, $"to the wallet {day.Money}, in the depot {m.Lot("334")!.Count} bars at cost {m.Lot("334")!.Cost:0}");
            m = Rich(goods, 4, Calm, 0, 2); m.BuildPlant("smelter", int.MaxValue); m.PlantOf("smelter")!.Store = true; m.Wallet = 50; day = m.AdvanceDay(None); check("without money nothing appears in the depot for free", m.Lot("334") is null && day.Money >= -50, $"to the wallet {day.Money}, bars in the depot {m.Lot("334")?.Count ?? 0}");
            // A disabled mod's good doesn't vanish and comes back with the mod.
            m = Rich(goods, 4, Calm, 0, 2); m.Buy("378", 30, int.MaxValue); m.Buy("382", 10, int.MaxValue); double was = m.Lot("378")!.Cost; string saved = System.Text.Json.JsonSerializer.Serialize(m.State, Json); MarketState Load(string text) => System.Text.Json.JsonSerializer.Deserialize<MarketState>(text, Json)!;
            var less = new Market(goods.Where(g => g.Id != "378").ToList(), Load(saved), Calm); bool hidden = less.Lot("378") is null && less.Lot("382")!.Count == 10; less.AdvanceDay(None); var back = new Market(goods, Load(System.Text.Json.JsonSerializer.Serialize(less.State, Json)), Calm);
            check("a good from a disabled mod comes back with the mod", hidden && back.Lot("378") is { Count: 30 } lot && Math.Abs(lot.Cost - was) < .01 && back.State.Player.Stranded.Count == 0, $"{back.Lot("378")?.Count ?? 0} pcs.");
        }
    }

    private static void Diner(List<GoodDef> goods, Action<string, bool, string> check)
    {
        Console.WriteLine("\nRestaurant: daily profit and payback:"); bool sane = true; int total = 0; double lazyWorst = 0;
        for (int level = 1; level <= 4; level++)
        {
            total += BusinessCatalog.Diners[level].Cost; double good = 0, lazy = 0, rating = 0; const int seeds = 5;
            for (int s = 0; s < seeds; s++)
            {
                foreach (bool care in new[] { true, false })
                {
                    var m = Rich(goods, 700 + s, new MarketSettings(), level - 1, 0); m.State.Player.Diner.Level = level; var d = m.State.Player.Diner; int slots = BusinessCatalog.Diners[level].Slots;
                    foreach (var dish in m.Dishes.Values.Take(care ? slots : 1)) m.ToggleDish(dish.Id);
                    for (int day = 0; day < 112; day++)
                    {
                        if (care && day % 7 == 0)
                        {   // Once a week: a dish for the week's taste and fresh ones instead of the tired ones.
                            d.Menu.Clear(); foreach (var dish in m.Dishes.Values.OrderByDescending(x => (m.DishPrice(x) - m.DishCost(x)) * (x.Tags.Contains(d.Craving) ? 2 : 1)).Take(slots)) m.ToggleDish(dish.Id);
                        }
                        m.AdvanceDay(None);
                    }
                    if (care) { good += d.Total / 112 / seeds; rating += d.Rating / seeds; } else lazy += d.Total / 112 / seeds;
                }
            }
            double back = total / good; Console.WriteLine($"  level {level}: {good:0} g./day, pays off in {back:0} days, rating {rating:0.0}; with one dish all year {lazy:0} g./day"); if (good <= 0 || back is < 20 or > 200) sane = false; if (lazy > good * .6) lazyWorst++;
        }
        {   // Removing and putting right back isn't new; a rested dish is fresh again.
            var m = Rich(goods, 3, Calm, 0, 0); m.State.Player.Diner.Level = 1; string id = m.Dishes.Keys.First(); m.ToggleDish(id); for (int i = 0; i < 24; i++) m.AdvanceDay(None); double tired = m.Freshness(id); m.ToggleDish(id); m.ToggleDish(id); double again = m.Freshness(id);
            m.ToggleDish(id); for (int i = 0; i < 24; i++) m.AdvanceDay(None); m.ToggleDish(id); check("a stale dish has to be taken off to rest", tired < .8 && again == tired && m.Freshness(id) == 1, $"{tired:0.00}, right back {again:0.00}, after a rest {m.Freshness(id):0.00}");
        }
        check("the restaurant pays off in 20–200 days", sane, ""); check("without menu care the restaurant earns half as much", lazyWorst == 0, "");
    }

    private static void Club(List<GoodDef> goods, Action<string, bool, string> check)
    {
        {   // Startups.
            double staked = 0, back = 0; int[] ends = new int[4];
            for (int s = 0; s < 40; s++) { var m = Rich(goods, 900 + s, Calm, 0, 0); for (int day = 0; day < 112; day++) { foreach (string id in m.State.Player.VentureOffers.ToList()) if (m.Invest(id, int.MaxValue) is { } cost) staked += cost; foreach (var v in m.AdvanceDay(None).Ventures) { back += v.Payout; ends[v.Outcome]++; } } }
            check("startups are profitable on average but risky", back / staked is > 1.05 and < 1.5 && ends[1] > ends.Sum() / 5, $"return {back / staked:P0}, flop {ends[1]}, so-so {ends[2]}, success {ends[3]}");
        }
        {   // Auction: we bid up to the valuation, sometimes we jump.
            int won = 0, lots = 0; double paid = 0, value = 0; int stuck = 0; var rng = new Random(1);
            for (int s = 0; s < 60; s++)
            {
                var m = Rich(goods, 1000 + s, Calm, 0, 0); while (m.State.Player.Auction is null) m.AdvanceDay(None); check2(m);
                foreach (var lot in m.State.Player.Auction!.Lots)
                {
                    lots++; int turns = 0; int got = 0; while (!lot.Done && turns++ < 60) { bool jump = rng.NextDouble() < .3; if (m.NextBid(lot, jump) > lot.Value) { m.Pass(lot); break; } got = m.Bid(lot, jump, int.MaxValue) ?? -1; if (got < 0) { stuck++; break; } }
                    if (lot.Done && lot.Leader == "player") { won++; paid += got; value += lot.Value; if (got != lot.Price) stuck++; } else if (turns >= 60) stuck++;
                }
            }
            void check2(Market m) { if (!Market.IsAuctionDay(m.State.Day) || m.State.Player.Auction!.Lots.Count != 3) stuck++; }
            check("auction: bidding always ends, you can win, nothing goes for free", stuck == 0 && won > lots / 5 && won < lots * .8 && paid / value is > .5 and < 1, $"won {won} of {lots}, we pay {paid / value:P0} of the estimate");
        }
        {   // Tips: 4 of 5 are right, and the event comes exactly on the named day.
            int hit = 0, n = 0; for (int s = 0; s < 80; s++) { var m = Rich(goods, 1100 + s, Calm, 0, 0); if (m.BuyTip(int.MaxValue) is null) continue; n++; var tip = m.State.Player.Tips[0]; var key = (tip.Event.Kind, tip.Event.Sector, tip.Event.Good); bool came = false; while (m.State.Day < tip.Day) came = m.AdvanceDay(None).NewEvents.Any(e => (e.Kind, e.Sector, e.Good) == key); if (came) hit++; if (came != tip.True) hit -= 1000; }
            check("the tip is right four times out of five", n > 70 && hit > n * .68 && hit < n * .92, $"{hit} of {n}"); var x = Rich(goods, 5, Calm, 0, 0); check("a second tip is not sold on the same day", x.BuyTip(999_999) != null && x.BuyTip(999_999) is null && x.DealWait("tip") == 1, "");
        }
        {   // Sabotage and smear PR.
            var m = Rich(goods, 12, Calm); double p = m.SectorPrice(Sector.Artisan); m.Smear(Sector.Artisan, 999_999); check("black PR drops the industry's prices", m.SectorPrice(Sector.Artisan) < p * .92, $"{p:0.00} → {m.SectorPrice(Sector.Artisan):0.00}"); check("can't repeat right away", m.Smear(Sector.Fish, 999_999) is null, "");
            var calm = Rich(goods, 12, Calm); var hurt = Rich(goods, 12, Calm); hurt.Sabotage("winery", 999_999); for (int i = 0; i < 8; i++) { calm.AdvanceDay(None); hurt.AdvanceDay(None); }
            check("sabotage sinks a company and raises its good", hurt.State.Firms["winery"].SharePrice < calm.State.Firms["winery"].SharePrice * .97 && hurt.SectorPrice(Sector.Artisan) > calm.SectorPrice(Sector.Artisan) * 1.01, $"share {calm.State.Firms["winery"].SharePrice:0} → {hurt.State.Firms["winery"].SharePrice:0}, prices {calm.SectorPrice(Sector.Artisan):0.00} → {hurt.SectorPrice(Sector.Artisan):0.00}");
            int caught = Enumerable.Range(0, 200).Count(s => Rich(goods.Take(40).ToList(), s, Calm).Sabotage("joja", 999_999)!.Value.Caught); check("caught in about a third of cases", caught is > 45 and < 95, $"{caught} of 200");
        }
        {   // Sabotaging your own company mustn't be free money: bought cheap, sold afterwards.
            double gain = 0, spent = 0; for (int s = 0; s < 12; s++) { var m = Rich(goods, 40 + s, new MarketSettings(), 0, 0); int w = 1_000_000, w0 = w; w -= m.Sabotage("joja", w)!.Value.Cost; int k = 0; while (k < 150 && m.TradeShares("joja", 10, w) is { } c) { w += c; k += 10; } for (int i = 0; i < 28; i++) w += m.AdvanceDay(None).Money; w += m.TradeShares("joja", -k, w)!.Value; gain += w - w0; spent += w0 - 1; }
            check("sabotage to buy up shares is not a money printer", gain / 12 < 25_000, $"on average {gain / 12:0} g. a month per million");
        }
        {   // Everything at once: saving mid-auction, depot and workshops.
            var json = new JsonSerializerOptions { IncludeFields = true }; string Go(bool reload)
            {
                var m = Rich(goods, 77, new MarketSettings(), 2, 3); m.BuildPlant("dairy", 999_999); m.State.Player.Diner.Level = 2; foreach (var d in m.Dishes.Values.Take(4)) m.ToggleDish(d.Id); m.Buy(goods[3].Id, 50, 9_999_999); m.BuyTip(99_999);
                for (int i = 0; i < 60; i++) { foreach (string v in m.State.Player.VentureOffers.ToList()) m.Invest(v, 999_999); if (m.State.Player.Auction is { } a && !a.Lots[0].Done) m.Bid(a.Lots[0], false, 9_999_999); if (reload && i % 7 == 4) { m = new Market(goods, JsonSerializer.Deserialize<MarketState>(JsonSerializer.Serialize(m.State, json), json)!, new MarketSettings()); m.SetDishes(Dishes(m.Goods.Keys.ToHashSet())); } m.AdvanceDay(None); }
                return JsonSerializer.Serialize(m.State, json);
            }
            check("investments survive saving", Go(false) == Go(true), "");
        }
    }
}
