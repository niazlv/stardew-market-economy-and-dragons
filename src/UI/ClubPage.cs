using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Club: here money is spent for the thrill. Villagers' startups, auction, shady deals and whims.</summary>
internal sealed partial class ClubPage : Board
{
    private const int MaxVentures = 3;
    private PlayerState Me => this.Market.Me;

    public ClubPage(ExchangeMenu menu) : base(menu, "club", "ventures", "auction", "cloak", "whims") { if (this.Me.Auction?.Lots.Any(l => !l.Done) == true) this.Sub = "auction"; }

    protected override void Body(SpriteBatch b, Rectangle area, Point mouse)
    {
        if (this.Sub == "auction") this.DrawAuction(b, area, mouse); else if (this.Sub == "cloak") this.DrawCloak(b, area, mouse); else if (this.Sub == "whims") this.DrawWhims(b, area, mouse); else this.DrawVentures(b, area, mouse);
    }

    // ───── Startups ─────

    /// <summary>Odds in words: a valley dweller doesn't know exact percentages themselves.</summary>
    private static (string Key, Color Color) Odds(VentureDef v) => v.Fail >= .45 ? ("club.odds.wild", Ui.Down) : v.Fail >= .35 ? ("club.odds.risky", Ui.Down) : v.Fail >= .28 ? ("club.odds.even", Ui.Gold) : ("club.odds.safe", Ui.Up);

    private void DrawVentures(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .64), running = this.Me.Ventures.Count(v => v.Outcome == 0); var left = new Rectangle(area.X, area.Y, split - 16, area.Height); int h = Math.Min(200, area.Height / 3), y = area.Y;
        if (this.Me.VentureOffers.Count == 0) Ui.Wrap(b, T.Get("club.ventures.empty", new { days = T.Days(7 - this.State.Day % 7) }), left.X + 8, y + 12, left.Width - 16, Ui.Soft);
        foreach (string id in this.Me.VentureOffers.ToList())
        {
            var def = BusinessCatalog.Venture(id); int stake = this.Market.ClubPrice(def.Cost); var r = new Rectangle(left.X, y, left.Width, h - 8); Ui.Row(b, r); int face = r.Height >= 152 ? 2 : 1, box = 64 * face + 8, x = r.X + 16 + box + 16, w = r.Right - 18 - x;
            Ui.Fill(b, r.X + 14, r.Center.Y - box / 2, box, box, Ui.Line); Ui.Fill(b, r.X + 18, r.Center.Y - box / 2 + 4, box - 8, box - 8, Ui.Paper); SagaArt.Npc(b, def.Npc, r.X + 18, r.Center.Y - box / 2 + 4, face); if (new Rectangle(r.X + 14, r.Y, box, r.Height).Contains(mouse)) this.Menu.Tip(Game1.getCharacterFromName(def.Npc)?.displayName ?? def.Npc);
            var (odds, color) = Odds(def); string terms = T.Get("club.venture.terms", new { days = T.Days(def.Days), n = def.WinPays.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) }); Ui.Right(b, terms, r.Right - 20, r.Y + 12, Ui.Soft); Ui.Fit(b, T.Get($"venture.{id}.title"), x, r.Y + 12, w - Ui.Size(terms).X - 14); int foot = r.Bottom - 57; this.Para(b, T.Get($"venture.{id}.about"), x, r.Y + 40, w, (foot - r.Y - 38) / Line, mouse, Ui.Soft);
            int bw = 200, tw = w - bw - 12; Ui.Fit(b, T.Get(odds), x, foot + 7, tw, color); if (new Rectangle(x, foot - 2, tw, 50).Contains(mouse)) this.Menu.Tip(T.Get("club.odds.tip"));
            this.Press(b, "invest-" + id, new Rectangle(r.Right - 16 - bw, foot, bw, 42), T.Get("club.invest", new { gold = T.Gold(stake) }), mouse, () => this.Exchange.Do<int?>(nameof(Market.Invest), paid => { if (Paid(paid)) this.Say(T.Get("club.invest.done", new { title = T.Get($"venture.{id}.title"), days = T.Days(def.Days) })); }, id), running >= MaxVentures ? T.Get("club.ventures.full") : Poor(stake), T.Get("club.invest.tip")); y += h;
        }
        this.DrawOdds(b, new Rectangle(left.X, this.Me.VentureOffers.Count == 0 ? y + 86 : y + 10, left.Width, left.Bottom - y - (this.Me.VentureOffers.Count == 0 ? 86 : 10)), mouse);

        var side = new Rectangle(area.X + split + 4, area.Y, area.Width - split - 4, area.Height); y = side.Y; Head(b, T.Get("club.running"), side.X, y, side.Width, $"{running} / {MaxVentures}", Ui.Soft); y += 42;
        if (running == 0) y += this.Para(b, T.Get("club.running.none"), side.X, y, side.Width, 3, mouse, Ui.Soft) + 6;
        foreach (var v in this.Me.Ventures.Where(v => v.Outcome == 0)) { this.Fact(b, T.Get($"venture.{v.Id}.title"), T.Short(v.Stake), new Rectangle(side.X, y, side.Width, 28), mouse, Ui.Ink); int days = v.End - this.State.Day; string left2 = T.Days(days); Ui.Meter(b, new Rectangle(side.X, y + 32, side.Width - 84, 18), (this.State.Day - v.Start) / (double)Math.Max(1, v.End - v.Start), Ui.Gold); Ui.Right(b, left2, side.Right, y + 28, Ui.Soft, scale: .85f); y += 62; }

        y += 6; Head(b, T.Get("club.results"), side.X, y, side.Width); y += 42; var done = this.Me.Ventures.Where(v => v.Outcome != 0).ToList(); if (done.Count == 0) { this.Para(b, T.Get("club.results.none"), side.X, y, side.Width, 3, mouse, Ui.Soft); return; }
        int shown = 0, rows = Math.Max(1, (side.Bottom - y) / 66); this.MaxFirst = Math.Max(0, done.Count - rows);
        foreach (var v in done.Skip(this.First).Take(rows))
        {
            var r = new Rectangle(side.X, y, side.Width, 60); int gain = v.Payout - v.Stake; var color = v.Outcome == 3 ? Ui.Up : v.Outcome == 2 ? Ui.Gold : Ui.Down; string how = v.Outcome switch { 1 => "fail", 2 => "meh", _ => "win" }; Ui.Fill(b, r, Color.White * (shown++ % 2 == 0 ? .3f : .16f)); Ui.Fill(b, r.X, r.Y, 6, r.Height, color);
            this.Fact(b, T.Get($"venture.{v.Id}.title"), (gain > 0 ? "+" : "") + T.Short(gain), new Rectangle(r.X + 14, r.Y + 2, r.Width - 20, 28), mouse, color); Ui.Fit(b, T.Get("club.result", new { stake = T.Short(v.Stake), paid = T.Short(v.Payout) }), r.X + 14, r.Y + 30, r.Width - 20, Ui.Soft); if (r.Contains(mouse)) this.Menu.Tip(T.Get($"venture.{v.Id}.{how}")); y += 66;
        }
    }

    /// <summary>What the words about odds mean. Shown in the space free of ventures.</summary>
    private void DrawOdds(SpriteBatch b, Rectangle area, Point mouse)
    {
        if (area.Height < 290) return; int y = area.Y; Head(b, T.Get("club.odds"), area.X, y, area.Width); y += 44;
        foreach (var (key, color) in new[] { ("safe", Ui.Up), ("even", Ui.Gold), ("risky", Ui.Down), ("wild", Ui.Down) }) { var r = new Rectangle(area.X, y, area.Width, 44); Ui.Fill(b, r, Color.White * .3f); Ui.Fill(b, r.X, r.Y, 6, r.Height, color); Ui.Fit(b, T.Get("club.odds." + key), r.X + 18, r.Y + 8, 260, color); Ui.Fit(b, T.Get("club.odds." + key + ".text"), r.X + 290, r.Y + 8, r.Width - 300, Ui.Soft); y += 50; }
        this.Para(b, T.Get("club.odds.tip"), area.X, y + 4, area.Width, (area.Bottom - y - 4) / Line, mouse, Ui.Soft);
    }

    // ───── Whims ─────

    private static readonly (string Id, string Icon)[] Whims = { ("rain", "(O)681"), ("feast", "(O)221"), ("fireworks", "(O)893"), ("boxes", "(O)MysteryBox") };

    private void DrawWhims(SpriteBatch b, Rectangle area, Point mouse)
    {
        if (this.Exchange.Host?.Whims is not { } whims) return; int w = (area.Width - 14) / 2, h = Math.Min(290, (area.Height - 12) / 2);
        for (int i = 0; i < Whims.Length; i++)
        {
            var (id, icon) = Whims[i]; var r = new Rectangle(area.X + i % 2 * (w + 14), area.Y + i / 2 * (h + 12), w, h); Ui.Row(b, r); int cost = this.Market.DealCost(id), wait = this.Market.DealWait(id); SagaArt.Icon(b, icon, r.X + 22, r.Y + 24, 64); int x = r.X + 106, tw = r.Right - 20 - x, foot = r.Bottom - 66;
            string? not = whims.WhyNot(id) is { } key ? T.Get(key) : null, why = not ?? (wait > 0 ? T.Get("club.wait", new { days = T.Days(wait) }) : Poor(cost)); bool done = whims.Ordered(id); Ui.Fit(b, T.Get($"deal.{id}.name"), x, r.Y + 16, tw); int lines = Math.Max(1, (foot - r.Y - 50 - 34) / Line);
            int y = r.Y + 48 + this.Para(b, T.Get($"deal.{id}.about"), x, r.Y + 48, tw, lines, mouse, Ui.Soft); string gets = id == "boxes" ? string.Join(", ", whims.BoxesFor(cost).Select(s => $"{ItemRegistry.GetDataOrErrorItem(s.Item).DisplayName} x{s.Count}")) : T.Get($"whim.{id}.gets"); Ui.Fit(b, gets, x, y + 4, tw, Ui.Up);
            if (why != null) this.Para(b, why, r.X + 22, foot + (Game1.parseText(why, Ui.Small, w - 250).Contains('\n') ? -8 : 10), w - 250, 2, mouse, done ? Ui.Up : not is null && wait > 0 ? Ui.Soft : Ui.Down);
            this.Press(b, "whim-" + id, new Rectangle(r.Right - 206, foot, 188, 50), T.Gold(cost), mouse, () => whims.Order(id, ok => { if (ok) this.Say(T.Get($"deal.{id}.done")); else Game1.playSound("cancel"); }), why, T.Get("club.whim.tip"), sure: id == "feast");
        }
    }
}
