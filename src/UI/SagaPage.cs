using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Defense: who's coming, when they strike, how much we'll lose and what to do about it.</summary>
internal sealed partial class SagaPage : Board
{
    private bool aiming;
    private readonly TaxPage tax;
    public SagaPage(ExchangeMenu menu) : base(menu, "saga", "threat", "defense", "chronicle", "tax") { this.tax = new TaxPage(menu); if (this.Marked("tax")) this.Sub = "tax"; }
    protected override IEnumerable<string> Subs => base.Subs.Where(s => s != "tax" || this.Market.TaxOn);
    protected override string Label(string sub) => sub == "tax" ? T.Get("tab.tax") : base.Label(sub);
    /// <summary>An audit is running or a bill is waiting: the tab opens with that.</summary>
    protected override bool Marked(string sub) => sub == "tax" && TaxDesk.Waiting(this.Market);
    public override void Scroll(int rows) { if (this.Sub == "tax") this.tax.Scroll(rows); else base.Scroll(rows); }
    private SagaState Saga => this.Market.Saga;
    /// <summary>With scouts the numbers are exact, without them it's a guess.</summary>
    private bool Exact => this.Market.DefenseOn("scouts");
    private bool Fights => this.Exchange.Host?.ActionAllowed == true;
    protected override void OnSub() => this.aiming = false;

    protected override void Body(SpriteBatch b, Rectangle area, Point mouse)
    {
        this.Market.Wallet = Game1.player.Money; // The forecast also goes by the wallet, but the core only learns about it in the morning.
        if (this.Sub == "defense") this.DrawDefense(b, area, mouse); else if (this.Sub == "chronicle") this.DrawHistory(b, area, mouse); else if (this.Sub == "tax") this.tax.Draw(b, area, mouse);
        else if (this.Saga.Arc is { } arc) this.DrawArc(b, arc, area, mouse); else this.DrawPeace(b, area, mouse);
    }

    private void DrawArc(SpriteBatch b, ArcState arc, Rectangle area, Point mouse)
    {
        this.DrawCalendar(b, arc, new Rectangle(area.X, area.Y, area.Width, 84), mouse); int top = area.Y + 94, split = (int)(area.Width * .48); var right = new Rectangle(area.X + split + 14, top, area.Width - split - 14, area.Bottom - top);
        this.DrawBoss(b, arc, new Rectangle(area.X, top, split - 14, area.Bottom - top), mouse); Ui.Fill(b, area.X + split - 2, top, 4, area.Bottom - top, Ui.Line);
        if (this.aiming) { this.DrawTargets(b, right, mouse); return; }
        int y = this.DrawRaid(b, arc, right, mouse) + 10; this.DrawDemand(b, arc, new Rectangle(right.X, y, right.Width, right.Bottom - y), mouse);
    }

    // ───── Timeline ─────

    private void DrawCalendar(SpriteBatch b, ArcState arc, Rectangle area, Point mouse)
    {
        int days = this.Market.FinaleDay - arc.Start + 1, today = this.State.Day, letter = arc.Demand > 0 ? arc.DemandDay : arc.Start + 4;
        for (int i = 0; i < days; i++)
        {
            int day = arc.Start + i, x = area.X + area.Width * i / days, w = area.X + area.Width * (i + 1) / days - x; var r = new Rectangle(x, area.Y, w - 4, 48); var raid = arc.Raids.FirstOrDefault(p => p.Day == day); bool past = day < today, now = day == today;
            string mark = raid != null ? raid.Final ? "final" : "raid" : i == 0 ? "omen" : day == letter ? "demand" : day == arc.LairFrom ? "lair" : "";
            var fill = mark switch { "final" => new Color(255, 160, 130), "raid" => new Color(255, 205, 165), "omen" => new Color(222, 200, 235), "demand" => new Color(255, 226, 130), "lair" => new Color(205, 230, 155), _ => new Color(250, 228, 184) };
            Ui.Fill(b, r, now ? Ui.Down : Ui.Line); var inner = r; inner.Inflate(now ? -4 : -2, now ? -4 : -2); Ui.Fill(b, inner, past ? Color.Lerp(fill, new Color(205, 180, 150), .6f) : fill); Ui.Text(b, $"{day % 28 + 1}", r.X + 7, r.Y + 3, past ? Ui.Soft : Ui.Ink, scale: .75f);
            string? icon = raid != null ? raid.Firm != null ? null : SagaArt.Icons[raid.Threat] : mark switch { "omen" => "(O)102", "demand" => "(O)79", "lair" => "(O)107", _ => null };
            if (raid is { Done: true }) Ui.Center(b, Pct(raid.Repelled), r.Center.X + 6, r.Y + 13, raid.Repelled >= .85 ? Ui.Up : raid.Repelled >= .5 ? Ui.Gold : Ui.Down, scale: .85f); else if (icon != null) SagaArt.Icon(b, icon, r.Center.X - 10, r.Y + 9, 32, past ? .5f : 1);
            if (raid is { Firm: { } firm, Done: false }) { Ui.Fill(b, r.Center.X - 6, r.Y + 16, 20, 20, Ui.Ink); Ui.Fill(b, r.Center.X - 4, r.Y + 18, 16, 16, Ui.FirmColors[firm]); }
            if (day >= arc.LairFrom) Ui.Fill(b, x, r.Bottom + 2, w, 5, past ? new Color(170, 180, 120) : new Color(96, 160, 60));
            string label = now ? T.Get("saga.today") : mark == "" ? "" : T.Get("saga.mark." + mark); float scale = Math.Min(.8f, (w - 2) / Math.Max(1, Ui.Size(label).X)); if (label != "") Ui.Center(b, label, r.Center.X, r.Bottom + 9, now ? Ui.Down : past ? Ui.Soft : Ui.Ink, scale: scale);
            if (!r.Contains(mouse)) continue; string tip = T.Date(day); if (mark != "") tip += "\n" + T.Get("saga.mark." + mark); if (raid != null) tip += ": " + (raid.Firm != null ? T.Firm(raid.Firm) : SagaArt.Name(raid.Threat)); if (raid is { Done: true }) tip += "\n" + T.Get("saga.repelled", new { pct = Pct(raid.Repelled) }); if (day >= arc.LairFrom) tip += "\n" + T.Get("saga.lair.day"); if (raid is { Final: true }) tip += "\n" + Game1.parseText(T.Get(arc.Boss == SagaCatalog.Last ? "saga.win.last" : "saga.win.text"), Ui.Small, 420); this.Menu.Tip(tip);
        }
    }

    // ───── Boss, wounds, lair ─────

    private void DrawBoss(SpriteBatch b, ArcState arc, Rectangle area, Point mouse)
    {
        var box = new Rectangle(area.X, area.Y, 144, 144); Ui.Well(b, box); SagaArt.Boss(b, this.Exchange, arc.Boss, box.X + 8, box.Y + 8, 2); if (box.Contains(mouse)) this.Menu.Tip(T.Get($"boss.{arc.Boss}.about"));
        int x = box.Right + 18, w = area.Right - x, y = area.Y; Ui.Title(b, T.Boss(arc.Boss), x, y, w); y += 48; Ui.Fit(b, T.Get($"boss.{arc.Boss}.title"), x, y, w, Ui.Soft); y += 32;
        bool open = this.Market.LairOpen; Ui.Fit(b, T.Get("saga.lair", new { place = T.Lair(arc.Boss) }), x, y, w); y += 30; Ui.Fit(b, !this.Fights ? T.Get("saga.lair.off") : open ? T.Get("saga.lair.open", new { days = T.Days(this.Market.FinaleDay - this.State.Day + 1) }) : T.Get("saga.lair.soon", new { days = T.Days(arc.LairFrom - this.State.Day) }), x, y, w, open && this.Fights ? Ui.Up : Ui.Soft);

        y = box.Bottom + 12; string left = Pct(arc.Health), name = T.Get("saga.health"); int nw = (int)Ui.Size(name).X + 14, pw = (int)Ui.Size(left).X + 14; Ui.Text(b, name, area.X, y, Ui.Soft); Ui.Right(b, left, area.Right, y, Ui.Down); Ui.Meter(b, new Rectangle(area.X + nw, y + 3, area.Width - nw - pw, 24), arc.Health, new Color(214, 62, 48)); if (new Rectangle(area.X, y, area.Width, 30).Contains(mouse)) this.Menu.Tip(T.Get("saga.health.tip") + (arc.Fights > 0 ? " " + T.Get("saga.fights", new { n = arc.Fights }) : "")); y += 36;
        if (this.HoardValue(this.Market.HoardOf(arc)) is > 0 and var loot) { this.Fact(b, T.Get("saga.hoard"), T.Gold(loot), new Rectangle(area.X, y, area.Width, 30), mouse, Ui.Down, T.Get("saga.hoard.tip")); y += 34; }

        int foot = area.Bottom - 110; int lines = (foot - y - 6) / Line; if (lines > 0) this.Para(b, T.Get($"boss.{arc.Boss}.about"), area.X, y, area.Width, lines, mouse, Ui.Soft);
        Head(b, T.Get("saga.prepare"), area.X, foot, area.Width); y = foot + 40; int x0 = area.X; float words = SagaCatalog.Edges.Keys.Sum(id => Ui.Size(T.Get($"edge.{id}.name")).X + 24); // Width follows the label length, otherwise "Call Marlon" shrinks.
        foreach (string id in SagaCatalog.Edges.Keys)
        {
            int cost = this.Market.EdgeCost(id); bool ready = arc.Edges.Contains(id); int cell = (int)((Ui.Size(T.Get($"edge.{id}.name")).X + 24) / words * (area.Width - 16)); var r = new Rectangle(x0, y, cell, 44); x0 += cell + 8;
            if (ready) this.Done(b, "edge-" + id, r, T.Get($"edge.{id}.name"), mouse, T.Get($"edge.{id}.about")); else this.Press(b, "edge-" + id, r, T.Get($"edge.{id}.name"), mouse, () => this.Exchange.Do<int?>(nameof(Market.BuyEdge), paid => Paid(paid), id), !this.Fights ? T.Get("saga.lair.off") : Poor(cost), T.Get($"edge.{id}.about"));
            Ui.Center(b, ready ? T.Get("saga.ready") : T.Gold(cost), r.Center.X, r.Bottom + 2, ready ? Ui.Up : Poor(cost) is null ? Ui.Ink : Ui.Down, scale: .85f);
        }
    }

    /// <summary>What the loot is worth: money and goods at usual prices.</summary>
    private int HoardValue(Hoard h) => h.Gold + (int)h.Goods.Where(g => this.Market.Goods.ContainsKey(g.Key)).Sum(g => (double)g.Value * this.Market.Goods[g.Key].BasePrice);

    // ───── Next raid ─────

    private string About(double gold)
    {
        if (this.Exact) return T.Gold(gold); double step = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1, gold)))); return T.Get("saga.about", new { n = T.Gold(Math.Round(gold / step) * step) });
    }
    private string Share(double part) => this.Exact ? Pct(part) : part < .05 ? T.Get("saga.hardly") : T.Get("saga.about", new { n = $"{Math.Round(part * 10) * 10:0}%" });

    private int DrawRaid(SpriteBatch b, ArcState arc, Rectangle area, Point mouse)
    {
        int y = area.Y; if (this.Market.NextRaid is not { } raid) { Ui.Wrap(b, T.Get("saga.raids-over"), area.X, y, area.Width, Ui.Soft); return y + 60; }
        int left = raid.Day - this.State.Day; bool tonight = left == 0; Head(b, raid.Final ? T.Get("saga.raid.final") : T.Get("saga.raid", new { n = arc.Raids.IndexOf(raid) + 1, all = arc.Raids.Count }), area.X, y, area.Width, left switch { 0 => T.Get("saga.tonight"), 1 => T.Get("saga.tomorrow"), _ => T.Get("saga.in", new { days = T.Days(left) }) }, left <= 1 ? Ui.Down : Ui.Ink); y += 40;
        if (raid.Firm != null) { Ui.Fill(b, area.X, y + 6, 18, 18, Ui.Ink); Ui.Fill(b, area.X + 2, y + 8, 14, 14, Ui.FirmColors[raid.Firm]); y += Ui.Wrap(b, T.Get("saga.raid.away", new { firm = T.Firm(raid.Firm) }), area.X + 28, y, area.Width - 28, Ui.Up); return y + 8; }

        SagaArt.Icon(b, SagaArt.Icons[raid.Threat], area.X, y - 2, 32); this.Fact(b, T.Get("saga.aim"), $"{SagaArt.Name(raid.Threat)} - {T.Get(raid.Threat == Threat.Crops ? "saga.at-farm" : "saga.at-yard")}", new Rectangle(area.X + 42, y, area.Width - 42, 32), mouse); y += 34;
        var f = this.Market.ForecastRaid(raid); string hold = this.Share(f.Repelled); int name = (int)Ui.Size(T.Get("saga.hold")).X + 14, pct = (int)Ui.Size(hold).X + 14; var row = new Rectangle(area.X, y, area.Width, 30);
        Ui.Text(b, T.Get("saga.hold"), area.X, y, Ui.Soft); Ui.Meter(b, new Rectangle(area.X + name, y + 3, area.Width - name - pct, 24), this.Exact ? f.Repelled : Math.Round(f.Repelled * 10) / 10, f.Repelled >= .6 ? new Color(96, 170, 70) : f.Repelled >= .35 ? new Color(240, 180, 50) : new Color(214, 62, 48)); Ui.Right(b, hold, area.Right, y);
        if (row.Contains(mouse)) this.Menu.Tip(this.Exact ? T.Get("saga.hold.exact", new { power = $"{f.Defense:0}", strength = $"{f.Strength:0}" }) : T.Get("saga.hold.tip")); y += 34;

        var losses = new List<(string Name, string Value, string? Tip)>(); if (f.DepotShare > .005) losses.Add((T.Get("saga.lose.depot"), f.DepotGold == 0 ? T.Get("saga.lose.empty") : this.About(f.DepotGold), null)); if (f.Gold > 0) losses.Add((T.Get("saga.lose.gold"), this.About(f.Gold), null)); if (f.CropShare > .005) losses.Add((T.Get("saga.lose.crops"), this.Share(f.CropShare), null));
        if (f.PlantDays > 0 && (this.Market.Me.Plants.Count > 0 || (raid.Threat == Threat.Frost && this.Market.Me.Diner.Level > 0))) losses.Add((T.Get("saga.lose.plants"), this.Exact ? T.Days(f.PlantDays) : T.Get("saga.about", new { n = T.Days(f.PlantDays) }), raid.Threat == Threat.Fire ? T.Get("saga.lose.plants.tip") : null));
        if (losses.Count == 0) { Ui.Fit(b, T.Get("saga.lose.nothing"), area.X, y, area.Width, Ui.Up); y += 30; } foreach (var (what, value, tip) in losses) { this.Fact(b, what, value, new Rectangle(area.X, y, area.Width, 30), mouse, Ui.Down, tip); y += 30; }
        string note = raid.Fought is { } own ? T.Get("saga.fought", new { pct = Pct(own) }) : tonight && this.Fights ? T.Get(raid.Threat == Threat.Crops ? "saga.go.farm" : "saga.go.yard") : this.Exact ? "" : T.Get("saga.guess"); if (note != "") { Ui.Fit(b, note, area.X, y, area.Width, raid.Fought != null ? Ui.Up : tonight ? Ui.Down : Ui.Gold); y += 32; }

        int w = (area.Width - 10) / 2, decoy = this.Market.DecoyCost, aim = this.Market.RedirectCost; y += 4;
        if (raid.Decoy) this.Done(b, "decoy", new Rectangle(area.X, y, w, 46), T.Get("deal.decoy.name"), mouse, T.Get("saga.decoy.ready")); else this.Press(b, "decoy", new Rectangle(area.X, y, w, 46), T.Get("deal.decoy.name"), mouse, () => this.Exchange.Do<int?>(nameof(Market.SetDecoy), paid => { if (Paid(paid)) this.Say(T.Get("deal.decoy.done")); }), this.Fight ?? Poor(decoy), T.Get("deal.decoy.about") + "\n" + T.Get("saga.decoy.tip"));
        Ui.Center(b, raid.Decoy ? T.Get("saga.ready") : T.Gold(decoy), area.X + w / 2, y + 48, raid.Decoy ? Ui.Up : Poor(decoy) is null ? Ui.Ink : Ui.Down, scale: .85f);
        this.Press(b, "redirect", new Rectangle(area.X + w + 10, y, w, 46), T.Get("saga.redirect"), mouse, () => { this.aiming = true; Game1.playSound("smallSelect"); }, this.Fight ?? (raid.Final ? T.Get("saga.redirect.final") : arc.Redirected ? T.Get("saga.redirect.used") : Poor(aim)), T.Get("saga.redirect.tip")); Ui.Center(b, T.Gold(aim), area.X + w + 10 + w / 2, y + 48, Poor(aim) is null ? Ui.Ink : Ui.Down, scale: .85f);
        return y + 74;
    }

    private void DrawTargets(SpriteBatch b, Rectangle area, Point mouse)
    {
        Head(b, T.Get("saga.target"), area.X, area.Y, area.Width); int row = Math.Min(50, (area.Height - 150) / Catalog.Firms.Length), y = area.Y + 42;
        this.Firms(b, new Rectangle(area.X, y, area.Width, row * Catalog.Firms.Length), row, mouse, firm => this.Exchange.Do<(int Cost, bool Caught)?>(nameof(Market.Redirect), got =>
        {
            if (got is not { } deal) { Game1.playSound("cancel"); return; }
            Paid(deal.Cost); this.aiming = false; this.Say(T.Get(deal.Caught ? "deal.redirect.caught" : "deal.redirect.done"), !deal.Caught);
        }, firm), sure: true); y += row * Catalog.Firms.Length + 4;
        y += this.Para(b, T.Get("saga.redirect.tip"), area.X, y, area.Width, (area.Bottom - 50 - y) / Line, mouse, Ui.Soft);
        this.Press(b, "back", new Rectangle(area.Right - 200, area.Bottom - 48, 200, 46), T.Get("saga.back"), mouse, () => { this.aiming = false; Game1.playSound("smallSelect"); });
    }

    // ───── Demand ─────

    /// <summary>You can't negotiate during a fight or raid: otherwise the enemy would keep fighting after peace.</summary>
    private string? Fight => this.Exchange.Host?.SceneActive == true ? T.Get("saga.demand.fight") : null;

    private void DrawDemand(SpriteBatch b, ArcState arc, Rectangle area, Point mouse)
    {
        int y = area.Y, w = (area.Width - 16) / 3, demand = arc.Demand; if (demand == 0) { Head(b, T.Get("saga.demand"), area.X, y, area.Width); y += 40; y += this.Para(b, T.Get("saga.demand.later", new { days = T.Days(Math.Max(1, arc.Start + 4 - this.State.Day)) }), area.X, y, area.Width, 2, mouse, Ui.Soft) + 12; this.DrawHint(b, arc, new Rectangle(area.X, y, area.Width, area.Bottom - y), mouse); return; }
        if (this.Market.Rivals) { this.DrawPool(b, arc, area, mouse); return; }
        Head(b, T.Get("saga.demand"), area.X, y, area.Width, T.Gold(demand), Ui.Down); y += 42; bool last = arc.Boss == SagaCatalog.Last; Rectangle Cell(int i) => new(area.X + i * (w + 8), y, w, 46); void Under(int i, string text, Color color) => Ui.Center(b, text, Cell(i).Center.X, y + 48, color, scale: Math.Min(.85f, w / Math.Max(1, Ui.Size(text).X)));
        string? fight = this.Fight, haggled = fight ?? (arc.Haggled ? T.Get("saga.haggle.used") : null); this.Press(b, "haggle", Cell(2), T.Get("saga.haggle"), mouse, this.Haggle, haggled, T.Get("saga.haggle.tip")); Under(2, arc.Haggled ? T.Get("saga.haggle.over") : T.Get("saga.chance", new { pct = Pct(this.Market.HaggleChance) }), Ui.Soft);
        if (last)
        {
            this.Press(b, "buyout", Cell(0), T.Get("saga.buyout"), mouse, () => this.Settle("buyout"), fight ?? Poor(demand), T.Get("saga.buyout.tip"), sure: true); Under(0, T.Gold(demand), Poor(demand) is null ? Ui.Ink : Ui.Down);
            this.Press(b, "partner", Cell(1), T.Get("saga.partner"), mouse, () => this.Settle("partner"), fight ?? (this.Market.CanPartner ? null : T.Get("saga.partner.need")), T.Get("saga.partner.tip"), sure: true);
            bool brand = this.Market.Me.Brand >= 55, firm = Catalog.Firms.Any(f => this.Market.Controls(f.Id)); Under(1, T.Get("saga.partner.brand", new { n = $"{Math.Floor(this.Market.Me.Brand):0}" }), brand ? Ui.Up : Ui.Down);
            if (y + 104 <= area.Bottom + 8) Ui.Fit(b, T.Get(firm ? "saga.partner.firm" : "saga.partner.no-firm"), area.X, y + 78, area.Width, firm ? Ui.Up : Ui.Down); y += 120; this.DrawHint(b, arc, new Rectangle(area.X, y, area.Width, area.Bottom - y), mouse); return;
        }
        int goods = this.Market.TributeGoods; string likes = T.Get($"boss.{arc.Boss}.appetite");
        this.Press(b, "pay", Cell(0), T.Get("saga.pay"), mouse, () => this.Exchange.Do<int?>(nameof(Market.PayTribute), paid => this.Finish(paid != null)), fight ?? Poor(demand), T.Get("saga.pay.tip"), sure: true); Under(0, T.Get("saga.pay.note"), Ui.Soft);
        this.Press(b, "goods", Cell(1), T.Get("saga.goods"), mouse, this.PayInGoods, fight ?? (goods >= demand ? null : T.Get("saga.goods.few", new { gold = T.Gold(goods), list = likes })), T.Get("saga.goods.tip", new { list = likes }), sure: true); Under(1, T.Get("saga.goods.have", new { gold = T.Gold(goods) }), goods >= demand ? Ui.Up : Ui.Down);
        y += 80; this.DrawHint(b, arc, new Rectangle(area.X, y, area.Width, area.Bottom - y), mouse);
    }

    /// <summary>How it all can end. Only if there's room left: on a narrow screen the same is said in the payback tooltip.</summary>
    private void DrawHint(SpriteBatch b, ArcState arc, Rectangle area, Point mouse)
    {
        int lines = (area.Height - 40) / Line; if (lines < 3) return; Head(b, T.Get("saga.win"), area.X, area.Y, area.Width); this.Para(b, T.Get(arc.Boss == SagaCatalog.Last ? "saga.win.last" : "saga.win.text"), area.X, area.Y + 40, area.Width, lines, mouse, Ui.Soft);
    }

    private void Haggle() => this.Exchange.Do<bool?>(nameof(Market.Haggle), answer =>
    {
        if (answer is null) Game1.playSound("cancel"); if (answer is not { } ok || this.Saga.Arc is not { } arc) return; Game1.playSound(ok ? "reward" : "breathin"); this.Say(T.Get(ok ? "saga.haggle.ok" : "saga.haggle.bad", new { gold = T.Gold(arc.Demand) }), ok);
    });

    private void Settle(string how) => this.Exchange.Do<int?>(nameof(Market.Settle), paid => this.Finish(paid != null), how);
    private void PayInGoods() => this.Exchange.Do<bool>(nameof(Market.PayTributeInGoods), this.Finish);

    /// <summary>A resolution without a fight: money, letters and the chronicle line right away, not in the morning. A guest may get the chronicle slightly after the reply.</summary>
    private void Finish(bool ok)
    {
        Game1.playSound(ok ? "reward" : "cancel"); if (!ok) return; this.Exchange.Host?.Collect(); this.Say(this.Market.Chronicle.FirstOrDefault() is { } line && line.Day == this.State.Day && line.Key.StartsWith("end-") ? T.Chron(line) : T.Get("saga.settled"));
    }
}
