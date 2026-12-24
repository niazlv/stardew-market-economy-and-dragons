using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Workshops and the restaurant: all holdings as cards on the left, the selected one on the right.</summary>
internal sealed class WorksPage : Page
{
    private const string Diner = "diner";
    private static readonly Dictionary<string, string> Icons = new() { ["bakery"] = "216", ["dairy"] = "424", ["cannery"] = "342", ["brewery"] = "346", ["smelter"] = "334", ["atelier"] = "428", [Diner] = "206" };
    private static readonly Dictionary<string, string> Tastes = new() { ["soup"] = "199", ["fish"] = "227", ["sweet"] = "221", ["veggie"] = "196", ["homely"] = "216" };

    private string selected; private int first, visible = 1;
    /// <summary>The dish order is kept while the screen is open: otherwise rows would jump under the mouse after every click.</summary>
    private List<string> order = new();

    public WorksPage(ExchangeMenu menu) : base(menu)
    {
        // The recipe may already have been learned today: the cook needn't wait till morning.
        this.Market.SetDishes(Kitchen.Dishes(this.Market));
        this.selected = this.Market.Me.Plants.FirstOrDefault()?.Id ?? (this.Market.Me.Diner.Level > 0 ? Diner : BusinessCatalog.Plants[0].Id);
    }

    public override void Scroll(int rows) => this.first = Math.Clamp(this.first + rows, 0, Math.Max(0, this.Market.Dishes.Count - this.visible));

    public override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .43); this.DrawList(b, new Rectangle(area.X, area.Y, split - 10, area.Height), mouse);
        var right = new Rectangle(area.X + split + 10, area.Y, area.Width - split - 10, area.Height); if (this.selected == Diner) this.DrawDiner(b, right, mouse); else this.DrawPlant(b, this.selected, right, mouse);
    }

    /// <summary>The door was closed by the tax office, not a raid. If it was both, name the one that holds longer.</summary>
    private bool Sealed(string id) => this.Market.Tax.Seals.Contains(id) && !(this.Market.Tax.Overlap.TryGetValue(id, out var dates) && dates.Damage > dates.Seal);
    private int DaysDown(string id) => Math.Max(0, this.Market.Down.GetValueOrDefault(id) - this.State.Day);

    // ───── Holdings ─────

    private void DrawList(SpriteBatch b, Rectangle area, Point mouse)
    {
        var p = this.Market.Me; int y = area.Y; double week = p.Plants.Sum(s => s.History.TakeLast(7).Sum()) + p.Diner.History.TakeLast(7).Sum();
        Ui.Text(b, T.Get("works.week"), area.X, y, Ui.Soft); if (p.Plants.Count > 0 || p.Diner.Level > 0) Ui.Right(b, Bits.Signed(week), area.Right, y, Bits.Tone(week)); y += 38;
        int h = Math.Clamp((area.Bottom - y) / (BusinessCatalog.Plants.Length + 1), 62, 88);
        foreach (var def in BusinessCatalog.Plants)
        {
            var st = this.Market.PlantOf(def.Id); int off = this.DaysDown(def.Id); string text; var tone = Ui.Soft;
            if (st is null) text = T.Get("works.none"); else if (off > 0) (text, tone) = (T.Get(this.Sealed(def.Id) ? "works.sealed" : "works.down", new { days = T.Days(off) }), Ui.Down); else if (st.Paused) text = T.Get("works.paused");
            else if (st.LastMade > 0) text = T.Get("works.made", new { good = T.Good(def.Lines[st.Line].Output), n = st.LastMade }); else if (st.History.Count > 0 && st.Store && this.Market.DepotFree == 0) (text, tone) = (T.Get("works.full"), Ui.Down); else if (st.History.Count > 0 && st.DepotOnly) (text, tone) = (T.Get("works.idle"), Ui.Down);
            else text = T.Get("works.tomorrow"); // Just built, repaired or unpaused.
            this.Card(b, new Rectangle(area.X, y, area.Width, h - 6), def.Id, T.Get($"plant.{def.Id}.name"), text, tone, st?.Level ?? 0, st?.History, this.Market.PlantCost(def.Id), mouse); y += h;
        }
        {
            var d = p.Diner; int off = this.DaysDown(Diner); string text; var tone = Ui.Soft; if (d.Level == 0) text = T.Get("diner.none"); else if (off > 0) (text, tone) = (T.Get(this.Sealed(Diner) ? "works.sealed" : "diner.down", new { days = T.Days(off) }), Ui.Down);
            else if (d.Menu.Count == 0) (text, tone) = (T.Get("diner.nomenu"), Ui.Down); else if (d.History.Count == 0) text = T.Get("diner.tomorrow"); else text = T.Get("diner.short", new { n = d.Guests, stars = Stars(d.Rating) });
            this.Card(b, new Rectangle(area.X, y, area.Width, h - 6), Diner, T.Get("diner.name"), text, tone, d.Level, d.History, BusinessCatalog.Diners[1].Cost, mouse);
        }
    }

    private static string Stars(double rating) => rating.ToString("0.0", CultureInfo.InvariantCulture);

    private void Card(SpriteBatch b, Rectangle r, string id, string name, string status, Color tone, int level, List<int>? history, int cost, Point mouse)
    {
        bool on = id == this.selected, own = level > 0, broken = own && this.DaysDown(id) > 0; int mid = r.Center.Y;
        Ui.Fill(b, r, on ? Bits.Chosen : r.Contains(mouse) ? Bits.Hover : broken ? Bits.Bad : own ? new Color(255, 236, 190) : Color.White * .15f); Ui.Fill(b, r.X, r.Y, 6, r.Height, on || broken ? Ui.Down : own ? Ui.Up : Ui.Line);
        Ui.Item(b, Icons[id], r.X + 18, mid - 22, 44, own ? 1f : .55f); int text = r.X + 76, end = r.Right - 14, spark = end - 204;
        int width = (!own ? end - 130 : history is { Count: > 0 } ? spark : end) - text - 10; Ui.Fit(b, name, text, mid - 28, width, own ? Ui.Ink : Ui.Soft); Bits.Note(b, status, text, mid + 2, width, tone);
        if (!own) Ui.Right(b, T.Gold(cost), end, mid - 14, Game1.player.Money >= cost ? Ui.Gold : Ui.Soft);
        else if (history is { Count: > 0 }) { int last = history[^1]; Ui.Spark(b, history, new Rectangle(spark, mid - 16, 84, 32), 28, last < 0 ? Ui.Down : Ui.Up); Ui.Right(b, Bits.Signed(last), end, mid - 14, Bits.Tone(last)); }
        this.Menu.Zone(r, () => { this.selected = id; this.first = 0; Game1.playSound("smallSelect"); });
    }

    // ───── Workshop ─────

    private void DrawPlant(SpriteBatch b, string id, Rectangle area, Point mouse)
    {
        var def = BusinessCatalog.Plant(id); var st = this.Market.PlantOf(id); int level = st?.Level ?? 0, max = BusinessCatalog.PlantScale.Length - 1, y = area.Y, off = this.DaysDown(id);
        int pips = max * 24 - 4, lines = def.Lines.Count(this.Market.LineWorks); bool tight = st != null && off == 0 && area.Height < 376 + lines * 52; // Four lines on a short screen: the chart matters more than the description, which goes into a tooltip.
        if (tight && new Rectangle(area.X, y, area.Width - pips - 16, 44).Contains(mouse)) this.Menu.Tip(T.Get($"plant.{id}.about")); Ui.Title(b, T.Get($"plant.{id}.name"), area.X, y, area.Width - pips - 16); Bits.Levels(b, area.Right - pips, y + 12, level, max); if (new Rectangle(area.Right - pips, y, pips, 40).Contains(mouse)) this.Menu.Tip(T.Get("works.level.tip", new { n = level, max })); y += 48;
        if (off > 0) { this.Banner(b, new Rectangle(area.X, y, area.Width, 40), T.Get(this.Sealed(id) ? "works.sealed.on" : "works.broken", new { date = T.Date(this.State.Day + off) })); y += 48; } else if (!tight) y += Ui.Wrap(b, T.Get($"plant.{id}.about"), area.X, y, area.Width, Ui.Soft) + 8;

        Ui.Text(b, T.Get(st is null ? "works.can" : "works.line"), area.X, y); Bits.Note(b, T.Get("works.line.note"), area.X + 200, y + 4, area.Width - 200, right: true); y += 34;
        for (int i = 0; i < def.Lines.Length; i++)
        {
            if (!this.Market.LineWorks(def.Lines[i])) continue; var r = new Rectangle(area.X, y, area.Width, 48); this.DrawLine(b, r, def, i, st, mouse); y += 52;
        }
        y += 4;
        if (st != null)
        {
            int x = area.X; x += this.Toggle(b, x, y, id, "pause", st.Paused, mouse); x += this.Toggle(b, x, y, id, "depotonly", st.DepotOnly, mouse); this.Toggle(b, x, y, id, "store", st.Store, mouse); y += 36;
            var line = def.Lines[st.Line]; int n = this.Market.PlantOutput(def, line, st.Level), days = line.Inputs.Min(i => (this.Market.Lot(i.Id)?.Count ?? 0) / Math.Max(1, i.Count * n)); bool some = line.Inputs.Any(i => this.Market.Lot(i.Id) != null);
            if (st.DepotOnly || some) { bool dry = st.DepotOnly && days == 0; Bits.Note(b, T.Get(days > 0 ? "works.stock" : some ? "works.stock.part" : "works.stock.none", new { days = T.Days(days) }), area.X, y, area.Width, dry ? Ui.Down : Ui.Soft); y += 28; }
        }

        const int foot = 68; string shown = def.Lines[Math.Max(0, st?.Line ?? this.Best(def, 1))].Output; int chart = Math.Min(230, area.Bottom - y - foot - 34);
        if (chart >= 60)
        {
            Ui.Text(b, st != null ? T.Get("works.history") : T.Get("works.price", new { good = T.Good(shown) }), area.X, y, Ui.Soft); if (st != null) Ui.Right(b, T.Get("works.total", new { gold = Bits.Signed(st.Total) }), area.Right, y, Bits.Tone(st.Total)); y += 32; var box = new Rectangle(area.X, y, area.Width, chart); int unit = this.Market.Goods[shown].BasePrice;
            this.Menu.Tip(st != null ? Ui.Chart(b, st.History, box, this.State.Day, v => T.Num(v), 0, Ui.Gold, mouse, fromZero: true) : Ui.Chart(b, this.State.Goods[shown].History, box, this.State.Day, v => T.Num(unit * v / 100), 100, Ui.Up, mouse));
        }
        this.DrawBuild(b, def, st, level, max, new Rectangle(area.X, area.Bottom - foot + 6, area.Width, foot - 6), mouse);
    }

    private int Best(PlantDef def, int level) => Enumerable.Range(0, def.Lines.Length).Where(i => this.Market.LineWorks(def.Lines[i])).OrderByDescending(i => this.Market.LineProfit(def, def.Lines[i], level)).FirstOrDefault();

    /// <summary>A line: daily input, arrow, output and profit at today's prices.</summary>
    private void DrawLine(SpriteBatch b, Rectangle r, PlantDef def, int index, PlantState? st, Point mouse)
    {
        var line = def.Lines[index]; int level = Math.Max(1, st?.Level ?? 0), n = this.Market.PlantOutput(def, line, level), profit = this.Market.LineProfit(def, line, level), x = r.X + 14; bool on = st?.Line == index, hover = r.Contains(mouse);
        Bits.Line(b, r, on, hover && st != null, index % 2 == 1); if (hover) this.Menu.Tip(T.Get(st is null ? "works.line.build" : on ? "works.line.on" : "works.line.pick"));
        if (st != null) this.Menu.Zone(r, () => this.Set(def.Id, "line", index, "smallSelect"));
        foreach (var (raw, count) in line.Inputs)
        {
            var icon = new Rectangle(x, r.Y + 6, 36, 36); bool over = icon.Contains(mouse); if (over) { Ui.Fill(b, icon, Color.White * .6f); this.Menu.Tip(T.Get("works.raw.tip", new { good = T.Good(raw), n = count * n, gold = T.Gold(this.Market.Goods[raw].BasePrice * this.Market.PriceOf(raw)) })); }
            Ui.Item(b, raw, icon.X + 2, icon.Y + 2, 32); Ui.Text(b, $"x{count * n}", x + 40, r.Y + 14, Ui.Soft, scale: .8f); this.Menu.Zone(icon, () => this.Menu.ShowGood(raw)); x += 96;
        }
        x = r.X + 14 + 2 * 96; Bits.Flow(b, x, r.Y + 17); x += 36; Ui.Item(b, line.Output, x, r.Y + 8, 32); string gain = Bits.Signed(profit); int right = r.Right - 12 - (int)Ui.Size(gain).X;
        Ui.Fit(b, T.Good(line.Output), x + 42, r.Y + 10, right - x - 42 - 74); Ui.Right(b, $"x{n}", right - 14, r.Y + 14, Ui.Soft, scale: .8f); Ui.Text(b, gain, right, r.Y + 10, Bits.Tone(profit));
    }

    private void Set(string plant, string lever, int value, string sound) => this.Exchange.Do<bool>(nameof(Market.SetPlant), ok => Game1.playSound(ok ? sound : "cancel"), plant, lever, value);

    private int Toggle(SpriteBatch b, int x, int y, string plant, string key, bool on, Point mouse)
    {
        string label = T.Get("works." + key); int w = 36 + (int)(Ui.Size(label).X * .9f); var r = new Rectangle(x, y, w, 32); Bits.Check(b, x, y + 2, on); Ui.Text(b, label, x + 36, y + 3, on ? Ui.Ink : r.Contains(mouse) ? Ui.Gold : Ui.Soft, scale: .9f);
        if (r.Contains(mouse)) this.Menu.Tip(T.Get($"works.{key}.tip")); this.Menu.Zone(r, () => this.Set(plant, key, on ? 0 : 1, "drumkit6")); return w + 22;
    }

    private void Banner(SpriteBatch b, Rectangle r, string text) { Ui.Fill(b, r, Bits.Bad); Ui.Fill(b, r.X, r.Y, 6, r.Height, Ui.Down); Ui.Fit(b, text, r.X + 18, r.Y + 7, r.Width - 30, Ui.Down); }

    private void DrawBuild(SpriteBatch b, PlantDef def, PlantState? st, int level, int max, Rectangle r, Point mouse)
    {
        Ui.Fill(b, r, Color.White * .3f); if (level >= max) { Ui.Fit(b, T.Get("works.max"), r.X + 14, r.Center.Y - 14, r.Width - 28, Ui.Soft); return; }
        int cost = this.Market.PlantCost(def.Id), next = level + 1, wallet = Game1.player.Money; var line = def.Lines[Math.Max(0, st?.Line ?? this.Best(def, 1))]; int more = this.Market.LineProfit(def, line, next) - (level > 0 ? this.Market.LineProfit(def, line, level) : 0);
        string? stop = !this.Market.PlantAvailable(def.Id) ? T.Get("works.nogoods") : next > this.Market.Me.Level + 1 ? T.Get("works.need-market", new { market = T.Get($"level.{Catalog.Levels[next - 1].Id}") }) : wallet < cost ? T.Get("no-money") : null;
        string pays = more > 0 ? T.Get("works.payback", new { days = T.Days((int)Math.Ceiling(cost / (double)more)) }) : T.Get("works.nopayback"); var button = new Rectangle(r.Right - 246, r.Y + 6, 238, r.Height - 12); int w = button.X - r.X - 26;
        Ui.Fit(b, level == 0 ? T.Get("works.first") : T.Get("works.next", new { n = (BusinessCatalog.PlantScale[next] / (double)BusinessCatalog.PlantScale[level]).ToString("0.#", CultureInfo.InvariantCulture) }), r.X + 14, r.Y + 6, w); Bits.Note(b, stop ?? pays, r.X + 14, r.Y + 34, w, stop != null ? Ui.Down : Ui.Soft);
        this.Menu.Button(b, button, T.Get(level == 0 ? "works.build" : "works.expand", new { gold = T.Gold(cost) }), mouse, () => this.Exchange.Do<int?>(nameof(Market.BuildPlant), paid =>
        {   // A new workshop takes on the most profitable one right away.
            Game1.playSound(paid is null ? "cancel" : "reward"); if (paid != null && level == 0) this.Exchange.Do<bool>(nameof(Market.SetPlant), _ => { }, def.Id, "line", this.Best(def, 1));
        }, def.Id), stop is null, stop ?? T.Get("works.build.tip"), confirm: "plant-" + def.Id);
    }

    // ───── Restaurant ─────

    private void DrawDiner(SpriteBatch b, Rectangle area, Point mouse)
    {
        var d = this.Market.Me.Diner; int y = area.Y, max = BusinessCatalog.Diners.Length - 1, wallet = Game1.player.Money, off = this.DaysDown(Diner); var (seats, slots, _, upkeep) = BusinessCatalog.Diners[d.Level]; string name = T.Get("diner.name");
        Ui.Title(b, name, area.X, y, area.Width); if (d.Level > 0) Bits.Levels(b, area.X + Ui.TitleWidth(name) + 18, y + 12, d.Level, max);
        if (d.Level > 0 && d.Level < max) this.Upgrade(b, new Rectangle(area.Right - 238, y, 238, 44), d.Level + 1, "diner.expand", wallet, mouse); y += 52;
        if (d.Level == 0) { this.DrawPromo(b, new Rectangle(area.X, y, area.Width, area.Bottom - y), wallet, mouse); return; }
        if (off > 0) { this.Banner(b, new Rectangle(area.X, y, area.Width, 40), T.Get(this.Sealed(Diner) ? "diner.sealed.on" : "diner.broken", new { date = T.Date(this.State.Day + off) })); y += 48; }

        // First line is yesterday's dining room, second is what draws guests.
        int half = area.Width / 2, x2 = area.X + half + 12; Bits.Rating(b, area.X, y + 3, d.Rating); Ui.Text(b, d.Rating > 0 ? Stars(d.Rating) : "-", area.X + 142, y, Ui.Gold); if (new Rectangle(area.X, y, 190, 30).Contains(mouse)) this.Menu.Tip(T.Get("diner.rating.tip"));
        Bits.Note(b, T.Get("diner.guests", new { n = d.Guests, max = seats }), area.X + 176, y + 2, x2 - area.X - 188, right: true); Ui.Text(b, T.Get("diner.yesterday"), x2, y, Ui.Soft); int last = d.History.Count > 0 ? d.History[^1] : 0; Ui.Right(b, d.History.Count > 0 ? Bits.Signed(last) : "-", area.Right, y, Bits.Tone(last)); if (new Rectangle(x2, y, half, 30).Contains(mouse)) this.Menu.Tip(T.Get("diner.upkeep.tip", new { gold = T.Gold(upkeep) })); y += 34;
        string pop = T.Get("diner.popularity"); int label = (int)Ui.Size(pop).X + 12; Ui.Text(b, pop, area.X, y, Ui.Soft); Ui.Meter(b, new Rectangle(area.X + label, y + 4, half - label, 22), d.Popularity / 100, new Color(240, 180, 50)); if (new Rectangle(area.X, y, half, 30).Contains(mouse)) this.Menu.Tip(T.Get("diner.popularity.tip", new { n = $"{d.Popularity:0}" }));
        Ui.Fit(b, T.Get("diner.craving"), x2, y, 170, Ui.Soft); string taste = T.Get("taste." + d.Craving); float w = Ui.Size(taste).X; Ui.Right(b, taste, area.Right, y, Ui.Gold); Ui.Item(b, Tastes[d.Craving], area.Right - w - 36, y, 28); if (new Rectangle(x2, y, half, 30).Contains(mouse)) this.Menu.Tip(T.Get("diner.craving.tip")); y += 40;

        y = this.DrawDishes(b, new Rectangle(area.X, y, area.Width, area.Bottom - y - 150), slots, mouse) + 10;
        int side = (int)(area.Width * .42), h = area.Bottom - y; this.Menu.Tip(Ui.Chart(b, d.History, new Rectangle(area.X, y, side, h), this.State.Day, v => T.Num(v), 0, Ui.Gold, mouse, fromZero: true)); this.DrawReviews(b, new Rectangle(area.X + side + 16, y, area.Width - side - 16, h));
    }

    private void Upgrade(SpriteBatch b, Rectangle r, int level, string key, int wallet, Point mouse)
    {
        var (seats, slots, cost, upkeep) = BusinessCatalog.Diners[level]; string gives = T.Get("diner.offer", new { seats, slots, gold = T.Gold(upkeep) });
        this.Menu.Button(b, r, T.Get(key, new { gold = T.Gold(cost) }), mouse, () => this.Exchange.Do<int?>(nameof(Market.UpgradeDiner), paid =>
        {   // The cook makes the first menu himself: nobody wants an empty dining room on opening day.
            Game1.playSound(paid is null ? "cancel" : "reward"); if (paid != null && level == 1) this.Exchange.Do<bool>(nameof(Market.FillMenu), _ => { });
        }), wallet >= cost, wallet >= cost ? gives : $"{gives}\n{T.Get("no-money")}", confirm: "diner");
    }

    private void DrawPromo(SpriteBatch b, Rectangle area, int wallet, Point mouse)
    {
        int y = area.Y; y += Ui.Wrap(b, T.Get("diner.about"), area.X, y, area.Width, Ui.Soft) + 12; var (seats, slots, _, upkeep) = BusinessCatalog.Diners[1]; var r = new Rectangle(area.X, y, area.Width, 64); Ui.Fill(b, r, Color.White * .3f);
        Bits.Note(b, T.Get("diner.offer", new { seats, slots, gold = T.Gold(upkeep) }), r.X + 14, r.Y + 20, r.Width - 290, Ui.Ink, .9f); this.Upgrade(b, new Rectangle(r.Right - 266, r.Y + 8, 258, 48), 1, "diner.open", wallet, mouse); y += 78;
        y = this.DrawDishes(b, new Rectangle(area.X, y, area.Width, area.Bottom - y), 0, mouse) + 12; if (y + 56 <= area.Bottom) Ui.Wrap(b, T.Get("diner.recipes"), area.X, y, area.Width, Ui.Soft);
    }

    /// <summary>All dishes the cook knows: the menu first, then the rest by profit. Returns the bottom edge.</summary>
    private int DrawDishes(SpriteBatch b, Rectangle area, int slots, Point mouse)
    {
        var d = this.Market.Me.Diner; bool open = slots > 0; const int row = 44; int y = area.Y, side = this.Market.Dishes.Count > (area.Height - 32) / row ? 32 : 0, cFresh = area.Right - side - 76, cCost = open ? cFresh - 24 : area.Right - side - 12, cPrice = cCost - 108, cTags = cPrice - 140;
        Ui.Text(b, open ? T.Get("diner.menu", new { n = d.Menu.Count, max = slots }) : T.Get("diner.preview"), area.X, y); if (new Rectangle(area.X, y, 280, 30).Contains(mouse)) this.Menu.Tip(T.Get("diner.menu.tip"));
        Ui.Right(b, T.Get("diner.price"), cPrice, y + 4, Ui.Soft, scale: .8f); Ui.Right(b, T.Get("diner.cost"), cCost, y + 4, Ui.Soft, scale: .8f); if (open) Bits.Note(b, T.Get("diner.fresh"), cFresh, y + 4, 72, right: true); y += 32;
        if (this.order.Count != this.Market.Dishes.Count) this.order = this.Market.Dishes.Values.OrderByDescending(x => d.Menu.ContainsKey(x.Id)).ThenByDescending(x => this.Market.DishPrice(x) - this.Market.DishCost(x)).ThenBy(x => x.Id, StringComparer.Ordinal).Select(x => x.Id).ToList();
        var list = this.order.Where(this.Market.Dishes.ContainsKey).Select(id => this.Market.Dishes[id]).ToList();
        this.visible = Math.Max(1, (area.Bottom - y) / row); this.first = Math.Clamp(this.first, 0, Math.Max(0, list.Count - this.visible)); int top = y, i = 0;
        foreach (var dish in list.Skip(this.first).Take(this.visible))
        {
            var r = new Rectangle(area.X, y, area.Width - side, row - 2); bool on = d.Menu.ContainsKey(dish.Id), hover = r.Contains(mouse), can = open && (on || d.Menu.Count < slots); double price = this.Market.DishPrice(dish), cost = this.Market.DishCost(dish), fresh = this.Market.Freshness(dish.Id);
            Bits.Line(b, r, false, hover && can, i++ % 2 == 1); if (on) Ui.Fill(b, r, Bits.Chosen * .8f); int x = r.X + 8; if (open) { Bits.Check(b, x, r.Y + 7, on, can); x += 36; } Ui.Item(b, dish.Id, x, r.Y + 5, 32); Ui.Fit(b, T.Good(dish.Id), x + 40, r.Y + 7, cTags - x - 46, on || !open ? Ui.Ink : Ui.Soft);
            int tag = cTags; foreach (string t in dish.Tags) { if (t == d.Craving) { Ui.Fill(b, tag - 2, r.Y + 6, 32, 30, new Color(255, 190, 80)); } Ui.Item(b, Tastes[t], tag + 2, r.Y + 9, 24); if (new Rectangle(tag - 2, r.Y + 6, 32, 30).Contains(mouse)) this.Menu.Tip(T.Get(t == d.Craving ? "taste.hit" : "taste.tip", new { taste = T.Get("taste." + t) })); else if (hover) this.Menu.Tip(this.DishTip(dish, price, cost, fresh, open, on, can)); tag += 34; }
            Ui.Right(b, T.Num(price), cPrice, r.Y + 7); Ui.Right(b, T.Num(cost), cCost, r.Y + 7, cost > price ? Ui.Down : Ui.Soft); if (open) Ui.Meter(b, new Rectangle(cFresh, r.Y + 12, 68, 18), fresh, fresh > .85 ? new Color(120, 180, 70) : fresh > .65 ? new Color(240, 180, 50) : new Color(214, 90, 60));
            if (can) this.Menu.Zone(r, () => this.Exchange.Do<bool>(nameof(Market.ToggleDish), ok => { if (ok) Game1.playSound("drumkit6"); }, dish.Id)); y += row;
        }
        this.Menu.ScrollBar(b, new Rectangle(area.Right - 24, top, 24, y - top - 4), this.first, this.visible, list.Count); return y;
    }

    private string DishTip(Dish dish, double price, double cost, double fresh, bool open, bool on, bool can)
    {
        string text = T.Get(price >= cost ? "dish.gain" : "dish.loss", new { gold = T.Gold(Math.Abs(price - cost)) }); if (fresh < 1) text += "\n" + T.Get("dish.tired", new { pct = $"{fresh * 100:0}%" });
        return !open ? text : text + "\n" + T.Get(on ? "dish.remove" : can ? "dish.add" : "dish.full");
    }

    private void DrawReviews(SpriteBatch b, Rectangle area)
    {
        var d = this.Market.Me.Diner; int y = area.Y; if (d.Reviews.Count == 0) { Ui.Wrap(b, T.Get("diner.noreviews"), area.X, y + 4, area.Width, Ui.Soft); return; }
        foreach (var r in d.Reviews)
        {
            if (y + 44 > area.Bottom + 4) break; string who = NPC.GetDisplayName(r.Who); Bits.Rating(b, area.X, y + 6, r.Stars, 2); Bits.Note(b, $"{who}: {T.Good(r.Dish)}", area.X + 98, y + 2, area.Width - 98, Ui.Ink);
            Bits.Note(b, T.Get($"review.{r.Stars}.{r.Text}", new { dish = T.Good(r.Dish) }), area.X, y + 24, area.Width); y += 50;
        }
    }
}
