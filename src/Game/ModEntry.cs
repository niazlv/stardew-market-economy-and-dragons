using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using ValleyExchange.Core;
using ValleyExchange.Saga;
using ValleyExchange.UI;
using SObject = StardewValley.Object;

namespace ValleyExchange;

public sealed class ModEntry : Mod
{
    private const string SaveKey = "market";
    internal ModConfig Config { get; private set; } = new();
    /// <summary>The market of the open save: the real one for the host, a copy for a guest. null in the main menu and until the host has replied.</summary>
    internal Exchange? Exchange { get; private set; }

    internal Net.Link Link { get; private set; } = null!;
    private Net.Copy copy = null!;
    /// <summary>Farm rules: for a guest, the ones sent by the host.</summary>
    internal Net.Rules HostRules { get; private set; } = new();
    internal SagaHost? Saga { get; private set; }
    internal Household? Household { get; private set; }

    private readonly ConditionalWeakTable<ShopMenu, object> repriced = new();
    private Tab? openLater;

    public override void Entry(IModHelper helper)
    {
        this.Config = helper.ReadConfig<ModConfig>(); T.Init(helper.Translation); this.Link = new Net.Link(this); this.copy = new Net.Copy(this, this.Link); this.WireGuests(); Patches.Install(this); new Courtyard.YardHost(this);
        var on = helper.Events;
        on.GameLoop.GameLaunched += (_, _) => this.AddConfigMenu();
        // A second player on the same computer gets the same events on their screen: only the first one runs the market.
        on.GameLoop.SaveLoaded += (_, _) => { if (!First) return; if (Net.Link.Leads) this.LoadMarket(); else { this.CloseMarket(); this.copy.Ask(); } };
        on.GameLoop.DayStarted += (_, _) => { if (!First) return; if (Net.Link.Leads) this.StartDay(); else { this.Exchange?.Wake(); this.risen = Game1.Date.TotalDays; this.Rise(); } };
        on.GameLoop.DayEnding += (_, _) => { if (!First) return; this.Saga?.EndDay(); this.Exchange?.CloseDay(); };
        on.GameLoop.Saving += (_, _) => { if (First && Net.Link.Leads && this.Exchange != null) helper.Data.WriteSaveData(SaveKey, this.Exchange.Market.State); };
        on.GameLoop.ReturnedToTitle += (_, _) => { if (!First) return; this.Saga?.Raid.Drop(); this.CloseMarket(); };
        on.GameLoop.UpdateTicked += (_, _) => { if (!First) return; this.OpenPending(); this.TendGuests(); this.Saga?.Update(Game1.currentGameTime); };
        on.GameLoop.TimeChanged += (_, e) => { if (First && this.Saga is { ActionAllowed: true } s) s.Raid.OnTime(e.NewTime); };
        on.Player.Warped += (_, e) => { if (First && e.IsLocalPlayer && this.Saga is { } s) { s.Lair.OnWarped(e.OldLocation, e.NewLocation); s.Raid.OnWarped(e.OldLocation, e.NewLocation); } };
        on.Display.RenderedWorld += (_, e) => { if (First) this.Saga?.DrawWorld(e.SpriteBatch); };
        on.Content.AssetRequested += (_, e) => { if (this.Saga != null && e.NameWithoutLocale.IsEquivalentTo("Data/mail")) e.Edit(a => this.Saga?.FillMail(a.AsDictionary<string, string>().Data)); };
        on.Display.MenuChanged += (_, e) => { if (First && e.NewMenu is ShopMenu shop) this.Reprice(shop); };
        on.Display.RenderedHud += (_, e) => { if (!First) return; if (this.Exchange != null && this.Config.HudButton) HudButton.Draw(e.SpriteBatch, this.Exchange.Market); this.Saga?.DrawHud(e.SpriteBatch); };
        on.Input.ButtonPressed += this.OnButton;
        helper.ConsoleCommands.Add("exchange_boss", "Starts a story chapter today: exchange_boss <kvashnya|gorislav|mytar|stuzha|zlatozub>", (_, args) => { if (this.Exchange is { } x && args.Length > 0 && SagaCatalog.Bosses.Any(b => b.Id == args[0]) && x.Market.Saga.Arc is null) { var r = new DayReport(); x.Market.Wallet = Game1.player.Money; x.Market.BeginArc(args[0], x.Market.State.Day, r); this.Saga?.StartDay(r); } });
        helper.ConsoleCommands.Add("exchange_event", "Triggers news on the exchange: exchange_event <type> [good id]", (_, args) => this.DebugEvent(args));
    }

    private static bool First => Context.ScreenId == 0;

    private void CloseMarket() { this.awaited = null; this.risen = -1; this.Exchange = null; this.Saga = null; this.Household = null; }

    private void LoadMarket()
    {
        this.CloseMarket(); this.HostRules = this.OwnRules();
        var goods = GoodCatalog.Build(); var saved = this.Helper.Data.ReadSaveData<MarketState>(SaveKey);
        var market = saved != null ? new Market(goods, saved, this.HostRules.Market) : Market.Create(goods, unchecked((int)Game1.uniqueIDForThisGame), Game1.Date.TotalDays, this.HostRules.Market);
        this.OpenMarket(market); this.Enlist(); this.Exchange!.Census(); this.Household!.Meet();
        this.Monitor.Log($"Market open: goods {goods.Count}, {(saved != null ? "continuing the saved one" : "new")}, day {market.State.Day}.", LogLevel.Debug);
    }

    private Net.Rules OwnRules() => new()
    {
        Fights = this.Config.BossFights, Family = this.Config.Family,
        Market = new MarketSettings { Depth = Math.Clamp(this.Config.MarketDepth, .1f, 10f), Volatility = Math.Clamp(this.Config.Volatility, 0f, 3f), Events = this.Config.Events, Taxes = this.Config.Taxes, Threats = Math.Clamp(this.Config.Threats, 0f, 1f), Grudges = this.Config.Grudges },
    };

    private void OpenMarket(Market market)
    {
        market.As(Net.Link.Me); this.Exchange = new Exchange(market, this.Link, this.Monitor); this.Saga = new SagaHost(this, this.Exchange); this.Household = new Household(this, this.Exchange); if (!Net.Link.Leads) return;
        this.Exchange.Ledger.Before += name => { if (name is nameof(Market.ToggleDish) or nameof(Market.FillMenu)) market.SetDishes(Kitchen.Dishes(market)); };
        this.Exchange.Ledger.Changed += () => { this.copy.Push(market); if (market.HasSpoils) this.Saga?.Collect(); };
    }

    private void StartDay()
    {
        if (this.Exchange is not { } x) return; this.Enlist(); this.Household!.Meet(); if (x.OpenDay(Game1.Date.TotalDays) is not { } day) { this.copy.Push(x.Market); return; }
        var main = day.Firms[0]; if (main.Raid is { } raid) { raid.Plots = CropDamage.Apply(raid.CropShare, x.Market.State.Day); foreach (var r in day.Firms.Values) if (r.Raid is { } same) same.Plots = raid.Plots; }
        foreach (var (firm, report) in day.Firms) x.Ledger.Move(firm == 0 ? Net.Link.Me : firm, report.Money, report.Money - report.Returned);
        this.Saga!.Collect();
        // A guest gets their own company, or with shared money the shared one, but with their family news.
        foreach (long id in x.Market.State.Kin.Keys.Where(this.Link.Trades).ToList()) this.copy.SendWhole(x.Market, id, day.Firms.TryGetValue(id, out var own) ? own : main.For(day.Kin.TryGetValue(id, out var notes) ? notes : new()));
        this.Morning(main);
    }

    /// <summary>Morning news: the same for host and guest, the money is already settled by then.</summary>
    private void Morning(DayReport report)
    {
        this.Saga?.StartDay(report); this.Household?.StartDay(report);
        if (!this.Config.MorningNews) return;
        void Say(string text, int icon) => Game1.addHUDMessage(new HUDMessage(text, icon));
        foreach (var (firm, amount) in report.Dividends) Say(T.Get("hud.dividends", new { firm = T.Firm(firm), gold = T.Gold(amount) }), HUDMessage.newQuest_type);
        foreach (var (c, penalty) in report.Failed) Say(T.Get("hud.failed", new { good = T.Good(c.Good), gold = T.Gold(penalty) }), HUDMessage.error_type);
        foreach (var c in report.DueSoon) Say(T.Get(c.Due == Game1.Date.TotalDays ? "hud.due-today" : "hud.due-soon", new { good = T.Good(c.Good), n = c.Left }), HUDMessage.newQuest_type);
        foreach (var e in report.NewEvents.TakeLast(2)) Say(T.Get("hud.news", new { title = T.Title(e) }), HUDMessage.newQuest_type);
        if (report.NewOffers.Count > 0) Say(T.Get("hud.offer", new { good = T.Good(report.NewOffers[^1].Good) }), HUDMessage.newQuest_type);
    }

    // ───── Multiplayer ─────

    /// <summary>Sets up companies and families for guests who have already picked a name. A second player on the same screen trades from the host's pocket.</summary>
    private void Enlist()
    {
        if (this.Exchange is not { } x) return; var guests = this.Guests(); x.Market.Enlist(guests, Game1.player.team.useSeparateWallets.Value, Folk().Select(f => f.UniqueMultiplayerID)); x.CountPeople(); x.Market.State.Guests = guests.Count(this.Link.Trades);
        x.Ledger.Settle(); // Merging gives deposits back, and the queue isn't saved.
    }

    private List<long> Guests()
    {
        var shared = this.Helper.Multiplayer.GetConnectedPlayers().Where(p => p.IsSplitScreen).Select(p => p.PlayerID).ToHashSet();
        return Folk().Select(f => f.UniqueMultiplayerID).Where(id => !shared.Contains(id)).ToList();
    }
    /// <summary>All the farmhands who live here, playing or not.</summary>
    private static IEnumerable<Farmer> Folk() => Game1.getAllFarmhands().Where(f => !f.isUnclaimedFarmhand && f.isCustomized.Value && f.Name.Length > 0);

    private void WireGuests()
    {
        this.copy.Asked += _ => this.Welcome(); this.copy.Ruled += rules => { this.HostRules = rules; this.Household?.Switch(); };
        this.copy.Arrived += (state, rules, report) =>
        {
            this.HostRules = rules; bool first = this.Exchange is null; if (this.Exchange is { } x) x.Market.Replace(state); else this.OpenMarket(new Market(GoodCatalog.Build(), state, rules.Market));
            this.Exchange!.CountPeople(); this.Exchange.Market.SetDishes(Kitchen.Dishes(this.Exchange.Market)); this.Household!.Meet(); this.Helper.GameContent.InvalidateCache("Data/mail");
            if (first) this.Monitor.Log($"Market received from the farm host, day {state.Day}.", LogLevel.Debug); if (report != null) { this.awaited = report; this.Rise(); }
        };
        this.Link.Left += id => { if (Net.Link.Leads) this.Exchange?.CountPeople(); };
    }

    /// <summary>The report reaches the guest before or after they wake up: we show the news once both are there.</summary>
    private DayReport? awaited; private int risen = -1;
    private void Rise() { if (this.awaited is { } report && this.Exchange?.Market.State.Day == this.risen) { this.awaited = null; this.Morning(report); } }

    private void Welcome() { this.Enlist(); this.Exchange!.Census(); this.Household!.Meet(); }

    private void TendGuests()
    {
        if (this.Exchange is not { } x) { if (Context.IsWorldReady && !Net.Link.Leads && Game1.ticks % 300 == 0 && Game1.player.Name.Length > 0) this.copy.Ask(); return; } // The message could have arrived before the host opened the market.
        if (Game1.ticks % 60 == 0) x.CountPeople(); if (!Net.Link.Leads) return;
        // A newcomer picks a name already in someone else's world: we set up the company as soon as they've named themselves. Those gone for good are merged in the morning.
        if (Game1.ticks % 60 == 30 && this.Guests().Any(id => !x.Ledger.Settled(id))) this.Welcome(); this.copy.Update(x.Market);
        // Fights and family can be switched in the middle of the day; market numbers wait for the next time the save is opened.
        if (this.HostRules.Fights != this.Config.BossFights || this.HostRules.Family != this.Config.Family) { (this.HostRules.Fights, this.HostRules.Family) = (this.Config.BossFights, this.Config.Family); this.copy.SendRules(); this.Household!.Switch(); }
        if (Game1.ticks % 120 == 0) foreach (var (name, missing) in this.Link.Misfits()) Game1.addHUDMessage(new HUDMessage(T.Get(missing ? "hud.peer.none" : "hud.peer.version", new { name }), HUDMessage.error_type));
    }

    // ───── Opening the screen ─────

    private void OnButton(object? sender, ButtonPressedEventArgs e)
    {
        if (this.Exchange is null || !First) return;
        if (Game1.activeClickableMenu is ExchangeMenu open && this.Config.OpenKey.JustPressed()) { open.exitThisMenu(); this.Helper.Input.SuppressActiveKeybinds(this.Config.OpenKey); return; }
        if (!Context.IsPlayerFree) return;
        if (e.Button.IsActionButton() && this.Saga?.OnAction(e.Cursor.GrabTile) == true) { this.Helper.Input.Suppress(e.Button); return; }
        bool hud = this.Config.HudButton && e.Button is SButton.MouseLeft or SButton.ControllerA && HudButton.Bounds.Contains(Game1.getMouseX(true), Game1.getMouseY(true));
        if (!hud && !this.Config.OpenKey.JustPressed()) return;
        this.Helper.Input.Suppress(e.Button); this.Open(Tab.Market);
    }

    internal void OpenLater(Tab tab) => this.openLater = tab;

    private void OpenPending()
    {
        if (this.openLater is not { } tab || Game1.activeClickableMenu != null || Game1.dialogueUp) return;
        this.openLater = null; this.Open(tab);
    }

    internal void Open(Tab tab)
    {
        if (this.Exchange is null) return;
        Game1.playSound("bigSelect"); Game1.activeClickableMenu = new ExchangeMenu(this.Exchange, tab);
    }

    // ───── Shops and tooltips ─────

    private void Reprice(ShopMenu shop)
    {
        if (this.Exchange is null || !this.Config.ShopPrices || shop.currency != 0 || shop.readOnly || this.repriced.TryGetValue(shop, out _)) return;
        this.repriced.Add(shop, this); var market = this.Exchange.Market;
        foreach (var (item, stock) in shop.itemPriceAndStock)
        {
            if (stock.Price <= 0 || stock.TradeItem != null || item is not SObject o || o.IsRecipe || shop.buyBackItems.Contains(item)) continue;
            double factor = GoodCatalog.KeyOf(o, market) is { } key ? market.ShopFactor(key) : o.TypeDefinitionId == "(O)" && GoodCatalog.SeedToCrop.TryGetValue(o.ItemId, out var crop) ? market.SeedFactor(crop) : 1;
            stock.Price = Math.Max(1, (int)Math.Round(stock.Price * factor));
        }
    }

    internal string TooltipLine(SObject item)
    {
        var market = this.Exchange!.Market; if (GoodCatalog.KeyOf(item, market) is not { } key) return "";
        int plain = this.Exchange.PlainPrice(item); if (plain <= 0) return "";
        return "\n\n" + T.Get("tooltip", new { gold = T.Gold(plain * market.SellFactor(key, plain)), pct = T.Pct(market.PriceOf(key)) });
    }

    private void DebugEvent(string[] args)
    {
        if (this.Exchange is null || args.Length == 0 || Catalog.Events.FirstOrDefault(e => e.Kind == args[0]) is not { } def) { this.Monitor.Log("Types: " + string.Join(", ", Catalog.Events.Select(e => e.Kind)), LogLevel.Info); return; }
        var state = this.Exchange.Market.State; var ev = new ActiveEvent { Id = state.NextId++, Kind = def.Kind, Demand = def.Demand, Supply = def.Supply, Start = state.Day, End = state.Day + def.MaxDays, Sector = def.Everything ? null : def.Sectors[0], Good = args.ElementAtOrDefault(1) };
        state.Events.Add(ev); state.Archive.Insert(0, ev); this.Monitor.Log("Launched, prices will react tomorrow: " + T.Title(ev), LogLevel.Info);
    }

    private void AddConfigMenu()
    {
        var menu = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu"); if (menu is null) return;
        var m = this.ModManifest; string N(string key) => T.Get("config." + key); string Tip(string key) => T.Get($"config.{key}.tip");
        menu.Register(m, () => this.Config = new ModConfig(), () => this.Helper.WriteConfig(this.Config));
        menu.AddKeybindList(m, () => this.Config.OpenKey, v => this.Config.OpenKey = v, () => N("key"));
        menu.AddNumberOption(m, () => this.Config.MarketDepth, v => this.Config.MarketDepth = v, () => N("depth"), () => Tip("depth"), .3f, 4f, .1f);
        menu.AddNumberOption(m, () => this.Config.Volatility, v => this.Config.Volatility = v, () => N("volatility"), () => Tip("volatility"), 0f, 2f, .1f);
        menu.AddBoolOption(m, () => this.Config.Events, v => this.Config.Events = v, () => N("events"), () => Tip("events"));
        menu.AddBoolOption(m, () => this.Config.ShopPrices, v => this.Config.ShopPrices = v, () => N("shops"), () => Tip("shops"));
        menu.AddBoolOption(m, () => this.Config.Tooltips, v => this.Config.Tooltips = v, () => N("tooltips"));
        menu.AddBoolOption(m, () => this.Config.HudButton, v => this.Config.HudButton = v, () => N("hud"));
        menu.AddNumberOption(m, () => this.Config.Threats, v => this.Config.Threats = v, () => N("threats"), () => Tip("threats"), 0f, 1f, .1f);
        menu.AddBoolOption(m, () => this.Config.Taxes, v => this.Config.Taxes = v, () => N("taxes"), () => Tip("taxes"));
        menu.AddBoolOption(m, () => this.Config.BossFights, v => this.Config.BossFights = v, () => N("fights"), () => Tip("fights"));
        menu.AddBoolOption(m, () => this.Config.Family, v => this.Config.Family = v, () => N("family"), () => Tip("family"));
        menu.AddBoolOption(m, () => this.Config.Grudges, v => this.Config.Grudges = v, () => N("grudges"), () => Tip("grudges"));
        menu.AddBoolOption(m, () => this.Config.MorningNews, v => this.Config.MorningNews = v, () => N("news"));
    }
}
