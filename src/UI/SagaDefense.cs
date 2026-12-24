using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>The "Defense" sub-tab: seven structures, the total against each calamity and insurance.</summary>
internal sealed partial class SagaPage
{
    private static readonly Threat[] Threats = Enum.GetValues<Threat>();

    private void DrawDefense(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .66), head = 34, h = Math.Min(92, (area.Height - head) / SagaCatalog.Defenses.Length), y = area.Y + head; var list = new Rectangle(area.X, area.Y, split - 16, area.Height);
        int buttons = 154, cell = 52, power = list.Right - buttons - 12 - cell * 4; foreach (var t in Threats) { var r = new Rectangle(power + (int)t * cell, area.Y, cell, 32); SagaArt.Icon(b, SagaArt.Icons[t], r.X + 10, r.Y - 2, 32); if (r.Contains(mouse)) this.Menu.Tip(T.Get("saga.against", new { what = SagaArt.Name(t).ToLower() })); }
        Ui.Text(b, T.Get("saga.def.head"), list.X + 4, area.Y, Ui.Soft); Ui.Center(b, T.Get("saga.def.col"), list.Right - buttons / 2, area.Y, Ui.Soft); foreach (var def in SagaCatalog.Defenses) { this.DrawDefenseRow(b, def, new Rectangle(list.X, y, list.Width, h - 6), power, cell, buttons, mouse); y += h; }
        var side = new Rectangle(area.X + split + 4, area.Y, area.Width - split - 4, area.Height); y = this.DrawTotals(b, side, mouse) + 12; this.DrawInsurance(b, new Rectangle(side.X, y, side.Width, side.Bottom - y), mouse);
    }

    private void DrawDefenseRow(SpriteBatch b, DefenseDef def, Rectangle r, int power, int cell, int buttons, Point mouse)
    {
        string id = def.Id; int level = this.Market.DefenseLevel(id), cost = this.Market.DefenseCost(id), max = def.Costs.Length; bool on = this.Market.DefenseOn(id), stored = level > 0 && !on;
        Ui.Fill(b, r, on ? new Color(222, 236, 172) : stored ? new Color(214, 206, 196) : Color.White * .22f); Ui.Fill(b, r.X, r.Y, 6, r.Height, on ? Ui.Up : stored ? Ui.Soft : Ui.Line); int mid = r.Center.Y;
        SagaArt.Icon(b, SagaArt.DefenseIcons[id], r.X + 14, mid - 24, 48, level > 0 ? 1 : .55f); int x = r.X + 74, w = power - x - 8; Ui.Fit(b, T.Get($"defense.{id}.name"), x, mid - 30, w, level > 0 ? Ui.Ink : Ui.Soft);
        for (int i = 0; i < max; i++) { Ui.Fill(b, x + i * 20, mid + 8, 16, 14, Ui.Ink); Ui.Fill(b, x + i * 20 + 3, mid + 11, 10, 8, i >= level ? Ui.Paper : on ? new Color(96, 170, 70) : Ui.Soft); }
        int next = Math.Min(max, level + 1); Ui.Text(b, stored ? T.Get("saga.def.stored") : T.Get("saga.upkeep", new { gold = T.Gold(def.Upkeep[Math.Max(1, level) - 1]) }), x + max * 20 + 8, mid + 1, Ui.Soft, scale: .8f);

        if (id == "vault") { var wide = new Rectangle(power, r.Y, cell * 4, r.Height); string save = Pct(SagaCatalog.VaultShare * Math.Max(1, level)); Ui.Center(b, T.Get("saga.vault", new { pct = save }), wide.Center.X, mid - 14, on ? Ui.Up : Ui.Soft); }
        else foreach (var t in Threats)
        {   // For unbuilt ones we show what level one would give, but faded.
            double v = def.Against(t) * Math.Max(1, level); int cx = power + (int)t * cell + cell / 2; string text = v == 0 ? "-" : v > 0 ? $"+{v:0}" : $"{v:0}"; var box = new Rectangle(cx - cell / 2 + 2, r.Y + 4, cell - 4, r.Height - 8);
            if (v < 0) Ui.Fill(b, box, new Color(240, 130, 110) * (on ? .7f : .35f)); Ui.Center(b, text, cx, mid - 14, v == 0 ? Ui.Soft * .6f : v < 0 ? Ui.Down : on ? Ui.Up : Ui.Soft); if (v < 0 && box.Contains(mouse)) this.Menu.Tip(T.Get(t == Threat.Fire ? "saga.def.burns" : "saga.def.freezes"));
        }
        if (new Rectangle(r.X, r.Y, power - r.X, r.Height).Contains(mouse)) this.Menu.Tip(T.Get($"defense.{id}.about") + (level < max ? "\n" + T.Get("saga.def.next", new { n = next, gold = T.Gold(cost), upkeep = T.Gold(def.Upkeep[next - 1]) }) : ""));

        int side = level > 0 ? 46 : 0; var up = new Rectangle(r.Right - buttons, r.Y + 3, buttons - side - 4, r.Height - 6);
        if (level < max) this.Press(b, "up-" + id, up, T.Short(cost), mouse, () => this.Exchange.Do<int?>(nameof(Market.UpgradeDefense), paid => { if (Paid(paid)) Game1.playSound("axchop"); }, id), Poor(cost), T.Get(level == 0 ? "saga.def.build" : "saga.def.up", new { gold = T.Gold(cost) })); else Ui.Center(b, T.Get("saga.def.max"), up.Center.X, mid - 14, Ui.Up);
        if (level == 0) return; var toggle = new Rectangle(r.Right - 48, r.Y + 3, 46, r.Height - 6);
        this.Press(b, "off-" + id, toggle, "", mouse, () => this.Exchange.Do<bool>(nameof(Market.ToggleDefense), ok => Game1.playSound(!ok ? "cancel" : on ? "doorClose" : "openBox"), id), tip: T.Get(on ? "saga.def.off" : "saga.def.on")); int cy = toggle.Center.Y;
        if (on) { Ui.Fill(b, toggle.Center.X - 9, cy - 10, 6, 20, Ui.Ink); Ui.Fill(b, toggle.Center.X + 3, cy - 10, 6, 20, Ui.Ink); } else for (int i = 0; i < 5; i++) Ui.Fill(b, toggle.Center.X - 8 + i * 4, cy - 10 + i * 2, 4, 20 - i * 4, Ui.Up);
    }

    // ───── Total and insurance ─────

    private int DrawTotals(SpriteBatch b, Rectangle area, Point mouse)
    {
        int y = area.Y; var raid = this.Market.NextRaid; double need = raid?.Strength ?? this.Market.ThreatScale; Head(b, T.Get("saga.totals"), area.X, y, area.Width); y += 42;
        foreach (var t in Threats)
        {
            double def = this.Market.DefenseAgainst(t), part = Math.Min(1, def / Math.Max(1, need)); bool aim = raid != null && raid.Firm is null && raid.Threat == t; var r = new Rectangle(area.X, y, area.Width, 38); if (aim) Ui.Fill(b, new Rectangle(r.X - 4, r.Y - 3, r.Width + 8, r.Height), new Color(255, 205, 165));
            SagaArt.Icon(b, SagaArt.Icons[t], area.X, y, 30); Ui.Fit(b, SagaArt.Name(t), area.X + 38, y + 1, 104, aim ? Ui.Down : Ui.Ink); Ui.Meter(b, new Rectangle(area.X + 146, y + 4, area.Width - 146 - 52, 22), part, part >= .8 ? new Color(96, 170, 70) : part >= .4 ? new Color(240, 180, 50) : new Color(214, 62, 48)); Ui.Right(b, $"{def:0}", area.Right, y + 1);
            if (r.Contains(mouse)) this.Menu.Tip(T.Get("saga.totals.tip", new { power = $"{def:0}", need = this.Exact ? $"{need:0}" : T.Get("saga.about", new { n = $"{Math.Round(need / 10) * 10:0}" }), pct = this.Share(.85 * part) })); y += 38;
        }
        bool rivals = this.Market.Rivals; int mine = this.Market.TotalUpkeep - this.Market.Premium; this.Fact(b, T.Get("saga.upkeep.all"), T.Gold(rivals ? this.Market.DefenseBill : mine), new Rectangle(area.X, y + 2, area.Width, 30), mouse, Ui.Ink, rivals ? T.Get("saga.upkeep.all.tip") : null); if (!rivals) return y + 34; y += 30;
        this.Fact(b, T.Get("saga.upkeep.mine", new { pct = Pct(this.Market.Part) }), T.Gold(mine), new Rectangle(area.X, y + 2, area.Width, 30), mouse, Ui.Down, T.Get("saga.upkeep.mine.tip", new { gold = T.Gold(this.Market.TotalUpkeep) })); return y + 34;
    }

    private void DrawInsurance(SpriteBatch b, Rectangle area, Point mouse)
    {
        int y = area.Y; Head(b, T.Get("saga.insurance"), area.X, y, area.Width); if (new Rectangle(area.X, y, area.Width, 34).Contains(mouse)) this.Menu.Tip(T.Get("saga.insurance.tip", new { gold = T.Gold(this.Market.InsuredValue) })); y += 40;
        bool can = this.Market.CanInsure; int note = can ? 0 : Line * 2 + 4, h = Math.Min(66, (area.Bottom - y - note) / 3);
        foreach (string id in new[] { "" }.Concat(SagaCatalog.Insurances.Select(i => i.Id)))
        {
            bool mine = this.Market.Me.Saga.Insurance == id; var r = new Rectangle(area.X, y, area.Width, h - 6); string key = id == "" ? "none" : id; string? why = mine ? T.Get("saga.insurance.mine") : id != "" && !can ? T.Get("saga.insurance.late") : null; bool hover = r.Contains(mouse);
            this.Spots["insure-" + key] = (r, why is null, 1, why); Ui.Fill(b, r, mine ? new Color(222, 236, 172) : why != null ? new Color(214, 206, 196) : Color.White * (hover ? .7f : .35f)); Ui.Fill(b, r.X, r.Y, 6, r.Height, mine ? Ui.Up : Ui.Line); if (why is null) this.Menu.Zone(r, () => this.Exchange.Do<bool>(nameof(Market.SetInsurance), ok => { if (ok) Game1.playSound("coin"); }, id));
            int mid = r.Center.Y; Ui.Fill(b, r.X + 16, mid - 9, 18, 18, Ui.Ink); Ui.Fill(b, r.X + 19, mid - 6, 12, 12, mine ? Ui.Down : Ui.Paper); var color = why != null && !mine ? Ui.Soft : Ui.Ink;
            if (id == "") Ui.Fit(b, T.Get("saga.insurance.none"), r.X + 44, mid - 14, r.Width - 60, color);
            else { string pays = Pct(SagaCatalog.Insurances.First(i => i.Id == id).Pays), price = T.Get("saga.insurance.price", new { gold = T.Gold(this.Market.PremiumOf(id)) }); Ui.Fit(b, T.Get($"insurance.{id}.name"), r.X + 44, mid - 14, r.Width - 64 - Math.Max(Ui.Size(price).X * .8f, 96), color); Ui.Right(b, price, r.Right - 14, mid - 23, color, scale: .8f); Ui.Right(b, T.Get("saga.insurance.pays", new { pct = pays }), r.Right - 14, mid - 1, mine || why is null ? Ui.Up : Ui.Soft, scale: .8f); }
            if (hover) this.Menu.Tip((id == "" ? T.Get("saga.insurance.none.tip") : T.Get($"insurance.{id}.about")) + (why != null && !mine ? "\n" + why : "")); y += h;
        }
        if (!can) this.Para(b, T.Get("saga.insurance.late"), area.X, y + 2, area.Width, (area.Bottom - y) / Line, mouse, Ui.Down);
    }
}
