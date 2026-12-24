// The "Defense" and "Club" screens: every action is a real button press, money is checked against the core to the coin.
using System; using System.Collections.Generic; using System.Linq;
using Microsoft.Xna.Framework; using StardewValley; using StardewValley.Menus;
using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.UI; using SObject = StardewValley.Object;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    static readonly (int W, int H)[] Sizes = { (1280, 720), (1728, 1040) };
    Board Page(Tab tab) => (Board)((Dictionary<Tab, Page>)typeof(ExchangeMenu).GetField("pages", Any)!.GetValue(Game1.activeClickableMenu)!)[tab];
    Board Show(Tab tab, string sub) { this.market.Open(tab); var p = this.Page(tab); p.Sub = sub; return p; }

    /// Presses a button by name in its middle; sure means the button asks to confirm, press twice.
    IEnumerable<int> Tap(Board p, string name, bool sure = false)
    {
        for (int i = sure ? 2 : 1; i > 0; i--)
        {
            foreach (int k in this.Drawn()) yield return k; if (!p.Spots.TryGetValue(name, out var s) || !s.Enabled) { Check("button " + name, false, p.Spots.ContainsKey(name) ? "inactive: " + s.Why : "not on screen"); yield break; }
            ((ExchangeMenu)Game1.activeClickableMenu).receiveLeftClick(s.Area.Center.X, s.Area.Center.Y);
        }
        foreach (int k in this.Drawn()) yield return k;
    }
    /// Disabled and explains why; clicking changes nothing.
    void Off(Board p, string name) { bool there = p.Spots.TryGetValue(name, out var s); int money = Game1.player.Money; if (there) ((ExchangeMenu)Game1.activeClickableMenu).receiveLeftClick(s.Area.Center.X, s.Area.Center.Y); Check($"{name} is inactive and explained", there && !s.Enabled && !string.IsNullOrEmpty(s.Why) && money == Game1.player.Money, there ? s.Why ?? "no reason" : "not on screen"); }

    /// Screenshot at both window sizes. Also: buttons don't overlap, stick out or shrink too much.
    IEnumerable<int> Look(string name, Board? p, (int W, int H)[]? sizes = null)
    {
        foreach (var (w, h) in sizes ?? Sizes)
        {
            Game1.game1.SetWindowSize(w, h); yield return 12; var menu = (ExchangeMenu)Game1.activeClickableMenu; menu.gameWindowSizeChanged(default, default); foreach (int k in this.Drawn()) yield return k;
            if (p != null)
            {
                var all = p.Spots.ToList(); var frame = new Rectangle(menu.xPositionOnScreen, menu.yPositionOnScreen, menu.width, menu.height); var bad = new List<string>();
                for (int i = 0; i < all.Count; i++) { if (!frame.Contains(all[i].Value.Area)) bad.Add($"{all[i].Key} за рамкой"); if (all[i].Value.Scale < .8f) bad.Add($"{all[i].Key} мелко {all[i].Value.Scale:0.00}"); for (int j = i + 1; j < all.Count; j++) if (all[i].Value.Area.Intersects(all[j].Value.Area) && !(all[j].Key == "toast" && all[i].Key.StartsWith("sub-"))) bad.Add($"{all[i].Key} на {all[j].Key}"); }
                Check($"layout {name} {w}", bad.Count == 0, bad.Count == 0 ? $"buttons {all.Count}" : string.Join(", ", bad));
            }
            this.shot = $"{name}-{w}"; yield return 4;
        }
    }

    void Rich(Market m)
    {
        var p = Game1.player; p.Money = 3_000_000; var me = m.State.Player; me.RevenueTotal = 90_000; me.Brand = 42; for (int i = 0; i < 3; i++) m.UpgradeDepot(p.Money); foreach (var (id, n) in new[] { ("24", 120), ("190", 60), ("348", 40), ("424", 80), ("72", 9), ("334", 150), ("440", 70), ("216", 40) }) m.Deposit(id, n);
        m.BuildPlant("bakery", p.Money); m.BuildPlant("dairy", p.Money); m.UpgradeDiner(p.Money);
    }
    DayReport Begin(Market m, string boss, int ago) { var r = new DayReport(); m.Wallet = Game1.player.Money; m.BeginArc(boss, m.State.Day - ago, r); var arc = m.Saga.Arc!; foreach (var raid in arc.Raids.Where(x => x.Day < m.State.Day)) { raid.Done = true; raid.Repelled = .72; } this.Ex.Host!.StartDay(r); return r; }

    IEnumerable<int> SagaUi()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; int money; var page = this.Show(Tab.Saga, "threat"); Check("whims and story are tied together", this.Ex.Host != null);
        m.State.Player.RevenueTotal = 0; foreach (int w in this.Look("1-quiet", page)) yield return w; Check("nobody cares", !m.Noticed);
        this.Rich(m); m.Saga.Seals.AddRange(new[] { "kvashnya", "gorislav" }); m.Record("kvashnya").Met = 1; m.Record("kvashnya").Slain = 1; m.Record("gorislav").Met = 2; m.Record("gorislav").Stood = 1; m.Record("mytar").Met = 1; m.Record("mytar").Hoard = new Hoard { Gold = 12_400, Goods = { ["348"] = 14, ["72"] = 3, ["424"] = 22 } }; m.Saga.Down["dairy"] = m.State.Day + 3;
        foreach (int w in this.Look("2-peace", page)) yield return w; m.Saga.Down.Clear();

        // Omen: bait, preparation, tip, poverty.
        this.Begin(m, "mytar", 0); var arc = m.Saga.Arc!; var raid = m.NextRaid!; foreach (int w in this.Look("3-omen", page)) yield return w; Check("no letter yet, no tribute buttons either", arc.Demand == 0 && !page.Spots.ContainsKey("pay")); Check("the omen letter is in the mailbox", p.mailbox.Any(x => x.EndsWith("mytar.omen")));
        p.Money = 100; foreach (int k in this.Drawn()) yield return k; foreach (string s in new[] { "decoy", "redirect" }) this.Off(page, s); p.Money = 3_000_000;
        money = p.Money; int cost = m.DecoyCost; foreach (int w in this.Tap(page, "decoy")) yield return w; Check("the bait is set and paid for", raid.Decoy && money - p.Money == cost, $"-{money - p.Money}"); this.Off(page, "decoy");
        if (this.Ex.Host!.ActionAllowed) foreach (string id in SagaCatalog.Edges.Keys) { money = p.Money; cost = m.EdgeCost(id); foreach (int w in this.Tap(page, "edge-" + id)) yield return w; Check("preparation " + id, arc.Edges.Contains(id) && money - p.Money == cost, $"-{money - p.Money}"); this.Off(page, "edge-" + id); } else Check("fights are on", false);
        foreach (int w in this.Tap(page, "redirect")) yield return w; foreach (int w in this.Look("4-target", page)) yield return w; foreach (int w in this.Tap(page, "back")) yield return w; Check("changed their mind", page.Spots.ContainsKey("redirect") && !arc.Redirected);
        foreach (int w in this.Tap(page, "redirect")) yield return w; money = p.Money; cost = m.RedirectCost; double brand = m.State.Player.Brand; foreach (int w in this.Tap(page, "firm-grampleton", true)) yield return w; Check("the raid went to the rival", raid.Firm == "grampleton" && money - p.Money == cost, $"-{money - p.Money}, reputation {m.State.Player.Brand - brand:0}, «{page.Toast}»"); foreach (int w in this.Look("5-away", page)) yield return w;

        // Defense and insurance.
        page = this.Show(Tab.Saga, "defense"); foreach (string id in new[] { "guards", "walls", "tower", "scouts", "vault" }) { money = p.Money; cost = m.DefenseCost(id); foreach (int w in this.Tap(page, "up-" + id)) yield return w; Check("built " + id, m.DefenseLevel(id) == 1 && money - p.Money == cost, $"-{money - p.Money}"); }
        for (int i = 0; i < 2; i++) foreach (int w in this.Tap(page, "up-guards")) yield return w; Check("level cap", m.DefenseLevel("guards") == 3 && !page.Spots.ContainsKey("up-guards")); double fire = m.DefenseAgainst(Threat.Fire); foreach (int w in this.Tap(page, "off-walls")) yield return w; Check("the palisade is mothballed, the fire is weaker", !m.DefenseOn("walls") && m.DefenseAgainst(Threat.Fire) == fire + 2);
        foreach (int w in this.Tap(page, "insure-mutual")) yield return w; Check("insured", m.Saga.Insurance == "mutual"); foreach (int w in this.Look("6-defense", page)) yield return w; raid.Day = m.State.Day + 1; foreach (int k in this.Drawn()) yield return k; this.Off(page, "insure-joja"); foreach (int w in this.Look("7-insure-late", page)) yield return w; foreach (int w in this.Tap(page, "insure-none")) yield return w; Check("you can always refuse", m.Saga.Insurance == "");
        p.Money = 10; foreach (int k in this.Drawn()) yield return k; this.Off(page, "up-stoves"); p.Money = 3_000_000; m.Saga.Arc = null; m.State.Events.Clear(); Game1.exitActiveMenu();
    }

    IEnumerable<int> SagaUi2()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; int money; this.Rich(m);
        // Raid evening: the screen calls you out, the button under the clock blinks.
        this.Begin(m, "gorislav", 3); var arc = m.Saga.Arc!; m.Saga.Defense["scouts"] = 1; m.Saga.Defense["tower"] = 1; Check("the raid is today", m.RaidTonight != null); Game1.timeOfDay = 1850; Game1.game1.SetWindowSize(1280, 720); yield return 20; for (int i = 0; i < 3; i++) { this.shot = $"8-hud-{i}"; yield return 17; }
        var page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Look("8-tonight", page)) yield return w; var f = m.ForecastRaid(m.NextRaid!); Check("with scouts the forecast is exact", f.DepotGold > 0 && f.PlantDays >= 0, $"{f}"); m.ReportScene(.64); var after = m.ForecastRaid(m.NextRaid!); Check("after the fight the forecast is milder", after.Repelled > f.Repelled && after.DepotGold < f.DepotGold, $"{f.Repelled:0.00} → {after.Repelled:0.00}"); foreach (int w in this.Look("9-fought", page)) yield return w; Game1.exitActiveMenu(); Game1.timeOfDay = 900;

        // The night passes for real: the raid is tallied, the demand arrives.
        foreach (int w in this.Sleep()) yield return w; Check("the raid was resolved in the morning", arc.Raids[0].Done && arc.Raids[0].Repelled > .6, $"repelled {arc.Raids[0].Repelled:P0}"); Check("the demand arrived", arc.Demand > 0 && p.mailbox.Any(x => x.EndsWith("gorislav.demand")), $"{arc.Demand}"); page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Look("10-demand", page)) yield return w;
        int demand = arc.Demand; money = p.Money; foreach (int w in this.Tap(page, "haggle")) yield return w; Check("haggled", arc.Haggled && arc.Demand != demand && money == p.Money, $"{demand} → {arc.Demand}, «{page.Toast}»"); this.Off(page, "haggle");
        p.Money = arc.Demand - 1; foreach (int k in this.Drawn()) yield return k; this.Off(page, "pay"); p.Money = 3_000_000; money = p.Money; demand = arc.Demand; int mail = p.mailbox.Count; foreach (int w in this.Tap(page, "pay", true)) yield return w; Check("bought off", m.Saga.Arc is null && money - p.Money == demand && m.Record("gorislav").Paid == 1, $"-{money - p.Money}"); Check("the letter about the tribute", p.mailbox.Count == mail + 1); foreach (int w in this.Look("11-paid", page)) yield return w;

        // The lair is open, the boss is wounded; tribute in goods.
        this.Begin(m, "stuzha", 6); arc = m.Saga.Arc!; arc.Demand = 6_000; arc.DemandDay = m.State.Day - 2; arc.Fights = 2; arc.Health = .37; arc.Hoard = new Hoard { Gold = 0, Goods = { ["348"] = 6 } }; Check("the lair is open", m.LairOpen); foreach (int w in this.Look("12-lair", page)) yield return w;
        var depot = m.State.Player.Depot.ToDictionary(x => x.Key, x => x.Value); m.State.Player.Depot.Clear(); foreach (int k in this.Drawn()) yield return k; this.Off(page, "goods"); foreach (var (k, v) in depot) m.State.Player.Depot[k] = v;
        money = p.Money; int stock = m.DepotUsed; Check("enough goods", m.TributeGoods >= arc.Demand, $"{m.TributeGoods}"); foreach (int w in this.Tap(page, "goods", true)) yield return w; Check("paid in goods", m.Saga.Arc is null && p.Money == money && m.DepotUsed < stock, $"depot {stock} → {m.DepotUsed}");
        // The payback can't be redirected.
        this.Begin(m, "kvashnya", 13); foreach (int k in this.Drawn()) yield return k; Check("payback is under way", m.NextRaid!.Final); this.Off(page, "redirect"); foreach (int w in this.Look("13-final-night", page)) yield return w; m.Saga.Arc = null; m.State.Events.Clear(); Game1.exitActiveMenu();
    }

    IEnumerable<int> SagaUi3()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; int money; this.Rich(m); m.Saga.Seals.AddRange(new[] { "kvashnya", "gorislav", "mytar", "stuzha" }); var page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Look("14-four-seals", page)) yield return w;
        void Final() { this.Begin(m, "zlatozub", 7); m.Saga.Arc!.Demand = 240_000; m.Saga.Arc.DemandDay = m.State.Day - 3; }
        Final(); foreach (int w in this.Look("15-treasurer", page)) yield return w; this.Off(page, "partner"); Check("no tribute to the Treasurer", !page.Spots.ContainsKey("pay"));
        money = p.Money; foreach (int w in this.Tap(page, "buyout", true)) yield return w; Check("the contract is bought out", m.Saga.Ending == "buyout" && m.Saga.Arc is null && money - p.Money == 240_000, $"-{money - p.Money}"); Check("the letter about the buyout", p.mailbox.Any(x => x.EndsWith("zlatozub.buyout"))); yield return 30; foreach (int w in this.Look("16-buyout", page)) yield return w;
        m.Saga.Ending = ""; Final(); m.State.Player.Brand = 61; m.State.Firms["dairy"].Owned = 510; money = p.Money; foreach (int w in this.Look("17-can-partner", page)) yield return w; foreach (int w in this.Tap(page, "partner", true)) yield return w; Check("the dragon has a stake", m.Saga.Ending == "partner" && p.Money == money && m.DefenseAgainst(Threat.Fire) == 15); page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Look("18-partner", page)) yield return w;

        // Chronicle: long, scrolling stops at the last line.
        string[] keys = { "omen", "demand", "lair", "tonight", "raid-held", "raid-partly", "raid-lost", "raid-rival", "end-slain", "end-fled", "calamity-rats", "tonight-final" }; m.Saga.Chronicle.Clear(); for (int i = 0; i < 40; i++) m.Saga.Chronicle.Add(new Chronicle { Day = m.State.Day - i * 2 + 112, Key = keys[i % keys.Length], Boss = keys[i % keys.Length].StartsWith("calamity") ? "" : SagaCatalog.Bosses[i % 5].Id, Firm = "grampleton", Gold = 1000 * i, Share = .4, Days = 2 });
        page = this.Show(Tab.Saga, "chronicle"); foreach (int w in this.Look("19-chronicle", page)) yield return w; var menu = (ExchangeMenu)Game1.activeClickableMenu; for (int i = 0; i < 60; i++) { menu.receiveScrollWheelAction(-1); if (i % 10 == 0) foreach (int k in this.Drawn()) yield return k; } foreach (int w in this.Look("20-chronicle-end", page)) yield return w;

        // Story news: no good, sometimes no industry, but there is a company.
        m.State.Events.Clear(); m.State.Archive.Clear(); int id = 900; void News(string kind, Sector? s, string? firm, double demand, double supply) { var e = new ActiveEvent { Id = id++, Kind = kind, Sector = s, Firm = firm, Demand = demand, Supply = supply, Start = m.State.Day, End = m.State.Day + 6 }; m.State.Events.Add(e); m.State.Archive.Add(e); }
        foreach (var b in SagaCatalog.Bosses) News("saga-" + b.Id, b.Market, null, 1, b.Supply); News("saga-victory", null, null, 1.12, 1); News("saga-rival", null, "grampleton", 1, .5); News("smear", Sector.Fish, null, .72, 1); News("sabotage", null, "calico", 1, .45);
        foreach (var e in m.State.Archive) Check("news " + e.Kind, !T.Title(e).Contains("no translation") && !T.Body(e).Contains("no translation") && T.Target(e) != "", $"{T.Title(e)} / {T.Target(e)}");
        this.market.Open(Tab.News); foreach (int w in this.Look("21-news", null)) yield return w; menu = (ExchangeMenu)Game1.activeClickableMenu; for (int i = 0; i < 4; i++) menu.receiveScrollWheelAction(-1); foreach (int w in this.Look("22-news-more", null)) yield return w; menu.ShowGood("24"); foreach (int w in this.Look("23-market-firm", null)) yield return w; Game1.exitActiveMenu();
    }

    IEnumerable<int> ClubUi()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; var me = m.State.Player; int money, cost; p.Money = 900_000; me.VentureOffers = new() { "game", "bustour", "treasure" }; me.Ventures.Clear(); var page = this.Show(Tab.Club, "ventures"); foreach (int w in this.Look("30-ventures", page)) yield return w;
        p.Money = 5; foreach (int k in this.Drawn()) yield return k; this.Off(page, "invest-game"); p.Money = 900_000;
        foreach (string id in new[] { "game", "bustour", "treasure" }) { money = p.Money; cost = m.ClubPrice(BusinessCatalog.Venture(id).Cost); foreach (int w in this.Tap(page, "invest-" + id)) yield return w; Check("invested " + id, me.Ventures[0].Id == id && money - p.Money == cost, $"-{money - p.Money}"); }
        me.VentureOffers = new() { "novel" }; foreach (int k in this.Drawn()) yield return k; this.Off(page, "invest-novel"); me.Ventures[2].Start -= 9; me.Ventures[1].Start -= 4; for (int i = 0; i < 5; i++) me.Ventures.Add(new Venture { Id = BusinessCatalog.Ventures[i + 1].Id, Stake = 7_000, Outcome = 1 + i % 3, Payout = i % 3 == 0 ? 900 : i % 3 == 1 ? 6_800 : 21_000 }); foreach (int w in this.Look("31-running", page)) yield return w;
        me.VentureOffers.Clear(); foreach (int w in this.Look("32-no-offers", page)) yield return w;

        // Auction: closed, bidding to victory, full bag, pass.
        me.Auction = null; page = this.Show(Tab.Club, "auction"); foreach (int w in this.Look("33-closed", page)) yield return w; typeof(Market).GetMethod("OpenAuction", Any)!.Invoke(m, new object[] { new Random(5), m.State.Day }); var lots = me.Auction!.Lots; foreach (int w in this.Look("34-auction", page)) yield return w; this.Off(page, "jump");
        Bag(); money = p.Money; int bids = 0, spent = 0; var lot = lots[0]; for (; bids < 40 && !lot.Done; bids++) { foreach (int w in this.Tap(page, bids % 3 == 2 ? "jump" : "bid")) yield return w; if (!lot.Done) { spent += money - p.Money; if (bids == 1) foreach (int w in this.Look("35-bidding", page)) yield return w; } }
        Check("haggled until victory", lot.Done && lot.Leader == "player" && spent == 0 && money - p.Money == lot.Price, $"bids {bids}, -{money - p.Money}, «{page.Toast}»"); int Have(string id) => p.Items.Where(i => i?.QualifiedItemId == id).Sum(i => i.Stack); Check("the lot is in the bag", Have(lot.Item) == lot.Count, $"{lot.Item} x{lot.Count}"); foreach (int w in this.Look("36-won", page)) yield return w;
        for (int i = 0; i < p.Items.Count; i++) p.Items[i] = ItemRegistry.Create("(W)0"); lot = lots[1]; foreach (int w in this.Tap(page, "lot-1")) yield return w; money = p.Money; for (int i = 0; i < 40 && !lot.Done; i++) foreach (int w in this.Tap(page, "bid")) yield return w; var place = p.currentLocation; int Ground() => place.debris.Where(d => d.item?.QualifiedItemId == lot.Item).Sum(d => d.item.Stack); Check("no room, it lies nearby", money - p.Money == lot.Price && Ground() == lot.Count, $"{lot.Item} x{Ground()}, «{page.Toast}»"); foreach (int w in this.Look("37-ground", page)) yield return w;
        var third = lots[2]; foreach (int w in this.Tap(page, "lot-2")) yield return w; money = p.Money; foreach (int w in this.Tap(page, "bid")) yield return w; if (!third.Done) foreach (int w in this.Tap(page, "pass")) yield return w; Check("passed", third.Done && third.Leader != "player" && p.Money == money, third.Leader); foreach (int w in this.Look("38-passed", page)) yield return w; Game1.exitActiveMenu();
        me.Ventures.RemoveAll(v => v.Outcome != 0); foreach (var v in me.Ventures) v.End = m.State.Day + 1; money = p.Money; foreach (int w in this.Sleep()) yield return w; Check("what wasn't picked up is in lost and found", p.team.returnedDonations.Where(i => i?.QualifiedItemId == lot.Item).Sum(i => i.Stack) == lot.Count, $"{p.team.returnedDonations.Count} pcs.");
        Check("startup payouts are made", me.Ventures.All(v => v.Outcome != 0) && p.Money - money == me.Ventures.Sum(v => v.Payout), $"+{p.Money - money}"); page = this.Show(Tab.Club, "ventures"); foreach (int w in this.Look("39-results", page)) yield return w; Game1.exitActiveMenu();
    }

    IEnumerable<int> CloakUi()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; var me = m.State.Player; int money, cost; p.Money = 900_000; me.Brand = 50; var page = this.Show(Tab.Club, "cloak"); Check("the tip-off is in place", m.TaxOn); foreach (int w in this.Look("40-cloak", page)) yield return w;
        p.Money = 5; foreach (string s in new[] { "tip", "smear", "sabotage", "denounce" }) { foreach (int w in this.Tap(page, "deal-" + s)) yield return w; this.Off(page, s); } p.Money = 900_000;
        foreach (int w in this.Tap(page, "deal-tip")) yield return w; money = p.Money; cost = m.DealCost("tip"); foreach (int w in this.Tap(page, "tip")) yield return w; Check("the lead is bought", me.Tips.Count == 1 && money - p.Money == cost, $"-{money - p.Money}, «{page.Toast}»"); this.Off(page, "tip");
        foreach (int w in this.Tap(page, "deal-smear")) yield return w; foreach (int w in this.Tap(page, "sector-Fish")) yield return w; foreach (int w in this.Look("41-smear", page)) yield return w; money = p.Money; cost = m.DealCost("smear"); double brand = me.Brand, fish = m.SectorPrice(Sector.Fish); foreach (int w in this.Tap(page, "smear", true)) yield return w; Check("smear campaign against fish", m.State.Events.Any(e => e.Kind == "smear" && e.Sector == Sector.Fish) && money - p.Money == cost && m.SectorPrice(Sector.Fish) < fish, $"-{money - p.Money}, reputation {me.Brand - brand:0}, «{page.Toast}»"); this.Off(page, "smear");
        foreach (int w in this.Tap(page, "deal-sabotage")) yield return w; foreach (int w in this.Tap(page, "firm-fleet")) yield return w; foreach (int w in this.Look("42-sabotage", page)) yield return w; money = p.Money; cost = m.DealCost("sabotage"); brand = me.Brand; double share = m.State.Firms["fleet"].SharePrice; foreach (int w in this.Tap(page, "sabotage", true)) yield return w; Check("sabotage at the fleet", m.State.Events.Any(e => e.Kind == "sabotage" && e.Firm == "fleet") && money - p.Money == cost && m.State.Firms["fleet"].SharePrice < share, $"-{money - p.Money}, reputation {me.Brand - brand:0}, «{page.Toast}»"); this.Off(page, "sabotage");
        // Tip-off: we write until the inspector believes it; a company under audit can't be touched a second time.
        foreach (int w in this.Tap(page, "deal-denounce")) yield return w; foreach (int w in this.Tap(page, "firm-joja")) yield return w; foreach (int w in this.Look("43-denounce", page)) yield return w; bool shelved = false, worked = false;
        for (int i = 0; i < 12 && !worked; i++)
        {
            m.State.Day++; me.LastUsed.Remove("denounce"); foreach (int k in this.Drawn()) yield return k; money = p.Money; cost = m.DealCost("denounce"); brand = me.Brand; share = m.State.Firms["joja"].SharePrice; double heat = m.Tax.Heat; foreach (int w in this.Tap(page, "denounce", true)) yield return w; worked = m.State.Events.Any(e => e.Kind == "audit-firm" && e.Firm == "joja"); shelved |= !worked;
            Check(worked ? "the denunciation worked" : "the letter is shelved", money - p.Money == cost && m.Tax.Heat > heat && (worked ? m.State.Firms["joja"].SharePrice < share * .87 : m.State.Firms["joja"].SharePrice == share), $"-{money - p.Money}, share {share:0} → {m.State.Firms["joja"].SharePrice:0}, reputation {me.Brand - brand:0}, «{page.Toast}»"); this.Off(page, "denounce");
        }
        Check("the inspector believed it", worked); me.LastUsed.Remove("denounce"); foreach (int k in this.Drawn()) yield return k; this.Off(page, "denounce"); foreach (int w in this.Look("44-denounce-busy", page)) yield return w;
        foreach (var (kind, day, real) in new[] { ("storm", -1, true), ("boom", -2, false), ("vein", 2, false) }) { var def = Catalog.Events.First(e => e.Kind == kind); me.Tips.Add(new Tipoff { Day = m.State.Day + day, True = real, Event = new ActiveEvent { Kind = kind, Demand = def.Demand, Supply = def.Supply, Sector = def.Everything ? null : def.Sectors[0] } }); } foreach (int w in this.Tap(page, "deal-tip")) yield return w; foreach (int w in this.Look("45-tips", page)) yield return w; Game1.exitActiveMenu();

        // The tax sub-tab: a mark and straight entry to it while a bill is waiting or an audit is running; turn taxes off and it's gone, and so is the tip-off.
        page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Look("46-tax-quiet", page)) yield return w; Check("the sub-tab is there, no mark", page.Spots.ContainsKey("sub-tax")); foreach (int w in this.Tap(page, "sub-tax")) yield return w; Check("the tax office opened", page.Sub == "tax"); Game1.exitActiveMenu(); this.market.Open(Tab.Saga); Check("without cases the threat tab opens", this.Page(Tab.Saga).Sub == "threat"); Game1.exitActiveMenu();
        m.Tax.Bill = new TaxBill { Profit = 40_000, Due = 4_200, Deadline = m.State.Day + 6 }; this.market.Open(Tab.Saga); page = this.Page(Tab.Saga); Check("a bill is waiting, so the tax office opened", page.Sub == "tax"); foreach (int w in this.Look("47-tax-marked", page)) yield return w; Game1.exitActiveMenu(); m.Tax.Bill = null;
        var cfg = typeof(Market).GetField("cfg", Any)!.GetValue(m)!; cfg.GetType().GetField("Taxes")!.SetValue(cfg, false); page = this.Show(Tab.Saga, "tax"); foreach (int k in this.Drawn()) yield return k; Check("without taxes there is no sub-tab", !page.Spots.ContainsKey("sub-tax") && page.Sub == "threat"); page = this.Show(Tab.Club, "cloak"); foreach (int k in this.Drawn()) yield return k; Check("and no denunciation either", !page.Spots.ContainsKey("deal-denounce") && page.Spots.ContainsKey("deal-sabotage")); Game1.exitActiveMenu();
    }

    IEnumerable<int> WhimUi()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; var whims = this.Ex.Host!.Whims; int money, cost; p.Money = 900_000; Game1.stats.DaysPlayed = 40; Game1.weatherForTomorrow = "Sun"; p.friendshipData.Clear(); Bag(); var page = this.Show(Tab.Club, "whims"); foreach (int w in this.Look("50-whims", page)) yield return w; this.Off(page, "whim-feast");
        p.Money = 5; foreach (int k in this.Drawn()) yield return k; foreach (string s in new[] { "rain", "fireworks", "boxes" }) this.Off(page, "whim-" + s); p.Money = 900_000;
        // Rain isn't sold on the eve of the Egg Festival.
        int today = Game1.dayOfMonth; Game1.dayOfMonth = 12; Check("no rain on a festival day", whims.WhyNot("rain") == "whim.rain.holiday"); foreach (int k in this.Drawn()) yield return k; this.Off(page, "whim-rain"); Game1.dayOfMonth = today;
        money = p.Money; cost = m.DealCost("rain"); foreach (int w in this.Tap(page, "whim-rain")) yield return w; Check("rain is ordered", Game1.weatherForTomorrow == "Rain" && Game1.netWorldState.Value.WeatherForTomorrow == "Rain" && money - p.Money == cost, $"-{money - p.Money}"); this.Off(page, "whim-rain");
        foreach (string npc in new[] { "Robin", "Linus", "George" }) p.friendshipData[npc] = new Friendship(200); money = p.Money; cost = m.DealCost("feast"); foreach (int w in this.Tap(page, "whim-feast", true)) yield return w; Check("the feast made all acquaintances friendlier", p.friendshipData.Values.All(f => f.Points == 260) && !p.friendshipData.ContainsKey("Pierre") && money - p.Money == cost, string.Join(", ", p.friendshipData.Pairs.Select(f => $"{f.Key} {f.Value.Points}"))); this.Off(page, "whim-feast");
        money = p.Money; cost = m.DealCost("boxes"); var boxes = whims.BoxesFor(cost); foreach (int w in this.Tap(page, "whim-boxes")) yield return w; Check("the boxes are in the bag", boxes.Count > 0 && boxes.All(x => p.Items.Where(i => i?.QualifiedItemId == x.Item).Sum(i => i.Stack) == x.Count) && money - p.Money == cost, string.Join(", ", boxes)); this.Off(page, "whim-boxes");
        money = p.Money; cost = m.DealCost("fireworks"); foreach (int w in this.Tap(page, "whim-fireworks")) yield return w; Check("fireworks are ordered", money - p.Money == cost && whims.WhyNot("fireworks") != null, $"-{money - p.Money}"); this.Off(page, "whim-fireworks"); foreach (int w in this.Look("51-whims-after", page)) yield return w; Game1.exitActiveMenu();

        // Didn't come out in the evening: the fireworks don't burn up, they wait for the next one. In the morning the ordered rain pours.
        foreach (int w in this.Sleep()) yield return w; Check("the rain started", Game1.isRaining && Game1.getFarm().IsRainingHere()); Check("the fireworks waited it out", whims.WhyNot("fireworks") == "whim.fireworks.booked"); Game1.timeOfDay = 2030; Game1.game1.SetWindowSize(1280, 720); yield return 60; Check("houses don't get blown up", whims.WhyNot("fireworks") != null);
        p.eventsSeen.Add("1590166"); p.eventsSeen.Add("897405"); Game1.warpFarmer("Farm", 64, 18, 2); yield return 60; Check("there is free room on the farm", !Game1.eventUp && Game1.activeClickableMenu is null); int calm = Game1.getFarm().temporarySprites.Count, most = 0; for (int i = 0; i < 900; i++) { if (Game1.currentLocation is Farm farm) most = Math.Max(most, farm.temporarySprites.Count); if (i is 90 or 200 or 300) this.shot = $"52-fireworks-{i}"; yield return 1; } Check("fireworks over the farm", most > calm + 20 && whims.WhyNot("fireworks") is null, $"sparks {calm} → {most}");
        // Golden crates are for a big company.
        m.State.Player.Level = 3; Check("a big company gets golden ones", whims.BoxesFor(m.DealCost("boxes"))[0].Item == "(O)GoldenMysteryBox", string.Join(", ", whims.BoxesFor(m.DealCost("boxes"))));
    }

    /// English: different font and line lengths. The same layout is checked on the densest screens.
    IEnumerable<int> SagaEn()
    {
        foreach (int w in this.Start()) yield return w; LocalizedContentManager.CurrentLanguageCode = LocalizedContentManager.LanguageCode.en; yield return 30; var m = this.Ex.Market; var p = Game1.player; this.Rich(m); Check("the translation switched", T.Get("saga.today") == "today", T.Get("saga.today"));
        var page = this.Show(Tab.Saga, "threat"); foreach (int w in this.Look("60-en-peace", page)) yield return w; this.Begin(m, "stuzha", 6); var arc = m.Saga.Arc!; arc.Demand = 46_000; arc.DemandDay = m.State.Day - 2; m.Saga.Defense["scouts"] = 1; arc.Hoard = new Hoard { Gold = 9_000 }; foreach (int w in this.Look("61-en-arc", page)) yield return w;
        m.Saga.Arc = null; this.Begin(m, "zlatozub", 7); m.Saga.Arc!.Demand = 240_000; m.Saga.Arc.DemandDay = m.State.Day - 3; foreach (int w in this.Look("62-en-treasurer", page)) yield return w; page = this.Show(Tab.Saga, "defense"); foreach (int w in this.Look("63-en-defense", page)) yield return w; page = this.Show(Tab.Saga, "chronicle"); foreach (int w in this.Look("64-en-chronicle", page)) yield return w;
        m.State.Player.VentureOffers = new() { "game", "bustour", "treasure" }; typeof(Market).GetMethod("OpenAuction", Any)!.Invoke(m, new object[] { new Random(5), m.State.Day }); foreach (string sub in new[] { "ventures", "auction", "cloak", "whims" }) { page = this.Show(Tab.Club, sub); foreach (int w in this.Look("65-en-" + sub, page)) yield return w; if (sub == "cloak") foreach (string deal in new[] { "sabotage", "denounce" }) { foreach (int w in this.Tap(page, "deal-" + deal)) yield return w; foreach (int w in this.Look("66-en-" + deal, page)) yield return w; } } Game1.exitActiveMenu();
    }
}
