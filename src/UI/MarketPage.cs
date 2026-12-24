using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Quotes: a filtered list or your own depot on the left, the selected good on the right with trading or details.</summary>
internal sealed class MarketPage : Page
{
    private enum Sort { Name, Price, Change, Level }
    private enum View { Mine, All, Depot }
    /// <summary>Lot sizes to choose from; the last one is as many as you can get.</summary>
    private static readonly int[] Lots = { 1, 10, 50, 200, int.MaxValue };

    private Sector? sector; private View view = View.Mine; private bool details; private int lot = 10; private Sort sort = Sort.Level; private bool descending = true;
    private int first, visible = 1; private string? selected; private List<string>? list; private int listDay = int.MinValue, listKept;

    public MarketPage(ExchangeMenu menu) : base(menu)
    {
        if (this.Mine().Count == 0) this.view = View.All;
    }

    public void Select(string id) { this.selected = id; }
    public override void Scroll(int rows) => this.first = Math.Clamp(this.first + rows * 3, 0, Math.Max(0, (this.list?.Count ?? 0) - this.visible));

    private HashSet<string> Mine()
    {
        var ids = this.Market.Me.RevenueByGood.Where(p => p.Value > 0).Select(p => p.Key).ToHashSet();
        ids.UnionWith(Game1.player.Items.Select(i => GoodCatalog.KeyOf(i, this.Market)).Where(k => k != null)!); ids.UnionWith(Game1.player.basicShipped.Keys); ids.UnionWith(this.Market.Me.Depot.Keys);
        ids.IntersectWith(this.Market.Goods.Keys); return ids;
    }

    private static double Change(GoodState g, double now, int days) => g.History.Count <= days ? 1 : now * 100 / Math.Max(1, g.History[^(days + 1)]);

    private List<string> Build()
    {
        if (this.view == View.Depot) return this.Market.Me.Depot.Count > 0 ? this.Market.Me.Depot.OrderByDescending(l => this.Market.SellValue(l.Key, l.Value.Count)).Select(l => l.Key).ToList() : this.Ideas();
        IEnumerable<string> ids = this.view == View.Mine ? this.Mine() : this.sector is { } s ? this.Market.Goods.Values.Where(d => d.Sector == s).Select(d => d.Id) : this.Market.Goods.Keys;
        Func<string, double> key = this.sort switch
        {
            Sort.Price => id => this.Market.Goods[id].BasePrice * this.Market.PriceOf(id), Sort.Change => id => Change(this.State.Goods[id], this.Market.PriceOf(id), 7), _ => id => this.Market.PriceOf(id),
        };
        if (this.sort == Sort.Name) { var named = ids.OrderBy(T.Good, StringComparer.CurrentCulture); return (this.descending ? named.Reverse() : named).ToList(); }
        return (this.descending ? ids.OrderByDescending(key) : ids.OrderBy(key)).ThenBy(id => id, StringComparer.Ordinal).ToList();
    }

    /// <summary>What to put in an empty depot: cheaper than usual, doesn't spoil and is forecast to rise.</summary>
    private List<string> Bargains() => this.Market.Goods.Values.Where(d => this.Market.PriceOf(d.Id) < .92 && this.Market.Spoilage(d.Id) < .025 && d.BasePrice >= 20).Select(d => (d.Id, Rise: this.Market.Forecast(d.Id, 14))).Where(x => x.Rise > 1.05).OrderByDescending(x => x.Rise).Take(12).Select(x => x.Id).ToList();

    /// <summary>The forecast for all goods is computed once a day: doing it every frame is expensive.</summary>
    private List<string> Ideas() { if (this.ideasDay != this.State.Day) (this.ideas, this.ideasDay) = (this.Bargains(), this.State.Day); return this.ideas.Where(id => this.Market.Lot(id) is null).ToList(); }
    private List<string> ideas = new(); private int ideasDay = int.MinValue;

    /// <summary>Events that move the good's price; company news concerns the industries it works in.</summary>
    private IEnumerable<ActiveEvent> NewsOf(string id) { var sector = this.Market.Goods[id].Sector; return this.State.Events.Where(e => e.Firm != null ? Catalog.Firms.First(f => f.Id == e.Firm).Weights.ContainsKey(sector) : e.Good != null ? e.Good == id : e.Sector is null || e.Sector == sector); }

    private void Filter(View view, Sector? sector) { this.view = view; this.sector = sector; this.first = 0; this.list = null; this.selected = null; Game1.playSound("smallSelect"); }

    public override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        // A guest's depot fills not the moment the reply comes, but when the market copy arrives: so we watch the number of goods too.
        if (this.list is null || this.listDay != this.State.Day || (this.view == View.Depot && this.listKept != this.Market.Me.Depot.Count)) { this.list = this.Build(); this.listDay = this.State.Day; this.listKept = this.Market.Me.Depot.Count; }
        if (this.selected is null || !this.Market.Goods.ContainsKey(this.selected)) this.selected = this.list.FirstOrDefault() ?? this.Market.Goods.Keys.FirstOrDefault();
        int split = (int)(area.Width * .54); this.DrawList(b, new Rectangle(area.X, area.Y, split - 12, area.Height), mouse);
        if (this.selected != null) this.DrawGood(b, this.selected, new Rectangle(area.X + split + 8, area.Y, area.Width - split - 8, area.Height), mouse);
    }

    private void DrawList(SpriteBatch b, Rectangle area, Point mouse)
    {
        var filters = new List<(string Name, string? Icon, bool On, Action Act)> { (T.Get("filter.mine"), null, this.view == View.Mine, () => this.Filter(View.Mine, null)), (T.Get("filter.all"), null, this.view == View.All && this.sector is null, () => this.Filter(View.All, null)), (T.Get("filter.depot"), null, this.view == View.Depot, () => this.Filter(View.Depot, null)) };
        foreach (var s in Enum.GetValues<Sector>()) filters.Add((T.Name(s), Ui.SectorIcons[s], this.sector == s, () => this.Filter(View.All, s)));
        int words = filters.Where(f => f.Icon is null).Sum(f => (int)Ui.Size(f.Name).X + 17), size = Math.Min(48, (area.Width - words) / Ui.SectorIcons.Count), x = area.X;
        foreach (var (name, icon, on, act) in filters)
        {
            int w = icon is null ? (int)Ui.Size(name).X + 14 : size; var r = new Rectangle(x, area.Y, w, 44); bool hover = r.Contains(mouse);
            if (on) Ui.Fill(b, r, new Color(255, 206, 110)); else if (hover) Ui.Fill(b, r, Color.White * .35f);
            if (on) Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, Ui.Down);
            if (icon is null) Ui.Center(b, name, r.Center.X, r.Y + 8, on ? Ui.Ink : Ui.Soft); else { Ui.Item(b, icon, r.X + (w - 32) / 2, r.Y + 5, 32, on || hover ? 1f : .75f); if (hover) this.Menu.Tip(name); }
            this.Menu.Zone(r, act); x += w + (icon is null ? 3 : 0);
        }

        const int row = 52; int top = area.Y + 82; if (this.view == View.Depot) { top = this.DrawDepotHead(b, new Rectangle(area.X, area.Y + 54, area.Width, 0), mouse); if (this.Market.Me.Depot.Count > 0) { this.DrawDepot(b, new Rectangle(area.X, top, area.Width, area.Bottom - top), mouse); return; } top += 32; }
        int right = area.Right - 32, cPct = right - 14, cPrice = cPct - 108, cSpark = cPrice - 184;
        this.Header(b, T.Get("col.good"), Sort.Name, area.X + 12, false, top - 32, mouse); this.Header(b, T.Get("col.week"), Sort.Change, cSpark + 100, true, top - 32, mouse);
        this.Header(b, T.Get("col.price"), Sort.Price, cPrice, true, top - 32, mouse); this.Header(b, T.Get("col.level"), Sort.Level, cPct, true, top - 32, mouse);
        this.visible = Math.Max(1, (area.Bottom - top) / row); this.first = Math.Clamp(this.first, 0, Math.Max(0, this.list!.Count - this.visible));
        if (this.list.Count == 0) { Ui.Wrap(b, T.Get(this.view == View.Depot ? "depot.nobargains" : "market.empty"), area.X + 12, top + 20, area.Width - 60, Ui.Soft); return; }

        foreach (var (id, i) in this.list.Skip(this.first).Take(this.visible).Select((id, i) => (id, i)))
        {
            this.GoodRow(b, new Rectangle(area.X, top + i * row, right - area.X, row - 2), id, i % 2 == 1, mouse);
        }
        this.Menu.ScrollBar(b, new Rectangle(area.Right - 24, top, 24, area.Bottom - top - 8), this.first, this.visible, this.list.Count);
    }

    private void GoodRow(SpriteBatch b, Rectangle r, string id, bool odd, Point mouse)
    {
        int cPct = r.Right - 14, cPrice = cPct - 108, cSpark = cPrice - 184; double price = this.Market.PriceOf(id); Bits.Line(b, r, id == this.selected, r.Contains(mouse), odd); Ui.Item(b, id, r.X + 12, r.Y + 7, 36);
        int bag = this.Exchange.CountInBag(id), kept = this.Market.Lot(id)?.Count ?? 0; string have = string.Join(", ", new[] { bag > 0 ? T.Get("market.bag", new { n = bag }) : "", kept > 0 ? T.Get("market.kept", new { n = kept }) : "" }.Where(s => s != ""));
        Ui.Fit(b, T.Good(id), r.X + 58, r.Y + (have != "" ? 2 : 11), cSpark - r.X - 66); if (have != "") Bits.Note(b, have, r.X + 58, r.Y + 27, cSpark - r.X - 66, scale: .75f);
        Ui.Spark(b, this.State.Goods[id].History, new Rectangle(cSpark, r.Y + 10, 100, r.Height - 22), 28); Ui.Right(b, T.Num(this.Market.Goods[id].BasePrice * price), cPrice, r.Y + 11); Ui.Right(b, T.Pct(price), cPct, r.Y + 11, Ui.Trend(price));
        this.Menu.Zone(r, () => { this.selected = id; Game1.playSound("smallSelect"); });
    }

    private void Header(SpriteBatch b, string text, Sort by, int x, bool right, int y, Point mouse)
    {
        const float scale = .8f; int w = (int)(Ui.Size(text).X * scale); if (right) x -= w; var r = new Rectangle(x - 6, y, w + 12, 28); bool on = this.sort == by;
        Ui.Text(b, text, x, y, on ? Ui.Ink : r.Contains(mouse) ? Ui.Gold : Ui.Soft, scale: scale); if (on) Ui.Fill(b, x, y + 24, w, 3, Ui.Down);
        this.Menu.Zone(r, () => { if (on) this.descending = !this.descending; else { this.sort = by; this.descending = by != Sort.Name; } this.list = null; this.first = 0; Game1.playSound("smallSelect"); });
    }

    private void DrawGood(SpriteBatch b, string id, Rectangle area, Point mouse)
    {
        var d = this.Market.Goods[id]; var g = this.State.Goods[id]; double price = this.Market.PriceOf(id), day = Change(g, price, 1); int y = area.Y;
        Ui.Item(b, id, area.X + 2, y + 2, 64); Ui.Title(b, T.Good(id), area.X + 82, y, area.Width - 82);
        string season = d.Seasons is 0 or 15 ? "" : " - " + string.Join(", ", Enumerable.Range(0, 4).Where(i => (d.Seasons & (1 << i)) != 0).Select(i => T.Get("season." + i)));
        Ui.Fit(b, T.Name(d.Sector) + season, area.X + 82, y + 44, area.Width - 82, Ui.Soft); y += 82;

        string now = T.Num(d.BasePrice * price); string[] modes = { T.Get("good.trade"), T.Get("good.details") }; bool offered = this.view == View.Depot && this.Market.Me.DepotLevel == 0; int right = area.Right; // The depot is already offered on the left: don't repeat it.
        if (!offered) for (int m = 1; m >= 0; m--)
        {
            int w = (int)Ui.Size(modes[m]).X + 20; var r = new Rectangle(right - w, y - 2, w, 42); bool on = this.details == (m == 1), hover = r.Contains(mouse); Ui.Fill(b, r, on ? new Color(255, 206, 110) : hover ? Color.White * .4f : Color.White * .2f); if (on) Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, Ui.Down);
            Ui.Center(b, modes[m], r.Center.X, r.Y + 7, on ? Ui.Ink : Ui.Soft); bool to = m == 1; this.Menu.Zone(r, () => { this.details = to; Game1.playSound("smallSelect"); }); right -= w + 4;
        }
        Ui.Title(b, now, area.X, y + 2, area.Width / 2, Ui.Trend(price)); float x = area.X + Ui.TitleWidth(now) + 46; Ui.Coin(b, x - 38, y + 6); Ui.Arrow(b, x, y + 8, day);
        Bits.Note(b, T.Get("good.day", new { pct = T.Pct(day) }), x + 22, y - 2, right - x - 26, Ui.Trend(day), .85f); Bits.Note(b, T.Get("good.usual", new { gold = T.Gold(d.BasePrice) }), x, y + 22, right - x - 4, scale: .85f); y += 54;
        if (!this.details && !offered) { this.DrawTrade(b, id, new Rectangle(area.X, y, area.Width, area.Bottom - y), mouse); return; }

        int chart = Math.Clamp(area.Height - 442, 104, 240); this.Menu.Tip(Ui.Chart(b, g.History, new Rectangle(area.X, y, area.Width, chart), this.State.Day, v => T.Num(d.BasePrice * v / 100), 100, Ui.Trend(price) == Ui.Down ? Ui.Down : Ui.Up, mouse)); y += chart + 10;

        double next = this.Market.Forecast(id); string stock = g.Stock switch { < -5 => "shortage", < -1.5 => "low", < 2.5 => "normal", < 8 => "surplus", _ => "glut" };
        Ui.Text(b, T.Get("good.stock"), area.X, y, Ui.Soft); Ui.Right(b, T.Get("stock." + stock), area.Right, y, stock is "shortage" or "low" ? Ui.Up : stock is "normal" ? Ui.Ink : Ui.Down); y += 32;
        Ui.Text(b, T.Get("good.forecast"), area.X, y, Ui.Soft); string f = T.Pct(next); Ui.Right(b, f, area.Right, y, Ui.Trend(next)); Ui.Arrow(b, area.Right - Ui.Size(f).X - 24, y + 9, next); y += 32;
        if (new Rectangle(area.X, y - 64, area.Width, 30).Contains(mouse)) this.Menu.Tip(T.Get("good.stock.tip")); if (new Rectangle(area.X, y - 32, area.Width, 30).Contains(mouse)) this.Menu.Tip(T.Get("good.forecast.tip"));

        Ui.Text(b, T.Get("good.lots"), area.X, y, Ui.Soft); y += 32; int cell = (area.Width - 16) / 3, i = 0;
        foreach (int n in d.BasePrice >= 400 ? new[] { 1, 10, 50 } : new[] { 10, 50, 200 })
        {
            double factor = this.Market.SellFactor(id, (double)d.BasePrice * n); var r = new Rectangle(area.X + i++ * (cell + 8), y, cell, 58); Ui.Fill(b, r, Color.White * .3f);
            Ui.Center(b, T.Get("good.lot", new { n }), r.Center.X, r.Y + 2, Ui.Soft, scale: .8f); Ui.Center(b, T.Gold(d.BasePrice * factor * n), r.Center.X, r.Y + 26, Ui.Trend(factor), scale: .95f);
            if (r.Contains(mouse)) this.Menu.Tip(T.Get("good.lot.tip", new { gold = T.Gold(d.BasePrice * factor), pct = T.Pct(factor) }));
        }
        y += 68;

        var shares = this.Market.Shares(id); Ui.Text(b, T.Get("good.shares"), area.X, y, Ui.Soft); y += 32; var bar = new Rectangle(area.X, y, area.Width, 28); Ui.Shares(b, shares, bar);
        if (bar.Contains(mouse)) this.Menu.Tip(string.Join("\n", shares.Where(s => s.Share >= .005).Select(s => $"{T.Firm(s.Firm)}: {s.Share:P0}"))); y += 36;
        x = area.X; foreach (var (firm, share) in shares.Where(s => s.Firm is "player" or "neighbors" || s.Share > .12).OrderBy(s => s.Firm switch { "player" => 0, "neighbors" => 1, _ => 2 }).Take(3))
        {
            string text = $"{T.Brief(firm)} {share:P0}"; float w = Ui.Size(text).X * .8f + 34; if (x + w > area.Right) break;
            Ui.Fill(b, x, y + 5, 14, 14, Ui.Ink); Ui.Fill(b, x + 2, y + 7, 10, 10, Ui.FirmColors[firm]); Ui.Text(b, text, x + 20, y, scale: .8f); x += w;
        }
        y += 30;
        foreach (var e in this.NewsOf(id)) { if (y + 28 > area.Bottom + 8) break; Ui.Arrow(b, area.X, y + 8, e.Demand / e.Supply); Ui.Fit(b, T.Title(e), area.X + 24, y, area.Width - 24, Ui.Gold); y += 28; }
    }

    // ───── Own depot ─────

    /// <summary>Depot header: fill level and expansion, or an invitation if there's no depot. Returns where the list starts.</summary>
    private int DrawDepotHead(SpriteBatch b, Rectangle area, Point mouse)
    {
        var p = this.Market.Me; int y = area.Y;
        if (p.DepotLevel == 0) y = this.DrawOffer(b, new Rectangle(area.X, y, area.Width, 0), mouse, brief: false) + 16;
        else
        {
            int used = this.Market.DepotUsed, size = this.Market.DepotSize; double worth = p.Depot.Sum(l => (double)this.Market.SellValue(l.Key, l.Value.Count)), gain = worth - p.Depot.Values.Sum(l => l.Cost); bool grows = p.DepotLevel + 1 < BusinessCatalog.Depots.Length;
            Ui.Text(b, T.Get("depot.used", new { n = T.Num(used), max = T.Num(size) }), area.X + 4, y); if (this.Market.DepotSealed) { Bits.Note(b, T.Get("depot.sealed"), area.X + 270, y + 3, area.Width - 274, Ui.Down, right: true); if (new Rectangle(area.X + 270, y, area.Width - 274, 28).Contains(mouse)) this.Menu.Tip(T.Get("trade.sealed.tip")); } else if (used > 0) { string sum = T.Get("depot.worth", new { gold = T.Gold(worth) }); Bits.Note(b, sum, area.X + 270, y + 3, area.Width - 274, right: true); if (new Rectangle(area.X + 270, y, area.Width - 274, 28).Contains(mouse)) this.Menu.Tip(T.Get("depot.worth.tip", new { gold = Bits.Signed(gain) })); } y += 34;
            var meter = new Rectangle(area.X, y + 6, area.Width - (grows ? 262 : 0), 28); Ui.Meter(b, meter, used / (double)size, used >= size ? new Color(214, 90, 60) : new Color(240, 180, 50)); if (meter.Contains(mouse)) this.Menu.Tip(T.Get(p.DepotLevel >= 3 ? "depot.ice.tip" : "depot.tip")); if (grows) this.ExpandButton(b, new Rectangle(area.Right - 250, y - 2, 250, 44), mouse); y += 56;
        }
        if (p.Depot.Count == 0) { Ui.Fit(b, T.Get("depot.bargains"), area.X + 4, y, area.Width - 8, Ui.Gold); if (new Rectangle(area.X, y, area.Width, 30).Contains(mouse)) this.Menu.Tip(T.Get("depot.bargains.tip")); y += 36; }
        return y;
    }

    private void ExpandButton(SpriteBatch b, Rectangle r, Point mouse)
    {
        int level = this.Market.Me.DepotLevel; var (size, cost) = BusinessCatalog.Depots[level + 1]; bool can = Game1.player.Money >= cost; string gives = T.Get(level + 1 == 3 ? "depot.gives.ice" : "depot.gives", new { n = T.Num(size) });
        this.Menu.Button(b, r, T.Get(level == 0 ? "depot.open" : "depot.expand", new { gold = T.Gold(cost) }), mouse, () => this.Exchange.Do<int?>(nameof(Market.UpgradeDepot), paid => { this.list = null; Game1.playSound(paid is null ? "cancel" : "reward"); }), can, can ? gives : $"{gives}\n{T.Get("no-money")}", confirm: "depot");
    }

    /// <summary>Invitation to open a depot: what it's for and what it costs. Returns the bottom edge.</summary>
    private int DrawOffer(SpriteBatch b, Rectangle area, Point mouse, bool brief)
    {
        int y = area.Y; Ui.Fit(b, T.Get("depot.offer"), area.X + 4, y, area.Width - 8); y += 36;
        if (!brief) y += Ui.Wrap(b, T.Get("depot.about"), area.X + 4, y, area.Width - 8, Ui.Soft) + 10;
        else foreach (var (icon, key) in new[] { ("336", "buy"), ("24", "own"), ("335", "supply") }) { Ui.Item(b, icon, area.X + 4, y + 2, 32); y += Math.Max(38, Ui.Wrap(b, T.Get("depot.why." + key), area.X + 46, y + 4, area.Width - 50, Ui.Soft) + 6); }
        this.ExpandButton(b, new Rectangle(area.X, y + 2, Math.Min(400, area.Width), 52), mouse); return y + 58;
    }

    private void DrawDepot(SpriteBatch b, Rectangle area, Point mouse)
    {
        const int row = 52; int right = area.Right - 32, cGain = right - 12, cWorth = cGain - 124, cCount = cWorth - 112, top = area.Y + 28;
        foreach (var (key, x) in new[] { ("depot.count", cCount), ("depot.now", cWorth), ("depot.gain", cGain) }) Ui.Right(b, T.Get(key), x, area.Y - 2, Ui.Soft, scale: .8f); Ui.Text(b, T.Get("col.good"), area.X + 12, area.Y - 2, Ui.Soft, scale: .8f);
        this.visible = Math.Max(1, (area.Bottom - top) / row); this.first = Math.Clamp(this.first, 0, Math.Max(0, this.list!.Count - this.visible)); int i = 0;
        foreach (string id in this.list.Skip(this.first).Take(this.visible))
        {
            var r = new Rectangle(area.X, top + i * row, right - area.X, row - 2); if (this.Market.Lot(id) is not { } lot) { i++; continue; } int bought = lot.Count - lot.Own, worth = this.Market.SellValue(id, lot.Count); double gain = worth - lot.Cost, spoil = this.Market.Spoilage(id);
            Bits.Line(b, r, id == this.selected, r.Contains(mouse), i++ % 2 == 1); Ui.Item(b, id, r.X + 12, r.Y + 7, 36); int width = cCount - r.X - 58 - 64;
            string from = bought == 0 ? T.Get("depot.own") : T.Get(lot.Own > 0 ? "depot.mixed" : "depot.bought", new { own = lot.Own, n = bought, gold = T.Gold(lot.Cost / bought) }); Ui.Fit(b, T.Good(id), r.X + 58, r.Y + 2, width); string rots = spoil > 0 ? T.Get("depot.spoil", new { pct = $"{spoil * 100:0.#}%" }) : ""; Bits.Note(b, from, r.X + 58, r.Y + 27, cCount - r.X - 58 - 14 - Ui.Size(rots).X * .75f, scale: .75f);
            Ui.Right(b, T.Num(lot.Count), cCount, r.Y + (spoil > 0 ? 2 : 11)); if (spoil > 0) { Ui.Right(b, rots, cCount, r.Y + 27, Ui.Down, scale: .75f); if (new Rectangle(cCount - 100, r.Y, 100, r.Height).Contains(mouse)) this.Menu.Tip(T.Get("depot.spoil.tip")); }
            Ui.Right(b, T.Num(worth), cWorth, r.Y + 11); Ui.Right(b, (gain >= .5 ? "+" : "") + T.Num(gain), cGain, r.Y + 11, Bits.Tone(gain)); this.Menu.Zone(r, () => { this.selected = id; Game1.playSound("smallSelect"); });
        }
        this.Menu.ScrollBar(b, new Rectangle(area.Right - 24, top, 24, area.Bottom - top - 8), this.first, this.visible, this.list.Count);

        // A half-empty depot is a reason to suggest how to fill it.
        int y = top + i * row + 14; var ideas = this.Ideas(); if (this.list.Count > this.visible || ideas.Count == 0 || y + 36 + 2 * row > area.Bottom || this.Market.DepotFree == 0) return;
        Ui.Fit(b, T.Get("depot.bargains"), area.X + 4, y, area.Width - 40, Ui.Gold); if (new Rectangle(area.X, y, area.Width, 30).Contains(mouse)) this.Menu.Tip(T.Get("depot.bargains.tip")); y += 36; i = 0;
        foreach (string id in ideas) { if (y + row - 2 > area.Bottom) break; this.GoodRow(b, new Rectangle(area.X, y, right - area.X, row - 2), id, i++ % 2 == 1, mouse); y += row; }
    }

    // ───── Trading ─────

    /// <summary>The biggest lot you can afford: the price grows with the size.</summary>
    private static int Most(int max, int wallet, Func<int, int> cost) { int low = 0, high = Math.Max(0, max); while (low < high) { int mid = low + (high - low + 1) / 2; if (cost(mid) <= wallet) low = mid; else high = mid - 1; } return low; }

    /// <summary>How many times the price will move after the deal: the same formula as the market's, but counting the stock left after it.</summary>
    private double Jump(string id, int count)
    {
        var g = this.State.Goods[id]; double stock = g.Stock - (double)count * this.Market.Goods[id].BasePrice / this.Market.DepthOf(id); return Math.Clamp(Math.Exp(g.Bias - Market.Slope * stock), Market.MinPrice, Market.MaxPrice) / this.Market.PriceOf(id);
    }

    private void DrawTrade(SpriteBatch b, string id, Rectangle area, Point mouse)
    {
        var d = this.Market.Goods[id]; var g = this.State.Goods[id]; double price = this.Market.PriceOf(id), next = this.Market.Forecast(id); int y = area.Y, chart = Math.Clamp(area.Height - 316, 90, 230);
        this.Menu.Tip(Ui.Chart(b, g.History, new Rectangle(area.X, y, area.Width, chart), this.State.Day, v => T.Num(d.BasePrice * v / 100), 100, Ui.Trend(price) == Ui.Down ? Ui.Down : Ui.Up, mouse)); y += chart + 8;
        string f = T.Pct(next); Bits.Note(b, T.Get("good.forecast"), area.X, y, 260, scale: .9f); Ui.Right(b, f, area.Right, y - 2, Ui.Trend(next)); Ui.Arrow(b, area.Right - Ui.Size(f).X - 24, y + 7, next); if (new Rectangle(area.X, y, area.Width, 28).Contains(mouse)) this.Menu.Tip(T.Get("good.forecast.tip")); y += 34;
        if (this.Market.Me.DepotLevel == 0) { this.DrawOffer(b, new Rectangle(area.X, y + 6, area.Width, area.Bottom - y), mouse, brief: true); return; }

        // One lot for all four actions: buy, sell, take, store.
        Ui.Text(b, T.Get("trade.lot"), area.X, y + 6, Ui.Soft); int w = 74, x = area.Right - Lots.Length * (w + 6) + 6;
        foreach (int size in Lots)
        {
            var r = new Rectangle(x, y, w, 38); bool on = this.lot == size, hover = r.Contains(mouse); Ui.Fill(b, r, on ? new Color(255, 206, 110) : hover ? Color.White * .5f : Color.White * .3f); if (on) Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, Ui.Down);
            Ui.Center(b, size == int.MaxValue ? T.Get("trade.max") : size.ToString(), r.Center.X, r.Y + 5, on ? Ui.Ink : Ui.Soft); if (hover) this.Menu.Tip(size == int.MaxValue ? T.Get("trade.max.tip") : T.Get("trade.lot.tip", new { n = size, gold = T.Gold(this.Market.BuyCost(id, size)), pct = T.Pct(this.Jump(id, size)) }));
            this.Menu.Zone(r, () => { this.lot = size; Game1.playSound("smallSelect"); }); x += w + 6;
        }
        y += 46; int h = Math.Min(54, (area.Bottom - y) / 4); this.DrawBuy(b, id, new Rectangle(area.X, y, area.Width, h - 4), mouse); this.DrawSell(b, id, new Rectangle(area.X, y + h, area.Width, h - 4), mouse); this.DrawWithdraw(b, id, new Rectangle(area.X, y + 2 * h, area.Width, h - 4), mouse); this.DrawDeposit(b, id, new Rectangle(area.X, y + 3 * h, area.Width, h - 4), mouse); y += 4 * h + 8;
        foreach (var e in this.NewsOf(id)) { if (y + 28 > area.Bottom + 4) break; Ui.Arrow(b, area.X, y + 8, e.Demand / e.Supply); Ui.Fit(b, T.Title(e), area.X + 24, y, area.Width - 24, Ui.Gold); y += 28; }
    }

    /// <summary>A deal row: what we're doing on top, the sum and a note under it, a button with the exact item count on the right.</summary>
    private void Deal(SpriteBatch b, Rectangle r, string title, string sum, string note, Color tone, string label, Action act, bool can, string tip, Point mouse, string? confirm = null)
    {
        Ui.Fill(b, r, Color.White * .28f); int button = 176; Ui.Text(b, title, r.X + 10, r.Y + 1, Ui.Soft, scale: .75f); Ui.Text(b, sum, r.X + 10, r.Bottom - 29, can ? Ui.Ink : Ui.Soft); float at = r.X + 10 + Ui.Size(sum).X + 14; Bits.Note(b, note, at, r.Bottom - 26, r.Right - button - 10 - at, tone);
        this.Menu.Button(b, new Rectangle(r.Right - button, r.Y + 1, button, r.Height - 2), label, mouse, act, can, tip, confirm: confirm);
    }

    private void DrawBuy(SpriteBatch b, string id, Rectangle r, Point mouse)
    {
        int free = this.Market.DepotFree, wallet = Game1.player.Money, room = Math.Min(this.lot, free), n = Most(room, wallet, k => this.Market.BuyCost(id, k)), ask = n > 0 ? n : Math.Max(1, Math.Min(this.lot, Math.Max(1, free))), cost = this.Market.BuyCost(id, ask); if (this.lot == int.MaxValue && n == 0) { ask = 1; cost = this.Market.BuyCost(id, 1); }
        bool shut = this.Market.DepotSealed; string tip = shut ? T.Get("trade.sealed.tip") : free == 0 ? T.Get("trade.nospace") : n == 0 ? T.Get("no-money") : T.Get("trade.buy.tip", new { unit = T.Gold(cost / (double)n), pct = T.Pct(this.Jump(id, n)) }) + (n < this.lot && this.lot != int.MaxValue ? "\n" + T.Get(n == free ? "trade.less.space" : "trade.less.money", new { n }) : "");
        this.Deal(b, r, T.Get("trade.buy"), T.Gold(cost), shut ? T.Get("trade.sealed") : T.Get("trade.jump", new { pct = T.Pct(this.Jump(id, ask)) }), shut ? Ui.Down : Ui.Gold, T.Get("trade.buy.do", new { n = ask }), () => this.Exchange.Do<int?>(nameof(Market.Buy), paid => { this.list = null; Game1.playSound(paid is null ? "cancel" : "purchase"); }, id, n), n > 0 && !shut, tip, mouse, cost > wallet / 3 ? $"buy-{id}-{n}" : null);
    }

    private void DrawSell(SpriteBatch b, string id, Rectangle r, Point mouse)
    {
        if (this.Market.Lot(id) is not { } lot) { this.Deal(b, r, T.Get("trade.sell"), T.Get("trade.nothing"), "", Ui.Soft, T.Get("trade.sell.none"), () => { }, false, T.Get("trade.sell.empty"), mouse); return; }
        bool shut = this.Market.DepotSealed; int n = Math.Min(this.lot, lot.Count), paid = this.Market.SellValue(id, n), bought = lot.Count - lot.Own; double cost = bought == 0 ? 0 : lot.Cost * Math.Min(bought, n) / bought; int profit = (int)Math.Round(paid - cost);
        this.Deal(b, r, T.Get("trade.sell"), T.Gold(paid), shut ? T.Get("trade.sealed") : T.Get(profit >= 0 ? "trade.profit" : "trade.loss", new { gold = T.Gold(Math.Abs(profit)) }), shut ? Ui.Down : Bits.Tone(profit), T.Get("trade.sell.do", new { n }), () => this.Exchange.Do<(int Paid, int Profit)?>(nameof(Market.Sell), got => { this.list = null; Game1.playSound(got is null ? "cancel" : "purchase"); }, id, n), !shut, shut ? T.Get("trade.sealed.tip") : T.Get("trade.sell.tip", new { unit = T.Gold(paid / (double)n), pct = T.Pct(this.Jump(id, -n)) }), mouse);
    }

    private void DrawWithdraw(SpriteBatch b, string id, Rectangle r, Point mouse)
    {
        bool flavored = this.Market.Goods[id].Flavored; if (flavored || this.Market.Lot(id) is not { } lot) { this.Deal(b, r, T.Get("trade.take"), flavored ? T.Get("trade.cannot") : T.Get("trade.nothing"), flavored ? T.Get("trade.flavored.short") : "", Ui.Soft, T.Get("trade.take.none"), () => { }, false, T.Get(flavored ? "trade.flavored" : "trade.sell.empty"), mouse); return; }
        int wallet = Game1.player.Money, room = Purse.Room(id), want = Math.Min(this.lot, lot.Count), n = Most(Math.Min(want, room), wallet, k => this.Market.WithdrawFee(id, k)), ask = n > 0 ? n : want, fee = this.Market.WithdrawFee(id, ask);
        this.Deal(b, r, T.Get("trade.take"), fee == 0 ? T.Get("trade.free") : T.Gold(fee), T.Get("trade.own", new { own = lot.Own, n = lot.Count - lot.Own }), Ui.Soft, T.Get("trade.take.do", new { n = ask }), () => this.Exchange.Do<int?>(nameof(Market.Withdraw), paid =>
        {
            this.list = null; if (paid is not { } extra) { Game1.playSound("cancel"); return; } // The bag may have filled up while the reply was on its way: the extra drops at your feet.
            if (this.Exchange.Host?.Whims is { } hands) hands.Give("(O)" + id, n); else Purse.Give(id, n); Game1.playSound(extra > 0 ? "purchase" : "pickUpItem");
        }, id, n), n > 0, room == 0 ? T.Get("trade.full") : n == 0 ? T.Get("no-money") : T.Get("trade.take.tip"), mouse, fee > wallet / 3 ? $"take-{id}-{n}" : null);
    }

    private void DrawDeposit(SpriteBatch b, string id, Rectangle r, Point mouse)
    {
        bool flavored = this.Market.Goods[id].Flavored; int bag = this.Exchange.CountInBag(id), free = this.Market.DepotFree, n = Math.Min(this.lot, Math.Min(bag, free)); bool can = !flavored && n > 0, starred = can && Purse.Starred(this.Market, id, n);
        this.Deal(b, r, T.Get("trade.put"), flavored ? T.Get("trade.cannot") : T.Get("market.bag", new { n = bag }), starred ? T.Get("trade.starred") : flavored ? T.Get("trade.flavored.short") : "", starred ? Ui.Down : Ui.Soft, can ? T.Get("trade.put.do", new { n }) : T.Get("trade.put.none"), () => this.Exchange.Deposit(id, n, put => { this.list = null; Game1.playSound(put > 0 ? "Ship" : "cancel"); }), can,
            T.Get(flavored ? "trade.flavored" : bag == 0 ? "trade.nobag" : free == 0 ? "trade.nospace" : starred ? "trade.starred.tip" : "trade.put.tip"), mouse, starred ? $"put-{id}-{n}" : null);
    }
}
