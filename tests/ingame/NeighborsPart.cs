// The "Neighbors" tab and screens with several companies. The neighbors are made up: one process, two other heroes put straight into the market. Real game pairs are in other parts.
using System; using System.Collections.Generic; using System.Linq;
using Microsoft.Xna.Framework; using StardewValley;
using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.UI;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    static readonly (int W, int H)[] Wide = { (1280, 720), (1920, 1080) }; const long Anna = 101, Boris = 202;

    static Farmer Guest(long id, string name, bool male, int hair, Color color, string shirt, string? hat)
    {
        var f = new Farmer(new FarmerSprite(male ? "Characters\\Farmer\\farmer_base" : "Characters\\Farmer\\farmer_girl_base"), Vector2.Zero, 1, name, new List<Item>(), male); f.UniqueMultiplayerID = id; f.changeGender(male); f.changeHairStyle(hair); f.changeHairColor(color); f.changeSkinColor(male ? 3 : 1, true);
        f.shirtItem.Value = ItemRegistry.Create<StardewValley.Objects.Clothing>("(S)" + shirt); f.pantsItem.Value = ItemRegistry.Create<StardewValley.Objects.Clothing>("(P)0"); if (hat != null) f.hat.Value = ItemRegistry.Create<StardewValley.Objects.Hat>("(H)" + hat); f.isCustomized.Value = true; Game1.netWorldState.Value.farmhandData[id] = f; return f;
    }

    /// Two other companies with different business: Anna is rich and owns a factory, Boris has just started and isn't in the game today.
    void Settle(Market m, bool own)
    {
        var team = Game1.player.team; team.useSeparateWallets.Value = own; var anna = Guest(Anna, "Анна", false, 17, new Color(190, 90, 40), "1010", null); var boris = Guest(Boris, "Борис-Мельник", true, 3, new Color(60, 40, 30), "1003", "5"); m.Enlist(new[] { Anna, Boris }, own); m.Away.Clear(); m.Away.Add(Boris); Game1.player.Money = 3_000_000; this.Rich(m); if (!own) return;
        team.SetIndividualMoney(anna, 500_000); team.SetIndividualMoney(boris, 9_000);
        m.As(Anna, () => { m.UpgradeDepot(9_000_000); m.UpgradeDepot(9_000_000); m.Deposit("24", 200); m.Deposit("348", 30); m.BuildPlant("brewery", 9_000_000); m.BuildPlant("smelter", 9_000_000); m.UpgradeDiner(9_000_000); m.Me.Brand = 71; m.Me.Level = 2; m.Me.RevenueHistory.AddRange(new[] { 12_000, 9_500, 14_300, 8_000 }); return m.TradeShares("winery", 520, 90_000_000); });
        m.As(Boris, () => { m.UpgradeDepot(9_000_000); m.Me.Brand = 12; m.Me.RevenueHistory.AddRange(new[] { 300, 0, 1_250 }); return m.TradeShares("winery", 90, 9_000_000); });
    }

    static readonly string[] Keys = { "sale", "buy", "control", "control-lost", "expand", "deal-new", "deal-done", "deal-all", "deal-failed", "tender-new", "tender-win", "tender-none", "list-sell", "list-buy", "list-done", "snitch-known", "snitch-secret" };
    static void Gossip(Market m)
    {
        var feed = m.Board.Feed; feed.Clear(); int i = 0; foreach (string key in Keys) foreach (long who in new[] { Anna, 0L, Boris }) { feed.Add(new NeighborNote { Day = m.State.Day - i / 6, Key = key, Who = who, Other = who == Anna ? 0 : Anna, Good = key.StartsWith("control") || key.StartsWith("snitch") || key == "expand" ? "" : new[] { "24", "348", "190" }[i % 3], Firm = key.StartsWith("control") ? "winery" : "", Gold = 1_240 * (i + 1), Count = key == "expand" ? 2 : 35 + i, Share = key == "buy" ? -.12 : .18 }); i++; }
    }
    /// All feed phrases read: the translation exists, the substitutions are in place.
    void Phrases(Board page)
    {
        var say = page.GetType().GetMethod("Phrase", Any)!; var bad = this.Ex.Market.Board.Feed.Select(n => (n, Text: (string)say.Invoke(page, new object[] { n })!)).Where(x => x.Text.Contains("no translation") || x.Text.Contains("{{") || x.Text.Contains("  ") || x.Text.Length < 12).Select(x => $"{x.n.Key}: {x.Text}").ToList(); Check("feed phrases", bad.Count == 0, string.Join(" | ", bad));
    }
    JointDeal Order(Market m, bool tender, int count = 120) => m.Board.Deal = new JointDeal { Id = m.State.NextId++, Tender = tender, Good = "24", Buyer = "sanatorium", Quantity = count, Factor = 1.2, Start = m.State.Day - 2, Due = m.State.Day + 5, Crew = 3, Given = { [Anna] = 46, [Boris] = 9 } };

    IEnumerable<int> NeighborsUi()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; this.market.Open(Tab.Market); Check("alone on the farm: no tab", !TabsOf(this.Screen).Contains(Tab.Neighbors)); Game1.exitActiveMenu(); this.Settle(m, true);
        var page = this.Show(Tab.Neighbors, "who"); Check("the tab appeared", TabsOf(this.Screen).Contains(Tab.Neighbors)); foreach (int w in this.Look("80-who-quiet", page, Wide)) yield return w; var rows = m.Standings(); Check("three companies by wealth", rows.Count == 3 && page.Spots.ContainsKey("house-3") && rows[0].Worth >= rows[1].Worth && rows[1].Worth >= rows[2].Worth, string.Join(", ", rows.Select(r => $"{r.Firm} {r.Worth:0}")));
        Gossip(m); this.Phrases(page); foreach (int w in this.Look("81-who-feed", page, Wide)) yield return w; for (int i = 0; i < 80; i++) this.Screen.receiveScrollWheelAction(-1); foreach (int w in this.Look("82-who-feed-end", page, Wide)) yield return w;

        // No order: alone in the game, too early, any moment now.
        page = this.Show(Tab.Neighbors, "deal"); foreach (int w in this.Look("83-deal-soon", page, Wide)) yield return w; m.Board.LastDeal = m.State.Day - 2; foreach (int w in this.Look("84-deal-wait", page, Wide)) yield return w; m.Away.Add(Anna); m.Board.Feed.Clear(); foreach (int w in this.Look("85-deal-alone", page, Wide)) yield return w; m.Away.Remove(Anna);

        // Contract: empty bag, hand-in from the bag and the depot, the last lot closes the order and hands out the bonus.
        var d = this.Order(m, false); Bag(); m.State.Player.Depot.Remove("24"); foreach (int k in this.Drawn()) yield return k; this.Off(page, "bag"); this.Off(page, "depot"); foreach (int w in this.Look("86-deal-empty", page, Wide)) yield return w;
        Bag(Make("24", 12), Make("24", 5, 2)); m.Deposit("24", 300); foreach (int w in this.Look("87-deal", page, Wide)) yield return w; int money = p.Money, sum = (int)Math.Round(p.Items.Where(i => i != null).Sum(i => (double)this.Ex.PlainPrice(i) * i.Stack) * d.Factor); foreach (int w in this.Tap(page, "bag")) yield return w; Check("delivered from the bag", d.Given[0] == 17 && p.Money - money == sum && this.Ex.CountInBag("24") == 0, $"+{p.Money - money}, expected {sum}, «{page.Toast}»");
        foreach (int w in this.Look("88-deal-given", page, Wide)) yield return w; money = p.Money; int annas = p.team.GetIndividualMoney(Game1.GetPlayer(Anna)), left = m.DealRoom, prize = m.DealPrize(d, false), stock = m.Lot("24")!.Count; int pay = (int)Math.Round(left * (double)m.Goods["24"].BasePrice * d.Factor); foreach (int w in this.Tap(page, "depot")) yield return w;
        int mine = (int)((double)prize * (17 + left) / 120), hers = (int)((double)prize * 46 / 120); Check("the depot closed the order", m.Board.Deal is null && m.Lot("24")!.Count == stock - left, $"delivered {left}"); Check("payment and my bonus", p.Money - money == pay + mine, $"+{p.Money - money}, expected {pay} + {mine}"); Check("Anna's bonus goes to Anna", p.team.GetIndividualMoney(Game1.GetPlayer(Anna)) - annas == hers, $"expected {hers}"); foreach (int w in this.Look("89-deal-done", page, Wide)) yield return w; Game1.exitActiveMenu();
    }

    IEnumerable<int> NeighborsTender()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; this.Settle(m, true); var d = this.Order(m, true, 60); d.Due = m.State.Day + 1; var page = this.Show(Tab.Neighbors, "deal"); Bag(Make("24", 20)); foreach (int w in this.Look("90-tender", page, Wide)) yield return w;
        foreach (int w in this.Tap(page, "bag")) yield return w; Check("in a tender it's everyone for themselves", d.Given[0] == 20 && d.Given[Anna] == 46 && m.DealRoom == 40, $"left {m.DealRoom}"); int money = p.Money, prize = m.DealPrize(d, false), pay = (int)Math.Round(40.0 * m.Goods["24"].BasePrice * d.Factor); foreach (int w in this.Tap(page, "depot")) yield return w; Check("the tender is won", m.Board.Deal is null && p.Money - money == pay + prize && m.Board.Feed[0].Key == "tender-win", $"+{p.Money - money}, expected {pay} + {prize}"); foreach (int w in this.Look("91-tender-won", page, Wide)) yield return w;
        d = this.Order(m, false); m.State.Player.DepotLevel = 0; foreach (int k in this.Drawn()) yield return k; this.Off(page, "depot"); m.State.Player.DepotLevel = 3;

        // While the host's reply is on the way, clicks don't go through, and half a second later that's said.
        var waiting = (System.Collections.IDictionary)typeof(ValleyExchange.Net.Ledger).GetField("waiting", Any)!.GetValue(this.Ex.Ledger)!; Bag(Make("24", 8)); foreach (int k in this.Drawn()) yield return k; Action<string> none = _ => { }; waiting[777] = ValueTuple.Create(none, Game1.currentGameTime.TotalGameTime.TotalSeconds); Check("the ledger is busy", this.Ex.Ledger.Busy); var spot = page.Spots["bag"].Area; this.Screen.receiveLeftClick(spot.Center.X, spot.Center.Y); foreach (int k in this.Drawn()) yield return k; yield return 50; foreach (int k in this.Drawn()) yield return k; Check("it says what we're waiting for", this.Reads(T.Get("wait"))); this.shot = "92-waiting"; yield return 6;
        Check("while waiting, nothing can be clicked", !d.Given.ContainsKey(0) && this.Ex.CountInBag("24") == 8); waiting.Remove(777); foreach (int w in this.Tap(page, "bag")) yield return w; Check("the wait is over and it works", d.Given.GetValueOrDefault(0) == 8); Game1.exitActiveMenu();
    }

    IEnumerable<int> NeighborsBoard()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; this.Settle(m, true); var page = this.Show(Tab.Neighbors, "board"); foreach (int w in this.Look("93-board-empty", page, Wide)) yield return w; int Mine() => m.Board.Listings.Count(l => l.Who == 0);
        // Sale: the good leaves the depot, quantity and price change with buttons.
        int stock = m.Lot("24")!.Count, money = p.Money; foreach (int w in this.Tap(page, "good-24")) yield return w; foreach (int w in this.Tap(page, "count-10")) yield return w; foreach (int w in this.Tap(page, "count-1")) yield return w; foreach (int w in this.Tap(page, "price+10")) yield return w; foreach (int w in this.Tap(page, "post")) yield return w; var post = m.Board.Listings.FirstOrDefault(); int price = (int)Math.Round(m.Goods["24"].BasePrice * m.PriceOf("24") * 1.1);
        Check("listing to sell", post is { Sell: true, Good: "24", Who: 0 } && post.Count == stock - 11 && post.Price == price && m.Lot("24")!.Count == 11 && p.Money == money, post is null ? "no" : $"{post.Count} at {post.Price}, expected {stock - 11} at {price}"); foreach (int w in this.Look("94-board-posted", page, Wide)) yield return w;
        // Buying: money as a deposit, shelves by industry.
        foreach (int w in this.Tap(page, "mode-buy")) yield return w; foreach (int w in this.Look("95-board-buy", page, Wide)) yield return w; foreach (int w in this.Tap(page, "shelf-Fish")) yield return w; foreach (int w in this.Tap(page, "leaf+")) yield return w; foreach (int w in this.Look("96-board-shelf", page, Wide)) yield return w; foreach (int w in this.Tap(page, "shelf-all")) yield return w; money = p.Money; foreach (int w in this.Tap(page, "post")) yield return w; var want = m.Board.Listings[0]; Check("purchase with a deposit", !want.Sell && want.Count == 10 && money - p.Money == want.Count * want.Price, $"-{money - p.Money}");
        money = p.Money; int pledge = want.Count * want.Price; foreach (int w in this.Tap(page, "drop-" + want.Id)) yield return w; Check("the deposit came back", p.Money - money == pledge && Mine() == 1, $"+{p.Money - money}, «{page.Toast}»"); money = p.Money; stock = m.Lot("24")!.Count; int back = post!.Count; foreach (int w in this.Tap(page, "drop-" + post.Id)) yield return w; Check("the goods came back", m.Lot("24")!.Count == stock + back && Mine() == 0 && p.Money == money);

        // Others' listings: buy a part, sell, run into a shortage.
        int? sell = m.As(Anna, () => m.PostListing(true, "348", 20, 380, 0)), buy = m.As(Anna, () => m.PostListing(false, "190", 25, 90, 400_000)); m.As(Boris, () => { m.Deposit("388", 60); return m.PostListing(true, "388", 60, 3, 0); }); Check("the neighbors posted three", sell == 0 && buy == 2_250 && m.Board.Listings.Count == 3, $"{sell} {buy}"); var wine = m.Board.Listings.First(l => l.Good == "348"); var corn = m.Board.Listings.First(l => l.Good == "190");
        foreach (int w in this.Look("97-board-full", page, Wide)) yield return w; foreach (int w in this.Tap(page, "take-" + wine.Id)) yield return w; foreach (int w in this.Look("98-take-buy", page, Wide)) yield return w; foreach (int w in this.Tap(page, "count-10")) yield return w; money = p.Money; int annas = p.team.GetIndividualMoney(Game1.GetPlayer(Anna)), had = m.Lot("348")!.Count; foreach (int w in this.Tap(page, "take")) yield return w;
        Check("ten wines bought", wine.Count == 10 && money - p.Money == 3_800 && m.Lot("348")!.Count == had + 10, $"-{money - p.Money}"); Check("Anna gets it minus the fee", p.team.GetIndividualMoney(Game1.GetPlayer(Anna)) - annas == 3_800 - 76, $"+{p.team.GetIndividualMoney(Game1.GetPlayer(Anna)) - annas}");
        foreach (int w in this.Tap(page, "take-" + corn.Id)) yield return w; foreach (int w in this.Look("99-take-sell", page, Wide)) yield return w; money = p.Money; had = m.Lot("190")!.Count; foreach (int w in this.Tap(page, "take")) yield return w; Check("sold to the neighbor", p.Money - money == 2_250 - 45 && m.Lot("190")!.Count == had - 25 && m.Board.Listings.All(l => l.Id != corn.Id), $"+{p.Money - money}");
        foreach (int w in this.Tap(page, "take-" + wine.Id)) yield return w; p.Money = 100; foreach (int k in this.Drawn()) yield return k; this.Off(page, "take"); p.Money = 3_000_000; foreach (int w in this.Tap(page, "back")) yield return w; Check("back to the form", page.Spots.ContainsKey("post")); for (int i = 0; i < Market.MaxListings; i++) m.PostListing(true, "24", 1, 40, 0); foreach (int k in this.Drawn()) yield return k; this.Off(page, "post"); foreach (int w in this.Look("100-board-many", page, Wide)) yield return w;
        for (int i = 0; i < 20; i++) this.Screen.receiveScrollWheelAction(-1); foreach (int w in this.Look("101-board-end", page, Wide)) yield return w; int depot = m.State.Player.DepotLevel; m.State.Player.DepotLevel = 0; foreach (int w in this.Look("102-board-nodepot", page, Wide)) yield return w; m.State.Player.DepotLevel = depot; Game1.exitActiveMenu();
    }

    IEnumerable<int> NeighborsSnitch()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; this.Settle(m, true); m.State.Partners[Anna].Tax.Hidden = 4_000; m.State.Partners[Anna].Tax.Heat = 60; m.State.Partners[Boris].Tax.BadgeUntil = m.State.Day + 9; m.State.Player.LastUsed.Remove("denounce"); var page = this.Show(Tab.Neighbors, "board"); foreach (int w in this.Tap(page, "letter")) yield return w; foreach (int w in this.Look("103-snitch", page, Wide)) yield return w;
        p.Money = 5; foreach (int k in this.Drawn()) yield return k; this.Off(page, "snitch"); p.Money = 3_000_000; foreach (int w in this.Tap(page, "who-" + Boris)) yield return w; int money = p.Money, cost = m.DealCost("denounce"); double brand = m.State.Player.Brand; foreach (int w in this.Tap(page, "snitch", true)) yield return w;
        Check("the letter came back to the honest one", money - p.Money == cost && brand - m.State.Player.Brand == 5 && m.Board.Feed[0] is { Key: "snitch-known", Who: 0, Other: Boris }, $"-{money - p.Money}, «{page.Toast}»"); foreach (int w in this.Look("104-snitch-caught", page, Wide)) yield return w; foreach (int w in this.Tap(page, "letter")) yield return w; this.Off(page, "snitch"); foreach (int w in this.Look("105-snitch-wait", page, Wide)) yield return w;
        // Without taxes there's nowhere to write, but the board stays.
        var cfg = typeof(Market).GetField("cfg", Any)!.GetValue(m)!; cfg.GetType().GetField("Taxes")!.SetValue(cfg, false); foreach (int k in this.Drawn()) yield return k; Check("without taxes there is no letter", !page.Spots.ContainsKey("letter") && page.Spots.ContainsKey("post")); cfg.GetType().GetField("Taxes")!.SetValue(cfg, true); Game1.exitActiveMenu();

        // A neighbor the game doesn't remember doesn't crash the screens.
        m.Enlist(new[] { Anna, Boris, 303L }, true); page = this.Show(Tab.Neighbors, "who"); Gossip(m); m.Board.Feed.Insert(0, new NeighborNote { Day = m.State.Day, Key = "sale", Who = 303, Good = "24", Gold = 900, Share = .1 }); foreach (int w in this.Look("106-unknown", page, Wide)) yield return w; this.Order(m, false).Given[303] = 4; foreach (int w in this.Tap(page, "sub-deal")) yield return w; foreach (int w in this.Look("107-unknown-deal", page, Wide)) yield return w; m.Enlist(new[] { Anna, Boris }, true); Game1.exitActiveMenu();

        // One company for all: no table or board, people's contributions are there.
        m.Enlist(Array.Empty<long>(), false); m.Board.Feed.Clear(); this.Settle(m, false); page = this.Show(Tab.Neighbors, "who"); foreach (int w in this.Look("108-one-firm", page, Wide)) yield return w; Check("no board", !page.Spots.ContainsKey("sub-board") && !m.Rivals && m.Company); this.Order(m, false); Gossip(m); foreach (int w in this.Look("109-one-firm-deal", page, Wide)) yield return w; foreach (int w in this.Tap(page, "sub-deal")) yield return w; foreach (int w in this.Look("110-one-deal", page, Wide)) yield return w; Game1.exitActiveMenu();
    }

    /// Old screens when there are several companies: pooling, shared defense, shares, market shares, others' ads.
    IEnumerable<int> NeighborsOld()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; this.Settle(m, true); this.Begin(m, "gorislav", 6); var arc = m.Saga.Arc!; arc.Demand = 20_001; arc.DemandDay = m.State.Day - 1; var page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Look("111-pool", page, Wide)) yield return w; Check("the old tribute buttons are gone", !page.Spots.ContainsKey("pay"));
        int money = p.Money; foreach (int w in this.Tap(page, "quarter")) yield return w; Check("put in a quarter", arc.Chips.GetValueOrDefault(0) == 5_001 && money - p.Money == 5_001 && m.DemandLeft == 15_000, $"-{money - p.Money}"); this.Off(page, "haggle"); m.As(Anna, () => m.Chip(7_000, 500_000)); foreach (int w in this.Look("112-pool-two", page, Wide)) yield return w;
        p.Money = 100; foreach (int k in this.Drawn()) yield return k; this.Off(page, "rest"); p.Money = 3_000_000; money = p.Money; foreach (int w in this.Tap(page, "rest", true)) yield return w; Check("the tribute covered the rest", m.Saga.Arc is null && money - p.Money == 8_000 && m.Record("gorislav").Paid == 1, $"-{money - p.Money}, «{page.Toast}»");
        this.Begin(m, "zlatozub", 7); arc = m.Saga.Arc!; arc.Demand = 240_000; arc.DemandDay = m.State.Day - 3; foreach (int w in this.Look("113-pool-last", page, Wide)) yield return w; money = p.Money; m.As(Anna, () => m.Chip(200_000, 500_000)); foreach (int w in this.Tap(page, "buyout", true)) yield return w; Check("the contract is bought out together", m.Saga.Ending == "buyout" && money - p.Money == 40_000, $"-{money - p.Money}"); m.State.Events.Clear();
        foreach (string id in new[] { "guards", "walls", "scouts" }) m.UpgradeDefense(id, 9_000_000); page = this.Show(Tab.Saga, "defense"); foreach (int w in this.Look("114-defense", page, Wide)) yield return w; Check("defense shares add up", Math.Abs(m.Houses.Sum(id => m.As(id, () => m.Part)) - 1) < 1e-9 && m.DefenseBill > 0, $"{m.DefenseBill}, mine {m.Part:P0}"); Game1.exitActiveMenu();

        // Shares: Anna owns the factory, Boris has a little, you can't buy more than what's free.
        m.As(Anna, () => m.Advertise(Sector.Artisan, 0, 900_000)); m.State.Goods["24"].PlayerFlow += 3; m.State.Partners[Anna].Flow["24"] = 2; m.RecordSale("24", 3_000, 2_700, 0); Check("Anna owns the factory", m.BossOf("winery") == Anna && m.FreeShares("winery") == 390, $"free {m.FreeShares("winery")}");
        this.market.Open(Tab.Firms); foreach (int w in this.Press("Винный дом Зузу")) yield return w; foreach (int w in this.Look("115-firms", null, Wide)) yield return w; Check("you can see whose factory it is", this.Reads("Анна"));
        this.market.Open(Tab.Company); var company = ((Dictionary<Tab, Page>)typeof(ExchangeMenu).GetField("pages", Any)!.GetValue(this.Screen)!)[Tab.Company]; company.GetType().GetField("sector", Any)!.SetValue(company, Sector.Artisan); foreach (int w in this.Look("116-company", null, Wide)) yield return w; int ads = m.State.Player.Ads.Count; foreach (int k in this.Drawn()) yield return k; Check("someone else's ads can't be outbid", this.Reads("Анна") && !this.Reads("++") && this.ButtonAt("Листовки") is null && m.Advertise(Sector.Artisan, 0, 1_000_000) is null && m.State.Player.Ads.Count == ads);
        company.GetType().GetField("sector", Any)!.SetValue(company, Sector.Vegetables); foreach (int k in this.Drawn()) yield return k; Check("in a free industry ads are for sale", this.ButtonAt("Листовки") != null);
        this.market.Open(Tab.Market); this.Screen.ShowGood("24"); foreach (int w in this.Press("График")) yield return w; foreach (int w in this.Look("117-market", null, Wide)) yield return w; Check("neighbors are in the market shares", this.Reads(T.Firm("neighbors")) && this.Reads(T.Get("you"))); Game1.exitActiveMenu();
    }

    IEnumerable<int> NeighborsEn()
    {
        Watch(); foreach (int w in this.Start()) yield return w; LocalizedContentManager.CurrentLanguageCode = LocalizedContentManager.LanguageCode.en; yield return 30; var m = this.Ex.Market; Game1.player.Name = "Robin"; this.Settle(m, true); Game1.GetPlayer(Anna).Name = "Anna"; Game1.GetPlayer(Boris).Name = "Boris the Miller"; Gossip(m); Bag(Make("24", 12)); Check("the translation switched", T.Get("near.today") == "today"); var page = this.Show(Tab.Neighbors, "who"); this.Phrases(page); foreach (int w in this.Look("120-en-who", page, Wide)) yield return w;
        page = this.Show(Tab.Neighbors, "deal"); foreach (int w in this.Look("121-en-none", page, Wide)) yield return w; this.Order(m, false); foreach (int w in this.Look("122-en-deal", page, Wide)) yield return w; this.Order(m, true); foreach (int w in this.Look("123-en-tender", page, Wide)) yield return w; m.Board.Deal = null; page = this.Show(Tab.Neighbors, "board"); foreach (int w in this.Look("124-en-board", page, Wide)) yield return w;
        m.As(Anna, () => m.PostListing(true, "348", 20, 380, 0)); m.As(Anna, () => m.PostListing(false, "190", 25, 90, 400_000)); m.PostListing(true, "24", 40, 33, 0); foreach (int w in this.Tap(page, "mode-buy")) yield return w; foreach (int w in this.Look("125-en-buy", page, Wide)) yield return w; foreach (int w in this.Tap(page, "take-" + m.Board.Listings.First(l => l.Good == "348").Id)) yield return w; foreach (int w in this.Look("126-en-take", page, Wide)) yield return w; foreach (int w in this.Tap(page, "letter")) yield return w; foreach (int w in this.Look("127-en-snitch", page, Wide)) yield return w;
        this.Begin(m, "gorislav", 6); m.Saga.Arc!.Demand = 20_001; m.Saga.Arc.DemandDay = m.State.Day - 1; m.Chip(5_001, 90_000); page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Look("128-en-pool", page, Wide)) yield return w; m.Saga.Arc = null; page = this.Show(Tab.Saga, "defense"); foreach (int w in this.Look("129-en-defense", page, Wide)) yield return w; this.market.Open(Tab.Firms); foreach (int w in this.Look("130-en-firms", null, Wide)) yield return w; Game1.exitActiveMenu();
    }
}
