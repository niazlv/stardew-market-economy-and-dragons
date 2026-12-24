// Plays by itself: starts a farm, trades, sleeps, saves and loads, takes screenshots. Run: tests/ingame/run.sh
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text.Json;
using Microsoft.Xna.Framework; using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI; using StardewModdingAPI.Events; using StardewValley; using StardewValley.Menus; using StardewValley.Objects;
using ValleyExchange; using ValleyExchange.Core; using ValleyExchange.UI; using SObject = StardewValley.Object;
namespace ExchangeHarness;

/// Each part is an IEnumerable<int> method named after it (economy → Economy); the parts live in neighboring files of this same class.
public sealed partial class ModEntry : Mod
{
    const System.Reflection.BindingFlags Any = (System.Reflection.BindingFlags)62;
    static readonly string Part = Environment.GetEnvironmentVariable("PART") ?? "economy", Out = Environment.GetEnvironmentVariable("OUT")!;
    IEnumerator<int>? script; int wait, tick, failed; string? shot; ValleyExchange.ModEntry market = null!; int shippingTotal;
    Exchange? Opened => (Exchange?)typeof(ValleyExchange.ModEntry).GetProperty("Exchange", Any)!.GetValue(this.market);
    Exchange Ex => this.Opened!;

    void Say(string s) { File.AppendAllText(Path.Combine(Out, Part + ".log"), s + "\n"); this.Monitor.Log("TEST " + s, LogLevel.Info); }
    void Check(string name, bool ok, string info = "") { Say($"{(ok ? "ok  " : "FAIL")} {name}{(info == "" ? "" : "  — " + info)}"); if (!ok) this.failed++; }

    /// The test gives the hero millions and racks up days: with Steam connected this unlocks achievements on the player's real account.
    static bool CutSteam()
    {
        var program = typeof(Game1).Assembly.GetType("StardewValley.Program")!; var none = typeof(Game1).Assembly.GetType("StardewValley.SDKs.NullSDKHelper")!;
        program.GetField("_sdk", Any)!.SetValue(null, Activator.CreateInstance(none, true)); return program.GetProperty("sdk", Any)!.GetValue(null)!.GetType() == none;
    }

    /// A normal exit crashes sound and the window, and the system writes a report about every crash and eats a whole core doing it. The result is already in the log, so we kill it right away.
    static void Quit() => System.Diagnostics.Process.GetCurrentProcess().Kill();
    /// The game shows the window with one command, after the mods are loaded: we swap it for an empty one. It draws to memory, screenshots work. WATCH=1 to watch with your eyes.
    static void HideWindow()
    {
        if (Environment.GetEnvironmentVariable("WATCH") == "1") return; var show = typeof(Game).Assembly.GetType("Sdl+Window")!.GetField("Show", Any)!; show.SetValue(null, Delegate.CreateDelegate(show.FieldType, typeof(ModEntry).GetMethod("NoWindow", Any)!));
    }
    static void NoWindow(IntPtr window) { }
    static void Awake() { if (Game1.options != null) Game1.options.pauseWhenOutOfFocus = false; }

    public override void Entry(IModHelper h)
    {
        HideWindow();
        if (!CutSteam()) { Say("FAIL Steam did not disconnect, can't play"); Quit(); }
        // While the guest is loading, SMAPI sends no events, and the game is paused in a background window: we unpause in the game itself.
        new HarmonyLib.Harmony("harness.focus").Patch(typeof(Game1).GetMethod("Update", Any), new HarmonyLib.HarmonyMethod(typeof(ModEntry).GetMethod("Awake", Any)));
        h.Events.GameLoop.GameLaunched += (_, _) => { if (h.ModRegistry.Get("ValleyExchange.Market") is not { } info) return; this.market = (ValleyExchange.ModEntry)info.GetType().GetProperty("Mod")!.GetValue(info)!; };
        h.Events.Display.Rendered += (_, _) => this.frames++;
        h.Events.GameLoop.UpdateTicked += (_, _) =>
        {
            Tidy();
            this.tick++; if (this.tick > 60 * 150) { Say($"FAIL time is up  — menu {Game1.activeClickableMenu}, scene {Game1.CurrentEvent?.id}, event {Game1.farmEvent}, night menus {string.Join(",", Game1.endOfNightMenus)}, newDay {Game1.newDay}, fade {Game1.fadeToBlack} {Game1.fadeToBlackAlpha:0.00}, place {Game1.currentLocation?.Name}, can move {Game1.player?.CanMove}, warping {Game1.isWarping}, request {Game1.locationRequest?.Name}, dialogue {Game1.dialogueUp}, asleep {Game1.player?.isInBed.Value}"); Quit(); }
            if (this.shot == null && this.tick % 4 != 0) GameRunner.instance.SuppressDraw();
            // Under load several logic steps go into one frame, and it may not have been drawn: we only capture a fresh picture.
            if (this.shot == null) (this.shotFrom, this.shotHeld) = (this.frames, 0); else if (this.wait <= 1 && this.frames < this.shotFrom + 2 && this.shotHeld++ < 300) return;
            if (this.shot != null && this.wait <= 1) this.Shoot(); if (this.wait-- > 0) return;
            this.script ??= ((IEnumerable<int>)typeof(ModEntry).GetMethods(Any).First(m => m.Name.Equals(Part, StringComparison.OrdinalIgnoreCase) && m.GetParameters().Length == 0 && m.ReturnType == typeof(IEnumerable<int>)).Invoke(this, null)!).GetEnumerator();
            try { if (this.script.MoveNext()) this.wait = this.script.Current; else { Say(this.failed == 0 ? "ALL OK" : $"FAILURES: {this.failed}"); Quit(); } }
            catch (Exception x) { Say("FAIL " + x); Quit(); }
        };
    }

    /// The game draws the world and the interface into two textures, we combine them ourselves.
    void Shoot()
    {
        var a = Game1.game1.screen; var u = Game1.game1.uiScreen; int w = a.Width, h = a.Height; var px = new Color[w * h]; a.GetData(px);
        if (u != null) { int uw = u.Width, uh = u.Height; var up = new Color[uw * uh]; u.GetData(up); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = up[y * uh / h * uw + x * uw / w]; ref var d = ref px[y * w + x]; int k = 255 - c.A; d = new Color(Math.Min(255, c.R + d.R * k / 255), Math.Min(255, c.G + d.G * k / 255), Math.Min(255, c.B + d.B * k / 255), 255); } }
        using var t = new Texture2D(Game1.graphics.GraphicsDevice, w, h); t.SetData(px); using var f = File.Create(Path.Combine(Out, this.shot + ".png")); t.SaveAsPng(f, w, h); this.shot = null;
    }

    /// Waits until the screen is redrawn twice: logic and picture frames don't go in pairs, and the clickable spots are collected by the picture.
    int frames, shotFrom, shotHeld; IEnumerable<int> Drawn() { int from = this.frames; for (int i = 0; i < 300 && this.frames < from + 2; i++) yield return 1; }

    IEnumerable<int> Start()
    {
        while (this.tick < 90 || Game1.activeClickableMenu is not TitleMenu) yield return 5;
        LocalizedContentManager.CurrentLanguageCode = ForCover ? LocalizedContentManager.LanguageCode.en : LocalizedContentManager.LanguageCode.ru;
        (Game1.player.Name, Game1.player.farmName.Value, Game1.player.favoriteThing.Value) = ForCover ? ("Wren", "Clover", "Markets") : ("Тест", "Тестовая", "Рынок"); Game1.player.isCustomized.Value = true;
        Game1.uniqueIDForThisGame = 123456; Game1.game1.loadForNewGame(); Game1.player.eventsSeen.Add("60367"); Game1.player.currentLocation = Utility.getHomeOfFarmer(Game1.player); Game1.player.Position = new Vector2(9f, 9f) * 64f; Game1.player.isInBed.Value = true;
        Game1.saveOnNewDay = Part != "ui"; Game1.NewDay(0f); Game1.exitActiveMenu(); Game1.setGameMode(3);
        while (!Context.IsWorldReady || Game1.fadeToBlack) yield return 5; foreach (int w in this.Calm()) yield return w; yield return 30;
    }

    /// Waits until the night is over and the hero can walk; closes the shipping screen itself.
    IEnumerable<int> Calm()
    {
        for (int i = 0; i < 900; i++)
        {
            if (Game1.activeClickableMenu is ShippingMenu ship) { this.shippingTotal = ((List<int>)typeof(ShippingMenu).GetField("categoryTotals", Any)!.GetValue(ship)!)[5]; if (ship.CanReceiveInput()) ship.receiveLeftClick(ship.okButton.bounds.Center.X, ship.okButton.bounds.Center.Y); }
            else if (Game1.activeClickableMenu is LetterViewerMenu) Game1.exitActiveMenu(); else if (Game1.activeClickableMenu is DialogueBox box) box.closeDialogue(); // Otherwise the game thinks the talk goes on.
            else if (Context.IsPlayerFree && !Game1.newDay) yield break;
            yield return 2;
        }
        throw new Exception("ночь не кончилась: " + Game1.activeClickableMenu);
    }
    IEnumerable<int> Sleep() { this.shippingTotal = -1; Game1.player.isInBed.Value = true; Game1.NewDay(0f); yield return 20; foreach (int w in this.Calm()) yield return w; }

    static SObject Make(string id, int n, int q = 0, string? fruit = null)
    {
        var o = fruit is null ? (SObject)ItemRegistry.Create("(O)" + id) : new StardewValley.ItemTypeDefinitions.ObjectDataDefinition().CreateFlavoredItem(SObject.PreserveType.Wine, (SObject)ItemRegistry.Create("(O)" + fruit));
        o.Stack = n; o.Quality = q; return o;
    }
    static void Bag(params Item[] items) { for (int i = 0; i < Game1.player.Items.Count; i++) Game1.player.Items[i] = i < items.Length ? items[i] : null; }

    IEnumerable<int> Economy()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; var json = new JsonSerializerOptions { IncludeFields = true };
        Say($"goods {m.Goods.Count}: " + string.Join(", ", m.Goods.Values.GroupBy(d => d.Sector).Select(g => $"{g.Key} {g.Count()}"))); File.WriteAllText(Path.Combine(Out, "goods.json"), JsonSerializer.Serialize(m.Goods.Values.ToList(), json));
        Check("enough goods", m.Goods.Count > 250); Check("spring parsnip", m.Goods["24"].Seasons == 1 && m.Goods["24"].Lag == 4); Check("wine follows fruit", m.Goods["348"].InputSector == Sector.Fruit);

        // Shop: selling a stack, tooltip, seed prices.
        Bag(Make("24", 100), Make("348", 10, 0, "268"), ItemRegistry.Create("(O)472", 5), Make("390", 30)); int plain = this.Ex.PlainPrice(p.Items[0]); double before = m.PriceOf("24"); int unit = p.Items[0].sellToStorePrice(-1L);
        Check("the stack price is below the single item price", unit <= plain * before + 1 && unit > 0, $"one item at {plain * before:0.0}, in a stack of 100 at {unit}, usually {plain}"); Check("seeds sell as before", p.Items[2].sellToStorePrice(-1L) == this.Ex.PlainPrice(p.Items[2]));
        Check("the tooltip shows the market", p.Items[0].getDescription().Contains("На рынке"), p.Items[0].getDescription().Replace("\n", " | "));
        Utility.TryOpenShopMenu("SeedShop", "Pierre"); yield return 20; var shop = (ShopMenu)Game1.activeClickableMenu; var seeds = shop.itemPriceAndStock.First(s => s.Key is SObject { ItemId: "472" }); Check("seeds follow the harvest", seeds.Value.Price == (int)Math.Round(20 * m.SeedFactor("24")), $"{seeds.Value.Price} g. instead of the usual 20");
        int money = p.Money; var slot = shop.inventory.inventory[0].bounds; shop.receiveLeftClick(slot.Center.X, slot.Center.Y); Check("the stall paid the market price", p.Money - money == unit * 100, $"+{p.Money - money}"); Check("the price sagged", m.PriceOf("24") < before, $"{before:0.00} → {m.PriceOf("24"):0.00}"); Check("the proceeds are recorded", Math.Abs(m.State.Player.RevenueToday - unit * 100) < 1);
        this.shot = "shop"; yield return 10; Game1.exitActiveMenu(); yield return 10;

        // Night: several stacks of one good, different quality, a mini shipping bin. Payout, shipping screen and market must match.
        var bin = Game1.getFarm().getShippingBin(p); foreach (var item in new Item[] { Make("24", 40), Make("24", 40), Make("24", 25, 2), Make("348", 6, 0, "268"), Make("348", 6, 0, "400"), Make("80", 3), ItemRegistry.Create("(O)472", 7) }) bin.Add(item);
        var mini = new Chest(true, new Vector2(60, 20), "248") { SpecialChestType = Chest.SpecialChestTypes.MiniShippingBin }; Game1.getFarm().objects[new Vector2(60, 20)] = mini; mini.Items.Add(Make("24", 50)); mini.Items.Add(Make("184", 4));
        money = p.Money; double today = m.State.Player.RevenueToday, wine = m.PriceOf("348"); foreach (int w in this.Sleep()) yield return w; int paid = p.Money - money, sold = m.State.Player.RevenueHistory[^1] - (int)today, seedMoney = this.Ex.PlainPrice(ItemRegistry.Create("(O)472")) * 7;
        Check("the payout matches the shipping screen", paid == this.shippingTotal, $"wallet +{paid}, screen {this.shippingTotal}"); Check("the market recorded the same proceeds", Math.Abs(paid - seedMoney - sold) <= 170, $"market {sold} + seeds {seedMoney}, the gap comes from rounding to whole numbers per item"); Check("wine got cheaper after a batch", m.PriceOf("348") < wine, $"{wine:0.00} → {m.PriceOf("348"):0.00}"); Check("market day = game day", m.State.Day == Game1.Date.TotalDays, $"{m.State.Day}");

        // Orders, ads, shares, a new market.
        for (int i = 0; i < 6 && m.State.Player.Contracts.Count == 0; i++) foreach (int w in this.Sleep()) yield return w; var c = m.State.Player.Contracts.First(); m.Accept(c.Id); Bag(Make(c.Good, c.Quantity / 2, 4), Make(c.Good, c.Quantity, c.MinQuality)); money = p.Money; int count = 0, got = 0; this.Ex.DeliverFromBag(c, (n, gold) => (count, got) = (n, gold));
        Check("the order is delivered from the bag", count == c.Quantity && p.Money - money == got && m.State.Player.ContractsDone == 1, $"{T.Good(c.Good)} ×{count} = {got} g."); Check("the worst quality went first", p.Items[0]?.Stack == c.Quantity / 2 && p.Items[1] is null);
        p.Money = 5_000_000; p.Money += m.TradeShares("dairy", 510, p.Money) ?? 0; m.SetPolicy("dairy", FirmPolicy.Restrict); p.Money -= m.Advertise(Sector.Artisan, 1, p.Money) ?? 0; m.State.Player.Brand = 30; p.Money -= m.Expand(p.Money) ?? 0; Check("control, ads, new market", m.Controls("dairy") && m.State.Player.Ads.Count == 1 && m.State.Player.Level == 1, $"left {p.Money} g.");

        // Save, quit, load: the market must continue from the same place.
        foreach (int w in this.Sleep()) yield return w; string live = JsonSerializer.Serialize(this.Ex.Market.State, json); int cash = p.Money, day = Game1.Date.TotalDays; string slotName = Constants.SaveFolderName!;
        Game1.ExitToTitle(); while (Game1.activeClickableMenu is not TitleMenu || Context.IsWorldReady) yield return 10; yield return 60; Check("the market is closed in the menu", this.Opened is null);
        SaveGame.Load(slotName); Game1.exitActiveMenu(); while (!Context.IsWorldReady) yield return 10; yield return 60; Check("the same day loaded", Game1.Date.TotalDays == day && Game1.player.Money == cash, $"day {day}, {cash} g."); string loaded = JsonSerializer.Serialize(this.Ex.Market.State, json);
        File.WriteAllText(Path.Combine(Out, "a.json"), live); File.WriteAllText(Path.Combine(Out, "b.json"), loaded); Check("the market is the same after loading", live == loaded, $"{live.Length / 1024} KB");

        // Television.
        new TV("1466", Vector2.Zero).checkForAction(Game1.player); yield return 30; var box = Game1.activeClickableMenu as DialogueBox; Check("channel on the TV", box != null && box.responses.Any(r => r.responseKey == Patches.TvChannel)); this.shot = "tv"; yield return 10;
        box!.selectedResponse = Array.FindIndex(box.responses, r => r.responseKey == Patches.TvChannel); box.safetyTimer = 0; box.receiveLeftClick(box.x + 40, box.y + 40); yield return 60; Check("the channel opens the exchange", Game1.activeClickableMenu is ExchangeMenu, $"{Game1.activeClickableMenu}");
    }

    /// The tabs currently in the strip: family may be off, neighbors are only visible together.
    static List<Tab> TabsOf(ExchangeMenu menu) => ((Dictionary<Tab, Page>)typeof(ExchangeMenu).GetField("pages", Any)!.GetValue(menu)!).Keys.OrderBy(t => t).ToList();

    IEnumerable<int> Ui()
    {
        foreach (int w in this.Start()) yield return w; var m = this.Ex.Market; var p = Game1.player; var rng = new Random(1); string[] mine = { "24", "192", "190", "348", "424", "176", "16", "72" };
        m.State.Day -= 40; foreach (var e in m.State.Archive) { e.Start -= 40; e.End -= 40; }
        for (int day = 0; day < 40; day++) { foreach (string id in mine) if (rng.NextDouble() < .5) { double v = m.DepthOf(id) * (.3 + rng.NextDouble()); m.RecordSale(id, v, v * m.SellFactor(id, v), 1.5); } m.AdvanceDay(mine); }
        int today = m.State.Day; for (int i = 0; i < 30 && m.State.Player.Contracts.Count < 5; i++) { foreach (var c in m.State.Player.Contracts) c.OfferEnd = today + 9; m.AdvanceDay(mine); m.State.Day = today; m.State.Seed++; }
        foreach (var c in m.State.Player.Contracts) c.OfferEnd = today + 3; m.Accept(m.State.Player.Contracts[0].Id); m.Accept(m.State.Player.Contracts[2].Id); m.State.Player.Contracts[0].Delivered = m.State.Player.Contracts[0].Quantity / 3;
        p.Money = 1_250_000; m.State.Player.Brand = 28; m.Expand(p.Money); m.TradeShares("winery", 120, p.Money); m.Advertise(Sector.Artisan, 0, p.Money); Bag(Make("24", 35, 1), Make("190", 12, 2), Make("348", 8, 0, "268"), Make("72", 3), Make("192", 60));

        yield return 30; this.shot = "hud"; yield return 10;
        foreach (var (w, h) in new[] { (1280, 720), (1728, 1040) })
        {
            Game1.game1.SetWindowSize(w, h); yield return 30;
            this.market.Open(Tab.Market); Check("playing solo, neighbors are not visible", !TabsOf((ExchangeMenu)Game1.activeClickableMenu).Contains(Tab.Neighbors)); foreach (var tab in TabsOf((ExchangeMenu)Game1.activeClickableMenu)) { this.market.Open(tab); foreach (int k in this.Drawn()) yield return k; this.shot = $"{w}-{(int)tab}-{tab}"; yield return 2; }
            // We click every button of every tab once: nothing should crash.
            var menu = (ExchangeMenu)Game1.activeClickableMenu; var zones = (System.Collections.IList)typeof(ExchangeMenu).GetField("zones", Any)!.GetValue(menu)!; int clicks = 0, buttons = 0, tabs = TabsOf(menu).Count;
            foreach (var tab in TabsOf(menu))
            {
                menu.Go(tab); foreach (int k in this.Drawn()) yield return k; int n = zones.Count; buttons += n - tabs;
                for (int i = tabs; i < n; i++) { menu.Go(tab); foreach (int k in this.Drawn()) yield return k; if (i >= zones.Count) break; ((Action)zones[i]!.GetType().GetField("Item2")!.GetValue(zones[i])!)(); clicks++; menu.receiveScrollWheelAction(i % 2 == 0 ? 1 : -1); }
            }
            Check($"all buttons work at {w}×{h}", clicks >= 50 && clicks > buttons * .9, $"clicks {clicks}, clickable spots {buttons}, window {Game1.uiViewport.Width}×{Game1.uiViewport.Height}"); p.Money = 1_250_000; Game1.exitActiveMenu(); yield return 5;
        }
    }
}
