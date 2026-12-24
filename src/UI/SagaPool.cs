using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Pooled tribute: there's one dragon for the whole farm, but the wallets are separate.</summary>
internal sealed partial class SagaPage
{
    private void DrawPool(SpriteBatch b, ArcState arc, Rectangle area, Point mouse)
    {
        int y = area.Y, demand = arc.Demand, left = this.Market.DemandLeft, quarter = Math.Min(left, (int)Math.Ceiling(demand / 4.0)), w = (area.Width - 24) / 4; bool last = arc.Boss == SagaCatalog.Last; string? fight = this.Fight;
        Head(b, T.Get("saga.pool"), area.X, y, area.Width, T.Get("saga.pool.of", new { given = T.Num(demand - left), all = T.Gold(demand) }), left == 0 ? Ui.Up : Ui.Down); y += 30;

        // Contribution bar: a color for each player, the empty part is how much is still needed.
        var bar = new Rectangle(area.X, y, area.Width, 20); Ui.Fill(b, bar, Ui.Ink); var inner = bar; inner.Inflate(-4, -4); Ui.Fill(b, inner, Ui.Paper); double sum = 0; var houses = this.Market.Houses;
        foreach (long id in houses) if (arc.Chips.GetValueOrDefault(id) is > 0 and var gold) { int from = inner.X + (int)(inner.Width * sum / demand); sum += gold; Ui.Fill(b, from, inner.Y, inner.X + (int)(inner.Width * Math.Min(1, sum / demand)) - from, inner.Height, Ui.Person(this.Market, id)); }
        if (bar.Contains(mouse)) this.Menu.Tip(T.Get("saga.pool.tip") + "\n" + string.Join("\n", houses.Select(id => $"{T.Player(id)}: {(arc.Chips.GetValueOrDefault(id) is > 0 and var gold ? T.Gold(gold) : T.Get("saga.pool.none"))}"))); y += 25;

        Rectangle Cell(int i) => new(area.X + i * (w + 8), y, w, 44); void Under(int i, string text, Color color) => Ui.Center(b, text, Cell(i).Center.X, y + 45, color, scale: Math.Min(.85f, w / Math.Max(1, Ui.Size(text).X)));
        this.Press(b, "quarter", Cell(0), T.Get("saga.pool.quarter"), mouse, () => this.Chip(quarter), fight ?? (left == 0 ? T.Get("saga.pool.full") : Poor(quarter)), T.Get("saga.pool.quarter.tip"), sure: quarter == left); Under(0, left == 0 ? "-" : T.Gold(quarter), Poor(quarter) is null ? Ui.Ink : Ui.Down);
        if (last)
        {
            this.Press(b, "buyout", Cell(1), T.Get("saga.pool.buyout"), mouse, () => this.Settle("buyout"), fight ?? Poor(left), T.Get("saga.buyout.tip"), sure: true); Under(1, left == 0 ? T.Get("saga.pool.ready") : T.Gold(left), left == 0 ? Ui.Up : Poor(left) is null ? Ui.Ink : Ui.Down);
            this.Press(b, "partner", Cell(2), T.Get("saga.pool.partner"), mouse, () => this.Settle("partner"), fight ?? (this.Market.CanPartner ? null : T.Get("saga.partner.need")), T.Get("saga.partner.tip"), sure: true); double brand = this.Market.Me.Brand; Under(2, $"{Math.Floor(brand):0} / 55", brand >= 55 ? Ui.Up : Ui.Down);
        }
        else
        {
            int goods = this.Market.TributeGoods; string likes = T.Get($"boss.{arc.Boss}.appetite");
            this.Press(b, "rest", Cell(1), T.Get("saga.pool.rest"), mouse, () => this.Chip(left), fight ?? Poor(left), T.Get("saga.pool.rest.tip"), sure: true); Under(1, T.Gold(left), Poor(left) is null ? Ui.Ink : Ui.Down);
            this.Press(b, "goods", Cell(2), T.Get("saga.pool.goods"), mouse, this.PayInGoods, fight ?? (goods >= left ? null : T.Get("saga.goods.few", new { gold = T.Gold(goods), list = likes })), T.Get("saga.pool.goods.tip", new { list = likes }), sure: true); Under(2, T.Get("saga.goods.have", new { gold = T.Gold(goods) }), goods >= left ? Ui.Up : Ui.Down);
        }
        this.Press(b, "haggle", Cell(3), T.Get("saga.pool.haggle"), mouse, this.Haggle, fight ?? (arc.Haggled ? T.Get("saga.haggle.used") : arc.Chips.Count > 0 ? T.Get("saga.pool.haggle.late") : null), T.Get("saga.haggle.tip")); Under(3, arc.Haggled || arc.Chips.Count > 0 ? T.Get("saga.haggle.over") : T.Get("saga.chance", new { pct = Pct(this.Market.HaggleChance) }), Ui.Soft); y += 74;

        // Who put in how much, in words too if there's room.
        if (arc.Chips.Count > 0 && y + 26 <= area.Bottom + 8)
        {
            float x = area.X; foreach (var (id, gold) in arc.Chips.OrderByDescending(c => c.Value)) { string text = $"{T.Player(id)} {T.Short(gold)}"; float size = Ui.Size(text).X * .85f + 34; if (x + size > area.Right) break; Ui.Fill(b, x, y + 5, 14, 14, Ui.Ink); Ui.Fill(b, x + 2, y + 7, 10, 10, Ui.Person(this.Market, id)); Ui.Text(b, text, x + 20, y, Ui.Soft, scale: .85f); x += size; }
            y += 34;
        }
        this.DrawHint(b, arc, new Rectangle(area.X, y, area.Width, area.Bottom - y), mouse);
    }

    private void Chip(int gold)
    {
        bool closes = gold >= this.Market.DemandLeft && this.Saga.Arc?.Boss != SagaCatalog.Last; // The last contribution sends the boss away; the Treasurer also needs a contract.
        this.Exchange.Do<int?>(nameof(Market.Chip), paid => { if (closes) this.Finish(paid != null); else if (Paid(paid)) this.Say(T.Get("saga.pool.done", new { gold = T.Gold(paid!.Value) })); }, gold);
    }
}
