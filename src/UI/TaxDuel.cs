using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>An audit as a duel: instead of health the inspector has the case he's built, the player has eight moves, one a day.</summary>
internal sealed partial class TaxPage
{
    // The last hit: the bar catches up to the new value with a delay, so it can be seen.
    private double hitAt = -99, hitFrom; private bool greeted; private string aimed = "", hovered = "";
    private readonly List<(double At, string Cue)> cues = new();
    private static readonly Dictionary<string, string> Sounds = new() { ["papers"] = "shwip", ["tour"] = "doorOpen", ["tea"] = "sipTea", ["expert"] = "book_read", ["lawyer"] = "parry", ["confess"] = "purchaseClick", ["snitch"] = "crow", ["bribe"] = "coin" };

    private void PlayCues() { foreach (var c in this.cues.Where(c => c.At <= Now).ToList()) { Game1.playSound(c.Cue); this.cues.Remove(c); } }
    private static Color Shade(double strength) => strength <= 15 ? Green : strength <= 40 ? Yellow : strength <= 70 ? Orange : Red;
    private AuditTurn? Today(AuditState a) => a.Turns.LastOrDefault(t => t.Move != "" && t.Day == this.State.Day);

    private void DrawDuel(SpriteBatch b, AuditState a, Rectangle area, int room, Point mouse)
    {
        // Screen opened in the morning: show how much fatter the case got overnight.
        if (!this.greeted) { this.greeted = true; if (a.Turns.LastOrDefault() is { Move: "" } night) { this.hitAt = Now; this.hitFrom = Math.Max(0, a.Case - night.Delta); } }
        int half = area.Width * 495 / 1000, foot = 42; var left = new Rectangle(area.X, area.Y, half, area.Height - foot - 8); var right = new Rectangle(area.X + half + 26, area.Y, area.Width - half - 26, left.Height);
        Ui.Fill(b, right.X - 15, area.Y, 4, left.Height, Ui.Line); string aim = this.aimed; this.hovered = "";
        if (this.picking && !a.Moved) this.DrawFirms(b, right, room, true, mouse); else this.DrawMoves(b, a, right, room, mouse);
        this.DrawFoe(b, a, left, aim, mouse); this.aimed = this.hovered; this.DrawTurns(b, a, new Rectangle(area.X, area.Bottom - foot, area.Width, foot), mouse);
    }

    // ───── Inspector and case ─────

    private void DrawFoe(SpriteBatch b, AuditState a, Rectangle r, string aim, Point mouse)
    {
        var turn = this.Today(a); double since = Now - this.hitAt; int number = Math.Min(TaxCatalog.Days, this.State.Day - a.Start + 1), y = r.Y;
        string mood = turn is null ? a.Case > 40 ? "suspicious" : "calm" : turn.Good ? "pleased" : turn.Move == "bribe" ? "crush" : "suspicious";
        Ui.Title(b, T.Get("inspector.name"), r.X, y, r.Width - 124); Ui.Right(b, T.Get("taxui.day", new { n = number, all = TaxCatalog.Days }), r.Right, y + 9, Ui.Soft); y += 46;
        int k = Math.Clamp((r.Height - 46 - 88 - 84 - 32) / 64, 2, 4), box = 64 * k + 16, spare = r.Height - 46 - box - 88, cell = Math.Clamp(spare - 16, 80, 128), gap = Math.Max(4, (spare - cell) / 2);
        this.DrawFace(b, mood, r.X, y, k, mouse, turn is { Good: true } && since is > .2 and < .6 ? k : 0); int x = r.X + box + 24, w = r.Right - x;
        string key = turn is null ? "" : $"inspector.on.{turn.Move}.{(turn.Good ? "good" : "bad")}.{(this.State.Day + a.Turns.Count) % 2}"; string words = turn != null && this.poke == 0 && T.Has(key) ? T.Get(key) : this.Say(mood == "crush" ? "suspicious" : mood);
        this.Bubble(b, new Rectangle(x, y, w, box - 92), words, mouse); this.DrawOutlook(b, a, new Rectangle(x, y + box - 82, w, 82), mouse); y += box + gap;
        this.DrawCase(b, a, new Rectangle(r.X, y, r.Width, 88), aim, mouse); y += 88 + gap; this.DrawDays(b, a, new Rectangle(r.X, y, r.Width, cell), mouse);
    }

    /// <summary>How it will end if the case stays as it is.</summary>
    private void DrawOutlook(SpriteBatch b, AuditState a, Rectangle r, Point mouse)
    {
        string verdict = this.Market.Verdict(a.Case); int fine = this.Market.FineFor(verdict); Ui.Fill(b, r, Color.White * .28f); Ui.Fill(b, r.X, r.Y, 6, r.Height, Shade(a.Case)); TaxArt.Stamp(b, verdict, new Vector2(r.X + 66, r.Center.Y), 2, 1);
        int x = r.X + 126, w = r.Right - x - 8; float small = Math.Min(.85f, w / Ui.Size(T.Get("taxui.now")).X); Ui.Text(b, T.Get("taxui.now"), x, r.Y + 6, Ui.Soft, scale: small); Ui.Fit(b, T.Get("tax.verdict." + verdict), x, r.Y + 27, w, verdict == "clean" ? Ui.Up : verdict == "remarks" ? Ui.Gold : Ui.Down); Ui.Fit(b, fine > 0 ? T.Get("taxui.pay", new { gold = T.Gold(fine) }) : T.Get("taxui.pay.none"), x, r.Y + 52, w);
        if (r.Contains(mouse)) this.Menu.Tip(T.Get($"taxui.verdict.{verdict}.tip"));
    }

    /// <summary>This boss's health bar: four verdicts, a lagging trail of the hit and a preview of the move under the cursor.</summary>
    private void DrawCase(SpriteBatch b, AuditState a, Rectangle r, string aim, Point mouse)
    {
        double since = Now - this.hitAt, ease = Math.Clamp((since - .25) / .8, 0, 1); ease = 1 - Math.Pow(1 - ease, 3); double shown = this.hitFrom + (a.Case - this.hitFrom) * (this.hitAt < 0 ? 1 : ease); if (since > 1.1) shown = a.Case;
        Ui.Text(b, T.Get("taxui.case"), r.X, r.Y, Ui.Soft); Ui.Right(b, T.Get("taxui.of", new { n = $"{shown:0}" }), r.Right, r.Y);
        var bar = new Rectangle(r.X, r.Y + 29, r.Width, 34); Ui.Fill(b, bar, Ui.Ink); bar.Inflate(-4, -4); int X(double v) => bar.X + (int)(bar.Width * Math.Clamp(v, 0, 100) / 100); bool canClean = this.Market.Verdict(0) == "clean";
        var zones = new[] { ("clean", 0, 15), ("remarks", 15, 40), ("fine", 40, 70), ("crush", 70, 100) }; string now = this.Market.Verdict(a.Case);
        foreach (var (_, from, to) in zones) Ui.Fill(b, X(from), bar.Y, X(to) - X(from), bar.Height, Color.Lerp(Ui.Paper, Shade(to), .3f));
        double low = Math.Min(shown, a.Case), high = Math.Max(shown, a.Case); Ui.Fill(b, bar.X, bar.Y, X(low) - bar.X, bar.Height, Shade(a.Case)); Ui.Fill(b, bar.X, bar.Y, X(low) - bar.X, 6, Color.White * .35f); Ui.Fill(b, bar.X, bar.Bottom - 6, X(low) - bar.X, 6, Color.Black * .12f);
        if (high - low > .1) Ui.Fill(b, X(low), bar.Y, X(high) - X(low), bar.Height, a.Case < shown ? Color.White : Ui.Down);
        else if (aim != "" && !a.Moved) { double to = Math.Max(0, a.Case - this.Market.MoveForce(aim)); Ui.Fill(b, X(to), bar.Y, X(a.Case) - X(to), bar.Height, Color.White * (float)(.45 + .25 * Math.Sin(Now * 7))); }
        foreach (int mark in new[] { 15, 40, 70 }) Ui.Fill(b, X(mark) - 2, bar.Y - 4, 4, bar.Height + 12, Ui.Ink);
        foreach (var (id, from, to) in zones)
        {
            int cx = (X(from) + X(to)) / 2, width = X(to) - X(from) - 8; bool on = id == now || (id == "remarks" && now == "remarks"), off = id == "clean" && !canClean; string label = T.Get("tax.verdict." + id); float scale = Math.Min(.8f, width / Math.Max(1, Ui.Size(label).X)); Ui.Center(b, label, cx, bar.Bottom + 8, off ? Ui.Soft * .5f : on ? Ui.Ink : Ui.Soft, scale: scale); if (off) Ui.Fill(b, cx - Ui.Size(label).X * scale / 2, bar.Bottom + 20, Ui.Size(label).X * scale, 2, Ui.Soft);
            if (new Rectangle(X(from), r.Y + 26, X(to) - X(from), r.Height - 26).Contains(mouse)) this.Menu.Tip($"{label}: {from}-{to}. " + (off ? T.Get("taxui.noclean") : T.Get("taxui.zone", new { gold = T.Gold(this.Market.FineFor(id)) }) + " " + T.Get($"taxui.verdict.{id}.tip")));
        }
        if (new Rectangle(r.X, r.Y, r.Width, 26).Contains(mouse)) this.Menu.Tip(T.Get("taxui.case.tip"));
        if (since is < 0 or > 1.8) return; double change = a.Case - this.hitFrom; if (Math.Abs(change) < .5) return; float up = (float)Math.Min(1, since / .5), fade = (float)Math.Clamp((1.8 - since) / .5, 0, 1); // Sheets fly off the case, a tag with the number sits over the bar.
        for (int i = 0; i < 14 && change < 0; i++)
        {
            double t = since - .2 - i * .03; if (t is < 0 or > 1.3) continue; float vx = -230 + i * 101 % 460, vy = -250 - i * 53 % 190; var at = new Vector2(X(a.Case) + (float)(vx * t), bar.Center.Y + (float)(vy * t + 460 * t * t)); float turn = (float)(t * (i % 2 == 0 ? 5 : -4) + i), alpha = (float)Math.Clamp((1.3 - t) * 3, 0, 1);
            b.Draw(Game1.staminaRect, at, null, Ui.Ink * alpha, turn, new Vector2(.5f), new Vector2(20, 26), SpriteEffects.None, .9f); b.Draw(Game1.staminaRect, at, null, new Color(255, 250, 234) * alpha, turn, new Vector2(.5f), new Vector2(14, 20), SpriteEffects.None, .9f);
        }
        string hit = Signed(change); int hw = (int)(Ui.Size(hit, Ui.Big).X * 1.3f) + 26; var tag = new Rectangle(Math.Clamp(X(a.Case), bar.X + hw / 2, bar.Right - hw / 2) - hw / 2, (int)(bar.Y - 26 - 30 * up), hw, 46); var tint = change < 0 ? Ui.Up : Ui.Down;
        Ui.Fill(b, tag, tint * fade); tag.Inflate(-4, -4); Ui.Fill(b, tag, new Color(255, 250, 234) * fade); if (fade > .5f) Ui.Center(b, hit, tag.Center.X, tag.Y - 1, tint, Ui.Big, 1.3f);
    }

    // ───── Five days ─────

    private void DrawDays(SpriteBatch b, AuditState a, Rectangle r, Point mouse)
    {
        int today = this.State.Day;
        for (int i = 0; i < TaxCatalog.Days; i++)
        {
            int day = a.Start + i, x = r.X + r.Width * i / TaxCatalog.Days, w = r.X + r.Width * (i + 1) / TaxCatalog.Days - x - (i < TaxCatalog.Days - 1 ? 6 : 0); var c = new Rectangle(x, r.Y, w, r.Height); bool past = day < today, now = day == today;
            string target = now ? a.Target : day == today + 1 ? a.Next : past ? a.Turns.FirstOrDefault(t => t.Move == "" && t.Day == day + 1)?.Target ?? "" : ""; bool shut = now && target is "depot" or "plants" or "diner";
            Ui.Fill(b, c, now ? Ui.Down : Ui.Line); var inner = c; inner.Inflate(now ? -4 : -2, now ? -4 : -2); Ui.Fill(b, inner, past ? new Color(226, 200, 160) : now ? new Color(255, 236, 170) : target != "" ? new Color(255, 230, 186) : new Color(248, 220, 172));
            bool tall = c.Height >= 110; string name = now ? T.Get("taxui.today") : day == today + 1 ? T.Get("taxui.tomorrow") : T.Get("taxui.day.short", new { n = i + 1 }); Ui.Text(b, name, c.X + 8, c.Y + 5, now ? Ui.Down : past ? Ui.Soft : Ui.Ink, scale: Math.Min(.78f, (w - 16) / Ui.Size(name).X)); int size = tall ? 48 : 32, iy = tall ? c.Y + (c.Height - size) / 2 - 4 : c.Y + 28;
            if (target == "") Ui.Center(b, "?", c.Center.X, c.Center.Y - 14, Ui.Soft * .6f, Ui.Big); else TaxArt.Icon(b, TaxArt.Targets[target], c.Center.X - size / 2, iy, size, past ? .55f : 1);
            if (past) { double sum = a.Turns.Where(t => (t.Move != "" && t.Day == day) || (t.Move == "" && t.Day == day + 1)).Sum(t => t.Delta); Ui.Right(b, Signed(sum), c.Right - 8, c.Y + 4, sum < 0 ? Ui.Up : Ui.Down, scale: .75f); }
            string label = target == "" ? "" : Brief("tax.target." + target, target); float scale = Math.Min(.8f, (w - 18) / Math.Max(1, Ui.Size(label).X)); // On a narrow screen the strip goes where the caption was: what exactly is sealed is said in the moves header.
            if (shut) TaxArt.Tape(b, new Rectangle(c.X + 4, tall ? iy + size - 20 : c.Bottom - 34, c.Width - 8, 32), 2); if (label != "" && (tall || !shut)) Ui.Center(b, label, c.Center.X, c.Bottom - 28, shut ? Ui.Down : past ? Ui.Soft : Ui.Ink, scale: scale);
            if (!c.Contains(mouse)) continue; string tip = T.Date(day); if (target != "") tip += ": " + What(target) + (now && a.Plant != "" ? $" ({T.Get($"plant.{a.Plant}.name")})" : ""); this.Menu.Tip(tip + "\n" + Wrapped(T.Get(now ? "taxui.look." + (target == "" ? "trades" : target) : past ? "taxui.look.past" : target != "" ? "taxui.look.next" : "taxui.look.unknown")));
        }
    }
    private static string Wrapped(string text) => string.Join("\n", Lines(text, 420));

    // ───── Moves ─────

    private void DrawMoves(SpriteBatch b, AuditState a, Rectangle r, int room, Point mouse)
    {
        Head(b, a.Moved ? "" : T.Get("taxui.turn", new { what = What(a.Target) }), r.X, r.Y, r.Width - room); if (a.Moved) Ui.Fit(b, T.Get("taxui.turn.done"), r.X, r.Y, r.Width - room, Ui.Up); int top = r.Y + 42, w = (r.Width - 8) / 2, h = (r.Bottom - top - 3 * 6) / 4;
        for (int i = 0; i < TaxCatalog.Moves.Length; i++) this.DrawMove(b, a, TaxCatalog.Moves[i], new Rectangle(r.X + i % 2 * (w + 8), top + i / 2 * (h + 6), w, h), mouse);
    }

    private void DrawMove(SpriteBatch b, AuditState a, AuditMove m, Rectangle r, Point mouse)
    {
        string id = m.Id; int cost = this.Market.MoveCost(id), left = this.Market.MovesLeft(id); double risk = this.Market.MoveRisk(id), force = this.Market.MoveForce(id); bool strong = m.Best.Contains(a.Target), weak = m.Worst.Contains(a.Target), hover = r.Contains(mouse); var today = this.Today(a); bool played = today?.Move == id;
        string? why = a.Moved ? T.Get("taxui.why.moved") : left <= 0 ? T.Get(id == "confess" && !a.Used.ContainsKey(id) ? "taxui.why.nothing" : "taxui.why.used") : Game1.player.Money < cost ? T.Get("no-money") : null;
        bool sure = id != "snitch" && (cost > 0 || risk > 0), asks = why is null && sure && this.Armed("move-" + id); if (hover && why is null) this.hovered = id;
        Ui.Fill(b, r, played ? today!.Good ? Ui.Up : Ui.Down : asks ? Ui.Down : hover && why is null ? Ui.Ink : Ui.Line); var inner = r; inner.Inflate(-4, -4); Ui.Fill(b, inner, played ? today!.Good ? new Color(222, 236, 172) : new Color(255, 208, 176) : why != null ? new Color(236, 206, 158) : asks ? new Color(255, 200, 140) : hover ? new Color(255, 250, 230) : strong ? new Color(236, 240, 184) : weak ? new Color(246, 222, 186) : new Color(255, 238, 200));
        if (why is null) { Ui.Fill(b, inner.X, inner.Y, inner.Width, 4, Color.White * .5f); Ui.Fill(b, inner.X, inner.Bottom - 4, inner.Width, 4, Ui.Line * .5f); } float fade = why is null || played ? 1 : .45f; Color Ink(Color c) => why is null || played ? c : Color.Lerp(c, new Color(200, 160, 116), .6f);
        int icon = r.Height >= 124 ? 64 : 48, x = r.X + 8 + icon + 10, w = r.Right - 10 - x, step = r.Height >= 124 ? 32 : 27, y = r.Y + (r.Height - 3 * step) / 2 + (step - 27) / 2; TaxArt.Move(b, id, r.X + 8, r.Y + (strong || weak ? 10 : (r.Height - icon) / 2), icon, fade);
        if (strong || weak) { string tag = T.Get(strong ? "taxui.strong" : "taxui.weak"); float s = Math.Min(.75f, (icon + 14) / Ui.Size(tag).X); Ui.Center(b, tag, r.X + 8 + icon / 2, r.Y + 10 + icon + (r.Height - 20 - icon - 20) / 2, Ink(strong ? Ui.Up : Ui.Down), scale: s); }
        string title = Brief($"tax.move.{id}.name", id); float full = w / Ui.Size(title).X; if (full >= .72f) Ui.Text(b, title, x, y + (1 - Math.Min(1, full)) * 14, Ink(Ui.Ink), scale: Math.Min(1, full)); else Ui.Fit(b, title, x, y, w, Ink(Ui.Ink)); y += step;
        if (asks) { Ui.Fit(b, T.Get("taxui.sure"), x, y, w, Ui.Down); }
        else if (played) Ui.Fit(b, T.Get("taxui.played", new { n = Signed(today!.Delta) }), x, y, w, today.Good ? Ui.Up : Ui.Down);
        else { string price = cost > 0 ? T.Gold(cost) : T.Get("taxui.free"); Ui.Text(b, T.Get("taxui.force", new { n = $"{force:0}" }), x, y, Ink(strong ? Ui.Up : weak ? Ui.Down : Ui.Ink), scale: .9f); Ui.Right(b, price, r.Right - 12, y, Ink(Game1.player.Money < cost ? Ui.Down : cost > 0 ? Ui.Gold : Ui.Up), scale: .9f); }
        y += step; string word = played ? T.Get(today!.Good ? "taxui.played.good" : "taxui.played.bad") : left <= 0 ? T.Get(id == "confess" && !a.Used.ContainsKey(id) ? "taxui.why.nothing" : "taxui.why.used") : risk > 0 ? T.Get("taxui.risk", new { pct = Pct(risk) }) : T.Get("taxui.risk.none"), rest = left > 0 && !played ? T.Get("taxui.left", new { n = left }) : ""; float rw = rest == "" ? 0 : Ui.Size(rest).X * .8f + 8;
        Ui.Text(b, word, x, y + 2, Ink(played ? Ui.Soft : left > 0 && risk > 0 ? Ui.Down : Ui.Soft), scale: Math.Min(.8f, (w - rw) / Math.Max(1, Ui.Size(word).X))); if (rest != "") Ui.Right(b, rest, r.Right - 12, y + 2, Ink(Ui.Soft), scale: .8f);
        if (hover) this.Menu.Tip(this.About(a, m, cost, force, risk, strong, weak, why));
        this.Spots["move-" + id] = (r, why is null, 1, why); if (why != null) return;
        this.Menu.Zone(r, () =>
        {
            if (id == "snitch") { this.picking = true; Game1.playSound("smallSelect"); }
            else if (!sure || this.Arm("move-" + id)) this.Play(id); // Ask again for paid and risky ones: there's one move for the whole day.
        });
    }

    /// <summary>A short name for a cramped card, the full one stays in the tooltip.</summary>
    private static string Brief(string key, string id) => T.Has("taxui.short." + id) ? T.Get("taxui.short." + id) : T.Get(key);

    private string About(AuditState a, AuditMove m, int cost, double force, double risk, bool strong, bool weak, string? why)
    {
        var parts = new List<string> { T.Get($"tax.move.{m.Id}.name"), Wrapped(T.Get($"tax.move.{m.Id}.about")) }; if (why != null) parts.Add(Wrapped(why)); string at = What(a.Target);
        if (strong || weak) parts.Add(Wrapped(T.Get(strong ? "taxui.strong.tip" : "taxui.weak.tip", new { what = at, n = $"{m.Force:0}" })));
        if (!a.Moved && this.Market.MovesLeft(m.Id) > 0) parts.Add(Wrapped(T.Get("taxui.will", new { n = $"{Math.Max(0, a.Case - force):0}", now = $"{a.Case:0}" }))); if (risk > 0) parts.Add(Wrapped(T.Get("taxui.risk." + m.Id, new { pct = Pct(risk) }))); return string.Join("\n", parts);
    }

    private void Play(string id, string firm = "")
    {
        double before = this.Tax.Audit?.Case ?? 0; this.Exchange.Do<(int Cost, bool Good)?>(nameof(Market.Answer), got =>
        {
            if (got is not { } r) { Game1.playSound("cancel"); return; }
            this.picking = false; this.poke = 0; this.hitAt = Now; this.hitFrom = before;
            Game1.playSound(Sounds[id]); this.cues.Add((Now + .25, r.Good ? "hammer" : "thunder_small")); if (r.Good) this.cues.Add((Now + .4, "leafrustle"));
        }, id, firm);
    }

    // ───── Move history ─────

    private void DrawTurns(SpriteBatch b, AuditState a, Rectangle r, Point mouse)
    {
        Ui.Fill(b, r, Color.White * .28f); string name = T.Get("taxui.turns"); int x = r.X + 12, y = r.Center.Y - 14; Ui.Text(b, name, x, y, Ui.Soft); x += (int)Ui.Size(name).X + 16; if (a.Turns.Count == 0) { Ui.Fit(b, T.Get("taxui.turns.none"), x, y, r.Right - x - 8); return; }
        int w = Math.Min(108, (r.Right - 8 - x) / Math.Max(9, a.Turns.Count));
        foreach (var t in a.Turns)
        {
            var c = new Rectangle(x, r.Y + 5, w - 6, r.Height - 10); bool mine = t.Move != ""; Ui.Fill(b, c, !mine ? new Color(240, 206, 160) : t.Good ? new Color(214, 232, 160) : new Color(255, 196, 160)); Ui.Fill(b, c.X, c.Bottom - 3, c.Width, 3, !mine ? Ui.Line : t.Good ? Ui.Up : Ui.Down);
            if (mine) TaxArt.Move(b, t.Move, c.X + 4, c.Y, 32); else TaxArt.Lens(b, c.X + 7, c.Y + 3, 2); Ui.Right(b, Signed(t.Delta), c.Right - 6, c.Y + 3, t.Delta < 0 ? Ui.Up : Ui.Down, scale: .9f);
            if (c.Contains(mouse)) this.Menu.Tip($"{T.Date(t.Day)}\n" + Wrapped(mine ? T.Get(t.Good ? "taxui.turn.good" : "taxui.turn.bad", new { move = T.Get($"tax.move.{t.Move}.name"), what = What(t.Target), firm = t.Firm == "" ? "" : T.Firm(t.Firm) }) : T.Get("taxui.turn.hers", new { what = What(t.Target) }))); x += w;
        }
    }
}
