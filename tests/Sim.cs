// Market core checks and farmer bots. Run: tests/run.sh
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ValleyExchange.Core;

int failed = 0;
void Check(string name, bool ok, string info = "") { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}{(info == "" ? "" : "  — " + info)}"); if (!ok) failed++; }

var json = new JsonSerializerOptions { IncludeFields = true };
var goods = LoadGoods(args.FirstOrDefault(a => a.EndsWith(".json")));
if (PartnerTests.Run(args[0], goods, Check) || SagaTests.Run(args[0], goods, Check) || TaxTests.Run(args[0], goods, Check) || FamilyTests.Run(args[0], goods, Check) || BusinessTests.Run(args[0], goods, Check)) { Console.WriteLine(failed == 0 ? "PART OK" : $"FAILURES: {failed}"); return failed == 0 ? 0 : 1; }
var calm = new MarketSettings();
Console.WriteLine($"goods: {goods.Count}\n");

{   // The market by itself: ten years without a player.
    var m = Market.Create(goods, 7, 0, calm); var all = new List<double>(); int edge = 0;
    for (int i = 0; i < 1120; i++) { m.AdvanceDay(Array.Empty<string>()); foreach (var id in m.Goods.Keys) { double p = m.PriceOf(id); all.Add(p); if (p <= Market.MinPrice * 1.02 || p >= Market.MaxPrice * .98) edge++; } }
    double mean = all.Average(), sd = Math.Sqrt(all.Average(p => (p - mean) * (p - mean))); all.Sort();
    Check("prices stay near normal", mean is > .9 and < 1.2, $"average {mean:0.00}");
    Check("prices move noticeably", sd is > .1 and < .4, $"spread {sd:0.00}, 1%…99%: {all[all.Count / 100]:0.00}…{all[all.Count * 99 / 100]:0.00}");
    Check("prices don't stick to the bounds", edge < all.Count / 500, $"{100.0 * edge / all.Count:0.00}% of the time");
    var caps = Catalog.Firms.Select(f => (f.Id, Now: m.State.Firms[f.Id].SharePrice * Market.FirmShares, f.InitialCap)).ToList();
    Check("companies don't go broke or shoot off", caps.All(c => c.Now > c.InitialCap * .2 && c.Now < c.InitialCap * 4), string.Join(" ", caps.Select(c => $"{c.Id} {c.Now / 1000:0}k")));
}
{   // Seasonality.
    var crop = goods.First(g => g.Seasons == 1 && g.Sector == Sector.Vegetables).Id; var m = Market.Create(goods, 3, 0, new MarketSettings { Events = false }); var by = new List<double>[4]; for (int i = 0; i < 4; i++) by[i] = new();
    for (int i = 0; i < 1120; i++) { m.AdvanceDay(Array.Empty<string>()); by[Market.SeasonOf(m.State.Day)].Add(m.PriceOf(crop)); }
    Check("costs more out of season", by[3].Average() > by[0].Average() * 1.1, string.Join(" / ", by.Select(b => b.Average().ToString("0.00"))));
}
{   // A lot sold whole or in parts gives the same money.
    var a = Market.Create(goods, 5, 0, calm); var b = Market.Create(goods, 5, 0, calm); string id = goods[0].Id; double depth = a.DepthOf(id);
    foreach (double days in new[] { .3, 3, 30, 120 })
    {
        double v = depth * days, whole = a.SellFactor(id, v) * v, parts = 0; b = Market.Create(goods, 5, 0, calm);
        for (int i = 0; i < 50; i++) { parts += b.SellFactor(id, v / 50) * v / 50; b.State.Goods[id].Stock += days / 50; }
        Check($"a batch of {days} d. of demand = the sum of its parts", Math.Abs(whole - parts) < whole * .001, $"{whole:0} and {parts:0}, average price {whole / v:0.00}");
    }
}
{   // Market flood and recovery.
    var m = Market.Create(goods, 11, 0, new MarketSettings { Events = false, Volatility = 0 }); string id = goods.First(g => g.Sector == Sector.Artisan).Id;
    double before = m.PriceOf(id), v = m.DepthOf(id) * 12; m.RecordSale(id, v, v, 0); double after = m.PriceOf(id); int days = 0;
    while (m.PriceOf(id) < before * .92 && days < 200) { m.AdvanceDay(Array.Empty<string>()); days++; }
    Check("a big batch drops the price", after < before * .65, $"{before:0.00} → {after:0.00}");
    Check("the price recovers in 1–4 weeks", days is >= 7 and <= 28, $"{days} d.");
    double share = m.Shares(id).First(s => s.Firm == "player").Share; Check("the market share is visible", share > .1, $"{share:P0}"); Check("shares add up to 100%", Math.Abs(m.Shares(id).Sum(s => s.Share) - 1) < 1e-9);
}
{   // Repeatability and saving.
    string Run(bool reload)
    {
        var m = Market.Create(goods, 42, 10, calm); var mine = goods.Take(5).Select(g => g.Id).ToList();
        for (int i = 0; i < 80; i++) { m.RecordSale(mine[i % 5], 2000, 1800, 1); m.AdvanceDay(mine); if (reload && i == 40) m = new Market(goods, JsonSerializer.Deserialize<MarketState>(JsonSerializer.Serialize(m.State, json), json)!, calm); }
        return JsonSerializer.Serialize(m.State, json);
    }
    string one = Run(false); Check("same seed, same market", one == Run(false)); Check("saving and loading changes nothing", one == Run(true), $"{one.Length / 1024} KB");
    var cut = new Market(goods.Skip(3).ToList(), JsonSerializer.Deserialize<MarketState>(one, json)!, calm); cut.AdvanceDay(goods.Select(g => g.Id).ToList()); Check("goods vanishing from the game don't break the market", true);
}
{   // Orders.
    var m = Market.Create(goods, 9, 0, calm); var mine = goods.Take(6).Select(g => g.Id).ToList(); while (m.State.Player.Contracts.Count == 0) m.AdvanceDay(mine);
    var c = m.State.Player.Contracts[0]; double brand = m.State.Player.Brand, price = m.PriceOf(c.Good); Check("an order pays above market", c.Factor > price, $"{c.Factor:0.00} vs {price:0.00}, {c.Quantity} pcs.");
    Check("the order is signed", m.Accept(c.Id) && !m.Accept(c.Id)); int unit = m.Goods[c.Good].BasePrice, half = c.Quantity / 2; int paid = m.Deliver(c.Id, half, half * unit); paid += m.Deliver(c.Id, c.Left, c.Left * unit);
    Check("the order is closed, reputation grew", m.State.Player.ContractsDone == 1 && m.State.Player.Brand > brand && Math.Abs(paid - c.Quantity * unit * c.Factor) < 3, $"{paid} g.");
    while (m.State.Player.Contracts.Count == 0) m.AdvanceDay(mine); var bad = m.State.Player.Contracts[0]; m.Accept(bad.Id); DayReport r = new(); while (r.Failed.Count == 0) r = m.AdvanceDay(Array.Empty<string>());
    Check("being late is penalized", r.Failed[0].Penalty > 0 && m.State.Player.ContractsFailed == 1, $"−{r.Failed[0].Penalty} g.");
}
{   // Shares and control over a company.
    var m = Market.Create(goods, 21, 0, new MarketSettings { Events = false, Volatility = 0 }); int wallet = 50_000_000, start = wallet;
    wallet += m.TradeShares("joja", 200, wallet)!.Value; wallet += m.TradeShares("joja", -200, wallet)!.Value; Check("buy then sell loses the fee", wallet < start && wallet > start - 20_000, $"{wallet - start}");
    Check("can't sell what isn't yours or buy without money", m.TradeShares("joja", -1, wallet) is null && m.TradeShares("joja", 100, 5) is null); Check("orders don't pass without control", !m.SetPolicy("joja", FirmPolicy.Restrict));
    double before = m.SectorPrice(Sector.Cooking); int cost = -m.TradeShares("joja", 501, wallet)!.Value; Check("Joja controlling stake", m.Controls("joja"), $"{cost / 1000}k g."); m.SetPolicy("joja", FirmPolicy.Restrict);
    int dividends = 0; for (int i = 0; i < 112; i++) dividends += m.AdvanceDay(Array.Empty<string>()).Dividends.Sum(d => d.Amount);
    Check("collusion raises prices", m.SectorPrice(Sector.Cooking) > before * 1.05, $"{before:0.00} → {m.SectorPrice(Sector.Cooking):0.00}"); Check("dividends are reasonable", dividends > cost * .02 && dividends < cost * .5, $"{dividends / 1000}k a year, {100.0 * dividends / cost:0}%");
}
{   // Ads and a new market.
    var m = Market.Create(goods, 31, 0, new MarketSettings { Events = false, Volatility = 0 }); double p = m.SectorPrice(Sector.Artisan); Check("advertising raises the price", m.Advertise(Sector.Artisan, 2, 99_999) == 40_000 && m.SectorPrice(Sector.Artisan) > p * 1.1, $"{p:0.00} → {m.SectorPrice(Sector.Artisan):0.00}");
    Check("a second ad in the same industry doesn't run", m.Advertise(Sector.Artisan, 0, 99_999) is null); Check("without reputation the market is closed", m.Expand(9_999_999) is null); m.State.Player.Brand = 50; string id = goods[0].Id; double d = m.DepthOf(id);
    Check("the new market is deeper", m.Expand(9_999_999) == 20_000 && m.DepthOf(id) == d * 2);
}
{   // Forecast on a calm market.
    var m = Market.Create(goods, 77, 0, new MarketSettings { Volatility = .5 }); int hit = 0, n = 0;
    for (int week = 0; week < 40; week++) { var f = m.Goods.Keys.ToDictionary(id => id, id => (m.PriceOf(id), m.Forecast(id))); for (int i = 0; i < 7; i++) m.AdvanceDay(Array.Empty<string>()); foreach (var (id, (p, k)) in f) if (Math.Abs(k - 1) > .08) { n++; if ((m.PriceOf(id) > p) == (k > 1)) hit++; } }
    Check("the forecast is right more often than not", n > 50 && hit > n * .7, $"{100.0 * hit / Math.Max(1, n):0}% of {n}");
}

Console.WriteLine("\nBot revenue as a percent of normal play (same amount of goods at normal prices):");
Console.WriteLine($"{"",-26}{"year 1",8}{"year 2",8}{"year 3",8}   markets  reputation");
var bots = new (string Name, int Kinds)[] { ("everything into one wine", 1), ("3 goods", 3), ("8 goods", 8) };
var results = new Dictionary<string, double[]>();
foreach (var bot in bots)
{
    var years = new double[3]; int seeds = 6; double level = 0, brand = 0;
    for (int seed = 0; seed < seeds; seed++) { var (y, l, b) = Farm(bot.Kinds, 100 + seed); for (int i = 0; i < 3; i++) years[i] += y[i] / seeds; level += (l + 1.0) / seeds; brand += b / seeds; }
    results[bot.Name] = years; Console.WriteLine($"{bot.Name,-26}{years[0],8:P0}{years[1],8:P0}{years[2],8:P0}   {level:0.0}     {brand:0}");
}
Check("monoculture is punished", results["everything into one wine"][2] < .75); Check("variety is about the same as in normal play", results["8 goods"].All(y => y is > .85 and < 1.3)); 
double Avg(bool patient, double size) => Enumerable.Range(0, 12).Average(i => Trader(patient, 200 + i, size));
double hasty = Avg(false, 600), patient = Avg(true, 600), bigHasty = Avg(false, 4000), bigPatient = Avg(true, 4000);
Check("a small farm gains by waiting for a price", patient > hasty * 1.05, $"600 g/day: at once {hasty:P0}, waits {patient:P0}");
Check("a big farm is cramped on one market, hoarding is useless", bigHasty < .95 && bigPatient < bigHasty, $"4000 g/day: at once {bigHasty:P0}, waits {bigPatient:P0}");
Console.WriteLine(failed == 0 ? "PART OK" : $"\nFAILURES: {failed}"); return failed == 0 ? 0 : 1;

// The farm grows from ~300g a day to ~30,000 by the end of year three; goods are sold every four days.
(double[] Years, int Level, double Brand) Farm(int kinds, int seed)
{
    var m = Market.Create(goods, seed, 0, calm); var rng = new Random(seed); double wallet = 500; var got = new double[3]; var plain = new double[3];
    var pool = goods.Where(g => g.Sector is Sector.Artisan).OrderByDescending(g => g.BasePrice).Take(kinds == 1 ? 1 : kinds / 2).Concat(goods.Where(g => g.Sector is Sector.Vegetables or Sector.Fruit or Sector.Animal).OrderBy(_ => rng.Next())).Take(kinds).Select(g => g.Id).ToList();
    if (kinds == 1) pool = new() { goods.First(g => g.Id == "348").Id };
    var stock = pool.ToDictionary(id => id, _ => 0.0);
    for (int day = 0; day < 336; day++)
    {
        double daily = 300 * Math.Pow(100, day / 335.0); foreach (string id in pool) stock[id] += daily / kinds; plain[day / 112] += daily;
        if (day % 4 == 3) foreach (string id in pool)
        {
            double v = stock[id]; if (v < 1) continue;
            double paid = v * m.SellFactor(id, v); m.RecordSale(id, v, paid, 1.2); stock[id] -= v; wallet += paid; got[day / 112] += paid;
        }
        if (m.Expand((int)Math.Min(wallet / 2, 1e9)) is { } cost) wallet -= cost;
        m.AdvanceDay(pool);
    }
    return (got.Zip(plain, (a, b) => a / b).ToArray(), m.State.Player.Level, m.State.Player.Brand);
}

// A steady 8-good operation: 1500g a day two years in a row; the rest is sold at the end at the price of that time.
double Trader(bool patient, int seed, double daily = 1500)
{
    var m = Market.Create(goods, seed, 0, calm); var rng = new Random(seed); var pool = goods.Where(g => g.BasePrice > 30).OrderBy(_ => rng.Next()).Take(8).Select(g => g.Id).ToList(); var stock = pool.ToDictionary(id => id, _ => 0.0); double got = 0;
    for (int day = 0; day < 224; day++)
    {
        foreach (string id in pool)
        {
            stock[id] += daily / 8; double v = stock[id]; bool last = day == 223;
            if (patient && !last) { var h = m.State.Goods[id].History.OrderBy(x => x).ToList(); if (m.PriceOf(id) * 100 < h[h.Count * 3 / 4]) continue; v = Math.Min(v, m.DepthOf(id) * 2); } else if (!last && day % 4 != 3) continue;
            double paid = v * m.SellFactor(id, v); m.RecordSale(id, v, paid, 1); stock[id] -= v; got += paid;
        }
        m.AdvanceDay(pool);
    }
    return got / (daily * 224);
}

static List<GoodDef> LoadGoods(string? path)
{
    if (path != null) return JsonSerializer.Deserialize<List<GoodDef>>(File.ReadAllText(path), new JsonSerializerOptions { IncludeFields = true })!;
    GoodDef G(string id, int price, Sector s, int seasons = 0, int lag = 6, Sector? from = null) => new() { Id = id, BasePrice = price, Sector = s, Seasons = seasons, Lag = lag, InputSector = from };
    return new()
    {
        G("24", 35, Sector.Vegetables, 1, 4), G("190", 175, Sector.Vegetables, 1, 12), G("192", 80, Sector.Vegetables, 1, 6), G("270", 50, Sector.Vegetables, 6, 14), G("276", 320, Sector.Vegetables, 4, 13), G("266", 260, Sector.Vegetables, 2, 9),
        G("254", 250, Sector.Fruit, 2, 12), G("258", 50, Sector.Fruit, 2, 13), G("282", 75, Sector.Fruit, 4, 7), G("400", 120, Sector.Fruit, 1, 8), G("268", 750, Sector.Fruit, 2, 13), G("454", 550, Sector.Fruit, 7, 28),
        G("591", 30, Sector.Flowers, 1, 6), G("376", 140, Sector.Flowers, 2, 7), G("16", 50, Sector.Forage, 1), G("281", 160, Sector.Forage, 4), G("430", 625, Sector.Animal), G("176", 50, Sector.Animal), G("184", 125, Sector.Animal), G("440", 340, Sector.Animal),
        G("348", 400, Sector.Artisan, 0, 7, Sector.Fruit), G("424", 230, Sector.Artisan, 0, 5, Sector.Animal), G("306", 190, Sector.Artisan, 0, 5, Sector.Animal), G("340", 100, Sector.Artisan, 0, 5), G("342", 160, Sector.Artisan, 0, 5, Sector.Vegetables), G("428", 470, Sector.Artisan, 0, 5, Sector.Animal),
        G("142", 30, Sector.Fish), G("698", 200, Sector.Fish), G("128", 200, Sector.Fish), G("72", 750, Sector.Minerals), G("60", 250, Sector.Minerals), G("80", 25, Sector.Minerals),
        G("334", 60, Sector.Materials), G("336", 250, Sector.Materials), G("388", 2, Sector.Materials), G("194", 35, Sector.Cooking, 0, 3, Sector.Animal), G("206", 300, Sector.Cooking, 0, 3, Sector.Vegetables), G("766", 5, Sector.Monster), G("769", 50, Sector.Monster),
    };
}
