using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>The man in the cloak: a tip, black PR, sabotage, denunciation. Cheap, useful and a bit shameful.</summary>
internal sealed partial class ClubPage
{
    private string deal = "tip", victim = Catalog.Firms[1].Id; private Sector smeared = Sector.Vegetables;
    private static readonly Dictionary<string, string> DealIcons = new() { ["tip"] = "(O)102", ["smear"] = "(O)814", ["sabotage"] = "(O)112", ["denounce"] = "(O)79" };
    /// <summary>A denunciation only makes sense while there's someone to read it.</summary>
    private IEnumerable<string> Dirt => DealIcons.Keys.Where(id => id != "denounce" || this.Market.TaxOn);

    private void DrawCloak(SpriteBatch b, Rectangle area, Point mouse)
    {
        if (!this.Dirt.Contains(this.deal)) this.deal = "tip"; int split = (int)(area.Width * .34), n = this.Dirt.Count(), y = area.Y, h = Math.Min(116, area.Height / n);
        foreach (string id in this.Dirt)
        {
            var r = new Rectangle(area.X, y, split - 12, h - 8); bool on = id == this.deal; int wait = this.Market.DealWait(id), cost = this.Market.DealCost(id); Ui.Row(b, r, on ? new Color(255, 226, 150) : r.Contains(mouse) ? Color.White : new Color(245, 225, 195)); SagaArt.Icon(b, DealIcons[id], r.X + 22, r.Center.Y - 26, 52, wait > 0 ? .6f : 1);
            Ui.Fit(b, T.Get($"deal.{id}.name"), r.X + 90, r.Center.Y - 30, r.Width - 104); Ui.Fit(b, wait > 0 ? T.Get("club.wait", new { days = T.Days(wait) }) : T.Gold(cost), r.X + 90, r.Center.Y, r.Width - 104, wait > 0 ? Ui.Soft : Poor(cost) is null ? Ui.Gold : Ui.Down);
            this.Spots["deal-" + id] = (r, true, 1, null); this.Menu.Zone(r, () => { this.deal = id; Game1.playSound("smallSelect"); }); y += h;
        }
        this.DrawDeal(b, new Rectangle(area.X + split + 8, area.Y, area.Width - split - 8, area.Height), mouse);
    }

    /// <summary>What it is, what will change, what it risks, against whom, and one button at the bottom.</summary>
    private void DrawDeal(SpriteBatch b, Rectangle area, Point mouse)
    {
        string id = this.deal; bool low = area.Height < 540; int y = area.Y; Ui.Title(b, T.Get($"deal.{id}.name"), area.X, y, area.Width); y += 50; y += this.Para(b, T.Get($"deal.{id}.about"), area.X, y, area.Width, low ? 2 : 4, mouse, Ui.Soft) + 6;
        if (id != "tip") y += this.Para(b, T.Get("club.gain." + id), area.X, y, area.Width, low ? 1 : 2, mouse, Ui.Up) + 4; y += this.Para(b, T.Get("club.risk." + id) + (id != "tip" && this.Market.TaxOn ? " " + T.Get("club.risk.tax") : ""), area.X, y, area.Width, 2, mouse, id == "tip" ? Ui.Gold : Ui.Down) + 10;
        var r = new Rectangle(area.X, y, area.Width, area.Bottom - 60 - y); if (id == "tip") this.DrawTips(b, r, mouse); else if (id == "smear") this.DrawSectors(b, r, mouse); else this.DrawVictims(b, r, mouse, id == "denounce");
        int cost = this.Market.DealCost(id), wait = this.Market.DealWait(id); string? why = wait > 0 ? T.Get("club.wait", new { days = T.Days(wait) }) : id == "denounce" && this.Audited(this.victim) ? T.Get("club.denounce.busy") : Poor(cost); var button = new Rectangle(area.Right - 320, area.Bottom - 52, 320, 50);
        this.Press(b, id, button, T.Get("club.deal." + id, new { gold = T.Gold(cost) }), mouse, this.Strike, why, T.Get("club.deal.note"), sure: id != "tip"); if (why != null) this.Para(b, why, area.X, button.Y + 10, area.Width - 340, 1, mouse, wait > 0 ? Ui.Soft : Ui.Down);
    }

    private bool Audited(string firm) => this.State.Events.Any(e => e.Kind == "audit-firm" && e.Firm == firm);

    private void Strike()
    {
        switch (this.deal)
        {
            case "smear": this.Exchange.Do<(int Cost, bool Caught)?>(nameof(Market.Smear), d => this.Dirty("smear", d), this.smeared); break;
            case "sabotage": this.Exchange.Do<(int Cost, bool Caught)?>(nameof(Market.Sabotage), d => this.Dirty("sabotage", d), this.victim); break;
            case "denounce":
                this.Exchange.Do<(int Cost, bool Worked, bool Caught)?>(nameof(Market.Denounce), got =>
                {
                    if (got is not { } sent) { Game1.playSound("cancel"); return; }
                    Paid(sent.Cost, sent.Caught ? "thunder" : "purchase"); this.Say(T.Get(sent.Caught ? "deal.denounce.caught" : sent.Worked ? "deal.denounce.done" : "deal.denounce.failed"), !sent.Caught && sent.Worked); // Whether they believed it or not also shows in the list of companies.
                }, this.victim); break;
            default: this.Exchange.Do<int?>(nameof(Market.BuyTip), paid => { if (Paid(paid)) this.Say(T.Get("deal.tip.done")); else this.Say(T.Get("club.tip.empty"), false); }); break; // The news itself is already the first line in the list.
        }
    }

    private void Dirty(string id, (int Cost, bool Caught)? deal)
    {
        if (deal is not { } d) { Game1.playSound("cancel"); return; }
        Paid(d.Cost, d.Caught ? "thunder" : "purchase"); this.Say(T.Get($"deal.{id}.{(d.Caught ? "caught" : "done")}"), !d.Caught);
    }

    private void DrawTips(SpriteBatch b, Rectangle r, Point mouse)
    {
        int y = r.Y; Head(b, T.Get("club.tips"), r.X, y, r.Width); y += 42; if (this.Me.Tips.Count == 0) this.Para(b, T.Get("club.tips.none"), r.X, y, r.Width, 2, mouse, Ui.Soft);
        foreach (var tip in this.Me.Tips)
        {
            if (y + 58 > r.Bottom) break; bool past = tip.Day <= this.State.Day; double push = tip.Event.Demand / tip.Event.Supply; var line = new Rectangle(r.X, y, r.Width, 54); Ui.Fill(b, line, Color.White * .3f); Ui.Arrow(b, r.X + 10, y + 9, push); Ui.Fit(b, $"{T.Title(tip.Event)} ({T.Target(tip.Event)})", r.X + 36, y + 1, r.Width - 44, past && !tip.True ? Ui.Soft : Ui.Ink);
            Ui.Fit(b, past ? T.Get(tip.True ? "club.tip.true" : "club.tip.false") : $"{T.Get("club.tip.wait", new { days = T.Days(tip.Day - this.State.Day) })} {T.Get(push > 1 ? "club.tip.up" : "club.tip.down")}", r.X + 36, y + 27, r.Width - 44, !past ? Ui.Gold : tip.True ? Ui.Up : Ui.Down); y += 58;
        }
    }

    private void DrawSectors(SpriteBatch b, Rectangle r, Point mouse)
    {
        int y = r.Y; Head(b, T.Get("club.smear.pick"), r.X, y, r.Width); y += 42; var all = Enum.GetValues<Sector>(); int size = Math.Min(68, r.Width / all.Length), i = 0;
        foreach (var s in all)
        {
            var cell = new Rectangle(r.X + i++ * size, y, size, 60); if (s == this.smeared) { Ui.Fill(b, cell, new Color(255, 206, 110)); Ui.Fill(b, cell.X, cell.Bottom - 4, cell.Width, 4, Ui.Down); } else if (cell.Contains(mouse)) Ui.Fill(b, cell, Color.White * .5f);
            Ui.Item(b, Ui.SectorIcons[s], cell.X + (size - 40) / 2, cell.Y + 8, 40); if (cell.Contains(mouse)) this.Menu.Tip(T.Name(s)); this.Spots["sector-" + s] = (cell, true, 1, null); this.Menu.Zone(cell, () => { this.smeared = s; Game1.playSound("smallSelect"); });
        }
        y += 72; double level = this.Market.SectorPrice(this.smeared); Ui.Fit(b, T.Name(this.smeared), r.X, y, r.Width, Ui.Ink); this.Fact(b, T.Get("club.smear.level"), T.Pct(level), new Rectangle(r.X, y + 32, r.Width, 30), mouse, Ui.Trend(level)); y += 74; int x = r.X;
        // What exactly will get cheaper: on click, the good's card.
        foreach (var d in this.Market.Goods.Values.Where(d => d.Sector == this.smeared).OrderByDescending(d => d.BasePrice)) { if (x + 48 > r.Right) { x = r.X; y += 50; } var cell = new Rectangle(x, y, 46, 46); if (cell.Bottom > r.Bottom) break; if (cell.Contains(mouse)) { Ui.Fill(b, cell, Color.White * .5f); this.Menu.Tip($"{T.Good(d.Id)}: {T.Gold(d.BasePrice * this.Market.PriceOf(d.Id))}"); } Ui.Item(b, d.Id, x + 5, y + 5, 36); this.Menu.Zone(cell, () => this.Menu.ShowGood(d.Id)); x += 48; }
    }

    /// <summary>Companies as rows: the share price, to see what to buy up later; for a denunciation also how clean the company is.</summary>
    private void DrawVictims(SpriteBatch b, Rectangle r, Point mouse, bool letter)
    {
        Head(b, T.Get("club.victim"), r.X, r.Y, r.Width, T.Get("club.victim.share"), Ui.Soft); int row = Math.Clamp((r.Height - 40) / Catalog.Firms.Length, 31, 48); var list = new Rectangle(r.X, r.Y + 40, r.Width, row * Catalog.Firms.Length); this.Firms(b, list, row, mouse, id => { this.victim = id; Game1.playSound("smallSelect"); }, this.victim, plain: true); int y = list.Y;
        foreach (var f in Catalog.Firms)
        {
            int ty = y + (row - 4) / 2 - 14; Ui.Right(b, T.Num(this.State.Firms[f.Id].SharePrice), r.Right - 12, ty); double odds = this.Market.DenounceChance(f.Id);
            if (letter) { bool busy = this.Audited(f.Id); Ui.Right(b, T.Get(busy ? "club.guilt.busy" : odds >= .72 ? "club.guilt.high" : odds >= .58 ? "club.guilt.mid" : "club.guilt.low"), r.Right - 100, ty, busy ? Ui.Soft : odds >= .72 ? Ui.Up : odds >= .58 ? Ui.Gold : Ui.Down); }
            y += row;
        }
    }
}
