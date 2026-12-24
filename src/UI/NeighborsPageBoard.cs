using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>The board: goods and money change hands without the shop. On the right: your listing, a reply to someone else's, or a letter to the right place.</summary>
internal sealed partial class NeighborsPage
{
    /// <summary>What's on the right: "" is a new listing, "take" a reply to someone else's, "snitch" a tip-off.</summary>
    private string view = "";
    private int taken, count = 1, percent = 100, leaf; private bool selling = true; private string good = ""; private Sector? shelf; private long target = -1;
    private List<string>? wants; private Sector? wantsFor;

    private void DrawBoard(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .57); this.DrawListings(b, new Rectangle(area.X, area.Y, split - 16, area.Height), mouse); var right = new Rectangle(area.X + split + 4, area.Y, area.Width - split - 4, area.Height);
        var post = this.Market.Board.Listings.FirstOrDefault(l => l.Id == this.taken && l.Who != this.MyName); if (this.view == "take" && post is null) this.view = "";
        if (this.view == "take") this.DrawTake(b, post!, right, mouse); else if (this.view == "snitch" && this.Targets.Count > 0) this.DrawSnitch(b, right, mouse); else this.DrawForm(b, right, mouse);
    }

    private double PriceOf(string id) => this.Market.Goods[id].BasePrice * this.Market.PriceOf(id);
    private Color Fair(double part, bool cheapIsGood) => Math.Abs(part - 1) < .03 ? Ui.Soft : part < 1 == cheapIsGood ? Ui.Up : Ui.Down;

    // ───── What's posted ─────

    private void DrawListings(SpriteBatch b, Rectangle area, Point mouse)
    {
        var list = this.Market.Board.Listings; int mine = list.Count(l => l.Who == this.MyName); Head(b, T.Get("near.board"), area.X, area.Y, area.Width, T.Get("near.board.mine", new { n = mine, max = Market.MaxListings }), Ui.Soft); int y = area.Y + 42, foot = this.Targets.Count > 0 ? 56 : 0;
        if (list.Count == 0) y += this.Para(b, T.Get("near.board.none"), area.X, y, area.Width, 8, mouse, Ui.Soft);
        const int row = 88; int rows = Math.Max(1, (area.Bottom - foot - y + 6) / row); this.MaxFirst = Math.Max(0, list.Count - rows); int width = area.Width - (this.MaxFirst > 0 ? 34 : 0);
        foreach (var l in list.Skip(this.First).Take(rows))
        {
            var r = new Rectangle(area.X, y, width, row - 6); int id = l.Id; bool own = l.Who == this.MyName, on = this.view == "take" && this.taken == id; Ui.Fill(b, r, on ? new Color(255, 206, 110) : own ? new Color(255, 226, 150) : Color.White * .3f); Ui.Fill(b, r.X, r.Y, 6, r.Height, this.Tint(l.Who)); this.Face(b, l.Who, new Rectangle(r.X + 12, r.Y + 9, 64, 64)); Ui.Item(b, l.Good, r.X + 86, r.Y + 17, 48);
            const int bw = 132; int x = r.X + 146, w = r.Right - bw - 22 - x, left = l.End - this.State.Day; double part = l.Price / Math.Max(1, this.PriceOf(l.Good)); string what = T.Get(own ? l.Sell ? "near.you.sell" : "near.you.buy" : l.Sell ? "near.sells" : "near.buys", new { who = T.Player(l.Who) });
            Ui.Fit(b, what, x, r.Y + 2, w, l.Sell ? Ui.Gold : Ui.Up); Ui.Fit(b, $"{T.Good(l.Good)} x{T.Num(l.Count)}", x, r.Y + 26, w); string unit = T.Get("contracts.unit", new { gold = T.Gold(l.Price) }), share = Pct(part); Ui.Fit(b, unit, x, r.Y + 50, w - 70, Ui.Soft); Ui.Text(b, share, x + Math.Min(w - 64, Ui.Size(unit).X + 14), r.Y + 50, this.Fair(part, own ? !l.Sell : l.Sell));
            if (r.Contains(mouse)) this.Menu.Tip(T.Get("near.listing.tip", new { pct = share, market = T.Gold(this.PriceOf(l.Good)), sum = T.Gold((double)l.Price * l.Count), days = T.Days(Math.Max(0, left)) }));
            var button = new Rectangle(r.Right - bw - 8, r.Y + 17, bw, 48);
            if (own) this.Press(b, "drop-" + id, button, T.Get("near.drop"), mouse, () => this.Exchange.Do<int?>(nameof(Market.DropListing), back => { Game1.playSound(back is null ? "cancel" : "doorClose"); if (back != null) this.Say(T.Get(back > 0 ? "near.dropped.gold" : "near.dropped", new { gold = T.Gold(back.Value) })); }, id), l.Sell && l.Count > this.Market.DepotFree ? T.Get("near.drop.full") : null, T.Get(l.Sell ? "near.drop.tip" : "near.drop.tip.gold"));
            else this.Press(b, "take-" + id, button, T.Get(l.Sell ? "near.take.buy" : "near.take.sell"), mouse, () => { this.view = "take"; this.taken = id; this.count = l.Count; Game1.playSound("smallSelect"); }, null, T.Get(l.Sell ? "near.take.buy.tip" : "near.take.sell.tip"), selected: on);
            y += row;
        }
        if (this.MaxFirst > 0) this.Menu.ScrollBar(b, new Rectangle(area.Right - 24, area.Y + 42, 24, area.Bottom - foot - area.Y - 48), this.First, rows, list.Count);
        if (foot > 0) { var r = new Rectangle(area.X, area.Bottom - 46, 330, 46); bool on = this.view == "snitch"; this.Press(b, "letter", r, T.Get("near.snitch.open"), mouse, () => { this.view = on ? "" : "snitch"; Game1.playSound("smallSelect"); }, null, T.Get("near.snitch.open.tip"), selected: on); Ui.Fit(b, T.Get("near.board.fee"), r.Right + 16, r.Y + 8, area.Right - r.Right - 16, Ui.Soft); if (mouse.X > r.Right && new Rectangle(area.X, r.Y, area.Width, r.Height).Contains(mouse)) this.Menu.Tip(T.Get("near.board.fee.tip")); }
    }

    // ───── Quantity buttons ─────

    /// <summary>A number with buttons on both sides. Steps: big and small.</summary>
    private void Dial(SpriteBatch b, string name, string label, string value, Rectangle r, Point mouse, int small, int big, Action<int> move, string? tip = null, Color? color = null)
    {
        int w = 62, gap = 6; Ui.Fit(b, label, r.X, r.Y + 8, r.Width - 4 * w - 3 * gap - 150, Ui.Soft); int x = r.Right - 4 * w - 3 * gap - 140;
        void Step(int by) { var c = new Rectangle(x, r.Y, w, 44); this.Press(b, $"{name}{(by > 0 ? "+" : "")}{by}", c, $"{(by > 0 ? "+" : "")}{by}", mouse, () => { move(by); Game1.playSound("smallSelect"); }); x += w + gap; }
        Step(-big); Step(-small); float size = Math.Min(1, 126 / Math.Max(1, Ui.Size(value).X)); Ui.Center(b, value, x + 64, r.Y + 8, color ?? Ui.Ink, scale: size); if (new Rectangle(r.X, r.Y, r.Width, 44).Contains(mouse) && tip != null) this.Menu.Tip(tip); x += 128 + gap; Step(small); Step(big);
    }

    // ───── Your listing ─────

    private void DrawForm(SpriteBatch b, Rectangle area, Point mouse)
    {
        int y = area.Y, half = (area.Width - 10) / 2; Head(b, T.Get("near.post"), area.X, y, area.Width); y += 42;
        foreach (bool sell in new[] { true, false }) { bool s = sell; var r = new Rectangle(area.X + (s ? 0 : half + 10), y, half, 42); bool on = this.selling == s; string label = T.Get(s ? "near.post.sell" : "near.post.buy"); Ui.Fill(b, r, on ? new Color(255, 206, 110) : r.Contains(mouse) ? new Color(255, 236, 190) : new Color(240, 196, 128)); Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, on ? Ui.Down : Ui.Line); Ui.Center(b, label, r.Center.X, r.Y + 6, on ? Ui.Ink : Ui.Soft); if (r.Contains(mouse)) this.Menu.Tip(T.Get(s ? "near.post.sell.tip" : "near.post.buy.tip")); this.Spots[s ? "mode-sell" : "mode-buy"] = (r, true, 1, null); this.Menu.Zone(r, () => { if (this.selling == s) return; this.selling = s; this.good = ""; this.leaf = 0; this.percent = 100; Game1.playSound("smallSelect"); }); }
        y += 52; if (this.Me.DepotLevel == 0) { this.Para(b, T.Get("near.nodepot.board"), area.X, y, area.Width, 6, mouse, Ui.Down); return; }

        var goods = this.selling ? this.Me.Depot.Where(l => l.Value.Count > 0 && this.Market.Goods.TryGetValue(l.Key, out var g) && !g.Flavored).OrderByDescending(l => l.Value.Count * this.PriceOf(l.Key)).Select(l => l.Key).ToList() : this.Wants();
        if (!this.selling)
        {   // Industries are shelves: without them you can't pick from hundreds of goods.
            int cell = Math.Min(38, (area.Width + 4) / (Ui.SectorIcons.Count + 1)), x = area.X; foreach (Sector? s in Ui.SectorIcons.Keys.Select(k => (Sector?)k).Prepend(null)) { var r = new Rectangle(x, y, cell - 4, 34); bool on = this.shelf == s; Ui.Fill(b, r, on ? new Color(255, 206, 110) : Color.White * (r.Contains(mouse) ? .6f : .28f)); Ui.Item(b, s is { } k ? Ui.SectorIcons[k] : "434", r.X + (r.Width - 26) / 2, r.Y + 4, 26); if (r.Contains(mouse)) this.Menu.Tip(s is { } n ? T.Name(n) : T.Get("near.shelf.useful")); this.Spots["shelf-" + (s?.ToString() ?? "all")] = (r, true, 1, null); var pick = s; this.Menu.Zone(r, () => { this.shelf = pick; this.leaf = 0; this.good = ""; Game1.playSound("smallSelect"); }); x += cell; }
            y += 40;
        }
        if (goods.Count == 0) { this.Para(b, T.Get(this.selling ? "near.post.empty" : "near.post.nothing"), area.X, y, area.Width, 5, mouse, Ui.Soft); return; }
        if (!goods.Contains(this.good)) { this.good = goods[0]; this.count = this.selling ? this.Market.Lot(this.good)!.Count : 10; }

        // The shelf of goods: two rows, the rest scrolls with arrows.
        int columns = (area.Width - 76) / 50, lines = Math.Min(area.Height >= 580 ? 3 : 2, (goods.Count + columns - 1) / columns), page = columns * lines, pages = (goods.Count + page - 1) / page; this.leaf = Math.Clamp(this.leaf, 0, pages - 1); int gx = area.X + (pages > 1 ? 38 : 0);
        for (int i = 0; i < page && this.leaf * page + i < goods.Count; i++)
        {
            string id = goods[this.leaf * page + i]; var r = new Rectangle(gx + i % columns * 50, y + i / columns * 50, 46, 46); bool on = id == this.good; Ui.Fill(b, r, on ? new Color(255, 206, 110) : Color.White * (r.Contains(mouse) ? .6f : .28f)); if (on) Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, Ui.Down); Ui.Item(b, id, r.X + 6, r.Y + 5, 34);
            if (r.Contains(mouse)) this.Menu.Tip($"{T.Good(id)}\n{T.Get("contracts.market", new { gold = T.Gold(this.PriceOf(id)) })}" + (this.Market.Lot(id) is { } have ? "\n" + T.Get("contracts.depot", new { n = T.Num(have.Count) }) : "")); this.Spots["good-" + id] = (r, true, 1, null); this.Menu.Zone(r, () => { this.good = id; this.percent = 100; this.count = this.selling ? this.Market.Lot(id)?.Count ?? 1 : 10; Game1.playSound("smallSelect"); });
        }
        if (pages > 1) foreach (int by in new[] { -1, 1 }) { var r = new Rectangle(by < 0 ? area.X : area.Right - 32, y, 32, lines * 50 - 4); this.Press(b, by < 0 ? "leaf-" : "leaf+", r, "", mouse, () => { this.leaf = (this.leaf + by + pages) % pages; Game1.playSound("shwip"); }, null, $"{this.leaf + 1} / {pages}"); for (int i = 0; i < 4; i++) Ui.Fill(b, r.Center.X + (by < 0 ? i : 3 - i) * 3 - 6, r.Center.Y - i * 3 - 1, 3, i * 6 + 3, Ui.Ink); }
        y += lines * 50 + 6;

        string item = this.good; var def = this.Market.Goods[item]; int max = this.selling ? this.Market.Lot(item)?.Count ?? 0 : 999; this.count = Math.Clamp(this.count, 1, Math.Max(1, max)); double market = this.PriceOf(item); int price = Math.Clamp((int)Math.Round(market * this.percent / 100), 1, def.BasePrice * 10); double sum = (double)price * this.count; bool sell2 = this.selling; int amount = this.count;
        Ui.Fit(b, T.Good(item), area.X, y, area.Width - 190); Ui.Right(b, this.selling ? T.Get("contracts.depot", new { n = T.Num(max) }) : T.Get("near.have", new { n = T.Num(this.Market.Lot(item)?.Count ?? 0) }), area.Right, y + 3, Ui.Soft, scale: .85f); y += 34;
        this.Dial(b, "count", T.Get("depot.count"), T.Num(this.count), new Rectangle(area.X, y, area.Width, 44), mouse, 1, 10, by => this.count = Math.Clamp(this.count == 1 && by == 10 ? 10 : this.count + by, 1, Math.Max(1, max))); y += 50;
        this.Dial(b, "price", T.Get("near.price"), $"{this.percent}%", new Rectangle(area.X, y, area.Width, 44), mouse, 1, 10, by => this.percent = Math.Clamp(this.percent + by, 10, 400), T.Get("near.price.tip", new { gold = T.Gold(market) }), this.Fair(this.percent / 100.0, !this.selling)); y += 52;
        int fee = (int)Math.Ceiling(sum * .02); Ui.Fit(b, T.Get("contracts.unit", new { gold = T.Gold(price) }), area.X, y, area.Width * .5f, Ui.Soft); string total = T.Get(this.selling ? "near.post.gets" : "near.post.pledge", new { gold = T.Gold(this.selling ? sum - fee : sum) }); float ts = Math.Min(1, area.Width * .48f / Ui.Size(total).X); Ui.Right(b, total, area.Right, y, Ui.Ink, scale: ts); if (new Rectangle(area.X, y, area.Width, 30).Contains(mouse)) this.Menu.Tip(T.Get(this.selling ? "near.post.gets.tip" : "near.post.pledge.tip", new { fee = T.Gold(fee) })); y += 36;

        string? why = this.Market.DepotSealed ? T.Get("trade.sealed.tip") : this.Market.Board.Listings.Count(l => l.Who == this.MyName) >= Market.MaxListings ? T.Get("near.post.full", new { n = Market.MaxListings }) : sum > 100_000_000 ? T.Get("near.post.much") : !this.selling && Game1.player.Money < sum ? T.Get("no-money") : null;
        this.Press(b, "post", new Rectangle(area.X, Math.Min(y, area.Bottom - 50), area.Width, 50), T.Get(this.selling ? "near.post.go.sell" : "near.post.go.buy", new { n = T.Num(this.count), gold = T.Gold(sum) }), mouse, () => this.Exchange.Do<int?>(nameof(Market.PostListing), pledge => { Game1.playSound(pledge is null ? "cancel" : "newArtifact"); if (pledge is null) return; if (sell2) this.good = ""; this.Say(T.Get(sell2 ? "near.posted.sell" : "near.posted.buy", new { good = T.Good(item), days = T.Days(Market.ListingDays) })); }, sell2, item, amount, price), why, T.Get("near.post.go.tip", new { days = T.Days(Market.ListingDays) }));
    }

    /// <summary>What's worth looking for from neighbors. Without a shelf, what's needed now: for orders, workshops, the restaurant and the shared job.</summary>
    private List<string> Wants()
    {
        var all = this.Market.Goods; if (this.shelf is { } s)
        {
            if (this.wants != null && this.wantsFor == s) return this.wants; this.wantsFor = s; return this.wants = all.Values.Where(g => g.Sector == s && !g.Flavored).OrderBy(g => T.Good(g.Id), StringComparer.CurrentCulture).Select(g => g.Id).ToList();
        }
        var need = this.Me.Contracts.Where(c => c.Accepted).Select(c => c.Good).ToList(); if (this.Market.Board.Deal is { } d) need.Add(d.Good); need.AddRange(this.Me.Plants.SelectMany(p => BusinessCatalog.Plant(p.Id).Lines[p.Line].Inputs.Select(i => i.Id))); need.AddRange(this.Me.Depot.OrderByDescending(l => l.Value.Count).Select(l => l.Key)); need.AddRange(new[] { "24", "192", "184", "186", "378", "380", "388", "390", "766", "334", "335", "348" });
        return need.Where(id => all.TryGetValue(id, out var g) && !g.Flavored).Distinct().ToList();
    }

    // ───── Replying to someone else's ─────

    private void DrawTake(SpriteBatch b, Listing post, Rectangle area, Point mouse)
    {
        int y = area.Y, id = post.Id; Head(b, T.Get(post.Sell ? "near.answer.buy" : "near.answer.sell"), area.X, y, area.Width); y += 46; this.Face(b, post.Who, new Rectangle(area.X, y, 72, 72)); Ui.Item(b, post.Good, area.X + 86, y + 8, 56); int x = area.X + 156, w = area.Right - x; Ui.Fit(b, T.Player(post.Who), x, y, w, Ui.Soft); Ui.Fit(b, $"{T.Good(post.Good)} x{T.Num(post.Count)}", x, y + 28, w); double part = post.Price / Math.Max(1, this.PriceOf(post.Good)); y += 84;
        this.Fact(b, T.Get(post.Sell ? "near.price.one" : "near.price.give"), T.Gold(post.Price), new Rectangle(area.X, y, area.Width, 30), mouse, Ui.Ink); y += 32; this.Fact(b, T.Get("near.price.market"), $"{T.Gold(this.PriceOf(post.Good))} ({Pct(part)})", new Rectangle(area.X, y, area.Width, 30), mouse, this.Fair(part, post.Sell), T.Get("near.price.market.tip")); y += 32;
        int have = this.Market.Lot(post.Good)?.Count ?? 0, free = this.Market.DepotFree; this.Fact(b, T.Get(post.Sell ? "near.free" : "near.stock.own"), T.Num(post.Sell ? free : have), new Rectangle(area.X, y, area.Width, 30), mouse, Ui.Soft); y += 40; this.count = Math.Clamp(this.count, 1, post.Count); int amount = this.count, gold = amount * post.Price, fee = (int)Math.Ceiling(gold * .02);
        this.Dial(b, "count", T.Get("depot.count"), $"{T.Num(amount)} / {T.Num(post.Count)}", new Rectangle(area.X, y, area.Width, 44), mouse, 1, 10, by => this.count = Math.Clamp(this.count == 1 && by == 10 ? 10 : this.count + by, 1, post.Count)); y += 54;
        this.Fact(b, T.Get(post.Sell ? "near.pay" : "near.get"), T.Gold(post.Sell ? gold : gold - fee), new Rectangle(area.X, y, area.Width, 30), mouse, post.Sell ? Ui.Ink : Ui.Up, T.Get(post.Sell ? "near.pay.tip" : "near.get.tip", new { fee = T.Gold(fee) })); y += 42;
        string? why = this.Me.DepotLevel == 0 ? T.Get("near.nodepot") : this.Market.DepotSealed ? T.Get("trade.sealed.tip") : post.Sell ? free < amount ? T.Get("trade.nospace") : Poor(gold) : have < amount ? T.Get("near.take.few", new { n = T.Num(have) }) : !this.Market.As(post.Who, () => amount <= this.Market.DepotFree) ? T.Get("near.take.full") : null; bool sell = post.Sell; string name = T.Good(post.Good);
        this.Press(b, "back", new Rectangle(area.X, y, 130, 50), T.Get("near.back"), mouse, () => { this.view = this.good = ""; Game1.playSound("bigDeSelect"); });
        this.Press(b, "take", new Rectangle(area.X + 140, y, area.Width - 140, 50), T.Get(sell ? "near.take.go.buy" : "near.take.go.sell", new { gold = T.Gold(sell ? gold : gold - fee) }), mouse, () => this.Exchange.Do<int?>(nameof(Market.TakeListing), delta => { Game1.playSound(delta is null ? "cancel" : sell ? "purchase" : "sell"); if (delta is null) return; this.view = this.good = ""; this.Say(T.Get(sell ? "near.took.buy" : "near.took.sell", new { good = name, n = T.Num(amount) })); }, id, amount), why, T.Get("near.take.go.tip")); y += 62;
        if (area.Bottom - y >= Line) this.Para(b, T.Get(sell ? "near.answer.buy.hint" : "near.answer.sell.hint"), area.X, y, area.Width, (area.Bottom - y) / Line, mouse, Ui.Soft);
    }

    // ───── Tip-off ─────

    private List<long> Targets => this.Market.Houses.Where(this.Market.CanSnitch).ToList();
    /// <summary>How bad a neighbor's paperwork is, in words: not even the mailman knows the exact numbers.</summary>
    private static (string Key, Color Color) Guilt(double chance) => chance >= .7 ? ("dirty", Ui.Down) : chance >= .5 ? ("murky", Ui.Gold) : ("clean", Ui.Up);

    private void DrawSnitch(SpriteBatch b, Rectangle area, Point mouse)
    {
        var list = this.Targets; if (!list.Contains(this.target)) this.target = list[0]; int y = area.Y, cost = this.Market.DealCost("denounce"), wait = this.Market.DealWait("denounce"); long who = this.target; Head(b, T.Get("near.snitch"), area.X, y, area.Width, T.Gold(cost), Poor(cost) is null ? Ui.Soft : Ui.Down); y += 42;
        y += this.Para(b, T.Get("near.snitch.about"), area.X, y, area.Width, 4, mouse, Ui.Soft) + 10; int foot = 50 + 10 + Line * 3, h = Math.Min(80, Math.Max(40, (area.Bottom - foot - y) / list.Count));
        foreach (long id in list)
        {
            var r = new Rectangle(area.X, y, area.Width, h - 6); bool on = id == who, badge = this.Market.As(id, () => this.Market.Badge); var (key, color) = Guilt(this.Market.NeighborGuilt(id)); long pick = id; Ui.Fill(b, r, on ? new Color(255, 206, 110) : Color.White * (r.Contains(mouse) ? .6f : .28f)); int side = Math.Min(64, r.Height - 4); this.Face(b, id, new Rectangle(r.X + 6, r.Center.Y - side / 2, side, side)); int x = r.X + side + 20, w = r.Right - 10 - x;
            string word = T.Get(badge ? "near.guilt.badge" : "near.guilt." + key); if (badge) color = Ui.Up; if (r.Height >= 58) { Ui.Fit(b, T.Player(id), x, r.Center.Y - 28, w); Ui.Fit(b, word, x, r.Center.Y, w, color); } else { Ui.Fit(b, T.Player(id), x, r.Center.Y - 14, w * .4f); Ui.Fit(b, word, x + w * .42f, r.Center.Y - 14, w * .58f, color); }
            if (r.Contains(mouse)) this.Menu.Tip(T.Get(badge ? "near.guilt.badge.tip" : "near.guilt.tip")); this.Spots["who-" + id] = (r, true, 1, null); this.Menu.Zone(r, () => { this.target = pick; Game1.playSound("smallSelect"); }); y += h;
        }
        y += 6; this.Press(b, "back", new Rectangle(area.X, y, 130, 50), T.Get("near.back"), mouse, () => { this.view = ""; Game1.playSound("bigDeSelect"); });
        this.Press(b, "snitch", new Rectangle(area.X + 140, y, area.Width - 140, 50), T.Get("near.snitch.go"), mouse, () => this.Exchange.Do<(int Cost, bool Worked, bool Caught)?>(nameof(Market.Snitch), got =>
        {
            if (got is not { } sent) { Game1.playSound("cancel"); return; }
            Paid(sent.Cost, sent.Caught ? "thunder" : "purchase"); this.view = ""; this.Say(T.Get(sent.Caught ? "near.snitch.caught" : sent.Worked ? "near.snitch.done" : "near.snitch.failed"), !sent.Caught && sent.Worked);
        }, who), wait > 0 ? T.Get("club.wait", new { days = T.Days(wait) }) : Poor(cost), T.Get("near.snitch.go.tip"), sure: true); y += 58;
        this.Para(b, T.Get("near.snitch.risk"), area.X, y, area.Width, (area.Bottom - y) / Line, mouse, Ui.Soft);
    }
}
