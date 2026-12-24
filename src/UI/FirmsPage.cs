using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Rivals and their shares: buy a stake, take control, order them to cut output.</summary>
internal sealed class FirmsPage : Page
{
    private string selected = Catalog.Firms[0].Id;
    public FirmsPage(ExchangeMenu menu) : base(menu) { }

    public override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .46), h = Math.Min(92, area.Height / Catalog.Firms.Length), y = area.Y;
        foreach (var f in Catalog.Firms)
        {
            var st = this.State.Firms[f.Id]; var r = new Rectangle(area.X, y, split - 12, h - 6); bool on = f.Id == this.selected; double week = Week(st); int mine = this.Market.Owned(f.Id); long? boss = this.Boss(f.Id);
            Ui.Row(b, r, on ? new Color(255, 236, 180) : r.Contains(mouse) ? Color.White : new Color(240, 220, 190)); Ui.Fill(b, r.X + 16, r.Y + 16, 12, r.Height - 32, Ui.Ink); Ui.Fill(b, r.X + 18, r.Y + 18, 8, r.Height - 36, Ui.FirmColors[f.Id]);
            Ui.Fit(b, T.Firm(f.Id), r.X + 42, r.Y + 12, r.Width - 290); string note = mine > 0 ? T.Get("firms.yours", new { pct = $"{mine / 10.0:0.#}%" }) : boss is { } who ? T.Get("firms.boss", new { name = T.Player(who) }) : T.Get($"firm.{f.Id}.kind"); if (boss is null) Ui.Text(b, note, r.X + 42, r.Y + r.Height - 38, mine > 0 ? Ui.Gold : Ui.Soft, scale: .8f); else Bits.Note(b, note, r.X + 42, r.Y + r.Height - 38, r.Width - 290, mine > 0 ? Ui.Gold : Ui.Ink);
            Ui.Spark(b, st.History, new Rectangle(r.Right - 236, r.Y + 20, 100, r.Height - 40), 28); Ui.Right(b, T.Num(st.SharePrice), r.Right - 20, r.Y + 12); Ui.Right(b, T.Pct(week), r.Right - 20, r.Y + r.Height - 38, Ui.Trend(week), scale: .85f);
            string id = f.Id; this.Menu.Zone(r, () => { this.selected = id; Game1.playSound("smallSelect"); }); y += h;
        }
        this.DrawFirm(b, this.selected, new Rectangle(area.X + split + 8, area.Y, area.Width - split - 8, area.Height), mouse);
    }

    /// <summary>The neighbor who holds more than half of the shares.</summary>
    private long? Boss(string id) => this.Market.Rivals && this.Market.BossOf(id) is { } who && who != this.Market.Firm ? who : null;
    /// <summary>How much each player owns, biggest stakes first.</summary>
    private List<(long Who, int Count)> Holders(string id) => this.Market.Houses.Select(h => (Who: h, Count: this.Market.As(h, () => this.Market.Owned(id)))).Where(h => h.Count > 0).OrderByDescending(h => h.Count).ToList();

    private static double Week(FirmState st) => st.History.Count < 8 ? 1 : st.SharePrice / Math.Max(1, st.History[^8]);

    private void DrawFirm(SpriteBatch b, string id, Rectangle area, Point mouse)
    {
        var st = this.State.Firms[id]; int y = area.Y; bool control = this.Market.Controls(id); double profit = this.Market.ProfitOf(id); int mine = this.Market.Owned(id), free = this.Market.FreeShares(id); bool rivals = this.Market.Rivals;
        Ui.Title(b, T.Firm(id), area.X, y, area.Width); y += 50; y += Ui.Wrap(b, T.Get($"firm.{id}.about"), area.X, y, area.Width, Ui.Soft) + 10;
        void Line(string key, string value, Color? color = null) { Ui.Text(b, T.Get(key), area.X, y, Ui.Soft); Ui.Right(b, value, area.Right, y, color); y += 32; }
        Line("firms.cap", T.Gold(st.SharePrice * Market.FirmShares)); Line("firms.profit", T.Gold(profit), profit >= 0 ? Ui.Up : Ui.Down);
        Line("firms.stake", mine == 0 ? T.Get("firms.none") : T.Get("firms.value", new { n = mine, gold = T.Gold(this.Market.ShareCost(id, -mine)) }), mine > 0 ? Ui.Trend(this.Market.ShareCost(id, -mine) / Math.Max(1, this.Market.SpentOn(id))) : Ui.Soft);
        if (rivals) { if (new Rectangle(area.X, y, area.Width, 30).Contains(mouse)) this.Menu.Tip(this.Holders(id) is { Count: > 0 } held ? T.Get("firms.free.held", new { list = string.Join("\n", held.Select(h => $"{T.Player(h.Who)}: {h.Count / 10.0:0.#}%")) }) : T.Get("firms.free.tip")); Line("firms.free", T.Get("firms.free.count", new { n = T.Num(free), pct = $"{free / 10.0:0.#}%" }), free < Market.FirmShares / 2 ? Ui.Down : Ui.Ink); }
        y += 4;

        int foot = 176, chart = Math.Clamp(area.Bottom - y - foot, 80, 220); this.Menu.Tip(Ui.Chart(b, st.History, new Rectangle(area.X, y, area.Width, chart), this.State.Day, v => T.Num(v), null, Ui.FirmColors[id], mouse)); y += chart + 12;

        int w = (area.Width - 3 * 8) / 4, x = area.X; int wallet = Game1.player.Money;
        foreach (int n in new[] { 10, 100 }) { int cost = this.Market.ShareCost(id, n); this.Trade(b, new Rectangle(x, y, w, 52), T.Get("firms.buy", new { pct = $"{n / 10}%" }), id, n, n <= free && cost <= wallet, T.Get("firms.buy.tip", new { gold = T.Gold(cost) }) + (!rivals ? "" : n > free ? "\n" + T.Get(free == 0 ? "firms.buy.gone" : "firms.buy.few", new { n = free }) : cost > wallet ? "\n" + T.Get("no-money") : ""), mouse); x += w + 8; }
        foreach (int n in new[] { 10, 100 }) { int k = Math.Min(n, mine); this.Trade(b, new Rectangle(x, y, w, 52), T.Get("firms.sell", new { pct = $"{n / 10}%" }), id, -k, k > 0, k > 0 ? T.Get("firms.sell.tip", new { gold = T.Gold(this.Market.ShareCost(id, -k)) }) : T.Get("firms.none"), mouse); x += w + 8; }
        y += 62;

        long? boss = this.Boss(id); string rule = boss is { } who ? T.Get("firms.boss.rules", new { name = T.Player(who) }) : T.Get(control ? "firms.policy" : "firms.control"); Ui.Fit(b, rule, area.X, y, area.Width, control ? Ui.Ink : boss != null ? Ui.Ink : Ui.Soft); if (boss != null && new Rectangle(area.X, y, area.Width, 30).Contains(mouse)) this.Menu.Tip(T.Get("firms.boss.tip")); y += 32; w = (area.Width - 16) / 3; x = area.X;
        foreach (var policy in new[] { FirmPolicy.Restrict, FirmPolicy.Normal, FirmPolicy.Expand })
        {
            string key = "policy." + policy.ToString().ToLowerInvariant();
            this.Menu.Button(b, new Rectangle(x, y, w, 52), T.Get(key), mouse, () => this.Exchange.Do<bool>(nameof(Market.SetPolicy), ok => Game1.playSound(ok ? "smallSelect" : "cancel"), id, policy), control, T.Get(key + ".tip"), control && st.Policy == policy); x += w + 8;
        }
    }

    private void Trade(SpriteBatch b, Rectangle r, string label, string firm, int count, bool enabled, string tip, Point mouse) => this.Menu.Button(b, r, label, mouse, () =>
    {
        int owned = this.Market.Owned(firm); bool wins = owned <= Market.FirmShares / 2 && owned + count > Market.FirmShares / 2; // Check control before the deal: by the time of the reply the market copy may already be updated.
        this.Exchange.Do<int?>(nameof(Market.TradeShares), delta => Game1.playSound(delta is null ? "cancel" : wins ? "reward" : "purchase"), firm, count);
    }, enabled, tip);
}
