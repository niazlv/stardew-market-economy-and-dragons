using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Friday auction: three lots, rivals with a voice and a character.</summary>
internal sealed partial class ClubPage
{
    private int lotIndex;
    /// <summary>What was said in the hall: the core remembers only the last line. We recognize a lot by day and number: the lot itself is new every time for a guest.</summary>
    private readonly List<((int Day, int At) Lot, string Who, string Text)> heard = new();
    private (int Day, int At)? onGround;
    private (int Day, int At) Key => (this.Me.Auction?.Day ?? -1, this.lotIndex);
    private static string Emblem(string bidder) => bidder switch { "morris" => "(O)167", "qi" => "(O)858", "governor" => "(O)220", "lady" => "(O)72", "marquis" => "(O)348", _ => "(O)GoldCoin" };
    private static string Bidder(string id) => id == "player" ? T.Get("you") : T.Get($"bidder.{id}.name");

    private void DrawAuction(SpriteBatch b, Rectangle area, Point mouse)
    {
        if (this.Me.Auction is not { } sale) { this.DrawClosed(b, area, mouse); return; }
        int split = (int)(area.Width * .34), y = area.Y, h = Math.Min(116, (area.Height - 90) / sale.Lots.Count); this.lotIndex = Math.Clamp(this.lotIndex, 0, sale.Lots.Count - 1);
        for (int i = 0; i < sale.Lots.Count; i++)
        {
            var lot = sale.Lots[i]; int at = i; var r = new Rectangle(area.X, y, split - 12, h - 8); bool on = i == this.lotIndex, won = lot.Done && lot.Leader == "player"; Ui.Row(b, r, on ? new Color(255, 226, 150) : lot.Done ? new Color(212, 190, 164) : r.Contains(mouse) ? Color.White : new Color(245, 225, 195)); SagaArt.Icon(b, lot.Item, r.X + 20, r.Center.Y - 28, 56, lot.Done ? .6f : 1);
            Ui.Fit(b, LotName(lot), r.X + 90, r.Center.Y - 30, r.Width - 104, lot.Done && !won ? Ui.Soft : Ui.Ink); Ui.Fit(b, won ? T.Get("club.lot.yours") : lot.Done ? T.Get("club.lot.gone", new { who = Bidder(lot.Leader) }) : T.Get("club.lot.price", new { gold = T.Gold(lot.Price) }), r.X + 90, r.Center.Y, r.Width - 104, won ? Ui.Up : lot.Done ? Ui.Soft : Ui.Gold);
            this.Spots["lot-" + i] = (r, true, 1, null); this.Menu.Zone(r, () => { this.lotIndex = at; Game1.playSound("smallSelect"); }); y += h;
        }
        this.Para(b, T.Get("club.auction.rules"), area.X + 4, y + 6, split - 20, (area.Bottom - y - 6) / Line, mouse, Ui.Soft); this.DrawLot(b, sale.Lots[this.lotIndex], new Rectangle(area.X + split + 8, area.Y, area.Width - split - 8, area.Height), mouse);
    }

    private static string LotName(AuctionLot lot) => ItemRegistry.GetDataOrErrorItem(lot.Item).DisplayName + (lot.Count > 1 ? $" x{lot.Count}" : "");

    private void DrawLot(SpriteBatch b, AuctionLot lot, Rectangle area, Point mouse)
    {
        int y = area.Y; var box = new Rectangle(area.X, y, 128, 128); Ui.Well(b, box); SagaArt.Icon(b, lot.Item, box.X + 16, box.Y + 16, 96); int x = box.Right + 18, w = area.Right - x; Ui.Title(b, LotName(lot), x, y, w); this.Para(b, ItemRegistry.GetDataOrErrorItem(lot.Item).Description ?? "", x, y + 48, w, 3, mouse, Ui.Soft); y = box.Bottom + 10;
        int third = area.Width / 3; void Cell(int i, string name, string value, Color color) { Ui.Text(b, name, area.X + i * third, y, Ui.Soft, scale: .85f); Ui.Fit(b, value, area.X + i * third, y + 24, third - 12, color); }
        Cell(0, T.Get("club.lot.value"), T.Gold(lot.Value), Ui.Ink); Cell(1, T.Get(lot.Done ? "club.lot.sold" : "club.lot.now"), T.Gold(lot.Price), lot.Price > lot.Value ? Ui.Down : Ui.Up); Cell(2, T.Get(lot.Done ? "club.lot.owner" : "club.lot.leader"), lot.Leader == "" ? T.Get("club.lot.nobody") : Bidder(lot.Leader), lot.Leader == "player" ? Ui.Up : Ui.Ink); y += 60;

        int cw = (area.Width - 16) / lot.Limits.Count, i = 0; foreach (string id in lot.Limits.Keys)
        {
            bool gone = lot.Out.Contains(id), leads = lot.Leader == id; var r = new Rectangle(area.X + i++ * (cw + 8), y, cw, 64); Ui.Fill(b, r, leads ? new Color(255, 214, 130) : gone ? Color.Black * .08f : Color.White * .35f); if (lot.Speaker == id && lot.Said != "") Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, Ui.Gold);
            SagaArt.Icon(b, Emblem(id), r.X + 8, r.Y + 12, 40, gone ? .4f : 1); Ui.Fit(b, Bidder(id), r.X + 56, r.Y + 4, r.Width - 62, gone ? Ui.Soft : Ui.Ink); Ui.Text(b, T.Get(leads ? lot.Done ? "club.bidder.won" : "club.bidder.leads" : gone || lot.Done ? "club.bidder.out" : "club.bidder.in"), r.X + 56, r.Y + 32, leads ? Ui.Gold : gone || lot.Done ? Ui.Down : Ui.Up, scale: .85f);
        }
        y += 74; int foot = area.Bottom - 82; this.DrawHall(b, lot, new Rectangle(area.X, y, area.Width, Math.Min(240, foot - y - 10)), mouse);

        if (lot.Done) { bool mine = lot.Leader == "player"; Ui.Center(b, mine ? T.Get("club.lot.won", new { gold = T.Gold(lot.Price) }) : T.Get("club.lot.lost", new { who = Bidder(lot.Leader), gold = T.Gold(lot.Price) }), area.Center.X, foot + 8, mine ? Ui.Up : Ui.Soft); if (this.onGround == this.Key) Ui.Center(b, T.Get("club.lot.find"), area.Center.X, foot + 38, Ui.Soft); return; }
        int bw = (area.Width - 20) / 3, bid = this.Market.NextBid(lot, false), jump = this.Market.NextBid(lot, true); Rectangle Spot(int n) => new(area.X + n * (bw + 10), foot, bw, 48); void Under(int n, string text, Color color) => Ui.Center(b, text, Spot(n).Center.X, foot + 50, color, scale: .85f);
        this.Press(b, "bid", Spot(0), T.Get("club.bid"), mouse, () => this.Raise(false), Poor(bid), T.Get("club.bid.tip")); Under(0, T.Gold(bid), Poor(bid) is null ? Ui.Ink : Ui.Down);
        // Without a first bid there's nothing to jump from: the price is the same, and it would scare for nothing.
        this.Press(b, "jump", Spot(1), T.Get("club.jump"), mouse, () => this.Raise(true), lot.Leader == "" ? T.Get("club.jump.first") : Poor(jump), T.Get("club.jump.tip")); Under(1, lot.Leader == "" ? "-" : T.Gold(jump), lot.Leader != "" && Poor(jump) != null ? Ui.Down : Ui.Ink);
        this.Press(b, "pass", Spot(2), T.Get("club.pass"), mouse, () => this.Exchange.Do<bool>(nameof(Market.PassOn), ok => Game1.playSound(ok ? "woodyHit" : "cancel"), this.lotIndex), tip: T.Get("club.pass.tip")); Under(2, T.Get("club.pass.note"), Ui.Soft);
    }

    /// <summary>Voices of the hall: the fresh line in black at the bottom, earlier ones above it fainter.</summary>
    private void DrawHall(SpriteBatch b, AuctionLot lot, Rectangle r, Point mouse)
    {
        if (lot.Said != "") { string text = T.Get($"bidder.{lot.Speaker}.{lot.Said}"); var last = this.heard.LastOrDefault(h => h.Lot == this.Key); if (last.Who != lot.Speaker || last.Text != text) this.heard.Add((this.Key, lot.Speaker, text)); if (this.heard.Count > 40) this.heard.RemoveAt(0); }
        Ui.Well(b, r); var lines = this.heard.Where(h => h.Lot == this.Key).Select(h => $"{Bidder(h.Who)}: {h.Text}").ToList(); if (lines.Count == 0) lines.Add(T.Get("club.lot.open")); int y = r.Bottom - 10;
        for (int i = lines.Count - 1; i >= 0; i--) { int rows = (y - r.Y - 8) / Line, need = Ui.Wrap(b, lines[i], 0, 0, r.Width - 32, draw: false); if (rows < 1 || (need > rows * Line && i < lines.Count - 1)) break; y -= Math.Min(need, rows * Line); this.Para(b, lines[i], r.X + 16, y, r.Width - 32, rows, mouse, i == lines.Count - 1 ? Ui.Ink : Ui.Soft); y -= 4; }
    }

    private void Raise(bool jump)
    {
        if (this.Me.Auction is not { } sale || this.lotIndex >= sale.Lots.Count) return; var lot = sale.Lots[this.lotIndex]; var key = this.Key; string item = lot.Item, name = LotName(lot); int count = lot.Count;
        this.Exchange.Do<int?>(nameof(Market.BidOn), cost =>
        {
            if (cost is not > 0) { Game1.playSound(cost is null ? "cancel" : jump ? "throwDownITem" : "smallSelect"); return; } // Zero means the hall is still bidding.
            Paid(cost, "reward"); bool fits = this.Exchange.Host?.Whims.Give(item, count) != false; this.onGround = fits ? null : key; this.Say(T.Get(fits ? "club.lot.bag" : "club.lot.ground", new { item = name, gold = T.Gold(cost.Value) }));
        }, this.lotIndex, jump);
    }

    private void DrawClosed(SpriteBatch b, Rectangle area, Point mouse)
    {
        int wait = Enumerable.Range(1, 7).First(n => Market.IsAuctionDay(this.State.Day + n)), y = area.Y + 8; Ui.Center(b, T.Get("club.auction.closed", new { days = T.Days(wait) }), area.Center.X, y); y += 34; y += this.Para(b, T.Get("club.auction.rules"), area.X + 40, y, area.Width - 80, 4, mouse, Ui.Soft) + 14;
        Head(b, T.Get("club.auction.guests"), area.X, y, area.Width); y += 46; int n = BusinessCatalog.Bidders.Length, h = Math.Min(76, (area.Bottom - y) / n);
        foreach (string id in BusinessCatalog.Bidders) { var r = new Rectangle(area.X, y, area.Width, h - 6); Ui.Fill(b, r, Color.White * .3f); SagaArt.Icon(b, Emblem(id), r.X + 14, r.Center.Y - 22, 44); Ui.Fit(b, Bidder(id), r.X + 76, r.Center.Y - 14, 270); Ui.Fit(b, T.Get($"bidder.{id}.bid.0"), r.X + 360, r.Center.Y - 14, r.Width - 374, Ui.Soft); y += h; }
    }
}
