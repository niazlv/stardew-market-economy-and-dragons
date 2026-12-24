using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.Projectiles;
using StardewValley.Tools;
using ValleyExchange.Core;
using ValleyExchange.Net;

namespace ValleyExchange.Saga.Raids;

/// <summary>Ice hearts: they grow in the yard and freeze the houses, the blizzard knocks you off your feet, bats all around. Smash them all before it's too late. With several players the hearts rise in pairs at different ends of the yard, and hits from two players on one heart count double.</summary>
internal sealed class FrostRaid : Raid
{
    /// <summary>By is who hit last. Busy, Was and Quiet are each machine's own: the pause between its player's hits, and so that one gust from Old Rime doesn't burn twice.</summary>
    private sealed class Heart { public Vector2 Foot; public float Age, Left, Full, Flash, Pulse, Struck = 9; public bool Broken; public float Gone; public List<Point> Ice = new(); public long By; [Local] public float Busy, Was, Quiet; public Rectangle Box => new((int)this.Foot.X - 46, (int)this.Foot.Y - 84, 92, 92); public Vector2 Mid => this.Foot + new Vector2(0, -36); }
    private readonly List<Heart> hearts = new(); [Local] private readonly List<Point> spots = new(); [Local] private readonly List<Point> walls; [Local] private readonly List<Vector2> stoves;
    [Local] private readonly Vector3[] snow = new Vector3[190]; [Local] private float gustNext = 9; private float gust; private Vector2 wind = new(-1, .15f); private const float Warn = 1.1f; private float Blown => 2.1f + (this.Plan.Final ? .7f : 0);
    private Vector2 snake; private float snakeWay; private bool flying; [Local] private float snakeNext = 6;

    public FrostRaid(SagaHost host, Brief brief, GameLocation place) : base(host, brief, place)
    {
        var plan = this.Plan; var buildings = YardPlan.Buildings(brief); this.walls = (buildings.Count > 0 ? buildings.Select(x => x.Wall) : new[] { Yard.Depot }).SelectMany(YardPlan.Facade).Where(p => YardPlan.Relief(place, p).Min() >= 100).ToList(); int warm = this.Level("stoves"); this.stoves = YardPlan.Braziers.Take(warm).Select(p => new Vector2(p.X * 64 + 32, p.Y * 64 + 56)).ToList();
        foreach (var s in this.stoves) this.Solids.Add(new Rectangle((int)s.X - 28, (int)s.Y - 32, 56, 32));
        this.Total = (int)Math.Round((7 + plan.Strength * .13 + (plan.Final ? 3 : 0)) * Factor(this.Crowd)); this.Scatter(this.Total); this.Total = this.spots.Count; float step = this.Length * .62f / Math.Max(1, this.Total - 3); for (int i = 0; i < this.Total; i++) this.Due.Enqueue((i < 3 ? 1.5f + i * .8f : 5 + (this.Team ? (i - 1) / 2 * 2 : i - 2) * step, 0));
        this.Heap(); for (int i = 0; i < this.snow.Length; i++) this.snow[i] = new Vector3((float)this.Dice.NextDouble(), (float)this.Dice.NextDouble(), .4f + (float)this.Dice.NextDouble());
        var doors = buildings.Count > 0 ? buildings.Select(x => x.Door).ToList() : new List<Point> { Yard.DepotDoor }; for (int i = 0; i < this.Level("guards"); i++) this.Sentries.Add(new Sentry { Foot = YardPlan.AtDoor(doors[i % doors.Count], i % 2 == 0 ? 1 : -1), Reload = 4 + i });
    }

    /// <summary>Spots all over the area, no closer than five steps to each other: you'll have to run.</summary>
    private void Scatter(int n)
    {
        var free = new List<Point>(); for (int y = Yard.Open.Y + 1; y < Yard.Open.Bottom - 1; y++) for (int x = Yard.Open.X + 1; x < Yard.Open.Right - 1; x++) { var p = new Point(x, y); if (YardPlan.Free(this.Place, p) && !YardPlan.Braziers.Any(s => Math.Abs(s.X - x) + Math.Abs(s.Y - y) < 3)) free.Add(p); }
        var got = new List<Point>(); for (int gap = 6; gap > 1 && got.Count < n; gap--) foreach (var p in free.OrderBy(_ => this.Dice.Next())) { if (got.Count >= n) break; if (got.Concat(this.spots).All(g => Math.Abs(g.X - p.X) + Math.Abs(g.Y - p.Y) >= gap)) got.Add(p); }
        got = got.OrderBy(_ => this.Dice.Next()).ToList(); if (!this.Team) { this.spots.AddRange(got); return; }
        // Every other one: west, east, so that a pair of hearts never ends up side by side.
        var line = got.OrderBy(p => p.X).ToList(); var west = line.Take(line.Count / 2).OrderBy(_ => this.Dice.Next()).ToList(); var east = line.Skip(line.Count / 2).OrderBy(_ => this.Dice.Next()).ToList(); for (int i = 0; i < east.Count; i++) { this.spots.Add(east[i]); if (i < west.Count) this.spots.Add(west[i]); }
    }
    protected override void Swell(double times) { int before = this.Total; base.Swell(times); this.Scatter(this.Total - before); while (this.spots.Count < this.Total) this.spots.Add(this.spots[this.Dice.Next(this.spots.Count)]); }

    /// <summary>Snowdrifts: some are there from the start, by the end of the evening the yard is almost white.</summary>
    [Local] private readonly List<(Vector2 At, int Kind, float Since)> drifts = new();
    private void Heap() { for (int i = 0; i < 130; i++) this.drifts.Add((new Vector2(this.Dice.Next(4 * 16, 44 * 16) * 4, this.Dice.Next(15 * 16, 29 * 16) * 4), this.Dice.Next(3), i < 45 ? -30 : (i - 45) * 1.1f)); }
    private void Snow(SpriteBatch b, Vector2 at, int kind, float alpha) => Props.Stand(b, this.Sheet, Props.Drift[kind], at, Color.White * alpha, flip: ((int)at.X / 4 + (int)at.Y / 4) % 2 == 0, depth: .0001f + at.Y * 1e-8f);

    protected override bool Fleeting => false;
    public override string Music => this.Plan.Final ? "cowboy_boss" : "Icicles";
    protected override float Grace => 30;

    protected override void Arrive(int tag)
    {
        var p = this.spots[this.hearts.Count]; float full = 3 + 2.2f * this.Hard; var h = new Heart { Foot = new Vector2(p.X * 64 + 32, p.Y * 64 + 58), Left = full, Full = full, Pulse = 3 + (float)this.Dice.NextDouble() * 2 }; this.hearts.Add(h);
        var taken = this.hearts.SelectMany(x => x.Ice).ToHashSet(); h.Ice.AddRange(this.walls.Where(w => !taken.Contains(w)).OrderBy(w => Math.Abs(w.X - p.X)).Take(4)); this.Sprout(h.Mid);
        int bats = this.Foes.Count(f => !f.Counts); if (bats < (int)((this.Plan.Final ? 6 : 4) * Factor(this.Crowd)) && this.Dice.NextDouble() < .55 + .35 * this.Hard) { var bat = this.Release(new Bat(h.Foot - new Vector2(32, 140), 45), .9 + .9 * this.Hard, .045 + .035 * this.Hard, 0, counts: false); bat.Body.focusedOnFarmers = true; }
    }
    private void Sprout(Vector2 at) => this.Echo(() => { this.Sound("coldSpell"); this.Spray(at, new Color(190, 236, 255), 18, 220, .7f, 8, glow: true, up: 120); });
    protected override void Steer(Foe foe, float dt) { }

    /// <summary>An old heart is tougher: dragging it out doesn't pay, and neither does being late.</summary>
    private void Grow(Heart h, float seconds) { float more = Math.Min(seconds, Math.Max(0, 60 - h.Age)) * 1.6f / 60 * (1 + this.Hard); h.Age += seconds; h.Left += more; h.Full += more; }
    public override void Return(float gap)
    {
        base.Return(gap); foreach (var h in this.hearts) if (!h.Broken) this.Grow(h, gap);
        while (this.Due.Count > 0 && this.Due.Peek().At <= this.Clock) { var (at, tag) = this.Due.Dequeue(); this.Arrive(tag); this.Grow(this.hearts[^1], this.Clock - at); }
    }
    /// <summary>Slingshot: the game's stone only sees monsters, so we catch hits on a heart ourselves.</summary>
    private void Shots()
    {
        if (this.Place.projectiles.Count == 0) return;
        foreach (var shot in this.Place.projectiles.OfType<BasicProjectile>().Where(p => p.damagesMonsters.Value && !p.destroyMe && (p.theOneWhoFiredMe.Get(this.Place) is not Farmer who || who.IsLocalPlayer)).ToList())
            if (this.hearts.FirstOrDefault(h => !h.Broken && h.Box.Intersects(shot.getBoundingBox())) is { } hit) { shot.destroyMe = true; this.Strike(hit, Math.Clamp(shot.damageToFarmer.Value / (float)this.Blow, .5f, 1.6f)); }
    }

    protected override void Think(float dt)
    {
        foreach (var h in this.hearts)
        {
            if (h.Broken) { h.Gone += dt; continue; } this.Grow(h, dt); h.Struck += dt; h.Busy -= dt; h.Quiet -= dt; h.Flash -= dt; int stage = Stage(h);
            if (this.stoves.Any(s => Vector2.Distance(s, h.Foot) < 64 * 5)) { h.Left -= dt * .06f; if (this.Spark.NextDouble() < dt * 3) this.Spray(h.Mid, new Color(150, 220, 250), 1, 60, .6f, up: 20); if (h.Left <= 0 && this.Leads) { if (this.HelpLeft) { this.Shatter(h, true); continue; } h.Left = .5f; } }
            // Old Rime from within: a circle on the ground warns, then burns with cold.
            // The guest catches the gust even when the snapshot skipped over the very moment.
            h.Pulse -= dt; bool beat = h.Pulse <= 0 || (h.Was > 0 && h.Pulse > h.Was + 1); if (h.Pulse <= 0) h.Pulse = 5.2f - this.Hard; h.Was = h.Pulse;
            if (beat && this.Here && h.Quiet <= 0) { h.Quiet = 1; this.Spray(h.Foot, new Color(200, 240, 255), 26, 300, .45f, 4, fall: 0, glow: true); if (Vector2.Distance(this.MyAt, h.Foot) < Reach) { this.Sound("frozen"); Me.takeDamage(Harm(.045 + .03 * this.Hard), true, null); } }
            this.Shine($"heart{this.hearts.IndexOf(h)}", h.Mid, .8f + .25f * stage + .08f * (float)Math.Sin(this.Clock * 3 + h.Foot.X), Cold);
        }
        for (int i = 0; i < this.stoves.Count; i++) { this.Shine($"stove{i}", this.stoves[i] - new Vector2(0, 40), 1.7f + .06f * (float)Math.Sin(this.Clock * 8 + i), Warm); if (this.Spark.NextDouble() < dt * 6) this.Spray(this.stoves[i] - new Vector2(0, 60), new Color(255, 180, 70), 1, 30, .8f, glow: true, fall: -80, up: 30); }
        if (this.Here) this.Shots(); this.Gust(dt); this.Fly(dt);
        float force = this.gust <= 0 ? .18f : this.gust <= this.Blown ? 1 : .45f; this.haze += (force - this.haze) * Math.Min(1, dt * 4); this.drift += new Vector2(this.wind.X * (90 + 1500 * this.haze), 130 + 260 * this.haze) * dt;
    }
    private const float Reach = 118;
    private static int Stage(Heart h) => h.Age < 7 ? 0 : h.Age < 24 ? 1 : 2;

    /// <summary>Gusts: first a whistle and sideways snow, then it drags you. No dragging by a brazier or under a wall.</summary>
    private void Gust(float dt)
    {
        if (this.gust > 0)
        {
            bool was = this.gust > this.Blown; this.gust -= dt; if (this.gust > this.Blown) return; if (was && this.Leads) this.Echo(() => this.Sound("wind")); if (!this.Here) return;
            if (this.stoves.Any(s => Vector2.Distance(s, this.MyAt) < 64 * 3.2f) || this.MyAt.Y < Yard.Depot.Bottom * 64 + 70) return;
            var push = this.wind * (150 + 90 * this.Hard + (this.Plan.Final ? 40 : 0)) * dt; var box = Me.GetBoundingBox(); box.Offset((int)Math.Round(push.X), (int)Math.Round(push.Y)); if (!this.Place.isCollidingPosition(box, Game1.viewport, true, 0, false, Me) && Yard.Open.Contains(Flow.Tile(box.Center.ToVector2()))) Me.Position += push; return;
        }
        if (!this.Leads || (this.gustNext -= dt) > 0) return; this.gustNext = 11 - 3 * this.Hard; this.wind = Vector2.Normalize(new Vector2(this.Dice.Next(2) == 0 ? -1 : 1, (float)this.Dice.NextDouble() * .5f - .2f)); this.gust = Warn + this.Blown; this.Echo(() => this.Sound("windstorm"));
    }

    /// <summary>Payback: Old Rime circles over the yard herself, and a gust follows each of her passes.</summary>
    private void Fly(float dt)
    {
        if (!this.Plan.Final) return;
        if (!this.flying) { if (!this.Leads || (this.snakeNext -= dt) > 0) return; this.flying = true; this.snakeWay = this.Dice.Next(2) == 0 ? 1 : -1; this.snake = new Vector2(this.snakeWay > 0 ? -500 : Yard.Size.X * 64 + 500, 64 * this.Dice.Next(9, 21)); this.gust = 0; this.gustNext = 1.2f; this.Echo(() => this.Sound("serpentHit")); return; }
        this.snake.X += this.snakeWay * 620 * dt; this.snake.Y += (float)Math.Cos(this.Clock * 2) * 60 * dt; if (this.Spark.NextDouble() < dt * 20) this.Spray(this.snake + new Vector2(0, 40), new Color(200, 240, 255), 2, 90, .9f, glow: true); if (this.snake.X < -520 || this.snake.X > Yard.Size.X * 64 + 520) { this.flying = false; this.snakeNext = 12; }
    }

    // ───── Strikes ─────

    private void Strike(Heart h, float power) { if (h.Broken || h.Busy > 0) return; h.Busy = .27f; this.Do(Deed.Strike, num: this.hearts.IndexOf(h), power: power); }
    protected override void Act(Hand hand, long who)
    {
        if (hand.What != Deed.Strike) { base.Act(hand, who); return; } if (hand.Num < 0 || hand.Num >= this.hearts.Count || this.hearts[hand.Num] is not { Broken: false } h) return;
        bool pair = h.By != 0 && h.By != who && h.Struck < 3; h.By = who; h.Struck = 0; h.Flash = .1f; h.Left -= hand.Power * (pair ? 2 : 1); this.Crack(h.Mid, h.Left <= 0, pair); if (h.Left > 0) return; this.Shatter(h, false); this.Credit(who);
    }
    private void Crack(Vector2 at, bool last, bool pair) => this.Echo(() => { this.Sound(last ? "breakingGlass" : "stoneCrack"); if (pair) this.Sound("crit"); this.Spray(at, new Color(214, 244, 255), pair ? 22 : 10, 230, .5f, up: 100); this.Spray(at, new Color(240, 150, 214), pair ? 9 : 3, 160, .5f, up: 100); });
    private void Shatter(Heart h, bool help) { h.Broken = true; if (help) this.Helped++; else this.Saved++; this.Burst(h.Mid); }
    private void Burst(Vector2 at) => this.Echo(() => { this.Sound("breakingGlass"); this.Sound("crystal"); this.Spray(at, new Color(150, 220, 252), 34, 380, .8f, 8, up: 190); this.Spray(at, new Color(255, 190, 236), 14, 260, .9f, 4, glow: true, up: 160); this.Puff(at, new Color(200, 236, 255)); });
    public override bool OnTool(Tool tool, Point tile)
    {
        if (tool is not (Pickaxe or Axe or Hoe)) return false; var at = Flow.Center(tile); var h = this.hearts.Where(x => !x.Broken && Vector2.Distance(x.Foot + new Vector2(0, -26), at) < 82).OrderBy(x => Vector2.Distance(x.Foot, at)).FirstOrDefault(); if (h is null) return false;
        this.Strike(h, tool is Pickaxe ? 1.5f + .4f * tool.UpgradeLevel : .8f + .2f * tool.UpgradeLevel); return true;
    }
    /// <summary>The swing of a pickaxe also counts as a weak blow and comes first: without the check it would shut out the real one in OnTool.</summary>
    public override void OnSwing(Rectangle area, int min, int max, bool bomb) { if (!bomb && Me.CurrentTool is Pickaxe or Axe or Hoe) return; foreach (var h in this.hearts.Where(h => !h.Broken && h.Box.Intersects(area)).ToList()) this.Strike(h, bomb ? 3 : Math.Clamp((min + max) / 2f / this.Blow, .5f, 1.6f)); }

    // ───── Screen ─────

    public override string Hint => T.Get(this.gust > 0 ? this.stoves.Count > 0 ? "raid.frost.hint.stove" : "raid.frost.hint.gust" : this.Team ? "raid.frost.hint.pair" : "raid.frost.hint");
    public override IEnumerable<Goal> Goals() => this.hearts.Where(h => !h.Broken).OrderBy(h => Vector2.Distance(h.Foot, this.MyAt)).Select(h => new Goal(h.Mid, Stage(h) == 2 ? new Color(255, 170, 226) : new Color(170, 226, 255), Stage(h) == 2));

    public override void PaintWorld(SpriteBatch b)
    {
        base.PaintWorld(b);
        foreach (var d in this.drifts) { float grown = Math.Clamp((this.Clock - d.Since) / 9, 0, 1); if (grown > 0 && !this.stoves.Any(s => Vector2.Distance(s, d.At) < 210)) this.Snow(b, d.At, d.Kind, grown); }
        foreach (var s in this.stoves) { Props.Shadow(b, s - new Vector2(0, 4), 5); Props.Stand(b, this.Sheet, Props.Brazier, s + new Vector2(0, 4)); for (int i = 0; i < 2; i++) Props.Stand(b, Game1.mouseCursors, Props.Flame(this.Clock * 9 + i * 2), s + new Vector2(i * 20 - 10, -58), scale: 3.6f, flip: i == 1, depth: Props.Depth(s.Y + 1 + i)); }
        foreach (var h in this.hearts)
        {
            // Ice on the walls holds while the heart is whole, and comes off once it's smashed.
            float cold = Math.Clamp((h.Age - 3) / 22, 0, 1) * (h.Broken ? Math.Max(0, 1 - h.Gone / 2.5f) : 1); if (cold > 0) foreach (var w in h.Ice) this.Rime(b, w, cold); if (h.Broken) continue;
            int stage = Stage(h); float rise = Math.Min(1, h.Age / .5f), shake = h.Flash > 0 ? (float)Math.Sin(this.Clock * 90) * 5 : 0; var src = Props.Heart[stage]; int high = (int)(src.Height * rise);
            if (h.Pulse < 1) { Boss.Circle(b, h.Foot, Reach, new Color(120, 200, 255) * .16f); Boss.Circle(b, h.Foot, Reach * (1 - h.Pulse), new Color(150, 220, 255) * .3f); }
            this.Snow(b, h.Foot + new Vector2(0, 26), stage == 0 ? 1 : 0, rise); Props.Shadow(b, h.Foot, 7); Props.Stand(b, this.Sheet, new Rectangle(src.X, src.Y, src.Width, high), h.Foot + new Vector2(shake, 12), h.Flash > 0 ? new Color(255, 214, 240) : Color.White);
        }
        if (this.flying) Boss.Circle(b, this.snake + new Vector2(0, 260), 130, Color.Black * .25f);
    }

    private void Rime(SpriteBatch b, Point w, float cold)
    {
        var foot = new Vector2(w.X * 64 + 32, w.Y * 64 + 64); Props.Stand(b, this.Sheet, new Rectangle(Props.Icicles.X, 64, 16, (int)(3 + 7 * cold)), foot + new Vector2(0, -92 + (3 + 7 * cold) * 4), Color.White * Math.Min(1, cold * 2), depth: Props.Depth(foot.Y + 2), flip: w.X % 2 == 0);
        var p = Game1.GlobalToLocal(Game1.viewport, foot); int high = (int)(28 * cold) / 4 * 4; for (int i = 0; i < 8; i++) { int h = high - (w.X * 7 + i * 5) % 4 * 4; if (h > 0) b.Draw(Game1.staminaRect, new Rectangle((int)p.X - 32 + i * 8, (int)p.Y - h, 8, h), null, (i % 3 == 0 ? Color.White : new Color(206, 236, 252)) * .85f, 0, Vector2.Zero, SpriteEffects.None, Props.Depth(foot.Y + 2)); }
    }

    public override void PaintTop(SpriteBatch b)
    {
        foreach (var h in this.hearts) if (!h.Broken) Halo(b, h.Mid, 130 + 40 * Stage(h) + 12 * (float)Math.Sin(this.Clock * 3 + h.Foot.X), new Color(30, 90, 170) * (h.Pulse < 1 ? 1 : .75f));
        base.PaintTop(b);
        // Above each heart: how much it has left, if it has been hit.
        foreach (var h in this.hearts.Where(h => !h.Broken && h.Struck < 4)) { var p = Game1.GlobalToLocal(Game1.viewport, h.Foot + new Vector2(-28, -148)); b.Draw(Game1.staminaRect, new Rectangle((int)p.X, (int)p.Y, 56, 12), new Color(36, 44, 92)); b.Draw(Game1.staminaRect, new Rectangle((int)p.X + 4, (int)p.Y + 4, (int)(48 * Math.Clamp(h.Left / h.Full, 0, 1)) / 4 * 4, 4), new Color(150, 220, 255)); }
        if (this.flying) this.Portray(b, this.Golden ? SagaCatalog.Last : "stuzha", 0, this.snake + new Vector2(0, 120), 5, this.snakeWay < 0, depth: 1, speed: 8);

        int w = Game1.viewport.Width, hgt = Game1.viewport.Height; float t = this.Clock;
        b.Draw(Game1.staminaRect, new Rectangle(0, 0, w, hgt), new Color(206, 226, 246) * (.05f + .2f * this.haze));
        foreach (var f in this.snow) { float x = Wrap(f.X * w + this.drift.X * f.Z - Game1.viewport.X * f.Z, w + 80) - 40, y = Wrap(f.Y * hgt + this.drift.Y * f.Z - Game1.viewport.Y * f.Z + (float)Math.Sin(t * 2 + f.X * 40) * 12, hgt + 40) - 20; int size = f.Z > 1 ? 8 : 4, tail = (int)(Math.Max(0, this.haze - .25f) * 70 * f.Z) / 4 * 4; b.Draw(Game1.staminaRect, new Rectangle((int)x / 4 * 4, (int)y / 4 * 4, size + tail, size), Color.White * (.45f + .4f * Math.Min(1, f.Z - .4f))); }
    }
    [Local] private float haze; [Local] private Vector2 drift;
    private static float Wrap(float v, float size) => (v % size + size) % size;
}
