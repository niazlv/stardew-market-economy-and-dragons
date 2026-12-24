using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ValleyExchange.Core;

static class SagaTests
{
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    static readonly Dictionary<int, string> Warm = new();
    static string Save(object value) => JsonSerializer.Serialize(value, Json);
    static Market Load(List<GoodDef> goods, string save, double threats = 1)
    {
        var m = new Market(goods, JsonSerializer.Deserialize<MarketState>(save, Json)!, new MarketSettings { Threats = threats });
        m.SetDishes(BusinessTests.Dishes(m.Goods.Keys.ToHashSet()));
        return m;
    }

    static Market Fresh(List<GoodDef> goods, int seed = 1, double threats = 1)
    {
        if (!Warm.TryGetValue(seed, out var save))
            Warm[seed] = save = Save(Market.Create(goods, seed, 0, new MarketSettings()).State);
        var m = Load(goods, save, threats);
        m.Wallet = 600_000;
        return m;
    }

    static DayReport Day(Market m)
    {
        var r = m.AdvanceDay(Array.Empty<string>());
        m.Wallet += r.Money;
        return r;
    }

    static void Farm(Market m)
    {
        m.State.Player.DepotLevel = 3;
        foreach (var id in new[] { "dairy", "atelier" }) m.BuildPlant(id, m.Wallet);
        m.UpgradeDiner(m.Wallet);
        foreach (var id in new[] { "194", "206", "221" }) m.ToggleDish(id);
    }

    public static bool Run(string part, List<GoodDef> goods, Action<string, bool, string> check)
    {
        if (part == "saga") Rules(goods, check);
        else if (part == "sagabots") Bots(goods, check);
        else return false;
        return true;
    }

    enum Play { Quiet, Idle, Pay, Season, Insure, Fight, All }
    record Result(double Worth, int Loss, int Defense, int Tribute, int Battles, int Seals, int Fourth, string Ending);

    static void Prepare(Market m, Play play, ref int spent)
    {
        if (play is not (Play.Season or Play.Insure or Play.All)) return;
        var threats = m.Saga.Arc?.Raids.Where(r => !r.Done).Select(r => r.Threat).Distinct().ToArray()
            ?? new[] { SagaCatalog.Bosses.Single(b => b.Season == Market.SeasonOf(m.State.Day)).Threat };
        foreach (var d in SagaCatalog.Defenses)
        {
            // The season's main protection, for theft it's the palisade and guards. A hideout is needed all year round.
            bool use = play == Play.All || d.Id == "vault" || threats.Any(t => d.Against(t) >= 9);
            if (use)
            {
                int target = play == Play.All || m.State.Day >= 112 ? 3 : 2;
                while (m.DefenseLevel(d.Id) < target && m.UpgradeDefense(d.Id, m.Wallet) is int cost)
                { spent += cost; m.Wallet -= cost; }
            }
            if (m.DefenseOn(d.Id) != use) m.ToggleDefense(d.Id);
        }
        if (play == Play.Insure && m.Saga.Insurance == "") m.SetInsurance("mutual");
    }

    static Result Simulate(Market m, Play play)
    {
        Farm(m);
        int spent = 0, paid = 0, losses = 0, fourth = 0, battles = 0;
        var p = m.State.Player;
        for (int day = 1; day <= 336; day++)
        {
            int year = (day - 1) / 112;
            // Stock is replenished from own production at market value, without free replacement of what was stolen.
            int revenue = 10_000 + 5_000 * year;
            p.RevenueTotal += revenue;
            m.Wallet += revenue;
            int missing = 200 * (year + 1) - (m.Lot("60")?.Count ?? 0);
            if (missing > 0) m.Wallet -= (int)(m.Deposit("60", missing) * m.Goods["60"].BasePrice * m.PriceOf("60"));
            var r = Day(m);
            spent += r.Upkeep;
            if (r.Raid is { } hit)
            {
                // A week's harvest in the open beds.
                int crops = (int)(7 * revenue * hit.CropShare);
                m.Wallet -= crops;
                losses += hit.GoldLost + hit.GoodsValue + crops - hit.Insurance;
            }
            Prepare(m, play, ref spent);
            if (play == Play.Pay && m.Saga.Arc is { Demand: > 0 })
            {
                int cost = m.PayTribute(m.Wallet) ?? throw new InvalidOperationException($"Couldn't afford the tribute on day {day}");
                paid += cost;
                m.Wallet -= cost;
            }
            if (play == Play.Fight)
            {
                if (m.RaidTonight != null) { m.ReportScene(.7); battles++; }
                if (m.LairOpen && day == m.Saga.Arc!.Start + 6) { m.ReportFight(0); battles++; }
            }
            m.Wallet += m.CollectSpoils().Gold;
            if (fourth == 0 && m.Saga.Seals.Count == 4) fourth = day;
        }
        return new(m.NetWorth, losses, spent, paid, battles, m.Saga.Seals.Count, fourth, m.Saga.Ending == "" ? "open" : m.Saga.Ending);
    }

    static void Bots(List<GoodDef> goods, Action<string, bool, string> check)
    {
        var seeds = Enumerable.Range(1, 6).ToArray();
        // Fill the cache before parallel reading. Each strategy gets its own copy.
        foreach (int seed in seeds) Fresh(goods, seed);
        var runs = seeds.AsParallel().Select(seed => Enum.GetValues<Play>().ToDictionary(
            play => play, play => Simulate(Fresh(goods, seed, play == Play.Quiet ? 0 : 1), play))).ToArray();
        string[] names = { "no trouble", "idle", "tribute", "seasonal", "insured", "fighter", "everything" };
        var plays = Enum.GetValues<Play>().Except(new[] { Play.Quiet }).ToArray();
        double Mean(Play p, Func<Result,double> f) => runs.Average(run => f(run[p]));
        double Ratio(Play p) => runs.Average(run => run[p].Worth / run[Play.Quiet].Worth);
        Console.WriteLine("3 years, 6 seeds. Direct losses net of insurance. Defense includes contributions and upkeep.");
        Console.WriteLine("strategy       losses  defense    tribute   total  fights seals  story");
        foreach (var p in plays)
        {
            var endings = runs.GroupBy(r => r[p].Ending).Select(g => $"{g.Key}×{g.Count()}");
            Console.WriteLine($"{names[(int)p],-14} {Mean(p,r=>r.Loss),7:F0} {Mean(p,r=>r.Defense),8:F0} {Mean(p,r=>r.Tribute),8:F0} {Ratio(p)*100,6:F1}% {Mean(p,r=>r.Battles),4:F1} {Mean(p,r=>r.Seals),4:F1}    {string.Join(", ", endings)}");
        }
        check("every buyout went through", runs.All(r => r[Play.Pay].Tribute > 0 && r[Play.Pay].Seals == 0), "");
        check("the fighter beat the Treasurer", runs.All(r => r[Play.Fight].Ending == "slain"), "");
        check("painful without protection, but not ruin", runs.All(r => r[Play.Idle].Worth / r[Play.Quiet].Worth is >= .55 and <= .85), "");
        foreach (var p in plays)
        {
            check(names[(int)p] + " ≤ 110%", runs.All(r => r[p].Worth <= 1.10 * r[Play.Quiet].Worth), "");
            if (p != Play.Idle) check(names[(int)p] + " is better than doing nothing", runs.All(r => r[p].Worth > r[Play.Idle].Worth), "");
        }
        // We look for at least one drawback even in the leader by net worth.
        bool Better(Play p, Play q) => Ratio(p) > Ratio(q) || Mean(p,r=>r.Loss) < Mean(q,r=>r.Loss)
            || Mean(p,r=>r.Defense+r.Tribute) < Mean(q,r=>r.Defense+r.Tribute)
            || Mean(p,r=>r.Battles) < Mean(q,r=>r.Battles) || Mean(p,r=>r.Seals) > Mean(q,r=>r.Seals);
        check("no leader on every metric", plays.All(p => plays.Any(q => Better(q,p))), "");
        check("four seals in two years", runs.All(r => r[Play.Fight].Fourth is > 0 and <= 224), $"day ≤ {runs.Max(r=>r[Play.Fight].Fourth)}");
    }

    static void Rules(List<GoodDef> goods, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        Market Arc(string boss = "mytar", int seed = 1)
        {
            var m = Fresh(goods, seed);
            m.State.Player.DepotLevel = 3;
            m.Saga.DecidedSeason = 0;
            m.BeginArc(boss, 0, new DayReport());
            return m;
        }
        DayReport Until(Market m, int day)
        {
            DayReport r = new();
            while (m.State.Day < day) r = Day(m);
            return r;
        }

        {
            var m = Fresh(goods);
            m.State.Player.RevenueTotal = 7999;
            Check("a full wallet with no revenue draws no attention", !m.Noticed);
            Until(m, 112);
            Check("the unnoticed face no chapters and no minor calamities", m.Saga.Chronicle.Count == 0);
            m.State.Player.RevenueTotal = 8000;
            Check("the attention threshold is inclusive", m.Noticed);
            m.State.Player.RevenueTotal = 0;
            m.State.Player.DepotLevel = 1;
            Check("a depot is enough", m.Noticed);
            m.State.Player.DepotLevel = 0;
            m.BuildPlant("dairy", m.Wallet);
            Check("a workshop is enough", m.Noticed);
            m.State.Player.Plants.Clear();
            m.UpgradeDiner(m.Wallet);
            Check("a restaurant is enough", m.Noticed);
        }
        {
            var m = Fresh(goods);
            m.State.Player.RevenueTotal = 8000;
            var starts = new List<int>();
            var small = new List<int>();
            bool outside = true, seasons = true;
            for (int day = 1; day < 337; day++)
            {
                bool active = m.Saga.Arc != null;
                var r = Day(m);
                if (r.Saga.Any(c => c.Key == "omen"))
                {
                    starts.Add(day);
                    seasons &= SagaCatalog.Boss(m.Saga.Arc!.Boss).Season == Market.SeasonOf(day);
                }
                if (r.Saga.Any(c => c.Key.StartsWith("calamity-")))
                {
                    small.Add(day);
                    outside &= !active && m.Saga.Arc == null;
                }
                if (m.PayTribute(m.Wallet) is int cost) m.Wallet -= cost;
                m.CollectSpoils();
            }
            Check("the omen is between the 5th and 10th", starts.Count > 0 && starts.All(d => d % 28 is >= 4 and <= 9));
            Check("one chapter a season, even if it ends early", starts.Select(d=>d/28).SequenceEqual(Enumerable.Range(0,12)));
            Check("collectors by season", seasons);
            Check("minor calamities only outside a chapter", small.Count > 0 && outside);
            Check("up to two minor calamities a season", small.Count > 0 && small.GroupBy(d=>d/28).All(g=>g.Count() <= 2));
        }
        {
            var m = Fresh(goods);
            m.State.Player.RevenueTotal = 8000;
            DayReport omen;
            do omen = Day(m); while (m.Saga.Arc == null && m.State.Day < 10);
            Check("the letter and the drop in supply", omen.Letters.Contains("kvashnya.omen") && omen.NewEvents.Any(e=>e.Kind=="saga-kvashnya" && e.Supply < 1));
            var a = m.Saga.Arc!;
            Check("evenings D+3,6,9,13", a.Raids.Select(r=>r.Day-a.Start).SequenceEqual(new[]{3,6,9,13}));
            Check("strength grows up to ×1.7", a.Raids.Zip(a.Raids.Skip(1)).All(x=>x.First.Strength < x.Second.Strength)
                && Math.Abs(a.Raids[0].Strength*1.7-a.Raids[^1].Strength) <= 1 && a.Raids[^1].Final);
            var days = Enumerable.Range(1,14).ToDictionary(i=>i, i=>(Report:Day(m), Tonight:m.RaidTonight != null, Open:m.LairOpen));
            Check("raids in the evening, damage the next morning", days.Where(x=>x.Value.Tonight).Select(x=>x.Key).SequenceEqual(new[]{3,6,9,13})
                && days.Where(x=>x.Value.Report.Raid != null).Select(x=>x.Key).SequenceEqual(new[]{4,7,10,14}));
            Check("the demand on D+4", a.DemandDay == a.Start+4 && days[4].Report.Letters.Contains("kvashnya.demand"));
            Check("the lair is open from D+5 to the reckoning", days.All(x=>x.Value.Open == (x.Key is >=5 and <=13)));
            Check("the last letter two days ahead", days[11].Report.Letters.Contains("kvashnya.last"));
            Check("crops up to a quarter usually, up to half at the reckoning", days[14].Report.Raid?.CropShare == .5
                && new[]{4,7,10}.All(i=>days[i].Report.Raid?.CropShare is >0 and <=.25));
        }
        {
            var m = Fresh(goods);
            m.IsBusy = d => d is >=3 and <=6 or 8 or 13;
            m.BeginArc("mytar",0,new());
            Check("back-to-back festivals don't combine raids", m.Saga.Arc!.Raids.Select(r=>r.Day).SequenceEqual(new[]{7,9,10,14}));
        }
        {
            var m = Arc("gorislav");
            Check("no money for defense", m.UpgradeDefense("tower",2999)==null && !m.ToggleDefense("tower"));
            Check("first level and upkeep", m.UpgradeDefense("tower",3000)==3000 && m.TotalUpkeep==30 && m.DefenseAgainst(Threat.Fire)==15);
            m.UpgradeDefense("walls",m.Wallet);
            Check("the palisade burns", m.DefenseAgainst(Threat.Fire)==13);
            m.ToggleDefense("walls");
            Check("mothballing removes the penalty and costs", m.TotalUpkeep==30 && m.DefenseAgainst(Threat.Fire)==15 && m.DefenseLevel("walls")==1);
            m.UpgradeDefense("stoves",m.Wallet);
            Check("stoves are dangerous in summer", m.DefenseAgainst(Threat.Fire)==12);
            Check("the tower freezes", m.DefenseAgainst(Threat.Frost)==12 && m.ToggleDefense("tower") && m.DefenseAgainst(Threat.Frost)==15);
            m.ToggleDefense("stoves");
            for (int i=0;i<2;i++) m.UpgradeDefense("tower",m.Wallet);
            Check("cap of three levels", m.DefenseLevel("tower")==3 && m.UpgradeDefense("tower",m.Wallet)==null);
            Check("auto defense up to 85%", m.ForecastRaid(m.NextRaid!).Repelled==.85);
            Until(m,3);
            m.ReportScene(.6);
            Check("personal defense takes from the rest", Math.Abs(Day(m).Raid!.Repelled-.94)<1e-8);
        }
        {
            var m = Arc();
            m.Deposit("60",1000);
            var plain = m.ForecastRaid(m.NextRaid!);
            m.UpgradeDefense("vault",m.Wallet);
            Check("the stash saves a fifth of the losses", Math.Abs(m.ForecastRaid(m.NextRaid!).DepotShare-plain.DepotShare*.8)<1e-8);
            Check("the stash works when goods are written off", Until(m,4).Raid!.Goods["60"] == Math.Round(1000*plain.DepotShare*.8));
        }
        {
            var m = Arc();
            Check("an unknown policy doesn't break the premium calculation", !m.SetInsurance("unknown") && m.Premium == 0);
        }
        foreach (var policy in new[]{"joja","mutual"})
        {
            var m = Arc("gorislav");
            m.Deposit("60",1000);
            Day(m);
            Check(policy+" is sold two days ahead", m.SetInsurance(policy));
            Day(m);
            Check(policy+" can't be bought the day before", !m.CanInsure && !m.SetInsurance(policy));
            Day(m);
            Check(policy+" can't be bought on the raid day", !m.SetInsurance(policy));
            var hit = Day(m).Raid!;
            Check(policy+" payout is within the damage", hit.Insurance>0 && hit.Insurance<=hit.GoodsValue+hit.GoldLost);
            int after = m.Premium;
            m.Saga.Claims=0;
            Check(policy+" costs more after a payout with the same property", after>m.Premium);
        }
        {
            var m = Arc("kvashnya");
            Check("no demand means no tribute and no haggling", m.PayTribute(m.Wallet)==null && !m.PayTributeInGoods() && m.Haggle()==null);
            Until(m,4);
            int amount = m.Saga.Arc!.Demand;
            Check("one coin short", amount>0 && m.PayTribute(amount-1)==null);
            Check("cash tribute", m.PayTribute(amount)==amount && m.Saga.Arc==null);
            Check("paid without a seal", m.Record("kvashnya").Paid==1 && m.Saga.Seals.Count==0 && m.CollectSpoils().Letters.Contains("kvashnya.paid"));
            m.BeginArc("kvashnya",4,new());
            Until(m,8);
            Check("a repeat demand is ×1.5", m.Saga.Arc!.Demand==amount*1.5);
        }
        {
            var m = Arc("kvashnya");
            m.Deposit("60",500);
            Until(m,4);
            Check("the wrong good is rejected", m.TributeGoods==0 && !m.PayTributeInGoods());
            m.Deposit("276",900);
            int units=(int)Math.Ceiling(m.Saga.Arc!.Demand/(m.Goods["276"].BasePrice*m.PriceOf("276")*1.25));
            Check("tribute in goods is exactly up to the demand", m.PayTributeInGoods() && m.Lot("276")?.Count==900-units && m.Lot("60")?.Count==500 && m.Record("kvashnya").Paid==1);
        }
        {
            var bargains = new HashSet<bool>();
            var decoys = new HashSet<bool>();
            for (int seed=1;seed<=12 && (bargains.Count<2 || decoys.Count<2);seed++)
            {
                var m=Arc("mytar",seed);
                Check("one bait per raid "+seed, m.SetDecoy(0)==null && m.SetDecoy(m.Wallet)==m.DecoyCost && m.SetDecoy(m.Wallet)==null);
                var hit=Until(m,4).Raid!;
                decoys.Add(hit.Decoyed);
                Check("bait effect "+seed, hit.Repelled==(hit.Decoyed ? .65 : 0));
                var a=m.Saga.Arc!;
                double strength=m.NextRaid!.Strength;
                int demand=a.Demand;
                bool success=m.Haggle()!.Value;
                bargains.Add(success);
                Check("haggling changes price and strength "+seed, a.Demand==Math.Round(demand*(success ? .7 : 1.15)/100)*100
                    && m.NextRaid.Strength==(success?strength:Math.Round(strength*1.1)));
                Check("haggling only once "+seed, m.Haggle()==null);
            }
            Check("both haggling branches", bargains.Count==2);
            Check("the bait may not work", decoys.Count==2);
        }
        {
            var m=Arc();
            var firm=Catalog.Firms.First().Id;
            Check("a false lead only against an existing company", m.Redirect("unknown",m.Wallet)==null);
            Check("the price of a lead", m.Redirect(firm,0)==null && m.Redirect(firm,m.Wallet)?.Cost==m.RedirectCost);
            Until(m,3);
            Check("you can't repel someone else's raid", m.RaidTonight==null);
            var r=Day(m);
            Check("instead of losses, something happens to the rival", r.Raid is {Repelled:1,GoldLost:0,GoodsValue:0} && r.Raid.Firm==firm && r.NewEvents.Any(e=>e.Kind=="saga-rival" && e.Firm==firm));
            Check("one lead per chapter", m.Redirect(firm,m.Wallet)==null);
            m=Arc();
            Until(m,10);
            Check("the reckoning can't be redirected", m.Redirect(firm,m.Wallet)==null);
        }
        {
            var m=Arc();
            m.ReportFight(0);
            Check("you can't win before the lair opens", m.Saga.Arc is {Fights:0});
            m=Arc();
            m.Deposit("60",1000);
            Until(m,5);
            var a=m.Saga.Arc!;
            m.ReportFight(.4);
            Day(m);
            Check("wounds heal 12% a night", Math.Abs(a.Health-.52)<1e-8);
            Check("Marlon takes off 20% once", m.BuyEdge("marlon",m.Wallet)>0 && m.BossPower==.8 && m.BuyEdge("marlon",m.Wallet)==null);
            m.ReportFight(0);
            var loot=m.CollectSpoils();
            Check("slain gives a seal and a celebration", m.Saga.Seals.SequenceEqual(new[]{"mytar"}) && m.Record("mytar").Slain==1 && m.State.Events.Any(e=>e.Kind=="saga-victory"));
            Check("all the loot and the reward", a.Hoard.Gold>0 && loot.Gold>a.Hoard.Gold && loot.Letters.Contains("mytar.slain") && m.Lot("60")?.Count==1000);
            Check("the reward is given once", m.CollectSpoils() is (0,{Count:0}));
        }
        {
            var m=Arc();
            m.Deposit("60",1000);
            var a=m.Saga.Arc!;
            var r=Until(m,14);
            var hoard=m.Record("mytar").Hoard;
            Check("fled keeps all the loot without a seal", r.Letters.Contains("mytar.fled") && m.Saga.Seals.Count==0
                && hoard.Gold>0 && hoard.Goods["60"]==1000-m.Lot("60")!.Count && hoard.Gold==a.Hoard.Gold);
            int stolen=hoard.Gold;
            m=Load(goods,Save(m.State));
            m.Wallet=600_000;
            m.BeginArc("stuzha",14,new());
            Until(m,19);
            m.ReportFight(0);
            m.CollectSpoils();
            Check("another boss doesn't take the loot", m.Record("mytar").Hoard.Gold==stolen);
            m.BeginArc("mytar",19,new());
            Check("the loot moves to the next lair", m.Saga.Arc!.Hoard.Gold==stolen && m.Record("mytar").Hoard.Gold==0);
            Until(m,24);
            m.ReportFight(0);
            Check("return for both chapters", m.CollectSpoils().Gold>stolen && m.Lot("60")?.Count==1000);
        }
        foreach (var (normal,final,held) in new[]{(.7,.6,true),(1.0,.59,false),(.6,.7,false)})
        {
            var m=Arc();
            m.Deposit("60",1000);
            var a=m.Saga.Arc!;
            foreach (var raid in a.Raids) { Until(m,raid.Day); m.ReportScene(raid.Final?final:normal); }
            int before=m.Lot("60")!.Count;
            var r=Day(m);
            Check($"stood at the reckoning {final} and on medium {(3*normal+final)/4}", r.Letters.Contains(held?"mytar.stood":"mytar.fled") && m.Saga.Seals.Contains("mytar")==held);
            if (held) Check("held out, got half back", r.Money+r.Raid!.GoldLost==a.Hoard.Gold/2
                && m.Lot("60")!.Count==before-r.Raid.Goods["60"]+a.Hoard.Goods["60"]/2);
        }
        foreach (var ending in new[]{"slain","partner","buyout"})
        {
            var m=Fresh(goods);
            m.State.Player.RevenueTotal=8000;
            m.Saga.Seals.AddRange(new[]{"kvashnya","gorislav","mytar"});
            // In winter the fourth seal was left.
            m.State.Day=84;
            Until(m,93);
            Check("three seals are not the finale yet "+ending, m.Saga.Arc?.Boss=="stuzha");
            Until(m,98);
            m.ReportFight(0);
            m.Wallet+=m.CollectSpoils().Gold;
            Until(m,121);
            Check("after four the Treasurer comes "+ending, m.Saga.Seals.Count==4 && m.Saga.Arc?.Boss==SagaCatalog.Last);
            Until(m,126);
            int demand=m.Saga.Arc!.Demand;
            Check("the usual tribute is unavailable "+ending, demand>0 && m.PayTribute(m.Wallet)==null && !m.PayTributeInGoods());
            if (ending=="slain") m.ReportFight(0);
            if (ending=="partner")
            {
                m.State.Player.Brand=55;
                Check("a stake needs control", m.Settle(ending,m.Wallet)==null);
                m.State.Firms[Catalog.Firms.First().Id].Owned=501;
                m.State.Player.Brand=54;
                Check("a stake needs reputation", m.Settle(ending,m.Wallet)==null);
                m.State.Player.Brand=55;
                Check("a stake at 55 and control", m.Settle(ending,0)==0);
            }
            if (ending=="buyout") Check("buyout for the full sum", m.Settle(ending,demand-1)==null && m.Settle(ending,demand)==demand);
            Check("finale "+ending, m.Saga.Ending==ending && m.Saga.Arc==null && m.CollectSpoils().Letters.Contains("zlatozub."+ending));
        }
        foreach (var boss in new[]{"stuzha","gorislav"})
        {
            var m=Arc(boss);
            Farm(m);
            m.Deposit("60",200);
            m.Deposit("276",500);
            Until(m,3);
            m.Wallet=100;
            var hit=Day(m).Raid!;
            Check("repairs within the wallet "+boss, hit.GoldLost==(boss=="gorislav"?18:0));
            if (boss=="stuzha") Check("only perishables freeze", hit.Goods.ContainsKey("276") && !hit.Goods.ContainsKey("60"));
            var p=m.State.Player;
            Check("breakdowns "+boss, hit.PlantDays==3 && hit.Broken.Count==(boss=="stuzha"?3:1) && p.Plants.Count==2 && p.Diner.Level==1);
            Until(m,5);
            m.ReportFight(0);
            bool stopped=true;
            while (m.State.Day<=4+hit.PlantDays)
            {
                stopped &= p.Plants.All(x=>(x.LastMade==0)==hit.Broken.Contains(x.Id)) && (p.Diner.Guests==0)==hit.Broken.Contains("diner");
                Day(m);
            }
            Check("downtime lasts exactly as long as the breakdown "+boss, stopped);
            Check("auto repair "+boss, m.Saga.Down.Count==0 && p.Plants.All(x=>x.LastMade>0) && p.Diner.Guests>0);
        }
        foreach (int wallet in new[]{0,1000,100_000_000})
        {
            var m=Arc();
            var a=m.Saga.Arc!;
            bool bounded=true;
            foreach (var raid in a.Raids)
            {
                Until(m,raid.Day);
                m.Wallet=wallet;
                var hit=Day(m).Raid!;
                bounded &= hit.GoldLost>=0 && hit.GoldLost<=Math.Min(400000,.18*wallet) && hit.CropShare==0 && hit.Broken.Count==0;
            }
            Check("theft cap at wallet "+wallet,bounded);
        }
        {
            var m=Arc();
            Farm(m);
            m.Deposit("60",500);
            m.SetInsurance("joja");
            Until(m,6);
            m.Haggle();
            m.ReportFight(.35);
            m.ReportScene(.7);
            var copy=Load(goods,Save(m.State));
            copy.Wallet=m.Wallet;
            bool same=true;
            for (int i=0;i<20;i++) same &= Save(Day(m))==Save(Day(copy)) && m.Wallet==copy.Wallet;
            Check("JSON mid-chapter keeps reports, money and state", same && Save(m.State)==Save(copy.State));
        }
        {
            var a=Fresh(goods);
            var b=Fresh(goods);
            Farm(a);
            Farm(b);
            bool equal=true;
            for (int i=0;i<112;i++) equal &= Save(Day(a))==Save(Day(b));
            Check("one seed, one story", equal && a.Saga.Chronicle.Count>0 && Save(a.State)==Save(b.State));
            var off=Fresh(goods,threats:0);
            Farm(off);
            var initial=Save(off.Saga);
            Until(off,112);
            Check("Threats=0 turns calamities off", Save(off.Saga)==initial);
            var active=Arc();
            Farm(active);
            active.UpgradeDefense("guards",active.Wallet);
            Until(active,4);
            int stolen=active.Saga.Arc!.Hoard.Gold;
            active.Saga.Down["diner"]=9;
            off=Load(goods,Save(active.State),0);
            off.Wallet=active.Wallet;
            var first=Day(off);
            Check("turning off removes downtime and the event, the loot is kept", off.State.Player.Diner.Guests>0
                && off.Saga.Arc==null && off.Record("mytar").Hoard.Gold==stolen && stolen>0
                && !off.State.Events.Any(e=>e.Kind.StartsWith("saga-")));
            bool quiet=first.Upkeep==0 && first.Raid==null;
            for(int i=0;i<15;i++) { var r=Day(off); quiet &= r.Raid==null && r.Upkeep==0 && r.Saga.Count==0; }
            Check("turning off mid-chapter cancels raids and costs",quiet);
        }
    }
}
