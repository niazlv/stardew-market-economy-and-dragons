using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>A shared job: a contract is gathered together, a tender is a race.</summary>
internal sealed partial class NeighborsPage
{
    private void DrawDeal(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .6); var left = new Rectangle(area.X, area.Y, split - 16, area.Height); var right = new Rectangle(area.X + split + 4, area.Y, area.Width - split - 4, area.Height); if (this.Market.Board.Deal is not { } d) { this.DrawNoDeal(b, left, right, mouse); return; }
        int days = d.Due - this.State.Day, y = left.Y, mine = d.Given.GetValueOrDefault(this.MyName); var r = new Rectangle(left.X, y, left.Width, 132); Ui.Row(b, r); SagaArt.Icon(b, "(O)" + d.Good, r.X + 24, r.Y + 26, 80); int x = r.X + 124, w = r.Right - 24 - x; string term = days <= 0 ? T.Get("contracts.today") : T.Get("contracts.due", new { days = T.Days(days) });
        Ui.Right(b, term, r.Right - 24, r.Y + 16, days <= 2 ? Ui.Down : Ui.Soft); Ui.Fit(b, T.Get(d.Tender ? "near.tender" : "near.deal"), x, r.Y + 16, w - Ui.Size(term).X - 16, d.Tender ? Ui.Down : Ui.Gold); Ui.Fit(b, T.Get("near.deal.what", new { good = T.Good(d.Good), n = T.Num(d.Quantity) }), x, r.Y + 48, w); Ui.Fit(b, T.Get($"buyer.{d.Buyer}"), x, r.Y + 80, w, Ui.Soft);
        if (r.Contains(mouse)) this.Menu.Tip(T.Get(d.Tender ? "near.tender.tip" : "near.deal.tip")); y += 144;

        if (!d.Tender)
        {   // A shared bar made of pieces: you see at once whose work it is.
            var bar = new Rectangle(left.X, y, left.Width, 30); Ui.Fill(b, bar, Ui.Ink); var inner = bar; inner.Inflate(-4, -4); Ui.Fill(b, inner, Ui.Paper); int sum = 0;
            foreach (long id in this.People) if (d.Given.GetValueOrDefault(id) is > 0 and var n) { int from = inner.X + (int)(inner.Width * (double)sum / d.Quantity); sum += n; int to = inner.X + (int)(inner.Width * Math.Min(1, (double)sum / d.Quantity)); Ui.Fill(b, from, inner.Y, to - from, inner.Height, this.Tint(id)); Ui.Fill(b, from, inner.Y, to - from, 4, Color.White * .3f); }
            if (bar.Contains(mouse)) this.Menu.Tip(T.Get("near.deal.bar", new { n = T.Num(d.Quantity - d.Total) })); y += 40;
        }
        Head(b, T.Get(d.Tender ? "near.race" : "near.hands"), left.X, y, left.Width, d.Tender ? T.Get("near.race.goal", new { n = T.Num(d.Quantity) }) : T.Get("near.got", new { n = T.Num(d.Total), all = T.Num(d.Quantity) }), Ui.Soft); y += 42;
        var people = this.People.Where(id => !d.Tender || this.Market.Rivals).ToList(); if (d.Tender) people = people.OrderByDescending(id => d.Given.GetValueOrDefault(id)).ToList(); int h = Math.Min(84, (left.Bottom - y + 8) / Math.Max(1, people.Count));
        foreach (long id in people) { this.DrawHand(b, d, id, new Rectangle(left.X, y, left.Width, h - 8), mouse); y += h; }
        if (left.Bottom - y >= Line * 2) this.Para(b, T.Get(d.Tender ? "near.tender.hint" : "near.deal.hint", new { n = T.Num(this.Market.FairPart(d)) }), left.X, y + 6, left.Width, (left.Bottom - y - 6) / Line, mouse, Ui.Soft);

        y = right.Y; Head(b, T.Get("near.terms"), right.X, y, right.Width); y += 42; var def = this.Market.Goods[d.Good]; double unit = def.BasePrice * d.Factor, now = def.BasePrice * this.Market.PriceOf(d.Good) * this.Market.BrandFactor;
        void Term(string key, string value, Color color, object? tokens = null, string? name = null) { this.Fact(b, name ?? T.Get("near.term." + key), value, new Rectangle(right.X, y, right.Width, 30), mouse, color, T.Get($"near.term.{key}.tip", tokens)); y += 34; }
        Term("pay", T.Gold(unit), Ui.Ink, new { now = T.Gold(now) }); if (d.Tender) Term("prize", T.Gold(this.Market.DealPrize(d, false)), Ui.Up); else { Term("bonus", T.Gold(this.Market.DealPrize(d, false)), Ui.Ink); Term("all", T.Gold(this.Market.DealPrize(d, true)), Ui.Up, new { n = T.Num(this.Market.FairPart(d)) }); Term("brand", "+3", Ui.Up); }
        y += 8; Head(b, T.Get("near.mine"), right.X, y, right.Width); y += 42; int fair = this.Market.FairPart(d), goal = d.Tender ? d.Quantity : fair, bag = Math.Min(this.Exchange.CountInBag(d.Good), this.Market.DealRoom), stock = this.Market.Lot(d.Good)?.Count ?? 0, kept = Math.Min(stock, this.Market.DealRoom);
        Term(d.Tender ? "given" : "fair", T.Get("near.got", new { n = T.Num(mine), all = T.Num(goal) }), mine >= goal ? Ui.Up : Ui.Ink); Ui.Meter(b, new Rectangle(right.X, y, right.Width, 20), mine / (double)goal, mine >= goal ? Ui.Up : this.Tint(this.MyName)); y += 30;
        this.Fact(b, T.Get("near.stock"), T.Get("near.stock.have", new { bag = T.Num(this.Exchange.CountInBag(d.Good)), depot = T.Num(stock) }), new Rectangle(right.X, y, right.Width, 30), mouse, Ui.Soft); y += 40;

        int half = (right.Width - 10) / 2, id0 = d.Id; string? full = this.Market.DealRoom == 0 ? T.Get("near.full") : null;
        this.Press(b, "bag", new Rectangle(right.X, y, half, 50), T.Get("near.give.bag", new { n = T.Num(bag) }), mouse, () => { if (this.Market.Board.Deal is { } now2 && now2.Id == id0) this.Exchange.GiveFromBag(now2, (n, gold) => this.Given(id0, n > 0, gold)); else Game1.playSound("cancel"); }, full ?? (bag == 0 ? T.Get("near.give.bag.none") : null), T.Get("near.give.bag.tip"));
        this.Press(b, "depot", new Rectangle(right.X + half + 10, y, half, 50), T.Get("near.give.depot", new { n = T.Num(kept) }), mouse, () => this.Exchange.Do<(int Paid, int Profit)?>(nameof(Market.GiveStored), got => this.Given(id0, got != null, got?.Paid ?? 0), id0), full ?? (this.Me.DepotLevel == 0 ? T.Get("near.nodepot") : this.Market.DepotSealed ? T.Get("trade.sealed.tip") : kept == 0 ? T.Get("contracts.depot.none") : null), T.Get("near.give.depot.tip")); y += 62;
        if (right.Bottom - y >= Line * 2) this.Para(b, T.Get(mine >= goal ? "near.give.thanks" : bag + kept > 0 ? "near.give.go" : "near.give.where"), right.X, y, right.Width, (right.Bottom - y) / Line, mouse, Ui.Soft);
    }

    private void Given(int deal, bool ok, int gold)
    {
        Game1.playSound(ok ? "purchase" : "cancel"); if (!ok) return; bool closed = this.Market.Board.Deal?.Id != deal; Game1.playSound(closed ? "reward" : "Ship"); this.Say(T.Get(closed ? "near.given.last" : "near.given", new { gold = T.Gold(gold) }));
    }

    /// <summary>A person's row: face, name, contribution bar and how much they've handed in.</summary>
    private void DrawHand(SpriteBatch b, JointDeal? d, long id, Rectangle r, Point mouse)
    {
        Ui.Fill(b, r, id == this.MyName ? new Color(255, 226, 150) : Color.White * .3f); int side = Math.Min(r.Height - 4, 72); this.Face(b, id, new Rectangle(r.X + 6, r.Center.Y - side / 2, side, side)); int x = r.X + side + 20, w = r.Right - 12 - x, n = d?.Given.GetValueOrDefault(id) ?? 0; bool tall = r.Height >= 60;
        string where = this.Where(id); if (d is null) { Ui.Right(b, where, r.Right - 12, r.Center.Y - 13, this.WhereColor(id), scale: .85f); Ui.Fit(b, T.Player(id), x, r.Center.Y - 15, w - Ui.Size(where).X - 10); return; }
        int fair = this.Market.FairPart(d), part = d.Tender ? d.Quantity : Math.Max(Math.Max(1, d.Quantity / Math.Max(1, d.Crew)), d.Given.Count == 0 ? 0 : d.Given.Values.Max()), mark = d.Tender ? (d.Quantity + 1) / 2 : fair; string count = T.Num(n); int name = tall ? w : (int)(w * .4), top = tall ? r.Y + (r.Height < 72 ? 1 : 4) : r.Center.Y - 15;
        Ui.Right(b, count, r.Right - 12, top, n >= mark ? Ui.Up : n > 0 ? Ui.Ink : Ui.Soft); float edge = Ui.Size(T.Player(id)).X; int room = (int)(name - (tall ? Ui.Size(count).X + 14 : 8)); Ui.Fit(b, T.Player(id), x, top, room); if (tall && edge + 16 + Ui.Size(where).X * .85f < room) Ui.Text(b, where, x + edge + 16, top + 3, this.WhereColor(id), scale: .85f);
        var bar = tall ? new Rectangle(x, r.Bottom - (r.Height < 72 ? 24 : 30), w, r.Height < 72 ? 18 : 22) : new Rectangle(x + name, r.Center.Y - 9, w - name - (int)Ui.Size(T.Num(d.Quantity)).X - 14, 18); Ui.Meter(b, bar, n / (double)part, this.Tint(id)); int at = bar.X + 4 + (int)((bar.Width - 8) * Math.Min(1, mark / (double)part)); Ui.Fill(b, at - 1, bar.Y - 3, 3, bar.Height + 6, Ui.Ink);
        if (r.Contains(mouse)) this.Menu.Tip($"{T.Player(id)}: {where}\n" + T.Get(d.Tender ? "near.hand.race" : n >= fair ? "near.hand.enough" : "near.hand.more", new { n = T.Num(n), part = T.Num(mark), left = T.Num(Math.Max(0, (d.Tender ? d.Quantity : fair) - n)) }));
    }

    // ───── No order ─────

    private void DrawNoDeal(SpriteBatch b, Rectangle left, Rectangle right, Point mouse)
    {
        int y = left.Y; Head(b, T.Get("near.none"), left.X, y, left.Width); y += 42; int since = this.State.Day - this.Market.Board.LastDeal, from = Math.Max(1, 5 - since), to = Math.Max(1, 12 - since);
        y += this.Para(b, this.Market.Crew < 2 ? T.Get("near.none.alone") : to == 1 ? T.Get("near.none.soon") : T.Get("near.none.wait", new { from, to = T.Days(to) }), left.X, y, left.Width, 3, mouse) + 14; Head(b, T.Get("near.how"), left.X, y, left.Width); y += 44;
        foreach (var (key, icon) in new[] { ("deal", "(O)79"), ("tender", "(O)434") })
        {
            if (key == "tender" && !this.Market.Rivals) continue; int room = left.Bottom - y; if (room < 90) break; int lines = Math.Min(5, (room - 46) / Line); string text = T.Get($"near.how.{key}"); int h = 46 + Math.Min(lines, Game1.parseText(text, Ui.Small, left.Width - 110).Split('\n').Length) * Line + 10; var r = new Rectangle(left.X, y, left.Width, h); Ui.Fill(b, r, Color.White * .3f); Ui.Fill(b, r.X, r.Y, 6, r.Height, key == "deal" ? Ui.Gold : Ui.Down);
            SagaArt.Icon(b, icon, r.X + 22, r.Y + 16, 56); Ui.Fit(b, T.Get("near." + key), r.X + 96, r.Y + 8, r.Width - 110, key == "deal" ? Ui.Gold : Ui.Down); this.Para(b, text, r.X + 96, r.Y + 40, r.Width - 110, lines, mouse, Ui.Soft); y += h + 10;
        }
        y = right.Y; Head(b, T.Get("near.past"), right.X, y, right.Width); y += 42; var past = this.Market.Board.Feed.Where(n => n.Key is "deal-done" or "deal-all" or "deal-failed" or "tender-win" or "tender-none").Take(6).ToList(); if (past.Count == 0) { this.Para(b, T.Get("near.past.none"), right.X, y, right.Width, 4, mouse, Ui.Soft); return; }
        foreach (var n in past) { string text = this.Phrase(n); int h = Ui.Wrap(b, text, 0, 0, right.Width - 62, draw: false) + 34; if (y + h > right.Bottom) break; var r = new Rectangle(right.X, y, right.Width, h - 4); Ui.Fill(b, r, Color.White * .28f); Ui.Fill(b, r.X, r.Y, 6, r.Height, this.Tone(n)); Ui.Item(b, n.Good, r.X + 14, r.Y + 4, 32); Ui.Text(b, T.Date(n.Day), r.X + 56, r.Y + 2, Ui.Soft, scale: .8f); Ui.Wrap(b, text, r.X + 56, r.Y + 24, right.Width - 62); y += h + 2; }
    }
}
