using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Contracts: a locked price and a deadline against the market lottery.</summary>
internal sealed class ContractsPage : Page
{
    private int first;
    public ContractsPage(ExchangeMenu menu) : base(menu) { }
    public override void Scroll(int rows) => this.first = Math.Clamp(this.first + rows, 0, Math.Max(0, this.Market.Me.Contracts.Count - 1));

    public override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        var p = this.Market.Me; int signed = p.Contracts.Count(c => c.Accepted), y = area.Y;
        Ui.Text(b, T.Get("contracts.head", new { n = signed, max = Market.MaxContracts }), area.X + 4, y + 2); Ui.Right(b, T.Get("contracts.stats", new { done = p.ContractsDone, failed = p.ContractsFailed }), area.Right - 4, y + 2, Ui.Soft); y += 42;
        if (p.Contracts.Count == 0) { Ui.Wrap(b, T.Get("contracts.empty"), area.X + 8, y + 16, area.Width - 16, Ui.Soft); return; }

        foreach (var c in p.Contracts.OrderByDescending(c => c.Accepted).ThenBy(c => c.Accepted ? c.Due : c.OfferEnd).Skip(this.first).ToList())
        {
            const int h = 128; if (y + h > area.Bottom + 6) break;
            var r = new Rectangle(area.X, y, area.Width, h - 8); Ui.Row(b, r, c.Accepted ? new Color(255, 246, 214) : Color.White); int unit = this.Market.Goods[c.Good].BasePrice, right = r.Right - 212;
            Ui.Item(b, c.Good, r.X + 24, r.Y + 28, 60); Ui.Stars(b, c.MinQuality, r.X + 20, r.Y + 72); var icon = new Rectangle(r.X + 16, r.Y + 24, 72, 72); if (icon.Contains(mouse) && c.MinQuality > 0) this.Menu.Tip(T.Get("contracts.quality." + c.MinQuality)); this.Menu.Zone(icon, () => this.Menu.ShowGood(c.Good));
            Ui.Fit(b, $"{T.Good(c.Good)} x{c.Quantity}", r.X + 98, r.Y + 14, right - r.X - 330); Ui.Fit(b, T.Get($"buyer.{c.Buyer}"), r.X + 98, r.Y + 44, right - r.X - 330, Ui.Soft);

            double market = this.Market.PriceOf(c.Good); int px = right - 220;
            Ui.Text(b, T.Get("contracts.unit", new { gold = T.Gold(unit * c.Factor) }), px, r.Y + 14, Ui.Up); Ui.Text(b, T.Get("contracts.market", new { gold = T.Gold(unit * market) }), px, r.Y + 44, Ui.Soft, scale: .85f);
            if (new Rectangle(px, r.Y + 10, 210, 64).Contains(mouse)) this.Menu.Tip(T.Get("contracts.price.tip", new { total = T.Gold(unit * c.Factor * c.Quantity) }));

            int left = c.Accepted ? c.Due - this.State.Day : c.OfferEnd - this.State.Day; bool urgent = left <= 1;
            if (c.Accepted) { Ui.Meter(b, new Rectangle(r.X + 98, r.Y + 82, right - r.X - 330, 18), c.Delivered / (double)c.Quantity, Ui.Up); Ui.Text(b, T.Get(left == 0 ? "contracts.today" : "contracts.due", new { days = T.Days(left) }), px, r.Y + 74, urgent ? Ui.Down : Ui.Ink, scale: .85f); }
            else Ui.Text(b, T.Get("contracts.term", new { days = T.Days(c.Term), left = T.Days(left + 1) }), r.X + 98, r.Y + 76, urgent ? Ui.Down : Ui.Soft, scale: .8f);

            var button = new Rectangle(right + 8, r.Y + 28, 188, 62); int id = c.Id, need = c.Left;
            if (c.Accepted)
            {
                int bag = Math.Min(c.Left, this.Exchange.CountInBag(c.Good, c.MinQuality));
                // Deliveries from the depot only if the buyer doesn't care about quality: the depot doesn't tell it apart.
                if (this.Market.Me.DepotLevel > 0)
                {
                    int kept = Math.Min(c.Left, this.Market.Lot(c.Good)?.Count ?? 0); var from = new Rectangle(button.X, r.Y + 60, button.Width, 46); button = new Rectangle(button.X, r.Y + 12, button.Width, 46);
                    this.Menu.Button(b, from, T.Get("contracts.depot", new { n = kept }), mouse, () => this.Exchange.Do<(int Paid, int Profit)?>(nameof(Market.DeliverStored), got => Handed(got != null, kept == need), id), kept > 0 && c.MinQuality == 0, T.Get(c.MinQuality > 0 ? "contracts.depot.quality" : kept == 0 ? "contracts.depot.none" : "contracts.depot.tip"));
                }
                this.Menu.Button(b, button, T.Get("contracts.deliver", new { n = bag, left = c.Left }), mouse, () => { if (this.Market.Me.Contracts.FirstOrDefault(x => x.Id == id) is { } now) this.Exchange.DeliverFromBag(now, (n, _) => Handed(n > 0, n == need)); }, bag > 0, T.Get("contracts.deliver.tip", new { gold = T.Gold(c.Left * unit * c.Factor * .15) }));
            }
            else this.Menu.Button(b, button, T.Get("contracts.sign"), mouse, () => this.Exchange.Do<bool>(nameof(Market.Accept), ok => { if (ok) Game1.playSound("newRecord"); }, id), signed < Market.MaxContracts, T.Get(signed < Market.MaxContracts ? "contracts.sign.tip" : "contracts.full", new { gold = T.Gold(c.Quantity * unit * c.Factor * .15) }));
            y += h;
        }
    }

    /// <summary>A batch accepted: the jingle of coins, and for a completed contract a fanfare too.</summary>
    private static void Handed(bool ok, bool whole) { if (!ok) { Game1.playSound("cancel"); return; } Game1.playSound("purchase"); Game1.playSound(whole ? "reward" : "Ship"); }
}
