using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>The lull between chapters (seals, what's ahead, what to fight off) and the chronicle.</summary>
internal sealed partial class SagaPage
{
    /// <summary>Record of encounters; drawing must not create empty ones in the save.</summary>
    private BossRecord Met(string boss) => this.Saga.Records.GetValueOrDefault(boss) ?? Stranger;
    private static readonly BossRecord Stranger = new();

    private void DrawPeace(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .6), gap = 14; var left = new Rectangle(area.X, area.Y, split - 16, area.Height); Head(b, T.Get("saga.seals"), left.X, left.Y, left.Width, $"{this.Saga.Seals.Count} / 4", Ui.Gold);
        int y = left.Y + 44, room = left.Bottom - y - gap, low = Math.Max(152, room - 292), high = room - low; this.DrawSeals(b, new Rectangle(left.X, y, left.Width, high), mouse); y += high + gap; this.DrawTreasurer(b, new Rectangle(left.X, y, left.Width, low), mouse);
        this.DrawAhead(b, new Rectangle(area.X + split + 4, area.Y, area.Width - split - 4, area.Height), mouse);
    }

    /// <summary>Four slots for seals: collected ones glow, the rest wait for their season.</summary>
    private void DrawSeals(SpriteBatch b, Rectangle area, Point mouse)
    {
        var four = SagaCatalog.Bosses.Where(d => d.Season >= 0).ToList(); int w = (area.Width - 30) / 4, x = area.X;
        foreach (var def in four)
        {
            bool have = this.Saga.Seals.Contains(def.Id), now = Market.SeasonOf(this.State.Day) == def.Season; var record = this.Met(def.Id); var r = new Rectangle(x, area.Y, w, area.Height); Ui.Row(b, r, have ? new Color(255, 226, 130) : now ? new Color(255, 240, 215) : new Color(214, 188, 158));
            int size = r.Width >= 152 && r.Height >= 236 ? 2 : 1, px = r.Center.X - 32 * size, py = r.Y + 48; Ui.Center(b, T.Get("season." + def.Season), r.Center.X, r.Y + 14, now ? Ui.Down : Ui.Soft); if (have) { Ui.Fill(b, px - 6, py - 6, 64 * size + 12, 64 * size + 12, Ui.Gold); Ui.Fill(b, px - 2, py - 2, 64 * size + 4, 64 * size + 4, new Color(255, 246, 190)); } else Ui.Fill(b, px - 4, py - 4, 64 * size + 8, 64 * size + 8, new Color(150, 108, 76));
            SagaArt.Boss(b, this.Exchange, def.Id, px, py, size, have ? Color.White : record.Met > 0 ? new Color(150, 130, 120) : new Color(40, 24, 24)); int ty = py + 64 * size + 10; foreach (string part in Game1.parseText(T.Boss(def.Id), Ui.Small, r.Width - 20).Split('\n')) { Ui.Center(b, part.Trim(), r.Center.X, ty, have || now ? Ui.Ink : Ui.Soft); ty += Line; }
            Ui.Center(b, T.Get(have ? "saga.seal.have" : record.Met > 0 ? "saga.seal.met" : "saga.seal.wait"), r.Center.X, ty + 2, have ? Ui.Up : Ui.Soft, scale: .85f); if (r.Contains(mouse)) this.Menu.Tip($"{T.Boss(def.Id)} - {T.Get($"boss.{def.Id}.title")}\n{T.Get("saga.aim")}: {SagaArt.Name(def.Threat)}\n{T.Get("saga.lair", new { place = T.Lair(def.Id) })}" + (record.Met > 0 ? "\n" + T.Get("saga.record", new { met = record.Met, slain = record.Slain, stood = record.Stood, paid = record.Paid }) : "")); x += w + 10;
        }
    }

    private void DrawTreasurer(SpriteBatch b, Rectangle r, Point mouse)
    {
        string end = this.Saga.Ending, last = SagaCatalog.Last; int seals = this.Saga.Seals.Count; bool awake = seals >= 4 && end == ""; Ui.Row(b, r, end != "" ? new Color(255, 226, 130) : awake ? new Color(255, 200, 160) : new Color(232, 206, 174)); int y = r.Y + 12;
        int py = r.Center.Y - 64; Ui.Fill(b, r.X + 16, py - 2, 132, 132, end != "" ? Ui.Gold : new Color(150, 108, 76)); SagaArt.Boss(b, this.Exchange, last, r.X + 18, py, 2, end != "" || awake ? Color.White : this.Met(last).Met > 0 ? new Color(150, 130, 120) : new Color(40, 24, 24)); int x = r.X + 164, w = r.Right - 20 - x;
        Ui.Fit(b, T.Boss(last), x, y, w); y += 32; y += this.Para(b, end != "" ? T.Get("saga.ending." + end) : awake ? T.Get("saga.last.awake") : T.Get("saga.last.sleeps", new { n = 4 - seals }), x, y, w, (r.Bottom - 14 - y) / Line, mouse, Ui.Ink) + 6; this.Para(b, T.Get($"boss.{last}.about"), x, y, w, (r.Bottom - 14 - y) / Line, mouse, Ui.Soft);
    }

    private void DrawAhead(SpriteBatch b, Rectangle area, Point mouse)
    {
        int y = area.Y; Head(b, T.Get("saga.ahead"), area.X, y, area.Width); y += 42; int day = this.State.Day, season = day / 28, index = day % 28; bool here = index < 10 && this.Saga.DecidedSeason != season;
        string text = this.Exchange.Host?.Mod.Config.Threats <= 0 ? T.Get("saga.ahead.off") : !this.Market.Noticed ? T.Get("saga.ahead.small") : T.Get(here ? "saga.ahead.now" : "saga.ahead.next", new { season = T.Get("season." + Market.SeasonOf(here ? day : day + 28)).ToLower(), who = T.Boss(this.NextBoss(here ? day : day + 28)) });
        y += this.Para(b, text, area.X, y, area.Width, 5, mouse) + 12;
        var down = this.Market.Down.Where(d => d.Value > day && !this.Market.Tax.Seals.Contains(d.Key)).ToList(); if (down.Count > 0) { this.Fact(b, T.Get("saga.repair", new { n = down.Count }), T.Get("saga.repair.until", new { days = T.Days(down.Max(d => d.Value) - day) }), new Rectangle(area.X, y, area.Width, 30), mouse, Ui.Down); y += 40; }

        var loot = SagaCatalog.Bosses.Select(d => (d.Id, Hoard: this.Market.HoardOf(this.Met(d.Id)))).Where(l => this.HoardValue(l.Hoard) > 0).ToList(); bool fresh = loot.Count == 0 && this.Market.Chronicle.Count == 0; if (!fresh) { Head(b, T.Get("saga.loot"), area.X, y, area.Width); y += 42; }
        if (loot.Count == 0 && !fresh) y += this.Para(b, T.Get("saga.loot.none"), area.X, y, area.Width, 2, mouse, Ui.Soft) + 12;
        foreach (var (id, hoard) in loot)
        {
            if (y + 76 > area.Bottom - 70) break; var r = new Rectangle(area.X, y, area.Width, 72); Ui.Fill(b, r, Color.White * .3f); SagaArt.Boss(b, this.Exchange, id, r.X + 4, r.Y + 4, 1); Ui.Fit(b, T.Boss(id), r.X + 78, r.Y + 6, r.Width - 84 - 130); Ui.Right(b, T.Gold(this.HoardValue(hoard)), r.Right - 8, r.Y + 6, Ui.Down); int x = r.X + 78;
            if (hoard.Gold > 0) { Ui.Coin(b, x, r.Y + 38); string gold = T.Short(hoard.Gold); Ui.Text(b, gold, x + 32, r.Y + 38, Ui.Soft, scale: .85f); x += 48 + (int)(Ui.Size(gold).X * .85f); }
            foreach (var (good, n) in hoard.Goods.Where(g => this.Market.Goods.ContainsKey(g.Key)).OrderByDescending(g => g.Value * this.Market.Goods[g.Key].BasePrice)) { int width = 40 + (int)(Ui.Size("x" + n).X * .85f); if (x + width > r.Right - 6) break; Ui.Item(b, good, x, r.Y + 36, 28); Ui.Text(b, "x" + n, x + 32, r.Y + 38, Ui.Soft, scale: .85f); x += width + 8; }
            if (r.Contains(mouse)) this.Menu.Tip(T.Get("saga.loot.tip")); y += 80;
        }
        if (this.Market.Chronicle.Count == 0) { this.DrawAnswers(b, new Rectangle(area.X, y, area.Width, area.Bottom - y), mouse); return; } if (area.Bottom - y < 42 + Line * 2) return; Head(b, T.Get("saga.recent"), area.X, y, area.Width); y += 42;
        foreach (var line in this.Market.Chronicle) { int rows = (area.Bottom - y) / Line; if (rows < 2) break; y += this.Para(b, $"{T.Date(line.Day)}: {T.Chron(line)}", area.X, y, area.Width, Math.Min(3, rows), mouse, Ui.Soft) + 8; }
    }

    /// <summary>For newcomers: how to answer raids at all. Shown while the chronicle is empty.</summary>
    private void DrawAnswers(SpriteBatch b, Rectangle area, Point mouse)
    {
        int y = area.Y; if (area.Height < 160) return; Head(b, T.Get("saga.how"), area.X, y, area.Width); y += 44;
        foreach (var (key, icon) in new[] { ("defense", "(BC)8"), ("fight", "(W)3"), ("pay", "(O)GoldCoin"), ("lair", "(O)107") }) { int lines = Math.Min(3, (area.Bottom - y) / Line); if (lines < 2) break; SagaArt.Icon(b, icon, area.X, y, 44); y += Math.Max(50, this.Para(b, T.Get("saga.how." + key), area.X + 58, y, area.Width - 58, lines, mouse, Ui.Soft)) + 8; }
    }

    private string NextBoss(int day) => this.Saga.Seals.Count >= 4 && this.Saga.Ending == "" ? SagaCatalog.Last : SagaCatalog.Bosses.First(d => d.Season == Market.SeasonOf(day)).Id;

    // ───── Chronicle ─────

    private static Color Tone(string key) => key switch { "raid-held" or "raid-rival" or "end-slain" or "end-stood" or "end-buyout" or "end-partner" or "tax-clean" or "tax-debt-done" or "tax-bounce" or "tax-mytar" => Ui.Up, "raid-lost" or "end-fled" or "tonight-final" or "tax-fine" or "tax-crush" or "tax-late" => Ui.Down, _ when key.StartsWith("calamity") => Ui.Down, _ => Ui.Gold };

    private void DrawHistory(SpriteBatch b, Rectangle area, Point mouse)
    {
        int split = (int)(area.Width * .62); var list = new Rectangle(area.X, area.Y, split - 48, area.Height); var lines = this.Market.Chronicle; Head(b, T.Get("saga.sub.chronicle"), area.X, area.Y, split - 16); int y = area.Y + 44, shown = 0;
        if (lines.Count == 0) Ui.Wrap(b, T.Get("saga.chronicle.empty"), list.X, y, list.Width, Ui.Soft);
        foreach (var line in lines.Skip(this.First))
        {
            string text = T.Chron(line); int h = Math.Max(48, Ui.Wrap(b, text, 0, 0, list.Width - 176, draw: false) + 18); if (y + h > area.Bottom + 2) break; var r = new Rectangle(list.X, y, list.Width, h - 6); Ui.Fill(b, r, Color.White * (shown % 2 == 0 ? .3f : .14f)); Ui.Fill(b, r.X, r.Y, 6, r.Height, Tone(line.Key));
            Ui.Fit(b, T.Date(line.Day), r.X + 16, r.Y + 6, 140, Ui.Soft); Ui.Wrap(b, text, r.X + 166, r.Y + 6, list.Width - 176); y += h; shown++;
        }
        // Row heights differ: count how many fit whole from the bottom, so scrolling stops at the last one.
        int fit = 0, room = area.Height - 44; foreach (var line in Enumerable.Reverse(lines)) { room -= Math.Max(48, Ui.Wrap(b, T.Chron(line), 0, 0, list.Width - 176, draw: false) + 18); if (room < 0) break; fit++; }
        this.MaxFirst = Math.Max(0, lines.Count - Math.Max(1, fit)); if (this.MaxFirst > 0) this.Menu.ScrollBar(b, new Rectangle(area.X + split - 40, area.Y + 44, 24, area.Height - 52), this.First, lines.Count - this.MaxFirst, lines.Count);

        var side = new Rectangle(area.X + split + 4, area.Y, area.Width - split - 4, area.Height); y = side.Y; Head(b, T.Get("saga.meetings"), side.X, y, side.Width); y += 42; int row = Math.Min(92, (side.Bottom - y) / SagaCatalog.Bosses.Length);
        foreach (var def in SagaCatalog.Bosses)
        {
            var rec = this.Met(def.Id); bool have = this.Saga.Seals.Contains(def.Id) || (def.Id == SagaCatalog.Last && this.Saga.Ending != ""); var r = new Rectangle(side.X, y, side.Width, row - 6); Ui.Fill(b, r, have ? new Color(255, 226, 130) : Color.White * .2f); SagaArt.Boss(b, this.Exchange, def.Id, r.X + 6, r.Center.Y - 32, 1, have ? Color.White : rec.Met > 0 ? new Color(170, 150, 140) : new Color(40, 24, 24));
            Ui.Fit(b, T.Boss(def.Id), r.X + 82, r.Center.Y - 30, r.Width - 90); Ui.Fit(b, rec.Met == 0 ? T.Get("saga.seal.wait") : T.Get("saga.record.short", new { won = rec.Slain + rec.Stood, met = rec.Met, paid = rec.Paid }), r.X + 82, r.Center.Y, r.Width - 90, Ui.Soft); y += row;
        }
    }
}
