// Investment screens: depot, workshops, restaurant, handing in from the depot. Clicks buttons by their labels, like a player, and checks the wallet against the core.
using System; using System.Collections.Generic; using System.Linq; using System.Text.Json;
using HarmonyLib; using Microsoft.Xna.Framework; using Microsoft.Xna.Framework.Graphics; using StardewValley;
using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.UI;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    /// What's written where in the last exchange frame: we find a button by its label. We fake the mouse, the real one isn't touched.
    static readonly List<(string Text, Vector2 At)> Written = new(); static Point? hand;
    static void Wrote(string text, Vector2 position) => Written.Add((text, position)); static void NewFrame() => Written.Clear();
    static void HandX(ref int __result) { if (hand is { } h) __result = h.X; } static void HandY(ref int __result) { if (hand is { } h) __result = h.Y; }

    static void Watch()
    {
        var harmony = new Harmony("ExchangeHarness.Invest"); HarmonyMethod M(string name) => new(typeof(ModEntry), name);
        harmony.Patch(typeof(Utility).GetMethods().First(m => m.Name == "drawTextWithShadow" && m.GetParameters()[1].ParameterType == typeof(string) && m.GetParameters()[4].ParameterType == typeof(Color)), postfix: M(nameof(Wrote)));
        harmony.Patch(AccessTools.Method(typeof(ExchangeMenu), "draw", new[] { typeof(SpriteBatch) }), prefix: M(nameof(NewFrame))); hand = new Point(2, 2);
        harmony.Patch(AccessTools.Method(typeof(Game1), "getMouseX", new[] { typeof(bool) }), postfix: M(nameof(HandX))); harmony.Patch(AccessTools.Method(typeof(Game1), "getMouseY", new[] { typeof(bool) }), postfix: M(nameof(HandY)));
    }

    ExchangeMenu Screen => (ExchangeMenu)Game1.activeClickableMenu;
    List<Rectangle> Zones() => ((System.Collections.IList)typeof(ExchangeMenu).GetField("zones", Any)!.GetValue(this.Screen)!).Cast<object>().Select(z => (Rectangle)z.GetType().GetField("Item1")!.GetValue(z)!).ToList();
    Rectangle? ButtonAt(string label) { var zones = this.Zones(); foreach (var (text, at) in Written.Where(t => t.Text == label).Concat(Written.Where(t => t.Text.StartsWith(label, StringComparison.Ordinal)))) for (int i = zones.Count - 1; i >= 0; i--) if (zones[i].Contains((int)at.X + 6, (int)at.Y + 10)) return zones[i]; return null; }
    bool Reads(string part) => Written.Any(w => w.Text.Contains(part, StringComparison.Ordinal));

    /// The label is on screen but can't be clicked: a gray button.
    bool Dead(string label) => Written.Any(w => w.Text.StartsWith(label, StringComparison.Ordinal)) && this.ButtonAt(label) is null;

    /// Clicks the button with the label; if it asks to confirm, clicks again.
    IEnumerable<int> Press(string label)
    {
        foreach (int w in this.Drawn()) yield return w; if (this.ButtonAt(label) is not { } r) { Check($"button '{label}' is in place", false, string.Join(" | ", Written.Select(t => t.Text).Take(80))); yield break; }
        this.Screen.receiveLeftClick(r.Center.X, r.Center.Y); foreach (int w in this.Drawn()) yield return w;
        if (this.ButtonAt(T.Get("confirm")) is { } again && again == r) { this.Screen.receiveLeftClick(r.Center.X, r.Center.Y); foreach (int w in this.Drawn()) yield return w; }
    }
    IEnumerable<int> Snap(string name) { foreach (int w in this.Drawn()) yield return w; this.shot = name; yield return 6; }
    IEnumerable<int> Hover(string label, string name) { foreach (int w in this.Drawn()) yield return w; int found = Written.FindIndex(t => t.Text.StartsWith(label, StringComparison.Ordinal)); if (found >= 0) hand = (Written[found].At + new Vector2(12, 12)).ToPoint(); else Check($"there is something to hover over: {label}", false); foreach (int w in this.Snap(name)) yield return w; hand = new Point(2, 2); }

    /// The same night on a market copy: how much money the core promises in the morning.
    int Promise() => this.Forecast().Money;
    DayReport Forecast() => this.Twin().AdvanceDay((HashSet<string>)typeof(Exchange).GetMethod("PlayerGoods", Any)!.Invoke(this.Ex, new object[] { 0L })!);
    Market Twin()
    {
        var json = new JsonSerializerOptions { IncludeFields = true }; var m = this.Ex.Market; var twin = new Market(m.Goods.Values, JsonSerializer.Deserialize<MarketState>(JsonSerializer.Serialize(m.State, json), json)!, (MarketSettings)typeof(Market).GetField("cfg", Any)!.GetValue(m)!) { IsBusy = m.IsBusy, Wallet = Game1.player.Money };
        twin.SetDishes(m.Dishes.Values); return twin;
    }

    IEnumerable<int> Invest()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var p = Game1.player; Game1.game1.SetWindowSize(1280, 720); yield return 20; var m = this.Ex.Market; m.State.Events.Clear();
        Check("a newcomer has a home menu", m.Dishes.Count == 4 && m.Dishes.Values.All(d => d.Tags.Length > 0 && d.Parts.Length > 0), string.Join("; ", m.Dishes.Values.Select(d => $"{T.Good(d.Id)} {m.DishPrice(d):0}/{m.DishCost(d):0} [{string.Join(' ', d.Tags)}]")));

        // Depot: can't open without money; with money, by a button right on the good's card.
        p.Money = 500; this.market.Open(Tab.Market); foreach (int w in this.Snap("inv-01-no-money")) yield return w; Check("without money the depot doesn't open", this.Dead("Открыть склад"));
        p.Money = 300_000; int money = p.Money; uint earned = p.totalMoneyEarned; foreach (int w in this.Press("Склад")) yield return w; foreach (int w in this.Snap("inv-02-offer")) yield return w;
        foreach (int w in this.Press("Открыть склад")) yield return w; Check("the depot is open", m.State.Player.DepotLevel == 1 && p.Money == money - 4_000, $"{p.Money - money}"); foreach (int w in this.Snap("inv-03-empty-depot")) yield return w;

        // Buy and sell.
        this.Screen.ShowGood("334"); foreach (int w in this.Press("50")) yield return w; money = p.Money; int cost = m.BuyCost("334", 50); double before = m.PriceOf("334"); foreach (int w in this.Hover("Купить 50", "inv-04-buy-tip")) yield return w; foreach (int w in this.Press("Купить 50")) yield return w;
        Check("bought 50 bars at the core's price", money - p.Money == cost && m.Lot("334")?.Count == 50 && m.PriceOf("334") > before, $"-{money - p.Money} g., rate {before:0.000} → {m.PriceOf("334"):0.000}"); foreach (int w in this.Snap("inv-05-bought")) yield return w;
        money = p.Money; int back = m.SellValue("334", 50); foreach (int w in this.Press("Продать 50")) yield return w; Check("sold at a loss, earnings didn't grow", p.Money - money == back && back < cost && p.totalMoneyEarned == earned, $"+{p.Money - money} of {cost}, earned {p.totalMoneyEarned - earned}");
        foreach (int w in this.Press("Купить 50")) yield return w; int paid = (int)m.Lot("334")!.Cost; m.State.Goods["334"].Stock -= 6; money = p.Money; back = m.SellValue("334", 50); foreach (int w in this.Press("Продать 50")) yield return w; Check("sold at a profit, only the profit counted as earnings", p.Money - money == back && p.totalMoneyEarned - earned == back - paid && back > paid, $"proceeds {back}, profit {back - paid}, earned {p.totalMoneyEarned - earned}");

        // Bag: store your own, take it back for free; bought goods come with a markup.
        Bag(Make("24", 30), Make("24", 10, 2)); this.Screen.ShowGood("24"); foreach (int w in this.Press("50")) yield return w; foreach (int w in this.Snap("inv-06-starred")) yield return w; foreach (int w in this.Press("Положить 40")) yield return w; Check("put in from the bag", m.Lot("24") is { Count: 40, Own: 40 } && this.Ex.CountInBag("24") == 0);
        foreach (int w in this.Press("10")) yield return w; money = p.Money; foreach (int w in this.Press("Забрать 10")) yield return w; Check("your own goods are taken back for free", p.Money == money && this.Ex.CountInBag("24") == 10 && m.Lot("24")!.Count == 30);
        foreach (int w in this.Press("50")) yield return w; foreach (int w in this.Press("Купить 50")) yield return w; money = p.Money; int fee = m.WithdrawFee("24", 50); foreach (int w in this.Press("Забрать 50")) yield return w; Check("bought goods carry a retail markup", fee > 0 && money - p.Money == fee && this.Ex.CountInBag("24") == 60 && m.Lot("24") is { Count: 30, Own: 0 }, $"extra {fee} g. for 20 bought");
        this.Screen.ShowGood("350"); foreach (int w in this.Snap("inv-07-flavored")) yield return w; foreach (int w in this.Press("10")) yield return w; Check("a good with a changing price is not put into the bag", this.Dead("Положить") && this.Dead("Забрать"));
        foreach (int w in this.Press("Склад")) yield return w; foreach (int w in this.Snap("inv-08-depot-list")) yield return w; money = p.Money; foreach (int w in this.Press("Расширить")) yield return w; Check("the depot is expanded", m.State.Player.DepotLevel == 2 && money - p.Money == 20_000);
        this.Screen.ShowGood("336"); foreach (int w in this.Press("Макс.")) yield return w; money = p.Money; foreach (int w in this.Press("Купить")) yield return w; Check("'Max' takes as much as fits and you can afford", m.Lot("336") is { } gold && money - p.Money == (int)gold.Cost && (m.DepotFree == 0 || m.BuyCost("336", 1) > p.Money), $"{m.Lot("336")?.Count} pcs. for {money - p.Money} g., free {m.DepotFree}, left {p.Money} g."); p.Money = 300_000; Game1.exitActiveMenu(); yield return 5;

        // Workshops.
        this.market.Open(Tab.Works); foreach (int w in this.Snap("inv-10-works-empty")) yield return w; money = p.Money; foreach (int w in this.Press("Построить")) yield return w; var st = m.PlantOf("bakery"); Check("the bakery is built", st?.Level == 1 && money - p.Money == 6_000);
        foreach (int w in this.Press("Хлеб")) yield return w; bool bread = st!.Line == 0; foreach (int w in this.Press("Печенье")) yield return w; Check("the line switches", bread && st.Line == 1); foreach (int w in this.Press("Пауза")) yield return w; bool paused = st.Paused; foreach (int w in this.Press("Пауза")) yield return w; foreach (int w in this.Press("Сырьё со склада")) yield return w; bool only = st.DepotOnly; foreach (int w in this.Press("Сырьё со склада")) yield return w; foreach (int w in this.Press("Готовое на склад")) yield return w; bool store = st.Store; foreach (int w in this.Press("Готовое на склад")) yield return w;
        Check("checkboxes tick and untick", paused && only && store && !st.Paused && !st.DepotOnly && !st.Store); foreach (int w in this.Snap("inv-11-bakery")) yield return w; money = p.Money; foreach (int w in this.Hover("Расширить", "inv-12-need-market")) yield return w; Check("without a sales market the workshop doesn't grow", this.Dead("Расширить") && this.Reads("Грамплтон"));

        // Restaurant.
        foreach (int w in this.Press("Ресторан")) yield return w; foreach (int w in this.Snap("inv-13-diner-offer")) yield return w; money = p.Money; foreach (int w in this.Press("Открыть за")) yield return w; var diner = m.State.Player.Diner; Check("the restaurant is open, the first menu is put together", diner.Level == 1 && money - p.Money == 30_000 && diner.Menu.Count == 3, string.Join(", ", diner.Menu.Keys.Select(T.Good)));
        var month = this.Twin(); for (int i = 0; i < 28; i++) { month.AdvanceDay(Array.Empty<string>()); month.Saga.Arc = null; month.Saga.Down.Clear(); } var nights = month.State.Player.Diner.History; Check("a newcomer's home menu is profitable over a month", nights.TakeLast(28).Sum() > 0, $"over 28 evenings {nights.TakeLast(28).Sum()}, first week {nights.Skip(1).Take(7).Sum()}, last {nights.TakeLast(7).Sum()}, evenings at a loss {nights.TakeLast(28).Count(n => n < 0)}");
        string off = diner.Menu.Keys.First(), on = m.Dishes.Keys.First(id => !diner.Menu.ContainsKey(id)); foreach (int w in this.Press(T.Good(off))) yield return w; bool gone = !diner.Menu.ContainsKey(off); foreach (int w in this.Press(T.Good(on))) yield return w; Check("dishes change on click", gone && diner.Menu.ContainsKey(on) && diner.Menu.Count == 3, $"-{T.Good(off)} +{T.Good(on)}"); foreach (int w in this.Snap("inv-14-diner-first")) yield return w; Game1.exitActiveMenu(); yield return 5;

        // Morning: exactly the money the core promised came in.
        money = p.Money; int promise = this.Promise(); foreach (int w in this.Sleep()) yield return w; Check("the morning money matches the core to the coin", p.Money - money == promise, $"wallet {p.Money - money}, core {promise}; bakery {st.History[^1]}, restaurant {diner.History[^1]}"); Check("the workshop made a profit, the restaurant worked an evening", st.LastMade > 0 && st.History[^1] > 0 && diner.Guests > 0 && diner.History.Count == 1);

        // Input from the depot is already paid for: in the morning it goes back into the wallet but isn't counted as earnings.
        p.Money = 100_000; var bake = BusinessCatalog.Plant("bakery").Lines[st.Line]; int batch = m.PlantOutput(BusinessCatalog.Plant("bakery"), bake, st.Level); m.State.Player.Depot.Clear(); foreach (var (raw, count) in bake.Inputs) p.Money -= m.Buy(raw, count * batch, p.Money)!.Value; st.DepotOnly = true; st.Store = false;
        var next = this.Forecast(); money = p.Money; earned = p.totalMoneyEarned; foreach (int w in this.Sleep()) yield return w;
        Check("a refund for raw materials doesn't count as earnings", next.Returned > 0 && next.Money > 0 && p.Money - money == next.Money && p.totalMoneyEarned - earned == Math.Clamp(next.Money - next.Returned, 0, next.Money), $"to the wallet {p.Money - money}, of which refund {next.Returned}, earned {p.totalMoneyEarned - earned}");

        // Tax office: while it's looking over the depot, you can't buy or sell, and you can see why.
        m.State.Player.Tax.Audit = new AuditState { Start = m.State.Day, End = m.State.Day + 5, Case = 30, Target = "depot", Next = "plants" }; m.Deposit("24", 10); this.market.Open(Tab.Market); foreach (int w in this.Press("Склад")) yield return w; foreach (int w in this.Snap("inv-17-sealed")) yield return w;
        Check("a sealed depot doesn't trade", this.Dead("Купить") && this.Dead("Продать") && this.ButtonAt("Забрать") is not null && this.Reads("опечатан")); m.State.Player.Tax.Audit = null;
        m.Tax.Seals.Add("bakery"); m.Saga.Down["bakery"] = m.State.Day + 2; this.Screen.Go(Tab.Works); foreach (int w in this.Press("Пекарня")) yield return w; foreach (int w in this.Snap("inv-18-sealed-plant")) yield return w; Check("a seal on a workshop is not passed off as a breakdown", this.Reads("Опечатан налоговой") && !this.Reads("сломан")); m.Tax.Seals.Clear(); m.Saga.Down.Clear();

        // Handing in an order from the depot.
        m.State.Player.Contracts.Clear(); m.State.Player.Depot.Clear(); m.State.Player.Contracts.Add(new Contract { Id = 9001, Good = "334", Buyer = "gus", Quantity = 20, Factor = 1.3, Term = 8, OfferEnd = m.State.Day + 3, Due = m.State.Day + 8 }); m.State.Player.Contracts.Add(new Contract { Id = 9002, Good = "24", Buyer = "joja", Quantity = 20, MinQuality = 1, Factor = 1.3, Term = 8, OfferEnd = m.State.Day + 3, Due = m.State.Day + 9 });
        p.Money = 100_000; cost = m.Buy("334", 30, p.Money)!.Value; m.Deposit("24", 20); this.market.Open(Tab.Contracts); foreach (int w in this.Snap("inv-15-contracts")) yield return w; money = p.Money; earned = p.totalMoneyEarned; foreach (int w in this.Press("Со склада: 20")) yield return w;
        int pay = (int)Math.Round(20 * m.Goods["334"].BasePrice * 1.3), gain = pay - (int)Math.Round(cost * 20 / 30.0); Check("the order is delivered from the depot, the profit counted as earnings", p.Money - money == pay && m.Lot("334")?.Count == 10 && m.State.Player.ContractsDone == 1 && Math.Abs(p.totalMoneyEarned - earned - Math.Max(0, gain)) <= 1, $"+{p.Money - money}, profit {gain}, earned {p.totalMoneyEarned - earned}");
        this.market.Open(Tab.Company); foreach (int w in this.Snap("inv-16-company")) yield return w; Check("the state and profit of investments are visible", this.Reads("Общее состояние") && this.Reads(T.Gold(m.NetWorth)) && this.Reads("Содержание обороны")); Game1.exitActiveMenu();
    }

    /// A rich operation: months of work, a full depot, calamities.
    void Thrive(Market m, bool all)
    {
        var s = m.State.Player; var p = Game1.player; string[] known = { "Omelet", "Salad", "Pumpkin Soup", "Pizza", "Pink Cake", "Rhubarb Pie", "Sashimi", "Chowder", "Red Plate", "Fruit Salad", "Lobster Bisque", "Maki Roll" }; foreach (string r in known) p.cookingRecipes.TryAdd(r, 0); m.SetDishes(Kitchen.Dishes(m));
        s.Level = all ? 4 : 1; s.Brand = 60; s.DepotLevel = all ? 4 : 2; int n = 0; foreach (var def in BusinessCatalog.Plants) if (all || n++ < 3) { int top = all ? 5 : n; for (int i = 0; i < top; i++) m.BuildPlant(def.Id, int.MaxValue); m.PlantOf(def.Id)!.Line = Enumerable.Range(0, def.Lines.Length).OrderByDescending(i => m.LineProfit(def, def.Lines[i], top)).First(); }
        s.Diner.Level = all ? 4 : 2; foreach (var d in m.Dishes.Values.OrderByDescending(d => m.DishPrice(d) - m.DishCost(d))) m.ToggleDish(d.Id);
        foreach (string id in new[] { "334", "24", "184", "348", "72", "176", "262", "340", "698", "190" }) m.Buy(id, all ? 60 : 25, int.MaxValue); m.Deposit("24", 20); m.Deposit("192", 40); int today = m.State.Day; m.State.Day -= 30; foreach (var d in s.Diner.Menu.Keys.ToList()) s.Diner.Menu[d] -= 30; foreach (var e in m.State.Archive) { e.Start -= 30; e.End -= 30; } m.State.Events.Clear();
        while (m.State.Day < today) { m.AdvanceDay(new[] { "24", "192", "190" }); m.Saga.Arc = null; m.Saga.Down.Clear(); } // Raids don't spoil the run: breakage is screenshotted separately.
        s.RevenueHistory = Enumerable.Range(0, 28).Select(i => 900 + i * 130 + i % 7 * 420).ToList(); s.RevenueTotal = s.RevenueHistory.Sum(); foreach (var (id, sum) in new[] { ("24", 21_300), ("348", 34_100), ("184", 15_800), ("340", 9_700), ("190", 6_200) }) s.RevenueByGood[id] = sum;
        foreach (string d in s.Diner.Menu.Keys.Take(2).ToList()) s.Diner.Menu[d] = today; foreach (string id in new[] { "334", "72", "24" }) m.Buy(id, 20, int.MaxValue);
    }

    IEnumerable<int> InvestLook()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var p = Game1.player; var m = this.Ex.Market; p.Money = 1_250_000; bool all = false;
        foreach (string state in new[] { "part", "full" })
        {
            this.Thrive(m, all); var s = m.State.Player; Bag(Make("24", 35), Make("334", 5)); if (all) { m.Saga.Down["dairy"] = m.State.Day + 4; m.Saga.Down["diner"] = m.State.Day + 3; m.Saga.Defense["guards"] = 2; m.PlantOf("bakery")!.Paused = true; m.PlantOf("smelter")!.DepotOnly = true; m.State.Player.Family.Shops.Add(new Shop { Owner = "Abigail", Kind = "caves", Level = 1, Paid = 3_450 }); } all = true;
            foreach (var (w, h) in new[] { (1280, 720), (1728, 1040) })
            {
                Game1.game1.SetWindowSize(w, h); yield return 30; string at = $"look-{state}-{w}";
                this.market.Open(Tab.Market); this.Screen.ShowGood("334"); foreach (int k in this.Snap(at + "-1-trade")) yield return k; foreach (int k in this.Press("График")) yield return k; foreach (int k in this.Snap(at + "-2-details")) yield return k; foreach (int k in this.Press("Торговля")) yield return k; foreach (int k in this.Press("Склад")) yield return k; foreach (int k in this.Snap(at + "-3-depot")) yield return k;
                this.market.Open(Tab.Works); foreach (int k in this.Press("Сыроварня")) yield return k; foreach (int k in this.Snap(at + "-4-dairy")) yield return k; foreach (int k in this.Press("Плавильня")) yield return k; foreach (int k in this.Snap(at + "-5-smelter")) yield return k; foreach (int k in this.Press("Ресторан")) yield return k; foreach (int k in this.Snap(at + "-6-diner")) yield return k; if (state == "part") foreach (int k in this.Hover("Пицца", at + "-7-dish-tip")) yield return k;
                this.market.Open(Tab.Company); foreach (int k in this.Snap(at + "-8-company")) yield return k; this.market.Open(Tab.Contracts); foreach (int k in this.Snap(at + "-9-contracts")) yield return k;
            }
        }
    }

    /// English labels are longer: we look at all our screens and the tab strip when there are fewer tabs.
    IEnumerable<int> InvestEnglish()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; Game1.player.Money = 1_250_000; this.Thrive(m, false); Bag(Make("24", 35)); LocalizedContentManager.CurrentLanguageCode = LocalizedContentManager.LanguageCode.en; yield return 30; Game1.game1.SetWindowSize(1280, 720); yield return 30;
        this.market.Open(Tab.Market); foreach (int k in this.Snap("en-1-trade")) yield return k; foreach (int k in this.Press("Depot")) yield return k; foreach (int k in this.Snap("en-2-depot")) yield return k; this.Screen.Go(Tab.Works); foreach (int k in this.Press("Creamery")) yield return k; foreach (int k in this.Snap("en-3-dairy")) yield return k; foreach (int k in this.Press("Atelier")) yield return k; foreach (int k in this.Snap("en-4-atelier")) yield return k; foreach (int k in this.Press("Restaurant")) yield return k; foreach (int k in this.Snap("en-5-diner")) yield return k;
        this.Screen.Go(Tab.Company); foreach (int k in this.Snap("en-6-company")) yield return k; this.Screen.Go(Tab.Contracts); foreach (int k in this.Snap("en-7-contracts")) yield return k;
        var pages = (System.Collections.IDictionary)typeof(ExchangeMenu).GetField("pages", Any)!.GetValue(this.Screen)!; pages.Remove(Tab.Family); pages.Remove(Tab.Club); this.Screen.Go(Tab.Company); foreach (int k in this.Drawn()) yield return k; Check("there are no hidden tabs in the bar", !this.Reads("Family") && !this.Reads("Club") && this.Reads("Defense")); this.Screen.Go(Tab.Family); this.Screen.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Right); foreach (int k in this.Snap("en-8-seven-tabs")) yield return k;
    }

    /// Every button of the investment tabs is clicked once, in every view and at both widths.
    IEnumerable<int> InvestKeys()
    {
        Watch(); foreach (int w in this.Start()) yield return w; var p = Game1.player; var m = this.Ex.Market; this.Thrive(m, false); Bag(Make("24", 35), Make("334", 5)); m.State.Player.Contracts.Add(new Contract { Id = 9001, Good = "334", Buyer = "gus", Quantity = 200, Factor = 1.3, Term = 8, OfferEnd = m.State.Day + 3, Due = m.State.Day + 8 });
        foreach (var (w, h) in new[] { (1280, 720), (1728, 1040) })
        {
            Game1.game1.SetWindowSize(w, h); yield return 30; this.market.Open(Tab.Market); int clicks = 0, seen = 0, outside = 0, tabs = TabsOf(this.Screen).Count;
            foreach (var (tab, view) in new[] { (Tab.Market, ""), (Tab.Market, "Склад"), (Tab.Works, "Сыроварня"), (Tab.Works, "Ателье"), (Tab.Works, "Ресторан"), (Tab.Contracts, ""), (Tab.Company, "") })
            {
                p.Money = 5_000_000; this.Screen.Go(tab); if (view != "") foreach (int k in this.Press(view)) yield return k; else foreach (int k in this.Drawn()) yield return k; int n = this.Zones().Count; seen += n - tabs;
                for (int i = tabs; i < n; i++)
                {
                    this.Screen.Go(tab); if (view != "" && this.ButtonAt(view) is { } r) this.Screen.receiveLeftClick(r.Center.X, r.Center.Y); foreach (int k in this.Drawn()) yield return k; var zones = this.Zones(); if (i >= zones.Count) break; var z = zones[i]; if (!new Rectangle(this.Screen.xPositionOnScreen, this.Screen.yPositionOnScreen, this.Screen.width, this.Screen.height).Contains(z)) outside++;
                    hand = z.Center; this.Screen.receiveLeftClick(z.Center.X, z.Center.Y); clicks++; if (i % 5 == 0) this.Screen.receiveScrollWheelAction(i % 2 == 0 ? 1 : -1); hand = new Point(2, 2); if (p.Money < 0) Check("the wallet doesn't go negative", false);
                }
            }
            Check($"investment buttons work at {w}×{h}", clicks > seen * .9 && outside == 0, $"clicks {clicks} of {seen}, outside the frame {outside}"); Game1.exitActiveMenu(); yield return 5;
        }
    }
}
