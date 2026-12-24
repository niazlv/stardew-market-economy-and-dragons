using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Your own business: revenue, brand reputation, sales markets and ads.</summary>
internal sealed class CompanyPage : Page
{
    private Sector sector = Sector.Vegetables;
    public CompanyPage(ExchangeMenu menu) : base(menu)
    {
        var best = this.Market.Me.RevenueByGood.Where(p => this.Market.Goods.ContainsKey(p.Key)).OrderByDescending(p => p.Value).Select(p => p.Key).FirstOrDefault();
        if (best != null) this.sector = this.Market.Goods[best].Sector;
    }

    public override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = area.Width / 2; this.DrawResults(b, new Rectangle(area.X, area.Y, split - 14, area.Height), mouse); this.DrawPlans(b, new Rectangle(area.X + split + 14, area.Y, area.Width - split - 14, area.Height), mouse);
    }

    private void DrawResults(SpriteBatch b, Rectangle area, Point mouse)
    {
        var p = this.Market.Me; int y = area.Y; Ui.Title(b, this.Market.Rivals ? T.Get("company.house", new { name = T.Player(this.Market.Firm) }) : T.Get("company.name", new { farm = Game1.player.farmName.Value }), area.X, y, area.Width); y += 54;
        string brand = T.Get("company.brand"), points = $"{p.Brand:0} / 100 ({T.Pct(this.Market.BrandFactor)})"; int from = area.X + (int)Ui.Size(brand).X + 14, to = area.Right - (int)Ui.Size(points).X - 14; Ui.Text(b, brand, area.X, y, Ui.Soft); Ui.Right(b, points, area.Right, y, Ui.Gold); Ui.Meter(b, new Rectangle(from, y + 4, to - from, 22), p.Brand / 100, new Color(240, 180, 50)); if (new Rectangle(area.X, y, area.Width, 30).Contains(mouse)) this.Menu.Tip(T.Get("company.brand.tip")); y += 34;
        void Line(string key, string value, Color? color = null, string? tip = null) { Ui.Text(b, T.Get(key), area.X, y, Ui.Soft); Ui.Right(b, value, area.Right, y, color); if (new Rectangle(area.X, y, area.Width, 28).Contains(mouse) && (tip != null || T.Has(key + ".tip"))) this.Menu.Tip(tip ?? T.Get(key + ".tip")); y += 30; }
        // The state is computed from the wallet, while the core only remembers it since morning.
        this.Market.Wallet = Game1.player.Money; double invested = p.BusinessHistory.TakeLast(28).Sum() + p.BusinessToday; int upkeep = this.Market.TotalUpkeep;
        Line("company.month", T.Gold(p.RevenueHistory.TakeLast(28).Sum() + p.RevenueToday)); Line("company.total", T.Gold(p.RevenueTotal)); Line("company.invest", Bits.Signed(invested), Bits.Tone(invested)); if (p.Family.Shops.Count > 0) { int kin = p.Family.Shops.Sum(s => s.Paid); Line("company.family", Bits.Signed(kin), Bits.Tone(kin)); } Line("company.upkeep", upkeep > 0 ? T.Get("company.perday", new { gold = T.Gold(upkeep) }) : T.Get("company.noupkeep"), upkeep > 0 ? Ui.Down : Ui.Soft, this.Market.Rivals ? T.Get("company.upkeep.share", new { all = T.Gold(this.Market.DefenseBill), pct = $"{this.Market.Part * 100:0}%", premium = T.Gold(this.Market.Premium) }) : null); Line("company.worth", T.Gold(this.Market.NetWorth), Ui.Gold); y += 6;
        var top = p.RevenueByGood.Where(g => g.Value > 0 && this.Market.Goods.ContainsKey(g.Key)).OrderByDescending(g => g.Value).Take(area.Height > 600 ? 5 : 3).ToList();
        int foot = 44 + (top.Count == 0 ? 60 : top.Count * 38), chart = Math.Clamp(area.Bottom - y - foot - 8, 90, 260); this.Menu.Tip(Ui.Chart(b, p.RevenueHistory, new Rectangle(area.X, y, area.Width, chart), this.State.Day - 1, v => T.Short(v), null, Ui.Gold, mouse, fromZero: true)); y += chart + 12;
        Ui.Text(b, T.Get("company.top"), area.X, y, Ui.Soft); y += 36; if (top.Count == 0) Ui.Wrap(b, T.Get("company.nothing"), area.X, y, area.Width, Ui.Soft);
        foreach (var (id, sum) in top)
        {
            var r = new Rectangle(area.X, y, area.Width, 36); if (r.Contains(mouse)) Ui.Fill(b, r, Color.White * .4f); double share = this.Market.Shares(id).First(s => s.Firm == "player").Share;
            Ui.Item(b, id, r.X + 4, y + 2, 30); Ui.Fit(b, T.Good(id), r.X + 44, y + 4, area.Width - 290); Ui.Right(b, T.Get("company.share", new { pct = $"{share:P0}" }), r.Right - 140, y + 6, Ui.Soft, scale: .85f); Ui.Right(b, T.Short(sum), r.Right - 6, y + 4); this.Menu.Zone(r, () => this.Menu.ShowGood(id)); y += 38;
        }
    }

    /// <summary>Whose ad is already running in the industry: the market won't sell it to two at once.</summary>
    private (long Who, Campaign Ad)? RivalAd(Sector s)
    {
        if (this.Market.Rivals) foreach (long id in this.Market.Houses) if (id != this.Market.Firm && this.Market.As(id, () => this.Market.Me.Ads.FirstOrDefault(a => a.Sector == s)) is { } ad) return (id, ad);
        return null;
    }

    private void DrawPlans(SpriteBatch b, Rectangle area, Point mouse)
    {
        var p = this.Market.Me; int y = area.Y, wallet = Game1.player.Money, row = Math.Clamp((area.Height - 250) / Catalog.Levels.Length, 50, 68); Ui.Text(b, T.Get("company.markets"), area.X, y); if (new Rectangle(area.X, y, area.Width, 32).Contains(mouse)) this.Menu.Tip(T.Get("company.markets.tip")); y += 38;
        for (int i = 0; i < Catalog.Levels.Length; i++)
        {
            var (id, depth, cost, brand) = Catalog.Levels[i]; var r = new Rectangle(area.X, y, area.Width, row - 6); bool open = i <= p.Level, next = i == p.Level + 1;
            Ui.Fill(b, r, open ? new Color(214, 232, 160) : next ? new Color(255, 236, 180) : Color.White * .15f); Ui.Fill(b, r.X, r.Y, 6, r.Height, open ? Ui.Up : next ? Ui.Gold : Ui.Line); int mid = r.Center.Y - 15;
            Ui.Fit(b, T.Get($"level.{id}"), r.X + 18, mid, r.Width - 300, open || next ? Ui.Ink : Ui.Soft); Ui.Text(b, T.Get("company.depth", new { n = depth }), r.Right - 270, mid, Ui.Soft, scale: .85f);
            if (open) Ui.Right(b, T.Get("company.open"), r.Right - 14, mid, Ui.Up);
            else if (next) this.Menu.Button(b, new Rectangle(r.Right - 176, r.Y + 2, 172, r.Height - 4), T.Gold(cost), mouse, () => this.Exchange.Do<int?>(nameof(Market.Expand), paid => Game1.playSound(paid is null ? "cancel" : "reward")), wallet >= cost && p.Brand >= brand, p.Brand < brand ? T.Get("company.need-brand", new { n = brand }) : wallet < cost ? T.Get("no-money") : T.Get("company.expand.tip"), confirm: "expand");
            else Ui.Right(b, T.Gold(cost), r.Right - 14, mid, Ui.Soft, scale: .9f);
            y += row;
        }

        y += 10; Ui.Text(b, T.Get("company.ads"), area.X, y); Ui.Right(b, T.Name(this.sector), area.Right, y, Ui.Gold); if (new Rectangle(area.X, y, area.Width, 32).Contains(mouse)) this.Menu.Tip(T.Get("company.ads.tip")); y += 38;
        int size = Math.Min(50, area.Width / Ui.SectorIcons.Count), x = area.X;
        foreach (var s in Enum.GetValues<Sector>())
        {
            var r = new Rectangle(x, y, size, 46); if (s == this.sector) { Ui.Fill(b, r, new Color(255, 206, 110)); Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, Ui.Down); } else if (r.Contains(mouse)) Ui.Fill(b, r, Color.White * .4f);
            Ui.Item(b, Ui.SectorIcons[s], r.X + (size - 32) / 2, r.Y + 5, 32); if (p.Ads.Any(a => a.Sector == s)) Ui.Fill(b, r.Right - 14, r.Y + 2, 10, 10, Ui.Up); else if (this.RivalAd(s) != null) Ui.Fill(b, r.Right - 14, r.Y + 2, 10, 10, Ui.FirmColors["neighbors"]); if (r.Contains(mouse)) this.Menu.Tip(T.Name(s)); this.Menu.Zone(r, () => { this.sector = s; Game1.playSound("smallSelect"); }); x += size;
        }
        y += 56; var running = p.Ads.FirstOrDefault(a => a.Sector == this.sector);
        if (running != null) { Ui.Text(b, T.Get("ads.running", new { days = T.Days(running.End - this.State.Day + 1), pct = T.Pct(Catalog.Ads[running.Tier].Demand) }), area.X, y + 8, Ui.Up); return; }
        if (this.RivalAd(this.sector) is var (who, ad2)) { Ui.Wrap(b, T.Get("ads.neighbor", new { name = T.Player(who), pct = T.Pct(Catalog.Ads[ad2.Tier].Demand), days = T.Days(ad2.End - this.State.Day + 1) }), area.X, y + 4, area.Width, Ui.Gold); return; }
        int w = (area.Width - 16) / 3;
        for (int tier = 0; tier < 3; tier++)
        {
            int t = tier; var ad = Catalog.Ads[tier]; var r = new Rectangle(area.X + tier * (w + 8), y, w, 54);
            this.Menu.Button(b, r, T.Get($"ads.{tier}"), mouse, () => this.Exchange.Do<int?>(nameof(Market.Advertise), paid => Game1.playSound(paid is null ? "cancel" : "purchase"), this.sector, t), wallet >= ad.Cost, T.Get("ads.tip", new { gold = T.Gold(ad.Cost), pct = T.Pct(ad.Demand) }));
            Ui.Center(b, T.Gold(ad.Cost), r.Center.X, r.Bottom + 4, wallet >= ad.Cost ? Ui.Ink : Ui.Down, scale: .85f);
        }
    }
}
