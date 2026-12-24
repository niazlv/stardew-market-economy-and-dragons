using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>The newspaper: what's moving prices now, the week's ranking and the archive.</summary>
internal sealed class NewsPage : Page
{
    private int first;
    public NewsPage(ExchangeMenu menu) : base(menu) { }
    public override void Scroll(int rows) => this.first = Math.Clamp(this.first + rows, 0, Math.Max(0, this.State.Archive.Count - 1));

    public override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .6), y = area.Y; var left = new Rectangle(area.X, area.Y, split - 16, area.Height);
        foreach (var e in this.State.Archive.OrderByDescending(e => e.End >= this.State.Day).ThenByDescending(e => e.Start).Skip(this.first))
        {
            bool live = e.End >= this.State.Day; string body = T.Body(e); int text = left.Width - 108, h = 58 + Ui.Wrap(b, body, 0, 0, text, draw: false) + 38; if (y + h > left.Bottom + 6) break;
            var r = new Rectangle(left.X, y, left.Width, h - 8); Ui.Row(b, r, live ? Color.White : new Color(225, 205, 180)); double push = e.Demand / e.Supply;
            string? boss = SagaCatalog.Bosses.FirstOrDefault(d => e.Kind == "saga-" + d.Id)?.Id;
            if (boss != null) { SagaArt.Boss(b, this.Exchange, boss, r.X + 16, r.Y + 16, 1, live ? Color.White : Color.White * .6f); this.Menu.Zone(r, () => this.Menu.Go(Tab.Saga)); }
            else if (e.Firm != null) { Ui.Fill(b, r.X + 28, r.Y + 24, 40, 40, Ui.Ink); Ui.Fill(b, r.X + 32, r.Y + 28, 32, 32, Ui.FirmColors[e.Firm] * (live ? 1 : .6f)); Ui.Fill(b, r.X + 32, r.Y + 28, 32, 4, Color.White * .25f); }
            else Ui.Item(b, e.Good ?? (e.Sector is { } s ? Ui.SectorIcons[s] : "336"), r.X + 24, r.Y + 20, 50, live ? 1 : .6f);
            Ui.Fit(b, T.Title(e), r.X + 88, r.Y + 14, r.Width - 104, live ? Ui.Ink : Ui.Soft); Ui.Wrap(b, body, r.X + 88, r.Y + 46, text, Ui.Soft);
            Ui.Arrow(b, r.X + 88, r.Bottom - 34, push); Ui.Text(b, T.Target(e), r.X + 112, r.Bottom - 40, Ui.Trend(push), scale: .85f);
            Ui.Right(b, live ? T.Get("news.left", new { days = T.Days(e.End - this.State.Day + 1) }) : T.Get("news.over"), r.Right - 20, r.Bottom - 40, Ui.Soft, scale: .85f);
            if (e.Good != null) { string id = e.Good; this.Menu.Zone(r, () => this.Menu.ShowGood(id)); }
            y += h;
        }
        if (this.State.Archive.Count == 0) Ui.Wrap(b, T.Get("news.empty"), left.X + 8, y + 16, left.Width - 16, Ui.Soft);

        int x = area.X + split + 8, w = area.Right - x, rows = Math.Clamp((area.Height - 130) / 2 / 46, 3, 6); y = area.Y;
        var moves = this.State.Goods.Where(p => this.Market.Goods.TryGetValue(p.Key, out var d) && d.BasePrice >= 20 && p.Value.History.Count > 7).Select(p => (Id: p.Key, Change: this.Market.PriceOf(p.Key) * 100 / Math.Max(1, p.Value.History[^8]))).OrderByDescending(p => p.Change).ToList();
        this.Movers(b, T.Get("news.up"), moves.Take(rows), x, ref y, w, mouse); y += 14; this.Movers(b, T.Get("news.down"), moves.AsEnumerable().Reverse().Take(rows), x, ref y, w, mouse);
    }

    private void Movers(SpriteBatch b, string title, IEnumerable<(string Id, double Change)> list, int x, ref int y, int w, Point mouse)
    {
        Ui.Text(b, title, x, y, Ui.Soft); Ui.Fill(b, x, y + 34, w, 4, Ui.Line); y += 44;
        foreach (var (id, change) in list)
        {
            var r = new Rectangle(x, y, w, 44); if (r.Contains(mouse)) Ui.Fill(b, r, Color.White * .4f); Ui.Item(b, id, x + 6, y + 6, 32); Ui.Fit(b, T.Good(id), x + 48, y + 8, w - 230);
            Ui.Right(b, T.Num(this.Market.Goods[id].BasePrice * this.Market.PriceOf(id)), r.Right - 88, y + 8); Ui.Right(b, T.Pct(change), r.Right - 8, y + 8, Ui.Trend(change)); this.Menu.Zone(r, () => this.Menu.ShowGood(id)); y += 46;
        }
    }
}
