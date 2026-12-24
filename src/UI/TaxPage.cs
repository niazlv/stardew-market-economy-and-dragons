using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Tax office: dossier, the season's bill, audit duel and verdict. Draws itself in any area, since it lives inside "Defense".</summary>
internal sealed partial class TaxPage : Page
{
    /// <summary>The last frame's buttons by name, with label scale: the in-game check presses exactly what the player sees.</summary>
    internal readonly Dictionary<string, (Rectangle Area, bool Enabled, float Scale, string? Why)> Spots = new();
    /// <summary>What the player opened: audit, bill or file. Empty means show the most urgent.</summary>
    internal string View = "";
    /// <summary>Pick a company: for an anonymous letter or to point the finger at it.</summary>
    private bool picking;
    private (string Text, bool Good)? answer; private int poke;
    private static readonly Color Green = new(120, 170, 80), Yellow = new(236, 190, 70), Orange = new(236, 140, 56), Red = new(214, 62, 48);

    public TaxPage(ExchangeMenu menu) : base(menu) { }
    private TaxState Tax => this.Market.Tax;
    private static double Now => Game1.currentGameTime.TotalGameTime.TotalSeconds;
    private static int Line => Math.Max(28, Ui.Small.LineSpacing);

    public override void Draw(SpriteBatch b, Rectangle area, Point mouse)
    {
        TaxArt.Load(this.Exchange); this.Spots.Clear(); this.Market.Wallet = Game1.player.Money; this.PlayCues(); // The fine also goes by the wallet, but the core only learns about it in the morning.
        if (!this.Market.TaxOn) { this.DrawFace(b, "pleased", area.Center.X - 104, area.Y + 40, 3, mouse); Ui.Center(b, T.Get("taxui.off"), area.Center.X, area.Y + 270, Ui.Soft); return; }
        if (TaxDesk.Verdict(this.Market) is { } verdict) { this.DrawVerdict(b, verdict, area); return; }
        var views = new List<string>(); if (this.Tax.Audit != null) views.Add("audit"); if (this.Tax.Bill != null) views.Add("bill"); views.Add("file");
        string view = views.Contains(this.View) ? this.View : views[0]; int room = views.Count > 1 ? views.Count * 50 + 8 : 0; if (room > 0) this.DrawSwitch(b, views, view, area, mouse);
        if (view == "audit") this.DrawDuel(b, this.Tax.Audit!, area, room, mouse); else if (view == "bill") this.DrawBill(b, this.Tax.Bill!, area, room, mouse); else this.DrawFile(b, area, room, mouse);
    }

    /// <summary>The "audit, bill, dossier" switch: only needed when there's something to choose from.</summary>
    private void DrawSwitch(SpriteBatch b, List<string> views, string now, Rectangle area, Point mouse)
    {
        int x = area.Right - views.Count * 50 + 4;
        foreach (string v in views)
        {
            var r = new Rectangle(x, area.Y - 2, 46, 40); bool on = v == now, hover = r.Contains(mouse); Ui.Fill(b, r, on ? new Color(255, 206, 110) : hover ? new Color(255, 236, 190) : new Color(240, 196, 128)); Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, on ? Ui.Down : Ui.Line);
            if (v == "audit") TaxArt.Lens(b, r.X + 10, r.Y + 5, 2); else TaxArt.Icon(b, v == "bill" ? "(O)79" : "(O)102", r.X + 7, r.Y + 2, 32); if (hover) this.Menu.Tip(T.Get("taxui.view." + v));
            this.Spots["view-" + v] = (r, true, 1, null); this.Menu.Zone(r, () => { if (v == now) return; this.View = v; this.picking = false; Game1.playSound("smallSelect"); }); x += 50;
        }
    }

    // ───── Dossier: peacetime ─────

    private void DrawFile(SpriteBatch b, Rectangle area, int room, Point mouse)
    {
        var t = this.Tax; int half = area.Width * 495 / 1000, x = area.X, y = area.Y; string mood = this.Market.Badge ? "pleased" : t.Heat >= 30 ? "suspicious" : "calm";
        Ui.Title(b, T.Get("inspector.name"), x, y, half); y += 46;
        int box = this.DrawFace(b, mood, x, y, 3, mouse), side = x + box + 24, w = x + half - side; this.Bubble(b, new Rectangle(side, y, w, box - 98), this.Say(mood), mouse);
        this.DrawHeat(b, new Rectangle(side, y + box - 90, w, 90), mouse); y += box + 14;

        Head(b, T.Get("taxui.reasons"), x, y, half); y += 42; string calm = T.Get("taxui.calm" + (t.Accountant ? ".accountant" : "")); int hint = Lines(calm, half).Count * Line, rows = (area.Bottom - y - hint - 6) / 30;
        if (t.Reasons.Count == 0) { y += Ui.Wrap(b, T.Get("taxui.reasons.none"), x, y, half, Ui.Soft); }
        foreach (var note in t.Reasons.Take(rows))
        {
            string delta = Signed(note.Delta), day = T.Date(note.Day), what = T.Get("tax.reason." + note.Key) + (note.Firm == "" ? "" : $": {T.Get($"firm.{note.Firm}.short")}"); int dw = Math.Max(118, (int)Ui.Size(day).X + 16); Ui.Text(b, day, x, y, Ui.Soft); Ui.Right(b, delta, x + half, y, note.Delta > 0 ? Ui.Down : Ui.Up);
            Ui.Fit(b, what, x + dw, y, half - dw - 60); y += 30;
        }
        Ui.Wrap(b, calm, x, area.Bottom - hint, half, Ui.Up);

        int rx = x + half + 26, rw = area.Right - rx; Ui.Fill(b, rx - 15, area.Y, 4, area.Height, Ui.Line);
        if (this.picking) { this.DrawFirms(b, new Rectangle(rx, area.Y, rw, area.Height), room, false, mouse); return; }
        y = area.Y; Head(b, T.Get("taxui.season"), rx, y, rw - room); y += 42; int due = this.Expected;
        void Fact(string key, string value, Color? color = null, string? tip = null) { var r = new Rectangle(rx, y, rw, 30); Ui.Right(b, value, r.Right, y, color); Ui.Fit(b, T.Get("taxui." + key), rx, y, rw - Ui.Size(value).X - 16, Ui.Soft); if (r.Contains(mouse)) this.Menu.Tip(tip ?? T.Get($"taxui.{key}.tip")); y += 30; }
        Fact("profit", T.Gold(t.Profit)); Fact("due", due > 0 ? T.Gold(due) : T.Get("taxui.due.none"), tip: T.Get("taxui.due.tip", new { free = T.Gold(TaxCatalog.Allowance), pct = Pct(TaxCatalog.Rate) }));
        Fact("hidden", t.Hidden > 0 ? T.Gold(t.Hidden) : T.Get("taxui.hidden.none"), t.Hidden > 0 ? Ui.Down : Ui.Up); if (t.Debt > 0) Fact("debt", T.Gold(t.Debt), Ui.Down);
        Fact("badge", this.Market.Badge ? T.Get("taxui.badge.till", new { day = T.Date(t.BadgeUntil) }) : T.Get("taxui.badge.none"), this.Market.Badge ? Ui.Up : Ui.Soft);

        y += 6; int gap = 8, h = Math.Min(136, (area.Bottom - y - 2 * gap) / 3); Rectangle Card(int i) => new(rx, area.Bottom - (3 - i) * h - (2 - i) * gap, rw, h);
        this.Offer(b, Card(0), "accountant", "(O)Book_PriceCatalogue", T.Get(t.Accountant ? "taxui.accountant.fire" : "taxui.accountant.hire"), T.Get("taxui.accountant.cost", new { gold = T.Gold(this.Market.AccountantCost) }), t.Accountant ? T.Get("taxui.accountant.works") : T.Get("taxui.accountant.about"), t.Accountant ? Ui.Up : Ui.Soft, () => this.Exchange.Do<bool?>(nameof(Market.SetAccountant), on => Game1.playSound(on is null ? "cancel" : on.Value ? "purchase" : "doorClose"), !t.Accountant), null, mouse, more: T.Get("taxui.accountant.tip"));
        string? late = this.WhyNoInvite(); bool dirty = t.Hidden > 0;
        this.Offer(b, Card(1), "invite", "(O)79", T.Get("taxui.invite.go"), late is null ? T.Get("taxui.free") : "", late ?? T.Get(dirty ? "taxui.invite.dirty" : "taxui.invite.about"), late != null ? Ui.Soft : dirty ? Ui.Down : Ui.Soft, () => this.Exchange.Do<bool>(nameof(Market.InviteAudit), ok => { if (ok) this.View = ""; Game1.playSound(ok ? "doorOpen" : "cancel"); }), late, mouse, sure: true, more: T.Get("taxui.invite.tip"));
        int cost = this.Market.DealCost("denounce"), wait = this.Market.DealWait("denounce"); string? why = wait > 0 ? T.Get("taxui.wait", new { days = T.Days(wait) }) : Game1.player.Money < cost ? T.Get("no-money") : null;
        this.Offer(b, Card(2), "denounce", "(O)444", T.Get("taxui.denounce.go"), wait > 0 ? T.Get("taxui.in", new { days = T.Days(wait) }) : T.Gold(cost), this.answer?.Text ?? T.Get("taxui.denounce.about"), this.answer is { } a ? a.Good ? Ui.Up : Ui.Down : Ui.Soft, () => { this.picking = true; Game1.playSound("smallSelect"); }, why, mouse, more: T.Get("taxui.denounce.tip"));
    }

    /// <summary>The tax if the season ended today. Repeats the core's rounding so the bill on the first doesn't surprise.</summary>
    internal int Expected { get { int due = (int)(Math.Round(Math.Max(0, (int)Math.Max(0, this.Tax.Profit) - TaxCatalog.Allowance) * TaxCatalog.Rate * (this.Tax.Accountant ? .92 : 1) / 10) * 10); return due >= 200 ? due : 0; } }

    private string? WhyNoInvite()
    {
        if (this.Market.CanInvite) return null; int wait = this.Tax.LastAudit + TaxCatalog.Pause - this.State.Day;
        return this.Tax.Audit != null ? T.Get("taxui.invite.now") : this.Tax.Bill != null ? T.Get("taxui.invite.bill") : wait > 0 ? T.Get("taxui.invite.wait", new { days = T.Days(wait) }) : T.Get("taxui.invite.empty");
    }

    /// <summary>An offer: icon, what it gives, a button with the price under it.</summary>
    private void Offer(SpriteBatch b, Rectangle r, string id, string icon, string label, string under, string text, Color color, Action act, string? why, Point mouse, bool sure = false, string? more = null)
    {
        Ui.Fill(b, r, Color.White * .28f); Ui.Fill(b, r.X, r.Y, 6, r.Height, why is null ? Ui.Gold : Ui.Line); TaxArt.Icon(b, icon, r.X + 16, r.Center.Y - 24, 48, why is null ? 1 : .5f);
        int bw = 168; var press = new Rectangle(r.Right - bw - 8, under == "" ? r.Center.Y - 23 : r.Center.Y - 38, bw, 46); this.Press(b, id, press, label, mouse, act, why, more, sure); if (under != "") Ui.Center(b, under, press.Center.X, press.Bottom + 3, why is null ? Ui.Ink : Ui.Soft, scale: .85f);
        int x = r.X + 76, w = press.X - x - 14, top = r.Y + Math.Max(6, (r.Height - 92) / 2); Ui.Fit(b, T.Get("taxui." + id), x, top, w, why is null ? Ui.Ink : Ui.Soft); this.Para(b, text, new Rectangle(x, top + 29, w, r.Bottom - 6 - top - 29), color, mouse, true);
    }

    /// <summary>Attention scale with a mark past which an audit is almost certain.</summary>
    private void DrawHeat(SpriteBatch b, Rectangle r, Point mouse)
    {
        double heat = this.Tax.Heat; int level = Level(heat); var color = level < 2 ? Green : level == 2 ? Yellow : level == 3 ? Orange : Red; Ui.Text(b, T.Get("taxui.heat"), r.X, r.Y, Ui.Soft); Ui.Right(b, T.Get("taxui.of", new { n = $"{heat:0}" }), r.Right, r.Y);
        var bar = new Rectangle(r.X, r.Y + 31, r.Width, 26); Ui.Meter(b, bar, heat / 100, color); int mark = bar.X + 4 + (bar.Width - 8) * 30 / 100; Ui.Fill(b, mark - 1, bar.Y - 5, 4, bar.Height + 10, Ui.Ink); Ui.Fit(b, T.Get("tax.heat." + level), r.X, r.Y + 62, r.Width, level < 2 ? Ui.Up : level == 2 ? Ui.Gold : Ui.Down);
        if (r.Contains(mouse)) this.Menu.Tip(T.Get("taxui.heat.tip"));
    }
    private static int Level(double heat) => heat < 10 ? 0 : heat < 30 ? 1 : heat < 50 ? 2 : heat < 70 ? 3 : 4;

    // ───── Season bill ─────

    /// <summary>What attention will be after an act: the sign and the accountant only soften the bad.</summary>
    internal double HeatAfter(string filing) { double d = TaxCatalog.Filings[filing].Heat; if (d > 0) d *= (this.Market.Badge ? .5 : 1) * (this.Tax.Accountant ? .8 : 1); return Math.Clamp(this.Tax.Heat + d, 0, 100); }
    /// <summary>The fine if that much had been hidden: there's one formula, in the core.</summary>
    private int FineIf(string verdict, double hidden) { double was = this.Tax.Hidden; this.Tax.Hidden = hidden; int fine = this.Market.FineFor(verdict); this.Tax.Hidden = was; return fine; }

    private void DrawBill(SpriteBatch b, TaxBill bill, Rectangle area, int room, Point mouse)
    {
        int x = area.X, y = area.Y, left = bill.Deadline - this.State.Day, k = area.Height >= 600 ? 3 : 2, half = area.Width * 495 / 1000; string mood = this.Tax.Heat >= 30 ? "suspicious" : "calm";
        Ui.Title(b, T.Get("taxui.bill"), x, y, area.Width - room - 20); y += 46; int box = this.DrawFace(b, mood, x, y, k, mouse), side = x + box + 24; this.Bubble(b, new Rectangle(side, y, x + half - side, box), this.Say(mood), mouse);
        int rx = x + half + 26, rw = area.Right - rx, fy = y + (box - 4 * 32) / 2;
        void Fact(string name, string value, Color? color = null) { Ui.Right(b, value, area.Right, fy, color); Ui.Fit(b, name, rx, fy, rw - Ui.Size(value).X - 16, Ui.Soft); fy += 32; }
        Fact(T.Get("taxui.bill.profit"), T.Gold(bill.Profit)); Fact(T.Get("taxui.bill.due", new { pct = Pct(TaxCatalog.Rate), free = T.Gold(TaxCatalog.Allowance) }), T.Gold(bill.Due), Ui.Gold);
        Fact(T.Get("taxui.bill.term", new { day = T.Date(bill.Deadline) }), left <= 0 ? T.Get("taxui.bill.today") : left == 1 ? T.Get("taxui.bill.tomorrow") : T.Get("taxui.in", new { days = T.Days(left) }), left <= 1 ? Ui.Down : Ui.Ink); Ui.Fit(b, T.Get("taxui.bill.late"), rx, fy, rw, Ui.Down); if (new Rectangle(rx, fy, rw, 30).Contains(mouse)) this.Menu.Tip(T.Get("taxui.bill.late.tip")); y += box + 14;
        int w = (area.Width - 28) / 3, i = 0; foreach (string how in TaxCatalog.Filings.Keys) this.DrawForm(b, how, bill, new Rectangle(x + i++ * (w + 14), y, w, area.Bottom - y), mouse);
    }

    /// <summary>Tax return form: how much now, how much later and who will hear about it.</summary>
    private void DrawForm(SpriteBatch b, string how, TaxBill bill, Rectangle r, Point mouse)
    {
        int cost = this.Market.FilingCost(how); double hidden = this.Tax.Hidden + bill.Due - cost, after = this.HeatAfter(how); bool clean = hidden <= 0; var color = how switch { "honest" => Green, "trim" => Yellow, _ => Red };
        TaxArt.Form(b, r, color); int x = r.X + 20, w = r.Width - 40, y = r.Y + 16, step = r.Height >= 320 ? 32 : 28; Ui.Center(b, T.Get($"tax.file.{how}.name"), r.Center.X, y); y += 32;
        int facts = r.Bottom - 62 - 4 * step; this.Para(b, T.Get($"tax.file.{how}.about"), new Rectangle(x, y, w, facts - y - 4), Ui.Soft, mouse); y = facts;
        void Fact(string key, string value, Color? tint = null, string? tip = null) { Ui.Right(b, value, x + w, y, tint); Ui.Fit(b, T.Get("taxui.form." + key), x, y, w - Ui.Size(value).X - 12, Ui.Soft); if (new Rectangle(x, y, w, step).Contains(mouse)) this.Menu.Tip(tip ?? T.Get($"taxui.form.{key}.tip")); y += step; }
        Fact("pay", T.Gold(cost), Game1.player.Money < cost ? Ui.Down : Ui.Ink); Fact("heat", $"{this.Tax.Heat:0} > {after:0}", after > this.Tax.Heat ? Ui.Down : Ui.Up); Fact("hidden", clean ? T.Get("taxui.form.nothing") : T.Gold(hidden), clean ? Ui.Up : Ui.Down);
        Fact("risk", clean ? T.Get("taxui.form.safe") : T.Get("taxui.form.upto", new { gold = T.Gold(this.FineIf("crush", hidden)) }), clean ? Ui.Up : Ui.Down, T.Get(clean ? "taxui.form.safe.tip" : "taxui.form.risk.tip", new { min = T.Gold(this.FineIf("remarks", hidden)), mid = T.Gold(this.FineIf("fine", hidden)), max = T.Gold(this.FineIf("crush", hidden)) }));
        this.Press(b, "file-" + how, new Rectangle(x, r.Bottom - 58, w, 46), T.Get("taxui.form.send." + how), mouse, () => this.Exchange.Do<int?>(nameof(Market.File), paid =>
        {
            if (paid != null) this.View = ""; Game1.playSound(paid is null ? "cancel" : how == "honest" ? "purchase" : "shwip");
        }, how), Game1.player.Money < cost ? T.Get("no-money") : null, sure: true);
    }

    // ───── Tip-off ─────

    /// <summary>List of rivals: for an anonymous letter or, mid-audit, to point at someone else.</summary>
    private void DrawFirms(SpriteBatch b, Rectangle area, int room, bool duel, Point mouse)
    {
        int cost = duel ? this.Market.MoveCost("snitch") : this.Market.DealCost("denounce"), y = area.Y; Head(b, T.Get(duel ? "taxui.snitch.pick" : "taxui.denounce.pick"), area.X, y, area.Width - room, duel ? null : T.Gold(cost)); y += 42;
        double risk = duel ? this.Market.MoveRisk("snitch") : BusinessCatalog.Deals["denounce"].Risk; int foot = 52, about = 2 * Line + 6, row = Math.Min(62, (area.Bottom - y - foot - about) / Catalog.Firms.Length);
        foreach (var firm in Catalog.Firms)
        {
            string id = firm.Id, spot = "firm-" + id; var r = new Rectangle(area.X, y, area.Width, row - 6); bool busy = !duel && this.State.Events.Any(e => e.Kind == "audit-firm" && e.Firm == id), hover = r.Contains(mouse), asks = !busy && this.Armed(spot); string? why = busy ? T.Get("taxui.firm.busy") : null; int mid = r.Center.Y - 14;
            Ui.Fill(b, r, busy ? new Color(230, 196, 146) : asks ? new Color(255, 200, 140) : hover ? new Color(255, 250, 230) : new Color(255, 238, 200)); Ui.Fill(b, r.X, r.Y, 6, r.Height, asks ? Ui.Down : hover && !busy ? Ui.Gold : Ui.Line); Ui.Fill(b, r.X, r.Bottom - 4, r.Width, 4, Ui.Line * .5f); Ui.Fill(b, r.X + 20, r.Center.Y - 10, 20, 20, Ui.Ink); Ui.Fill(b, r.X + 22, r.Center.Y - 8, 16, 16, Ui.FirmColors[id]);
            double chance = this.Market.DenounceChance(id); string word = asks ? T.Get("confirm") : busy ? T.Get("taxui.firm.already") : duel ? "" : T.Get("taxui.chance." + (chance < .55 ? 0 : chance < .7 ? 1 : 2)); Ui.Right(b, word, r.Right - 14, mid, asks ? Ui.Down : busy || chance < .55 ? Ui.Soft : chance < .7 ? Ui.Gold : Ui.Up);
            Ui.Fit(b, T.Firm(id), r.X + 54, mid, r.Width - 54 - 14 - Ui.Size(word).X - 12, busy ? Ui.Soft : Ui.Ink); if (hover) this.Menu.Tip(why ?? (this.Market.Controls(id) ? T.Get("taxui.firm.mine") + " " : "") + T.Get("taxui.firm.tip"));
            this.Spots[spot] = (r, !busy, 1, why); if (!busy) this.Menu.Zone(r, () => { if (!this.Arm(spot)) return; if (duel) this.Play("snitch", id); else this.Denounce(id); }); y += row;
        }
        this.Para(b, T.Get(duel ? "taxui.snitch.about" : "taxui.denounce.risk", new { pct = Pct(risk) }), new Rectangle(area.X, y + 2, area.Width, about), Ui.Soft, mouse);
        this.Press(b, "back", new Rectangle(area.Right - 180, area.Bottom - 46, 180, 46), T.Get("taxui.back"), mouse, () => { this.picking = false; Game1.playSound("smallSelect"); });
    }

    private void Denounce(string firm) => this.Exchange.Do<(int Cost, bool Worked, bool Caught)?>(nameof(Market.Denounce), got =>
    {
        if (got is not { } r) { Game1.playSound("cancel"); return; }
        this.picking = false; Game1.playSound(r.Caught ? "thunder_small" : "shwip");
        this.answer = (T.Get(r.Caught ? r.Worked ? "taxui.denounce.both" : "taxui.denounce.caught" : r.Worked ? "taxui.denounce.worked" : "taxui.denounce.nothing", new { firm = T.Firm(firm) }), r.Worked && !r.Caught);
    }, firm);

    // ───── Verdict ─────

    private double stampedAt = -1; private bool thud;

    /// <summary>A full-screen sheet with a seal. Only closes on a click: you can't skip past the week's result by accident.</summary>
    private void DrawVerdict(SpriteBatch b, Chronicle verdict, Rectangle area)
    {
        if (this.stampedAt < 0) this.stampedAt = Now + .45; double t = Now - this.stampedAt; string how = verdict.Key["tax-".Length..]; bool good = how is "clean" or "remarks"; var tax = this.Tax;
        if (t >= .16 && !this.thud) { this.thud = true; Game1.playSound("hammer"); Game1.playSound(how switch { "clean" => "reward", "crush" => "explosion", "fine" => "thudStep", _ => "newArtifact" }); }
        int shake = t is > .16 and < .5 ? (int)((.5 - t) * 30) : 0; if (shake > 0) { area.X += Game1.random.Next(-shake, shake + 1); area.Y += Game1.random.Next(-shake, shake + 1); }
        TaxArt.Sheet(b, area); int pad = 36, k = area.Height >= 600 ? 4 : 3, x = area.X + pad, y = area.Y + 26, half = area.Width * 45 / 100 - pad;
        Ui.Title(b, T.Get("taxui.verdict"), x, y, half); Ui.Text(b, T.Get("taxui.verdict.day", new { day = T.Date(verdict.Day) }), x, y + 44, Ui.Soft); y += 86;
        int box = this.DrawFace(b, how, x, y, k, Point.Zero); y += box + 16; string words = this.Say(how); this.Bubble(b, new Rectangle(x, y, half, Math.Min(area.Bottom - 34 - y, Lines(words, half - 44).Count * Line + 28)), words, Point.Zero, true);

        int rx = area.X + area.Width * 45 / 100 + 24, rw = area.Right - pad - rx, scale = k + 3; var at = new Vector2(rx + rw / 2, area.Y + 40 + 16 * scale);
        if (t >= 0) TaxArt.Stamp(b, how, at, scale * (1 + 2.2f * (float)Math.Pow(1 - Math.Min(1, t / .16), 2)), (float)Math.Min(1, t / .1 + .2));
        if (t > .3)
        {
            y = area.Y + 40 + 32 * scale + 34; string sum = verdict.Gold > 0 ? T.Get("taxui.verdict.sum", new { gold = T.Gold(verdict.Gold) }) : T.Get("taxui.verdict.free"); Ui.Center(b, sum, rx + rw / 2, y, verdict.Gold > 0 ? Ui.Down : Ui.Up, Ui.Big); y += 62; Ui.Fill(b, rx, y - 8, rw, 4, Ui.Line);
            foreach (var (text, up) in this.Aftermath(how, verdict)) { int lines = Lines(text, rw - 30).Count; Ui.Fill(b, rx, y + 10, 10, 10, up ? Ui.Up : Ui.Down); Ui.Wrap(b, text, rx + 24, y, rw - 30, up ? Ui.Up : Ui.Ink); y += lines * Line + 6; }
        }
        if (t > 1) Ui.Text(b, T.Get("taxui.verdict.close"), x, area.Bottom - 52, Ui.Soft * (float)(.75 + .25 * Math.Sin(Now * 4)));
        this.Spots["verdict"] = (area, t > .5, 1, null); if (t > .5) this.Menu.Zone(area, () => { TaxDesk.Acknowledge(verdict); this.stampedAt = -1; this.thud = false; this.View = ""; Game1.playSound(good ? "bigDeSelect" : "smallSelect"); });
    }

    /// <summary>What changed after the audit: only what the player will feel tomorrow.</summary>
    private List<(string Text, bool Good)> Aftermath(string how, Chronicle verdict)
    {
        var list = new List<(string, bool)>(); var t = this.Tax;
        if (how == "clean") { if (this.Market.Badge) list.Add((T.Get("taxui.after.badge", new { day = T.Date(t.BadgeUntil) }), true)); list.Add((T.Get("taxui.after.brand"), true)); }
        else if (how != "crush") list.Add((T.Get("taxui.after." + how), how == "remarks")); // A rout has many lines even without the extra remark.
        foreach (string id in how == "crush" ? t.Seals.Where(this.Market.Down.ContainsKey) : Enumerable.Empty<string>()) list.Add((T.Get("taxui.after.sealed", new { what = id == "diner" ? T.Get("tax.target.diner") : T.Get($"plant.{id}.name"), day = T.Date(this.Market.Down[id]) }), false));
        if (how == "crush") list.Add((T.Get("taxui.after.shame"), false)); if (t.Debt > 0) list.Add((T.Get("taxui.after.debt", new { gold = T.Gold(t.Debt) }), false)); return list;
    }

    // ───── Face, speech, buttons ─────

    private string Say(string mood) { string key = $"inspector.say.{mood}.{(this.State.Day + this.poke) % 4}"; return T.Get(T.Has(key) ? key : $"inspector.say.{mood}.0"); }

    /// <summary>A portrait in a frame. Returns the frame's side. Click it and it'll say something else.</summary>
    private int DrawFace(SpriteBatch b, string mood, int x, int y, int k, Point mouse, int shake = 0)
    {
        int side = 64 * k + 16; var box = new Rectangle(x, y, side, side); if (box.Contains(mouse)) this.Menu.Tip(T.Get("inspector.title")); Ui.Fill(b, box, Ui.Ink); box.Inflate(-4, -4); Ui.Fill(b, box, Ui.Line); box.Inflate(-4, -4);
        var tint = mood is "suspicious" or "fine" ? new Color(250, 214, 160) : mood is "crush" ? new Color(236, 160, 130) : mood is "pleased" or "clean" ? new Color(214, 226, 168) : new Color(206, 214, 214); Ui.Fill(b, box, tint);
        TaxArt.Face(b, mood switch { "suspicious" or "fine" => 1, "pleased" or "clean" => 2, "crush" => 3, _ => 0 }, box, k, shake); if (mood is not ("clean" or "remarks" or "fine" or "crush")) this.Menu.Zone(box, () => { this.poke++; Game1.playSound("dialogueCharacter"); }); return side;
    }

    /// <summary>A line in a bubble with its tail toward the portrait: on the left, or on top if the portrait is higher.</summary>
    private void Bubble(SpriteBatch b, Rectangle r, string text, Point mouse, bool up = false)
    {
        var paper = new Color(255, 250, 234); void Round(Rectangle a, Color c) { Ui.Fill(b, a.X + 4, a.Y, a.Width - 8, a.Height, c); Ui.Fill(b, a.X, a.Y + 4, a.Width, a.Height - 8, c); }
        Round(r, Ui.Ink); var inner = r; inner.Inflate(-4, -4); Round(inner, paper); int from = up ? r.X + 60 : r.Y + Math.Min(40, r.Height / 2);
        for (int i = 0; i < 4; i++) { int d = i * 4, n = 24 - i * 6; if (up) { Ui.Fill(b, from + (24 - n) / 2 - 4, r.Y - d, n + 8, 4, Ui.Ink); Ui.Fill(b, from + (24 - n) / 2, r.Y - d, n, 4, paper); } else { Ui.Fill(b, r.X - d, from + (24 - n) / 2 - 4, 4, n + 8, Ui.Ink); Ui.Fill(b, r.X - d, from + (24 - n) / 2, 4, n, paper); } }
        this.Para(b, text, new Rectangle(r.X + 18, r.Y + 10, r.Width - 32, r.Height - 20), Ui.Ink, mouse);
    }

    private void Press(SpriteBatch b, string name, Rectangle r, string label, Point mouse, Action act, string? why = null, string? tip = null, bool sure = false)
    {
        this.Spots[name] = (r, why is null, Math.Min(1, (r.Width - 20) / Math.Max(1, Ui.Size(label).X)), why); this.Menu.Button(b, r, label, mouse, act, why is null, why ?? tip, confirm: sure ? "tax-" + name : null);
    }

    // Our own confirmation for cards and rows: the menu only has it for buttons.
    private string armed = ""; private double armedUntil;
    private bool Armed(string name) => this.armed == name && Now < this.armedUntil;
    /// <summary>The first click arms it, a second within four seconds does it.</summary>
    private bool Arm(string name) { bool ready = this.Armed(name); this.armed = ready ? "" : name; this.armedUntil = Now + 4; if (!ready) Game1.playSound("smallSelect"); return ready; }

    private static List<string> Lines(string text, float width) => Game1.parseText(Ui.Safe(Ui.Small, text), Ui.Small, (int)width).Split('\n').Select(l => l.Trim('\r', ' ')).ToList();
    /// <summary>The name mid-sentence: "she's looking at: the depot".</summary>
    private static string What(string target) { string s = T.Get(target == "" ? "taxui.target.none" : "tax.target." + target); return char.ToLower(s[0]) + s[1..]; }
    private static string Pct(double part) => $"{part * 100:0}%";
    private static string Signed(double d) => Math.Abs(d) < .5 ? "0" : d > 0 ? $"+{d:0}" : $"-{-d:0}";

    /// <summary>A paragraph fitted into a rectangle and centered vertically (or at the top): first slightly smaller, then with an ellipsis and the full text on hover.</summary>
    private void Para(SpriteBatch b, string text, Rectangle r, Color color, Point mouse, bool top = false)
    {
        foreach (float scale in new[] { 1f, .9f, .82f })
        {
            var all = Lines(text, r.Width / scale); float step = Line * scale; int fits = Math.Max(1, (int)((r.Height + 4) / step)); bool cut = all.Count > fits; if (cut && scale > .85f) continue;
            if (cut) { all = all.Take(fits).ToList(); all[^1] = all[^1].TrimEnd('.', ',', ' ') + "..."; if (r.Contains(mouse)) this.Menu.Tip(text); }
            float y = r.Y + (top ? 0 : Math.Max(0, (r.Height - all.Count * step) / 2)); foreach (string line in all) { Ui.Text(b, line, r.X, y, color, scale: scale); y += step; } return;
        }
    }

    private static void Head(SpriteBatch b, string text, int x, int y, int width, string? right = null, Color? color = null)
    {
        float w = right is null ? 0 : Ui.Size(right).X + 16; if (right != null) Ui.Right(b, right, x + width, y, color); Ui.Fit(b, text, x, y, width - w); Ui.Fill(b, x, y + 30, width, 4, Ui.Line);
    }
}

/// <summary>Tax office art: portrait, seal prints, forms and icons.</summary>
internal static class TaxArt
{
    private static Texture2D? faces, stamps, tape;
    private static Texture2D Paper => Game1.content.Load<Texture2D>("LooseSprites\\letterBG");
    public static readonly Dictionary<string, string> Targets = new() { ["depot"] = "(O)922", ["plants"] = "(O)112", ["diner"] = "(O)206", ["trades"] = "(O)102", ["family"] = "(O)458" };
    private static readonly Dictionary<string, string> Moves = new() { ["papers"] = "(O)79", ["tour"] = "(B)506", ["tea"] = "(O)608", ["expert"] = "(O)Book_PriceCatalogue", ["lawyer"] = "(H)1", ["confess"] = "(O)PotOfGold", ["snitch"] = "(O)444" };
    private static readonly Dictionary<string, (int Frame, Color Ink)> Stamps = new() { ["clean"] = (0, new(28, 108, 58)), ["remarks"] = (1, new(36, 74, 158)), ["fine"] = (2, new(190, 36, 44)), ["crush"] = (3, new(98, 16, 30)) };

    public static void Load(Exchange exchange)
    {
        if (faces != null || exchange.Host is not { } host) return; var files = host.Mod.Helper.ModContent;
        faces = files.Load<Texture2D>("assets/inspector/portraits.png"); stamps = files.Load<Texture2D>("assets/inspector/stamps.png"); tape = files.Load<Texture2D>("assets/inspector/tape.png");
    }

    public static void Face(SpriteBatch b, int mood, Rectangle box, int k, int shake) =>
        b.Draw(faces, new Vector2(box.X + (shake > 0 ? Game1.random.Next(-shake, shake + 1) : 0), box.Y), new Rectangle(mood * 64, 0, 64, 64), Color.White, 0, Vector2.Zero, k, SpriteEffects.None, .87f);

    /// <summary>A stamp print, slightly crooked, as if by hand. The word is printed from below: the artist left room for it, and the game's language varies.</summary>
    public static void Stamp(SpriteBatch b, string verdict, Vector2 center, float scale, float alpha, float turn = -.12f)
    {
        var (frame, ink) = Stamps[verdict]; b.Draw(stamps, center, new Rectangle(frame * 48, 0, 48, 32), Color.White * alpha, turn, new Vector2(24, 16), scale, SpriteEffects.None, .9f); if (scale < 4) return;
        string text = Ui.Safe(Ui.Small, T.Get("tax.verdict." + verdict).ToUpper()); var size = Ui.Small.MeasureString(text); float fit = Math.Min(35 * scale / size.X, 8.5f * scale / 24); var down = new Vector2(-(float)Math.Sin(turn), (float)Math.Cos(turn)) * (verdict == "fine" ? 9.6f : 8.6f) * scale; // On the fine there's a circle with a star above the word: move down so it isn't touched.
        b.DrawString(Ui.Small, text, center + down, ink * alpha, turn, size / 2, fit, SpriteEffects.None, .9f);
    }

    /// <summary>A tape with sealing wax across what's sealed: the seal in the center, the ends cut to width.</summary>
    public static void Tape(SpriteBatch b, Rectangle r, int k)
    {
        int mid = 32 * k, x = r.Center.X - mid / 2; for (int left = x - 8 * k; left > r.X - 8 * k; left -= 8 * k) { int cut = Math.Max(0, (r.X - left + k - 1) / k); b.Draw(tape, new Vector2(left + cut * k, r.Y), new Rectangle(cut, 0, 8 - cut, 16), Color.White, 0, Vector2.Zero, k, SpriteEffects.None, .89f); int right = 2 * r.Center.X - left - 8 * k; b.Draw(tape, new Vector2(right, r.Y), new Rectangle(24, 0, 8 - cut, 16), Color.White, 0, Vector2.Zero, k, SpriteEffects.None, .89f); }
        b.Draw(tape, new Vector2(x, r.Y), null, Color.White, 0, Vector2.Zero, k, SpriteEffects.None, .89f);
    }

    /// <summary>Parchment from the game's own letters. The middle is filled evenly: a stretched tile leaves a pale blotch on the sheet.</summary>
    public static void Sheet(SpriteBatch b, Rectangle r)
    {
        IClickableMenu.drawTextureBox(b, Paper, new Rectangle(0, 180, 24, 24), r.X, r.Y, r.Width, r.Height, Color.White, 4f, false);
        if (sheet == default) { var one = new Color[1]; Paper.GetData(0, new Rectangle(8, 188, 1, 1), one, 0, 1); sheet = one[0]; } r.Inflate(-32, -32); Ui.Fill(b, r, sheet);
    }
    private static Color sheet;

    /// <summary>An official form: a white sheet with a colored spine and a folded corner.</summary>
    public static void Form(SpriteBatch b, Rectangle r, Color color)
    {
        const int fold = 20; Ui.Fill(b, r.X + 6, r.Y + 6, r.Width, r.Height, Color.Black * .15f); Ui.Fill(b, r.X, r.Y, r.Width - fold, r.Height, Ui.Ink); Ui.Fill(b, r.X, r.Y + fold, r.Width, r.Height - fold, Ui.Ink); var paper = new Color(255, 250, 234);
        Ui.Fill(b, r.X + 4, r.Y + 4, r.Width - fold - 4, r.Height - 8, paper); Ui.Fill(b, r.X + 4, r.Y + fold, r.Width - 8, r.Height - fold - 4, paper); Ui.Fill(b, r.X + 4, r.Y + 4, r.Width - fold - 4, 6, color);
        for (int i = 0; i < fold / 4; i++) { Ui.Fill(b, r.Right - fold, r.Y + i * 4, 4 + i * 4, 4, new Color(226, 206, 166)); Ui.Fill(b, r.Right - fold + 4 * i, r.Y + i * 4, 4, 4, Ui.Ink); } Ui.Fill(b, r.Right - fold - 4, r.Y, 4, fold, Ui.Ink); Ui.Fill(b, r.Right - fold - 4, r.Y + fold, fold + 4, 4, Ui.Ink);
    }

    /// <summary>The magnifying glass is the game's own inspect cursor.</summary>
    public static void Lens(SpriteBatch b, int x, int y, int k) => b.Draw(Game1.mouseCursors, new Vector2(x, y), new Rectangle(80, 0, 13, 13), Color.White, 0, Vector2.Zero, k, SpriteEffects.None, .88f);

    /// <summary>An item icon scaled by a whole factor so the pixels don't blur.</summary>
    public static void Icon(SpriteBatch b, string id, int x, int y, int size, float alpha = 1)
    {
        var data = ItemRegistry.GetDataOrErrorItem(id); var src = data.GetSourceRect(); int k = Math.Max(1, (size + 12) / Math.Max(src.Width, src.Height)); Put(b, data.GetTexture(), src, x + (size - src.Width * k) / 2, y + (size - src.Height * k) / 2, k, alpha);
    }
    private static void Put(SpriteBatch b, Texture2D sheet, Rectangle src, int x, int y, int k, float alpha)
    {
        b.Draw(sheet, new Vector2(x - k, y + k), src, Color.Black * .25f * alpha, 0, Vector2.Zero, k, SpriteEffects.None, .85f); b.Draw(sheet, new Vector2(x, y), src, Color.White * alpha, 0, Vector2.Zero, k, SpriteEffects.None, .86f);
    }

    public static void Move(SpriteBatch b, string id, int x, int y, int size, float alpha = 1)
    {
        if (id != "bribe") { Icon(b, Moves[id], x, y, size, alpha); return; }
        int k = Math.Max(1, size / 16); Put(b, Game1.mouseCursors, new Rectangle(189, 423, 15, 13), x, y + k, k, alpha); Put(b, Game1.mouseCursors, new Rectangle(193, 373, 9, 10), x + 7 * k, y + 6 * k, k, alpha); // An envelope with a coin sticking out.
    }
}
