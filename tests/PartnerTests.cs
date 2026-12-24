// Several companies on one market: the partners (rules) and partnerbots (a long four-player game) parts.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ValleyExchange.Core;

static class PartnerTests
{
    const long A = 1111111111111, B = -2222222222222;
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    public static bool Run(string part, List<GoodDef> goods, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        if (part == "partners") { Rules(goods, Check); return true; }
        if (part == "partnerbots") { Bots(goods, Check); return true; }
        return false;
    }

    static Market New(List<GoodDef> goods, int seed = 5, bool own = true, bool threats = false, bool taxes = false, params long[] guests)
    {
        var m = Market.Create(goods, seed, 30, new MarketSettings { Threats = threats ? 1 : 0, Taxes = taxes, Events = false }); m.Enlist(guests, own); return m;
    }
    static T By<T>(Market m, long who, Func<T> act) => m.As(who, act);
    /// <summary>A ledger as in the game: charges, credits and hands out what's due to others.</summary>
    sealed class Bank
    {
        public readonly Dictionary<long, long> Gold = new(); readonly Market m; public Bank(Market m, long gold, params long[] who) { this.m = m; foreach (long w in who) this.Gold[w] = gold; }
        public int Purse(long w) => (int)Math.Min(int.MaxValue / 2, this.Gold[w]);
        public bool Pay(long w, Func<int, int?> deal) { int? cost = By(this.m, w, () => deal(this.Purse(w))); if (cost is { } c) this.Gold[w] -= c; this.Rest(); return cost != null; }
        public bool Earn(long w, Func<int?> deal) { int? got = By(this.m, w, deal); if (got is { } g) this.Gold[w] += g; this.Rest(); return got != null; }
        public void Rest() { foreach (var (who, gold, _) in this.m.TakePayouts()) this.Gold[who] += gold; }
        public void Night(Func<long, IReadOnlyCollection<string>> goods) { foreach (long w in this.Gold.Keys) By(this.m, w, () => this.m.Wallet = this.Purse(w)); foreach (var (id, r) in this.m.AdvanceDay(goods).Firms) this.Gold[id] = Math.Max(0, this.Gold[id] + r.Money); }
        public long Sum => this.Gold.Values.Sum();
    }

    static void Rules(List<GoodDef> goods, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info); string wheat = goods.Where(g => !g.Flavored && g.Sector == Sector.Vegetables).OrderBy(g => g.BasePrice).ElementAt(3).Id;
        IReadOnlyCollection<string> None(long _) => Array.Empty<string>();
        {   // Whose it is.
            var m = New(goods, guests: new[] { A, B }); m.State.Player.Brand = 10; m.State.Partners[A].Brand = 20;
            Check("each sees their own company", m.Me.Brand == 10 && By(m, A, () => m.Me.Brand) == 20 && By(m, B, () => m.Me.Brand) == 0); Check("unknown number means the main company", By(m, 77, () => m.Me) == m.State.Player); Check("after someone else's call the owner is the same", m.Actor == 0);
            try { By<int>(m, A, () => throw new InvalidOperationException()); } catch (InvalidOperationException) { } Check("and after an error too", m.Actor == 0);
            Check("everyone has their own family", By(m, A, () => m.Family) != m.Family && By(m, A, () => m.Family) != By(m, B, () => m.Family));
            var one = New(goods, own: false, guests: new[] { A }); Check("shared ledger: one company, but two families", !one.Rivals && one.Company && By(one, A, () => one.Me) == one.Me && By(one, A, () => one.Family) != one.Family);
        }
        {   // The market is shared.
            var m = New(goods, guests: new[] { A }); double before = m.PriceOf(wheat), v = m.DepthOf(wheat) * 4; By<object?>(m, A, () => { m.RecordSale(wheat, v, v, 0); return null; }); Check("a neighbor dumped a batch and the price fell for me too", m.PriceOf(wheat) < before * .85, $"{before:0.00} → {m.PriceOf(wheat):0.00}");
            Check("big batches show up in the feed", m.Board.Feed is { Count: 1 } f && f[0].Key == "sale" && f[0].Who == A && f[0].Share > .15);
            for (int i = 0; i < 20; i++) { By<object?>(m, A, () => { m.RecordSale(wheat, v / 4, v / 4, 0); return null; }); m.RecordSale(wheat, v / 8, v / 8, 0); m.AdvanceDay(None); }
            double mine = m.FlowOf(wheat), theirs = By(m, A, () => m.FlowOf(wheat)); Check("everyone has their own market shares", theirs > mine * 1.7 && theirs < mine * 2.3 && Math.Abs(mine + theirs - m.State.Goods[wheat].PlayerFlow) < 1e-6, $"{mine:0.00} and {theirs:0.00}");
            var shares = m.Shares(wheat); Check("the shares include neighbors and add up to 100%", shares.Any(s => s.Firm == "neighbors") && Math.Abs(shares.Sum(s => s.Share) - 1) < 1e-9);
            var alone = New(goods); Check("in single player there are no neighbors in the shares", alone.Shares(wheat).All(s => s.Firm != "neighbors")); double d0 = alone.DepthOf(wheat); alone.State.Guests = 2; Check("with two guests the market is 30% deeper", Math.Abs(alone.DepthOf(wheat) / d0 - 1.3) < 1e-9);
        }
        {   // Shares.
            var m = New(goods, guests: new[] { A }); string f = Catalog.Firms[0].Id; int rich = int.MaxValue / 2;
            Check("both buy the same plant", m.TradeShares(f, 400, rich) != null && By(m, A, () => m.TradeShares(f, 550, rich)) != null && m.Owned(f) == 400 && By(m, A, () => m.Owned(f)) == 550 && m.FreeShares(f) == 50);
            Check("you can't sell more than a thousand", m.TradeShares(f, 60, rich) == null && m.TradeShares(f, 50, rich) != null); Check("whoever has more than half is in charge", m.BossOf(f) == A && !m.SetPolicy(f, FirmPolicy.Expand) && By(m, A, () => m.SetPolicy(f, FirmPolicy.Expand)));
            Check("another's vote doesn't move the policy", m.TradeShares(f, -10, 0) != null && m.State.Firms[f].Policy == FirmPolicy.Expand); By(m, A, () => m.TradeShares(f, -100, 0)); Check("control is lost, the policy is normal", m.BossOf(f) == null && m.State.Firms[f].Policy == FirmPolicy.Normal && m.Board.Feed.Any(n => n.Key == "control-lost" && n.Who == A));
            m.State.Firms[f].SeasonProfit = 0; foreach (var x in m.State.Firms.Values) x.SeasonProfit = 100_000; while ((m.State.Day + 1) % 28 != 0) { foreach (var x in m.State.Firms.Values) x.SeasonProfit = 100_000; m.AdvanceDay(None); }
            var (firms, _) = m.AdvanceDay(None); int d1 = firms[0].Dividends.Sum(d => d.Amount), d2 = firms[A].Dividends.Sum(d => d.Amount); Check("dividends go to each by their stake", d1 > 0 && Math.Abs((double)d2 / d1 - 450.0 / 440) < .01, $"{d1} and {d2}");
        }
        {   // Listing board: nothing appears or vanishes.
            var m = New(goods, guests: new[] { A }); var bank = new Bank(m, 100_000, 0, A); m.State.Player.DepotLevel = 1; m.State.Partners[A].DepotLevel = 1; m.Deposit(wheat, 100); int price = m.Goods[wheat].BasePrice;
            Check("the goods go into escrow", bank.Pay(0, w => m.PostListing(true, wheat, 60, price, w)) && m.Lot(wheat)!.Count == 40 && bank.Gold[0] == 100_000); int id = m.Board.Listings[0].Id;
            Check("you can't buy your own", !bank.Pay(0, w => -m.TakeListing(id, 1, w))); long sum = bank.Sum; Check("a neighbor bought part", bank.Earn(A, () => m.TakeListing(id, 25, bank.Purse(A))) && By(m, A, () => m.Lot(wheat))!.Count == 25 && m.Board.Listings[0].Count == 35, $"fee {sum - bank.Sum}");
            Check("the fee is two percent", sum - bank.Sum == (int)Math.Ceiling(25 * price * .02)); Check("the rest went back to its owners", bank.Earn(0, () => m.DropListing(id)) && m.Lot(wheat) is { Count: 75, Own: 75 });
            Check("purchase against a deposit", bank.Pay(A, w => m.PostListing(false, wheat, 50, price, w)) && bank.Gold[A] == 100_000 - 75 * price); id = m.Board.Listings[0].Id; Check("sold to a neighbor from the depot", bank.Earn(0, () => m.TakeListing(id, 50, 0)) && m.Lot(wheat)!.Count == 25 && By(m, A, () => m.Lot(wheat))!.Count == 75 && m.Board.Listings.Count == 0);
            bank.Pay(A, w => m.PostListing(false, wheat, 10, price, w)); long was = bank.Gold[A]; int upkeep = 0; for (int i = 0; i < 9; i++) bank.Night(None); Check("the term expired and the money came back", m.Board.Listings.Count == 0 && bank.Gold[A] == was + 10 * price - upkeep, $"{was} → {bank.Gold[A]}");
            Check("no buying on credit", !bank.Pay(A, w => m.PostListing(false, wheat, 1000, price * 9, w))); Check("you can't remove someone else's listing", bank.Pay(0, w => m.PostListing(true, wheat, 1, price, w)) && !bank.Earn(A, () => m.DropListing(m.Board.Listings[0].Id)));
            var solo = New(goods, own: false, guests: new[] { A }); solo.State.Player.DepotLevel = 1; solo.Deposit(wheat, 10); Check("with a shared ledger there is no board", solo.PostListing(true, wheat, 1, price, 1000) == null);
        }
        {   // Shared contract and tender.
            JointDeal Deal(Market m, bool tender, int n) => m.Board.Deal = new JointDeal { Id = 900, Tender = tender, Good = wheat, Buyer = Catalog.Buyers[0], Quantity = n, Factor = 1.2, Start = m.State.Day, Due = m.State.Day + 5, Crew = 2 };
            var m = New(goods, guests: new[] { A }); var bank = new Bank(m, 0, 0, A); int price = m.Goods[wheat].BasePrice; var d = Deal(m, false, 100); double worth = m.DealValue(d); int prize = m.DealPrize(d, true);
            Check("delivered and got paid at once", bank.Earn(0, () => m.GiveToDeal(900, 40, 40 * price)) && bank.Gold[0] == (int)Math.Round(40 * price * 1.2)); Check("no more than needed is taken", !bank.Earn(A, () => m.GiveToDeal(900, 61, 61 * price))); Check("someone else's number doesn't pass", !bank.Earn(A, () => m.GiveToDeal(901, 1, price)));
            bank.Earn(A, () => m.GiveToDeal(900, 60, 60 * price)); Check("filled by two, big bonus by contribution", m.Board.Deal == null && Math.Abs(bank.Sum - worth - prize) <= 3 && m.Board.Feed[0].Key == "deal-all" && bank.Gold[A] > bank.Gold[0], $"pay {worth:0}, bonus {prize}");
            bank = new Bank(m, 0, 0, A); d = Deal(m, false, 100); prize = m.DealPrize(d, false); bank.Earn(A, () => m.GiveToDeal(900, 95, 95 * price)); bank.Earn(0, () => m.GiveToDeal(900, 5, 5 * price)); Check("one slacked off, the bonus is normal", m.Board.Feed[0].Key == "deal-done" && Math.Abs(bank.Sum - worth - prize) <= 3);
            bank = new Bank(m, 0, 0, A); d = Deal(m, true, 50); prize = m.DealPrize(d, false); bank.Earn(0, () => m.GiveToDeal(900, 45, 45 * price)); bank.Earn(A, () => m.GiveToDeal(900, 50, 50 * price)); Check("the tender goes to whoever delivers everything first", m.Board.Deal == null && bank.Gold[A] == (int)Math.Round(50 * price * 1.2) + prize && m.Board.Feed[0] is { Key: "tender-win", Who: A });
            bank = new Bank(m, 0, 0, A); d = Deal(m, true, 50); prize = m.DealPrize(d, false); bank.Earn(0, () => m.GiveToDeal(900, 30, 30 * price)); bank.Earn(A, () => m.GiveToDeal(900, 28, 28 * price)); long had = bank.Gold[0]; for (int i = 0; i < 6; i++) bank.Night(None); Check("at the deadline the bigger contribution wins", m.Board.Deal == null && bank.Gold[0] == had + prize && m.Board.Feed.Any(n => n.Key == "tender-win" && n.Who == 0));
            m = New(goods, own: false, guests: new[] { A }); bank = new Bank(m, 0, 0, A); Deal(m, false, 10); By(m, A, () => m.GiveToDeal(900, 10, 10 * price)); Check("with a shared ledger contributions are counted per person", m.Board.Feed[0].Key == "deal-done" && m.TakePayouts() is { Count: 1 } p && p[0].Who == A);
            int seen = 0, days = 0; m = New(goods, guests: new[] { A }); bank = new Bank(m, 0, 0, A); for (; days < 224; days++) { bool had2 = m.Board.Deal != null; bank.Night(_ => new[] { wheat }); if (!had2 && m.Board.Deal != null) seen++; } Check("shop matters come once every one to three weeks", seen is >= 9 and <= 25, $"{seen} for {days} d.");
            m = New(goods, guests: new[] { A }); m.Away.Add(A); for (int i = 0; i < 60; i++) m.AdvanceDay(_ => new[] { wheat }); Check("while there is only one owner there are no shared matters", m.Board.Deal == null && m.Crew == 1);
        }
        {   // Away: the business goes on, deadlines wait.
            var m = New(goods, taxes: true, guests: new[] { A }); var p = m.State.Partners[A]; p.Contracts.Add(new Contract { Id = 5, Good = wheat, Quantity = 50, Factor = 1, Due = m.State.Day + 2, Term = 2 }); p.Tax.Bill = new TaxBill { Profit = 9000, Due = 900, Deadline = m.State.Day + 2 }; p.Tax.Heat = 95; p.RevenueTotal = 1e6; p.DepotLevel = 1; m.Away.Add(A);
            for (int i = 0; i < 20; i++) m.AdvanceDay(None); Check("while a player is away the order isn't failed", p.Contracts.Count == 1 && p.ContractsFailed == 0 && p.Contracts[0].Due == m.State.Day + 2); Check("the bill waits, no audit comes", p.Tax.Bill?.Deadline == m.State.Day + 2 && p.Tax.Audit == null); m.Away.Clear(); for (int i = 0; i < 4; i++) m.AdvanceDay(None); Check("they're back, the clock is running", p.ContractsFailed == 1 && p.Tax.Bill == null && p.Tax.Hidden > 0);
        }
        {   // A dragon for two.
            var m = New(goods, threats: true, guests: new[] { A }); var bank = new Bank(m, 200_000, 0, A); foreach (var p in new[] { m.State.Player, m.State.Partners[A] }) { p.DepotLevel = 2; p.RevenueTotal = 1e6; } m.Deposit(wheat, 300); By(m, A, () => m.Deposit(wheat, 600)); foreach (long w in new[] { 0, A }) By(m, w, () => m.Wallet = 200_000);
            Check("strength follows total wealth", Math.Abs(m.Estate - m.NetWorth - By(m, A, () => m.NetWorth)) < 1e-6); m.State.Player.Saga.Defense["dogs"] = 1; if (m.DefenseBill == 0) m.State.Player.Saga.Defense[SagaCatalog.Defenses[0].Id] = 1; int one = m.TotalUpkeep, two = By(m, A, () => m.TotalUpkeep); Check("defense upkeep is split by wealth", Math.Abs(one + two - m.DefenseBill) <= 1 && two >= one, $"{one} + {two} = {m.DefenseBill}");
            m.State.Player.Saga.Defense.Clear(); m.BeginArc("mytar", m.State.Day, new DayReport()); var arc = m.Saga.Arc!; for (int i = 0; i < 5; i++) bank.Night(None); Check("the omen is in both chronicles", m.Chronicle.Any(c => c.Key == "omen") && By(m, A, () => m.Chronicle).Any(c => c.Key == "omen")); int raid = m.Chronicle.Count(c => c.Key.StartsWith("raid")), raid2 = By(m, A, () => m.Chronicle).Count(c => c.Key.StartsWith("raid")); Check("the raid hit both companies", raid == 1 && raid2 == 1 && m.HoardOf(arc).Goods.GetValueOrDefault(wheat) > 0 && By(m, A, () => m.HoardOf(arc)).Goods.GetValueOrDefault(wheat) > m.HoardOf(arc).Goods[wheat], $"{m.HoardOf(arc).Goods.GetValueOrDefault(wheat)} and {By(m, A, () => m.HoardOf(arc)).Goods.GetValueOrDefault(wheat)}");
            Check("the demand arrived", arc.Demand > 0, $"{arc.Demand}"); int half = arc.Demand / 2; long g0 = bank.Gold[0], gA = bank.Gold[A]; Check("the contribution is accepted", bank.Pay(0, w => m.Chip(half, w)) && m.DemandLeft == arc.Demand - half && bank.Gold[0] == g0 - half); Check("no haggling after contributing", m.Haggle() == null);
            var wound = JsonSerializer.Deserialize<MarketState>(JsonSerializer.Serialize(m.State, Json), Json)!; var twin = new Market(goods, wound, new MarketSettings { Threats = 1, Events = false }); var hA = By(twin, A, () => twin.HoardOf(twin.Saga.Arc!)); int stolen = hA.Goods[wheat], stock = By(twin, A, () => twin.Lot(wheat)!.Count);
            Check("the neighbor paid the rest and the boss left", bank.Pay(A, w => m.Chip(int.MaxValue, w)) && m.Saga.Arc == null && m.Record("mytar").Paid == 1 && bank.Gold[A] == gA - (arc.Demand - half)); Check("tribute contributions were not returned", m.CollectSpoils().Gold == 0 && By(m, A, () => m.CollectSpoils()) is (0, { Count: 1 }));
            twin.State.Day = twin.Saga.Arc!.LairFrom; twin.ReportFight(0); var s0 = twin.CollectSpoils(); var sA = By(twin, A, () => twin.CollectSpoils()); Check("victory: the contribution came back, each gets their own loot", s0.Gold >= half + arc.Demand / 8 - 1 && By(twin, A, () => twin.Lot(wheat)!.Count) == stock + stolen && s0.Letters.Count == 1 && sA.Letters.Count == 1, $"{s0.Gold} and {sA.Gold}"); Check("the brand grew for both", twin.State.Player.Brand >= 8 && twin.State.Partners[A].Brand >= 8);
        }
        {   // Tip-off.
            var m = New(goods, taxes: true, guests: new[] { A }); double heat = m.State.Partners[A].Tax.Heat; int hits = 0, known = 0, n = 0; for (int i = 0; i < 80; i++) { m.State.Day++; m.State.Player.LastUsed.Clear(); m.State.Partners[A].Tax.Heat = 0; if (m.Snitch(A, 1_000_000) is not { } r) continue; n++; if (r.Worked) hits++; if (r.Caught) known++; if (r.Worked != m.State.Partners[A].Tax.Heat > 0) hits = -999; }
            Check("a tip-off on a neighbor sometimes works, and sometimes the author shows", n == 80 && hits is > 12 and < 50 && known is > 5 and < 50, $"{hits} and {known} of {n}"); Check("you can't report yourself or an empty spot", m.Snitch(0, 1_000_000) == null && m.Snitch(42, 1_000_000) == null); m.State.Partners[A].Tax.BadgeUntil = m.State.Day + 5; m.State.Player.LastUsed.Clear(); var back = m.Snitch(A, 1_000_000); Check("an honest one can't be accused: the letter came back", back is { Worked: false, Caught: true });
            var off = new Market(goods, m.State, new MarketSettings { Taxes = true, Grudges = false }); off.State.Player.LastUsed.Clear(); Check("the host can ban denunciations", off.Snitch(A, 1_000_000) == null);
        }
        {   // Merger.
            var m = New(goods, taxes: true, guests: new[] { A }); var a = m.State.Partners[A]; m.State.Player.DepotLevel = 1; a.DepotLevel = 2; m.Deposit(wheat, 100); By(m, A, () => m.Deposit(wheat, 200)); string f = Catalog.Firms[1].Id; m.TradeShares(f, 300, int.MaxValue / 2); By(m, A, () => m.TradeShares(f, 300, int.MaxValue / 2)); a.Plants.Add(new PlantState { Id = BusinessCatalog.Plants[0].Id, Level = 2 }); m.State.Player.Plants.Add(new PlantState { Id = BusinessCatalog.Plants[0].Id, Level = 1 }); a.Tax.Hidden = 500; a.Contracts.Add(new Contract { Id = 9, Good = wheat, Quantity = 5, Factor = 1, Due = 99 });
            double before = m.Estate; m.Enlist(new[] { A }, false); m.Wallet = m.CollectSpoils().Gold; Check("merger: everything is in one company", !m.Rivals && m.Lot(wheat)!.Count == 300 && m.Owned(f) == 600 && m.PlantOf(BusinessCatalog.Plants[0].Id)!.Level == 2 && m.Tax.Hidden == 500 && m.Me.Contracts.Count == 1 && m.Me.DepotLevel == 2); Check("no value was lost", m.Estate >= before * .99, $"{before:0} → {m.Estate:0}, in money {m.Wallet}"); Check("the guest's family stayed", m.State.Kin.ContainsKey(A)); m.Enlist(Array.Empty<long>(), false); Check("left for good, no family", m.State.Kin.Count == 0);
        }
        {   // Rough edges: split screen, a tender after merging wallets, a removed mod, threats switched off mid-chapter.
            var m = New(goods, taxes: true, guests: new[] { A }); m.State.Partners[A].DepotLevel = 1; By(m, A, () => m.Deposit(wheat, 90)); m.State.Kin[A].Trust = 2;
            m.Enlist(Array.Empty<long>(), true, new[] { A }); Check("a second player on the same screen keeps the company and the family", m.State.Partners.ContainsKey(A) && m.State.Kin[A].Trust == 2 && By(m, A, () => m.Lot(wheat)!.Count) == 90);
            m.Enlist(Array.Empty<long>(), true, new[] { B }); Check("nothing is set up for those who never traded", !m.State.Partners.ContainsKey(B) && !m.State.Kin.ContainsKey(B)); Check("whoever left for good is merged", !m.Rivals && m.Lot(wheat)!.Count == 90);

            m = New(goods, guests: new[] { A }); m.Board.Deal = new JointDeal { Id = 1, Tender = true, Good = wheat, Quantity = 100, Factor = 1, Due = m.State.Day + 9, Crew = 2 }; m.Enlist(new[] { A }, false); Check("one company has no tender to race in", m.Board.Deal is null && m.TakePayouts().Count == 0);
            m = New(goods, guests: new[] { A }); m.Board.Listings.Add(new Listing { Id = 1, Who = A, Good = wheat, Count = 10, Price = 50, End = m.State.Day + 5 }); m.Enlist(Array.Empty<long>(), true); Check("money held for someone who left goes to the farm", m.TakePayouts().SequenceEqual(new[] { (0L, 500, 0) }));
            m = New(goods, guests: new[] { A }); m.State.Player.DepotLevel = 1; m.Board.Listings.Add(new Listing { Id = 1, Good = wheat, Count = 10, Price = 50, End = m.State.Day + 5 }); m.Board.Listings.Add(new Listing { Id = 2, Sell = true, Good = wheat, Count = 7, Own = 7, Price = 50, End = m.State.Day + 5 });
            m.Enlist(Array.Empty<long>(), true); Check("nobody to trade with: the farm's own notices come back", m.Board.Listings.Count == 0 && m.Lot(wheat) is { Count: 7, Own: 7 } && m.TakePayouts().SequenceEqual(new[] { (0L, 500, 0) }));

            m = New(goods, guests: new[] { A }); m.State.Partners[A].DepotLevel = 1; m.State.Partners[A].Stranded["gone"] = new DepotLot { Count = 3, Own = 3 };
            m.Board.Listings.Add(new Listing { Id = 1, Who = A, Sell = true, Good = "gone", Count = 7, Own = 7, Price = 50, End = m.State.Day + 1 }); m.Board.Deal = new JointDeal { Id = 2, Good = "gone", Quantity = 10, Crew = 2, Due = m.State.Day + 5 };
            var less = new Market(goods, m.State, new MarketSettings { Events = false }); less.AdvanceDay(_ => new[] { wheat }); less.AdvanceDay(_ => new[] { wheat }); Check("goods of a removed mod wait for it, listings and all", less.Board.Listings.Count == 0 && less.Board.Deal?.Good != "gone" && less.State.Partners[A].Stranded["gone"] is { Count: 10, Own: 10 } && !less.State.Partners[A].Depot.ContainsKey("gone"));

            m = New(goods, threats: true, guests: new[] { A }); m.Saga.Arc = new ArcState { Boss = "mytar", Start = m.State.Day, Demand = 10_000 }; m.Chip(3_000, 9_000); By(m, A, () => m.Chip(2_000, 9_000));
            var calm = new Market(goods, m.State, new MarketSettings { Threats = 0, Events = false }); var reports = calm.AdvanceDay(_ => new[] { wheat }).Firms; Check("threats switched off: contributions come back", calm.Saga.Arc is null && reports[0].Money >= 3_000 && reports[A].Money >= 2_000, $"{reports[0].Money} and {reports[A].Money}"); Check("and they aren't earnings", reports[0].Returned >= 3_000 && reports[A].Returned >= 2_000, $"{reports[0].Returned} and {reports[A].Returned}");
        }
        {   // Old save and forwarding.
            var m = New(goods, threats: true, taxes: true, guests: new[] { A, B }); for (int i = 0; i < 40; i++) m.AdvanceDay(_ => new[] { wheat }); string text = JsonSerializer.Serialize(m.State, Json); var copy = new Market(goods, JsonSerializer.Deserialize<MarketState>(text, Json)!, new MarketSettings { Threats = 1, Taxes = true, Events = false }); Check("the guest has the same copy", JsonSerializer.Serialize(copy.State, Json) == text, $"{text.Length / 1024} KB");
            m.AdvanceDay(_ => new[] { wheat }); copy.AdvanceDay(_ => new[] { wheat }); Check("and it lives the same way", JsonSerializer.Serialize(copy.State, Json) == JsonSerializer.Serialize(m.State, Json));
            var old = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(New(goods).State, Json))!; foreach (string k in new[] { "Partners", "Kin", "Guests", "Purses", "Board" }) old.Remove(k); var back = new Market(goods, JsonSerializer.Deserialize<MarketState>(JsonSerializer.Serialize(old), Json)!, new MarketSettings { Threats = 1, Taxes = true }); back.AdvanceDay(new[] { wheat }); Check("an old save opens", !back.Rivals && !back.Company);
        }
        {   // Everything called by a message is called by name and survives JSON.
            var deals = typeof(Market).GetMethods().Where(x => x.GetCustomAttributes(typeof(DealAttribute), false).Length > 0).ToList(); Check("deal names don't repeat", deals.Select(x => x.Name).Distinct().Count() == deals.Count, $"{deals.Count}"); var odd = deals.SelectMany(x => x.GetParameters()).Where(p => !(p.ParameterType.IsPrimitive || p.ParameterType.IsEnum || p.ParameterType == typeof(string))).Select(p => p.Member.Name + "." + p.Name).ToList(); Check("the arguments are simple", odd.Count == 0, string.Join(", ", odd));
            var paid = deals.Where(x => ((DealAttribute)x.GetCustomAttributes(typeof(DealAttribute), false)[0]).Money != Flow.None).Where(x => x.ReturnType != typeof(int?) && x.ReturnType != typeof(int) && !(Nullable.GetUnderlyingType(x.ReturnType)?.Name.StartsWith("ValueTuple") == true)).Select(x => x.Name).ToList(); Check("paid deals answer with money", paid.Count == 0, string.Join(", ", paid));
        }
    }

    /// <summary>A farm for one, two and four: each hauls their own, invests, fights over shares, trades on the board.</summary>
    static void Bots(List<GoodDef> goods, Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info); var tables = new Dictionary<(int, bool), double>(); var prices = new Dictionary<(int, bool), double>();
        // same: everyone hauls the same thing, otherwise each their own.
        foreach (var (crew, same) in new[] { (1, false), (2, false), (4, false), (4, true) }) System.Threading.Tasks.Parallel.ForEach(new[] { 3, 8 }, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 2 }, seed =>
        {
            var guests = Enumerable.Range(1, crew - 1).Select(i => (long)i * 1_000_003).ToArray(); var cfg = new MarketSettings { Threats = 1, Taxes = true, Events = true }; var m = Market.Create(goods, seed, 0, cfg); m.Enlist(guests, true); m.State.Guests = crew - 1; var all = guests.Prepend(0L).ToArray(); var bank = new Bank(m, 5_000, all); var rng = new Random(seed); string trouble = ""; double got = 0, usual = 0;
            var pool = goods.Where(g => !g.Flavored && g.BasePrice is > 30 and < 400 && g.Sector is Sector.Vegetables or Sector.Fruit or Sector.Artisan or Sector.Animal).OrderBy(g => g.Id, StringComparer.Ordinal).ToList(); IReadOnlyCollection<string> Mine(long w) => Enumerable.Range(0, 6).Select(i => pool[(int)(((same ? 0 : w) % 97 + i * 13 + seed) % pool.Count)].Id).ToHashSet();
            for (int day = 0; day < 336; day++)
            {
                foreach (long w in all)
                {
                    var own = Mine(w).ToList(); string id = own[day % own.Count]; double v = 1_500 + 45 * Math.Min(day, 250); int gold = By(m, w, () => { double f = m.SellFactor(id, v); m.RecordSale(id, v, v * f, 1); if (day >= 112) { got += v * f; usual += v; } return (int)(v * f); }); bank.Gold[w] += gold;
                    if (day % 5 == 0) bank.Pay(w, x => x > 60_000 ? m.UpgradeDepot(x) : null); if (day % 9 == 0) bank.Pay(w, x => x > 60_000 ? m.BuildPlant(BusinessCatalog.Plants[rng.Next(BusinessCatalog.Plants.Length)].Id, x) : null); By<object?>(m, w, () => { foreach (var plant in m.Me.Plants) { var def = BusinessCatalog.Plant(plant.Id); m.SetPlant(plant.Id, "pause", m.LineProfit(def, def.Lines[plant.Line], plant.Level) < 0 ? 1 : 0); } return null; }); /* a loss-making one stays paused*/ if (day % 14 == 0) bank.Pay(w, x => x > 80_000 ? m.Expand(x) : null);
                    if (day % 7 == 1) bank.Earn(w, () => m.TradeShares(Catalog.Firms[rng.Next(Catalog.Firms.Length)].Id, rng.Next(3) == 0 ? -20 : 40, bank.Purse(w) / 4)); bank.Pay(w, x => m.Buy(id, 10, x / 5)); if (day % 3 == 0) bank.Earn(w, () => m.Sell(id, 5)?.Paid);
                    if (m.Board.Deal is { } d && rng.Next(3) == 0) bank.Earn(w, () => { int n = Math.Min(m.DealRoom, 15); return m.GiveToDeal(d.Id, n, (double)n * m.Goods[d.Good].BasePrice); });
                    if (crew > 1 && rng.Next(6) == 0) bank.Pay(w, x => m.PostListing(rng.Next(2) == 0, id, rng.Next(1, 9), Math.Max(1, (int)(m.Goods[id].BasePrice * m.PriceOf(id))), x)); if (m.Board.Listings.Count > 0 && rng.Next(3) == 0) { var l = m.Board.Listings[rng.Next(m.Board.Listings.Count)]; bank.Earn(w, () => m.TakeListing(l.Id, 1 + rng.Next(l.Count), bank.Purse(w))); }
                    if (m.Tax.Bill != null || By(m, w, () => m.Tax.Bill) != null) bank.Pay(w, x => m.File("honest", x)); if (m.Saga.Arc is { Demand: > 0 } arc && arc.Boss != SagaCatalog.Last && day % 2 == 0) bank.Pay(w, x => m.Chip(Math.Min(arc.Demand / crew + 1, x / 3), x));
                    foreach (long h in m.Houses) bank.Gold[h] += By(m, h, () => m.CollectSpoils().Gold);
                }
                bank.Night(Mine); if (day % 40 == 20) { string text = JsonSerializer.Serialize(m.State, Json); m.State.GetType(); if (JsonSerializer.Serialize(JsonSerializer.Deserialize<MarketState>(text, Json), Json) != text) trouble = "round trip"; }
                foreach (var f in Catalog.Firms) if (m.FreeShares(f.Id) < 0) trouble = "more than a thousand shares"; foreach (long w in all) { if (By(m, w, () => m.DepotUsed > m.DepotSize + 400)) trouble = "depot overflowed"; if (By(m, w, () => m.Me.Depot.Values.Any(l => l.Count <= 0 || l.Own < 0 || l.Own > l.Count || l.Cost < -1e-6))) trouble = $"depot corrupted, day {day}"; if (bank.Gold[w] < 0) trouble = "negative cash"; if (!double.IsFinite(By(m, w, () => m.NetWorth))) trouble = "NaN"; }
            }
            double each = all.Average(w => By(m, w, () => { m.Wallet = bank.Purse(w); return m.NetWorth; })); lock (tables) { tables[(crew, same)] = tables.GetValueOrDefault((crew, same)) + each / 2; prices[(crew, same)] = prices.GetValueOrDefault((crew, same)) + got / usual / 2; Check($"game year, players {crew}{(same ? ", one good" : "")}, seed {seed}", trouble == "", trouble != "" ? trouble : $"for each {each / 1000:0}k (money {string.Join("/", all.Select(w => bank.Gold[w] / 1000))}, workshops {string.Join("/", all.Select(w => By(m, w, () => m.Me.Plants.Sum(p => p.Level))))}, revenue {string.Join("/", all.Select(w => By(m, w, () => (int)m.Me.RevenueTotal / 1000)))}, business {string.Join("/", all.Select(w => By(m, w, () => m.Me.BusinessHistory.Sum() / 1000)))}), buyouts {m.Saga.Records.Values.Sum(r => r.Paid)}, held out {m.Saga.Records.Values.Sum(r => r.Stood)}"); }
        });
double solo = tables[(1, false)], two = tables[(2, false)], four = tables[(4, false)], crowd = tables[(4, true)]; string K(double v) => $"{v / 1000:0}k";
        Check("split the goods, each lives no worse than alone", two > solo * .8 && four > solo * .8 && two < solo * 1.3 && four < solo * 1.3, $"{K(solo)}, two players {K(two)}, four players {K(four)}"); double apart = prices[(4, false)], heap = prices[(4, true)]; Check("hauling the same thing lowers the price noticeably, but nobody goes broke", heap < apart * .9 && heap > apart * .5 && crowd < four && crowd > four * .4, $"price {apart:0.00} → {heap:0.00}, wealth {K(four)} → {K(crowd)}; solo price {prices[(1, false)]:0.00}");
    }
}
