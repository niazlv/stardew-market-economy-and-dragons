using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Neighbors: how everyone's doing, the shared order and the listing board. The tab only exists while guests visit the farm.</summary>
internal sealed partial class NeighborsPage : Board
{
    private static readonly Color Sky = new(196, 226, 236), Dusk = new(176, 166, 160);
    private PlayerState Me => this.Market.Me;
    private long MyName => this.Market.MyName;
    /// <summary>Everyone living on the farm: the host and the guests in number order.</summary>
    private List<long> People => this.State.Kin.Keys.OrderBy(k => k).Prepend(0L).ToList();
    private bool Away(long id) => this.Market.Away.Contains(id);

    public NeighborsPage(ExchangeMenu menu) : base(menu, "near", "who", "deal", "board") { }

    /// <summary>The board needs different companies: there's nothing to trade from a shared pocket into the same pocket.</summary>
    protected override IEnumerable<string> Subs => base.Subs.Where(s => s != "board" || this.Market.Rivals);
    /// <summary>A shared job is running and I haven't put anything into it yet.</summary>
    protected override bool Marked(string sub) => sub == "deal" && this.Market.Board.Deal is { } d && !d.Given.ContainsKey(this.MyName);

    protected override void Body(SpriteBatch b, Rectangle area, Point mouse)
    {
        if (this.Sub == "deal") { this.DrawDeal(b, area, mouse); return; } if (this.Sub == "board") { this.DrawBoard(b, area, mouse); return; }
        int split = (int)(area.Width * .6); var left = new Rectangle(area.X, area.Y, split - 16, area.Height); if (this.Market.Rivals) this.DrawStandings(b, left, mouse); else this.DrawCrew(b, left, mouse);
        this.DrawFeed(b, new Rectangle(area.X + split + 4, area.Y, area.Width - split - 4, area.Height), mouse);
    }

    // ───── People ─────

    private Color Tint(long id) => Ui.Person(this.Market, id);
    private string NameOf(long id) => id == this.MyName ? T.Get("you") : T.Player(id);

    /// <summary>A person in a frame of their color: full body in a tall one, face in a short one. Anyone the game doesn't remember gets a question mark.</summary>
    private void Face(SpriteBatch b, long id, Rectangle r)
    {
        bool away = this.Away(id); Ui.Fill(b, r, this.Tint(id)); r.Inflate(-4, -4); Ui.Fill(b, r, away ? Dusk : Sky);
        if (T.Farmer(id) is not { } who) { Ui.Center(b, "?", r.Center.X, r.Center.Y - 24, Ui.Ink, Ui.Big); return; }
        if (r.Height >= 128) { FarmerRenderer.isDrawingForUI = true; who.FarmerRenderer.draw(b, new FarmerSprite.AnimationFrame(0, 0, false, false), 0, new Rectangle(0, 0, 16, 32), new Vector2(r.Center.X - 32, r.Bottom - 128), Vector2.Zero, .8f, 2, away ? new Color(190, 180, 180) : Color.White, 0f, 1f, who); FarmerRenderer.isDrawingForUI = false; return; }
        int k = Math.Max(1, Math.Min(r.Width / 16, r.Height / 15)); who.FarmerRenderer.drawMiniPortrat(b, new Vector2(r.Center.X - 8 * k, r.Bottom - 15 * k), .8f, k, 2, who, away ? .55f : 1f);
    }

    private string Where(long id) => T.Get(id == this.MyName ? "near.me" : this.Away(id) ? "near.away" : "near.home");
    private Color WhereColor(long id) => id == this.MyName ? Ui.Gold : this.Away(id) ? Ui.Soft : Ui.Up;

    // ───── Company table ─────

    private void DrawStandings(SpriteBatch b, Rectangle area, Point mouse)
    {
        var rows = this.Market.Standings(); Head(b, T.Get("near.standings"), area.X, area.Y, area.Width, T.Get("near.standings.by"), Ui.Soft); if (new Rectangle(area.X, area.Y, area.Width, 34).Contains(mouse)) this.Menu.Tip(T.Get("near.worth.tip"));
        int y = area.Y + 44, h = Math.Min(160, (area.Bottom - y + 8) / Math.Max(1, rows.Count)), place = 0;
        foreach (var s in rows)
        {
            var r = new Rectangle(area.X, y, area.Width, h - 8); long id = s.Firm; bool mine = id == this.Market.Firm; place++; Ui.Fill(b, r, mine ? new Color(255, 226, 150) : Color.White * .3f); Ui.Fill(b, r.X, r.Y, 6, r.Height, this.Tint(id)); this.Spots["house-" + place] = (r, true, 1, null);
            Ui.Center(b, place.ToString(), r.X + 30, r.Center.Y - (r.Height >= 80 ? 26 : 15), place == 1 ? Ui.Gold : Ui.Soft, r.Height >= 80 ? Ui.Big : Ui.Small); bool whole = r.Height >= 144; int side = whole ? Math.Min(r.Height - 8, 140) : Math.Min(r.Height - 8, 76), wide = whole ? 88 : side; this.Face(b, id, new Rectangle(r.X + 54, r.Center.Y - side / 2, wide, side));
            int x = r.X + 54 + wide + 14, w = r.Right - 14 - x, line = r.Y + (whole ? 10 : r.Height >= 96 ? 6 : 1); string worth = T.Short(s.Worth), where = this.Where(id); float ws = Ui.Size(worth).X, state = Ui.Size(where).X * .85f;
            Ui.Right(b, worth, r.Right - 14, line, Ui.Ink); Ui.Coin(b, r.Right - 14 - ws - 32, line + 1); Ui.Right(b, where, r.Right - 14 - ws - 48, line + 3, this.WhereColor(id), scale: .85f); Ui.Fit(b, T.Player(id), x, line, w - ws - state - 60);
            if (new Rectangle((int)(r.Right - 14 - ws - 32), r.Y, (int)ws + 46, 40).Contains(mouse)) this.Menu.Tip(T.Get("near.worth.tip"));
            var firms = this.Market.As(id, () => Catalog.Firms.Where(f => this.Market.Controls(f.Id)).Select(f => T.Firm(f.Id)).ToList());
            var chips = new List<(string Icon, string Text, string Tip)> { ("(O)GoldCoin", T.Get("near.week", new { gold = T.Short(s.Week) }), T.Get("near.week.tip")), ("(O)434", T.Get("near.brand", new { n = $"{Math.Floor(s.Brand):0}" }), T.Get("near.brand.tip")), ("(O)688", T.Get("level." + Catalog.Levels[s.Level].Id), T.Get("near.level.tip")) };
            if (s.Plants > 0) chips.Add(("(BC)12", T.Get("near.plants", new { n = s.Plants }), T.Get("near.plants.tip"))); if (s.Diner > 0) chips.Add(("(O)206", T.Get("near.diner"), T.Get("near.diner.tip", new { n = s.Diner }))); if (s.Controls > 0) chips.Add(("(O)167", T.Get("near.controls", new { n = s.Controls }), T.Get("near.controls.tip", new { list = string.Join(", ", firms) })));
            this.Chips(b, chips, new Rectangle(x, line + 33, w, r.Bottom - line - 34), mouse); y += h;
        }
        if (area.Bottom - y > Line * 3) this.Para(b, T.Get("near.standings.hint"), area.X, y + 8, area.Width, (area.Bottom - y - 8) / Line, mouse, Ui.Soft);
    }

    /// <summary>Labeled icons in several rows; whatever doesn't fit in height goes into an ellipsis with a tooltip.</summary>
    private void Chips(SpriteBatch b, List<(string Icon, string Text, string Tip)> chips, Rectangle area, Point mouse)
    {
        float x = area.X; int y = area.Y; for (int i = 0; i < chips.Count; i++)
        {
            var (icon, text, tip) = chips[i]; float w = 34 + Ui.Size(text).X * .85f; bool last = y + 64 > area.Bottom; float tail = last && i < chips.Count - 1 ? 34 : 0;
            if (x + w + tail > area.Right && x > area.X) { if (last) { Ui.Text(b, "...", x, y + 2, Ui.Soft); if (new Rectangle((int)x, y, 34, 30).Contains(mouse)) this.Menu.Tip(string.Join("\n", chips.Skip(i).Select(c => c.Text))); return; } x = area.X; y += 34; }
            SagaArt.Icon(b, icon, x, y, 26); Ui.Text(b, text, x + 32, y + 2, Ui.Soft, scale: .85f); if (new Rectangle((int)x, y, (int)w, 30).Contains(mouse)) this.Menu.Tip(tip); x += w + 18;
        }
    }

    // ───── One company for all ─────

    private void DrawCrew(SpriteBatch b, Rectangle area, Point mouse)
    {
        int y = area.Y; Head(b, T.Get("near.crew"), area.X, y, area.Width, T.Short(this.Market.NetWorth), Ui.Gold); y += 42; y += this.Para(b, T.Get("near.crew.about"), area.X, y, area.Width, 3, mouse, Ui.Soft) + 12; var d = this.Market.Board.Deal;
        Head(b, T.Get("near.crew.work"), area.X, y, area.Width, d is null ? null : T.Get("near.got", new { n = d.Total, all = d.Quantity }), Ui.Soft); y += 42; var people = this.People; int h = Math.Min(84, (area.Bottom - y - (people.Count <= 4 ? Line * 2 + 8 : 0)) / people.Count);
        foreach (long id in people) { this.DrawHand(b, d, id, new Rectangle(area.X, y, area.Width, h - 8), mouse); y += h; }
        if (area.Bottom - y >= Line * 2) this.Para(b, T.Get("near.crew.split"), area.X, y + 6, area.Width, (area.Bottom - y - 6) / Line, mouse, Ui.Soft);
    }

    // ───── What people are saying ─────

    private Color Tone(NeighborNote n) => n.Key is "deal-done" or "deal-all" ? Ui.Up : n.Key is "deal-failed" or "tender-none" or "control-lost" ? Ui.Down : n.Key is "deal-new" or "tender-new" ? Ui.Gold : this.Tint(n.Who);

    /// <summary>About yourself, address the player as "you"; same for replies to my listing or letters about me: such phrases have their own keys.</summary>
    private string Phrase(NeighborNote n)
    {
        long me = this.MyName; string key = "feed." + n.Key, own = key + ".me", mine = key + ".mine"; key = n.Who == me && T.Has(own) ? own : n.Other == me && n.Key is ("list-done" or "snitch-known") ? mine : key;
        return T.Get(key, new { who = T.Player(n.Who), other = T.Player(n.Other), good = n.Good == "" ? "" : T.Good(n.Good), firm = n.Firm == "" ? "" : T.Firm(n.Firm), gold = T.Gold(n.Gold).Replace(' ', '\u00A0'), n = T.Num(n.Count), pct = Pct(Math.Abs(n.Share)), level = n.Key == "expand" ? T.Get("level." + Catalog.Levels[Math.Clamp(n.Count, 0, Catalog.Levels.Length - 1)].Id) : "" });
    }

    private void DrawFeed(SpriteBatch b, Rectangle area, Point mouse)
    {
        var feed = this.Market.Board.Feed; Head(b, T.Get("near.feed"), area.X, area.Y, area.Width); int top = area.Y + 42, y = top, width = area.Width - 32, day = int.MinValue; if (feed.Count == 0) { this.Para(b, T.Get("near.feed.none"), area.X, y, area.Width, 5, mouse, Ui.Soft); return; }
        int High(NeighborNote n) => Math.Max(36, Ui.Wrap(b, this.Phrase(n), 0, 0, width - 58, draw: false) + 6);
        foreach (var n in feed.Skip(this.First))
        {
            int h = High(n), date = n.Day != day ? 26 : 0; if (y + date + h > area.Bottom + 2) break; if (date > 0) { Ui.Text(b, n.Day == this.State.Day ? T.Get("near.today") : T.Date(n.Day), area.X, y, Ui.Soft, scale: .8f); y += date; day = n.Day; }
            var r = new Rectangle(area.X, y, width, h - 4); Ui.Fill(b, r, Color.White * .28f); Ui.Fill(b, r.X, r.Y, 6, r.Height, this.Tone(n)); if (n.Good != "") Ui.Item(b, n.Good, r.X + 14, r.Y + 2, 28); else SagaArt.Icon(b, Icon(n.Key), r.X + 14, r.Y + 2, 28);
            Ui.Wrap(b, this.Phrase(n), r.X + 52, r.Y + 2, width - 58); if (r.Contains(mouse) && T.Has($"feed.{n.Key}.tip")) this.Menu.Tip(T.Get($"feed.{n.Key}.tip")); y += h;
        }
        // Rows have different heights: count from the end how many of the last ones fit whole.
        int fit = 0, room = area.Bottom - top; for (int i = feed.Count - 1; i >= 0; i--) { room -= High(feed[i]) + (i == 0 || feed[i - 1].Day != feed[i].Day ? 26 : 0); if (room < 0) break; fit++; }
        this.MaxFirst = Math.Max(0, feed.Count - Math.Max(1, fit)); if (this.MaxFirst > 0) this.Menu.ScrollBar(b, new Rectangle(area.Right - 24, top, 24, area.Bottom - top), this.First, feed.Count - this.MaxFirst, feed.Count);
    }

    private static string Icon(string key) => key switch { "control" or "control-lost" => "(O)167", "expand" => "(O)688", "snitch-known" or "snitch-secret" => "(O)814", _ => "(O)102" };
}
