using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Tools;
using ValleyExchange.Core;
using ValleyExchange.Net;

namespace ValleyExchange.Saga.Raids;

/// <summary>
/// Fire: the dragon drops embers on walls and crates, the fire spreads, the player puts it out with their watering can. The score is how much didn't burn down.
/// With several players the water in the barrels runs out and refills slowly: one carries, another douses, and splashing a partner fills their can.
/// </summary>
internal sealed class FireRaid : Raid
{
    /// <summary>A cell with something to lose: a piece of wall or a stack of goods.</summary>
    private sealed class Cell { public Point Tile; public bool Crate, Lit, Charred, Mine, Towered, Safe; public float Burn, Wet; [Local] public float Leap; public Vector2 Foot => new(this.Tile.X * 64 + 32, this.Tile.Y * 64 + 64); public Vector2 Mid => new(this.Tile.X * 64 + 32, this.Tile.Y * 64 + 32); }
    /// <summary>An ember. Felt: it has landed on this machine too; sparks and burns are each player's own.</summary>
    private sealed class Ember { public Vector2 From; public Cell? Target; public Vector2 To; public float Age, Flight; [Local] public bool Felt; }

    private readonly List<Cell> cells = new(); [Local] private readonly Dictionary<Point, int[]> reliefs = new(); [Local] private readonly Queue<float> passes = new(); private readonly List<Ember> embers = new(); private readonly List<Cell> aimed = new();
    private Vector2 dragon; private float dragonWay; [Local] private float smoke, tower = 4, stomp, busy; private float jet; private Cell? jetAt; private bool flying;
    [Local] private readonly float burnTime, leapTime; [Local] private readonly double drops;
    /// <summary>Buckets in the barrels and how much water partners have poured for whom this evening.</summary>
    private readonly float[] water = new float[YardPlan.Barrels.Length]; private readonly Dictionary<long, int> gifts = new(); private const int Bucket = 10, Share = 8;
    [Local] private WateringCan? can; [Local] private int level, taken = -1;

    public FireRaid(SagaHost host, Brief brief, GameLocation place) : base(host, brief, place)
    {
        var plan = this.Plan; Array.Fill(this.water, this.Buckets); var buildings = YardPlan.Buildings(brief); foreach (var (wall, _) in buildings) foreach (var p in YardPlan.Facade(wall)) { var relief = YardPlan.Relief(place, p); if (relief.Max() < 32) continue; this.reliefs[p] = relief; this.cells.Add(new Cell { Tile = p }); }
        foreach (var p in YardPlan.Crates(place, buildings.Count == 0 ? 15 : 11)) { this.cells.Add(new Cell { Tile = p, Crate = true }); this.Solids.Add(new Rectangle(p.X * 64, p.Y * 64 + 8, 64, 56)); }
        foreach (var p in YardPlan.Barrels) this.Solids.Add(new Rectangle(p.X * 64, p.Y * 64 + 12, 64, 52));
        if (this.Level("tower") > 0) this.Solids.Add(new Rectangle(YardPlan.TowerFoot.X * 64 - 32, YardPlan.TowerFoot.Y * 64 + 16, 128, 48));
        this.Total = this.cells.Count; this.burnTime = 36 - 10 * this.Hard; this.leapTime = 12 - 3.5f * this.Hard; this.drops = 3 + (int)(2 * this.Hard) + (plan.Final ? 1 : 0);
        for (float t = 1.5f; t < this.Length - 28; t += 15 - 4 * this.Hard) this.passes.Enqueue(t);
        var doors = buildings.Count > 0 ? buildings.Select(x => x.Door).ToList() : new List<Point> { Yard.DepotDoor }; for (int i = 0; i < this.Level("guards"); i++) this.Sentries.Add(new Sentry { Foot = YardPlan.AtDoor(doors[i % doors.Count], i % 2 == 0 ? 1 : -1), Reload = 99999 });
    }

    private static readonly int[] Flat = new int[8];
    private int[] Relief(Cell c) => this.reliefs.GetValueOrDefault(c.Tile) ?? Flat;
    private int Burning => this.cells.Count(c => c.Lit);
    public override double Score { get { int help = this.cells.Count(c => !c.Charred && c.Towered && !c.Mine), whole = this.cells.Count(c => !c.Charred); return this.Total <= help ? 0 : Math.Clamp((whole - help) / (double)(this.Total - help), 0, 1); } }
    public override bool Decided => (this.passes.Count == 0 && !this.flying && this.embers.All(e => e.Felt) && this.Burning == 0) || this.cells.All(c => c.Charred);
    protected override bool Fleeting => false;

    protected override void Arrive(int tag) { }
    /// <summary>The yard can't get more cells, so with several players the dragon drops more embers.</summary>
    protected override void Swell(double times) { for (int i = 0; i < this.water.Length; i++) this.water[i]++; }
    private int Drops => (int)Math.Round(this.drops * Factor(this.Crowd));
    protected override void Steer(Foe foe, float dt) { }

    // ───── Fire ─────

    private void Ignite(Cell c) { if (c.Charred || c.Lit || c.Wet > 0) return; c.Lit = true; c.Safe = false; c.Leap = this.leapTime * (.6f + .6f * (float)this.Dice.NextDouble()); }

    /// <summary>The life of a fire: burns, jumps to neighbors, burns out. Runs without a viewer too: that's how we count what happened while the player was on the way.</summary>
    private void Spread(float dt)
    {
        foreach (var c in this.cells)
        {
            c.Wet -= dt; if (!c.Lit) continue; c.Burn += dt / this.burnTime; if (!this.Leads) { c.Burn = Math.Min(c.Burn, .99f); continue; } if (c.Burn >= 1) { c.Lit = false; c.Charred = true; this.OnCharred(c); continue; }
            if ((c.Leap -= dt) > 0) continue; c.Leap = this.leapTime * (.7f + .6f * (float)this.Dice.NextDouble());
            // Neighbors first, and if everything nearby is taken, the spark flies further.
            var near = this.Dry.Where(o => Reach(c, o) <= 1.6f).ToList(); if (near.Count == 0) near = this.Dry.Where(o => Reach(c, o) <= 6).ToList(); if (near.Count > 0) this.Ignite(near[this.Dice.Next(near.Count)]);
        }
    }
    private static float Reach(Cell a, Cell b) => Vector2.Distance(a.Tile.ToVector2(), b.Tile.ToVector2());
    [Local] private bool watched;
    private void OnCharred(Cell c) { if (this.watched) this.Echo(() => { this.Sound(c.Crate ? "woodyHit" : "breakingGlass"); this.Spray(c.Mid, new Color(50, 42, 44), 16, 170, .8f, 8, up: 80); }); }

    /// <summary>Quickly lives through time without a viewer: passes and fire, but no visuals.</summary>
    private void Fast(float seconds)
    {
        this.watched = false; foreach (var e in this.embers) if (e.Target != null) this.Ignite(e.Target); this.embers.Clear(); foreach (var c in this.aimed) this.Ignite(c); this.aimed.Clear(); this.flying = false; this.busy = 0; float end = this.Clock + seconds;
        while (this.Clock < end) { this.Clock += .25f; if (this.passes.Count > 0 && this.passes.Peek() <= this.Clock) { this.passes.Dequeue(); foreach (var c in this.Pick()) this.Ignite(c); } this.Spread(.25f); }
    }
    public override void Return(float gap) { base.Return(0); this.Fast(gap); }
    public override void Settle()
    {   // Left in the middle of a fire: the fire finishes its work without them.
        if (!this.Decided) { if (this.Clock < this.Length) this.Fast(this.Length - this.Clock + 20); foreach (var c in this.cells) if (c.Lit) { c.Lit = false; c.Charred = true; } }
        this.Lost = this.cells.Count(c => c.Charred); this.Helped = this.cells.Count(c => !c.Charred && c.Towered && !c.Mine); this.Saved = this.Total - this.Lost - this.Helped;
    }

    /// <summary>What else can catch fire by itself. What the player put out doesn't light up again: leave mid-fire and what was saved stays saved.</summary>
    private IEnumerable<Cell> Dry => this.cells.Where(c => !c.Lit && !c.Charred && !c.Safe && c.Wet <= 0);
    /// <summary>Where the embers will fall. When dry spots run short, the dragon aims at doused ones too, but only to spite whoever is dousing right now.</summary>
    private List<Cell> Pick()
    {
        int drops = this.Drops; var goals = this.Sides(this.Dry.Where(c => !this.aimed.Contains(c)).OrderBy(_ => this.Dice.Next())).Take(drops).ToList();
        if (goals.Count < drops && this.busy > 0) goals.AddRange(this.cells.Where(c => c.Safe && !c.Lit && c.Wet <= 0).OrderBy(_ => this.Dice.Next()).Take(drops - goals.Count)); return goals;
    }
    /// <summary>With several players the embers fall evenly on both ends of the yard.</summary>
    private IEnumerable<Cell> Sides(IEnumerable<Cell> all) { if (!this.Team) return all; var list = all.ToList(); int middle = Yard.Size.X / 2; var west = list.Where(c => c.Tile.X < middle).ToList(); var east = list.Where(c => c.Tile.X >= middle).ToList(); return Enumerable.Range(0, Math.Max(west.Count, east.Count)).SelectMany(i => west.Skip(i).Take(1).Concat(east.Skip(i).Take(1))); }

    protected override void Think(float dt)
    {
        this.watched = true; this.busy -= dt; this.stomp -= dt; this.jet -= dt; this.Draw(dt);
        if (this.Leads && !this.flying && this.passes.Count > 0 && this.passes.Peek() <= this.Clock)
        {
            this.passes.Dequeue(); this.flying = true; this.dragonWay = this.Dice.Next(2) == 0 ? 1 : -1; this.dragon = new Vector2(this.dragonWay > 0 ? -500 : Yard.Size.X * 64 + 500, 8.5f * 64); this.aimed.Clear(); this.aimed.AddRange(this.Pick()); this.Echo(() => { this.Sound("serpentHit"); this.Sound("flameSpell"); });
        }
        if (this.flying)
        {
            this.dragon.X += this.dragonWay * 860 * dt; this.dragon.Y = 8.5f * 64 + (float)Math.Sin(this.Clock * 2.2f) * 40;
            if (this.Leads) foreach (var c in this.aimed.Where(c => (this.dragon.X - c.Mid.X) * this.dragonWay > -60).ToList()) { this.aimed.Remove(c); this.embers.Add(new Ember { From = this.dragon + new Vector2(this.dragonWay * 90, -30), Target = c, To = c.Mid, Flight = .75f }); this.Echo(() => this.Sound("fireball")); }
            // In the payback phase he takes aim too: an ember at the feet of whoever is dousing.
            if (this.Leads && this.Plan.Final && this.Dice.NextDouble() < dt * .9 * Factor(this.Heroes.Count)) this.embers.Add(new Ember { From = this.dragon, To = this.Someone() + new Vector2(this.Dice.Next(-90, 90), this.Dice.Next(-60, 60)), Flight = 1.15f });
            if (this.Leads && (this.dragon.X < -520 || this.dragon.X > Yard.Size.X * 64 + 520)) this.flying = false;
        }
        foreach (var e in this.embers.ToList())
        {
            // The host holds a fallen ember a moment longer: the guest's clock is a bit behind, and they need to see it fall.
            e.Age += dt; if (this.Leads && e.Age > e.Flight + (this.Watched ? .4f : 0)) this.embers.Remove(e); if (e.Felt) continue;
            if (this.Spark.NextDouble() < dt * 30) this.Spray(this.EmberAt(e), new Color(255, 170, 60), 1, 40, .5f, glow: true, fall: -60); if (e.Age < e.Flight) continue; e.Felt = true;
            if (e.Target != null) { if (this.Leads) this.Ignite(e.Target); } else if (this.Here && Vector2.Distance(this.MyAt, e.To) < 70) Me.takeDamage(Harm(.07 + .05 * this.Hard), true, null); this.Spray(e.To, new Color(255, 150, 50), 12, 220, .5f, glow: true, up: 80); this.Sound("flameSpellHit");
        }
        this.Spread(dt);
        foreach (var c in this.cells) if (c.Lit && this.Spark.NextDouble() < dt * 1.6) this.Spray(c.Mid + new Vector2(this.Spark.Next(-24, 24), -30), this.Spark.Next(2) == 0 ? new Color(255, 196, 80) : new Color(255, 120, 40), 1, 40, 1.2f, glow: true, fall: -90, up: 40);
        if (this.Here && (this.smoke -= dt) <= 0) { this.smoke = .16f; var hot = this.cells.Where(c => c.Lit || (c.Charred && this.Spark.Next(6) == 0)).ToList(); if (hot.Count > 0) { var c = hot[this.Spark.Next(hot.Count)]; Utility.addSmokePuff(this.Place, c.Mid + new Vector2(this.Spark.Next(-30, 10), -70), 0, 3.5f, .02f, .55f, .004f); } }
        this.Hose(dt);
        foreach (var c in this.cells.Where(c => c.Lit && (c.Tile.X % 2 == 0 || c.Crate)).OrderBy(c => Vector2.DistanceSquared(c.Mid, this.MyAt)).Take(14)) this.Shine($"fire{c.Tile.X}.{c.Tile.Y}", c.Mid, 1.1f + .5f * c.Burn + .08f * (float)Math.Sin(this.Clock * 9 + c.Tile.X), Warm);
        if (this.flying) this.Shine("dragon", this.dragon, 3.2f, Warm);
    }

    /// <summary>The water tower pours on whatever is burning next to it by itself.</summary>
    private void Hose(float dt)
    {
        int level = this.Level("tower"); if (!this.Leads || level == 0 || (this.tower -= dt) > 0) return; var from = Flow.Center(YardPlan.TowerFoot); var c = this.cells.Where(x => x.Lit && Vector2.Distance(x.Mid, from) < 64 * (8 + 3 * level)).OrderBy(x => Vector2.Distance(x.Mid, from)).FirstOrDefault(); if (c is null) { this.tower = .6f; return; }
        this.tower = 9.5f - 2 * level; this.jetAt = c; this.jet = .9f; c.Lit = false; c.Wet = 9; c.Towered = true; this.Steam(c.Mid); this.Echo(() => this.Sound("wateringCan"));
    }

    private void Steam(Vector2 at) => this.Echo(() => { this.Sound("steam"); this.Puff(at + new Vector2(0, -10), new Color(230, 236, 240) * .8f); this.Spray(at, new Color(120, 200, 246), 9, 190, .5f, up: 110); });

    // ───── Water ─────

    private int Buckets => this.Crowd + 2;
    private static WateringCan? Can => Me.Items.OfType<WateringCan>().FirstOrDefault();
    /// <summary>
    /// The barrels refill, and this player's watering can is watched: the game fills it to the top, but with several players only a bucket comes out of a barrel.
    /// Water gifted by a partner arrives as an "all evening" total, so it won't be poured twice.
    /// </summary>
    private void Draw(float dt)
    {
        for (int i = 0; i < this.water.Length; i++) this.water[i] = Math.Min(this.Buckets, this.water[i] + dt * this.Crowd / 18); if (!this.Here) return; var can = Can; int gift = this.gifts.GetValueOrDefault(Link.Me);
        if (can != null && ReferenceEquals(can, this.can) && this.Team)
        {
            if (can.WaterLeft > this.level) { int near = Enumerable.Range(0, this.water.Length).MinBy(i => Vector2.Distance(Flow.Center(YardPlan.Barrels[i]), this.MyAt)); can.WaterLeft = Math.Min(can.WaterLeft, Math.Max(0, this.level) + Bucket); this.Do(Deed.Dip, num: near); }
            if (this.taken >= 0 && gift > this.taken) { can.WaterLeft = Math.Min(can.waterCanMax, Math.Max(0, can.WaterLeft) + gift - this.taken); this.Sound("slosh"); }
        }
        this.taken = gift; this.can = can; this.level = can?.WaterLeft ?? 0;
    }

    // ───── Player ─────

    public override bool OnTool(Tool tool, Point tile)
    {
        if (tool is not WateringCan can) return false; this.Do(Deed.Splash, tile); if (!this.Team) return false;
        // Splashed a partner who has an empty can: poured them some of your water.
        var mate = this.Place.farmers.FirstOrDefault(f => !f.IsLocalPlayer && Vector2.Distance(Utility.PointToVector2(f.StandingPixel), Flow.Center(tile)) < 84 && f.Items.OfType<WateringCan>().FirstOrDefault() is { } his && his.WaterLeft <= his.waterCanMax - Share);
        int part = Math.Min(Share, can.WaterLeft - 1); if (mate is null || part <= 0) return false; can.WaterLeft -= part; this.Do(Deed.Pour, tile, num: part, whom: mate.UniqueMultiplayerID); return false;
    }
    protected override void Act(Hand hand, long who)
    {
        var tile = new Point(hand.X, hand.Y); switch (hand.What)
        {
            case Deed.Splash:
                // Water splashes onto neighboring cells too: otherwise there wouldn't be enough cans or hands for a thirty-cell wall.
                var near = this.cells.Where(c => !c.Charred && Math.Abs(c.Tile.X - tile.X) + Math.Abs(c.Tile.Y - tile.Y) <= 1).ToList(); bool any = near.Any(c => c.Lit); if (any) this.busy = 15; if (this.Leads) this.Credit(who, near.Count(c => c.Lit));
                foreach (var c in near) { if (c.Lit) { c.Lit = false; c.Safe = true; this.Steam(c.Mid); } c.Mine = true; c.Wet = Math.Max(c.Wet, any ? 32 : 13); }
                if (any && this.Burning == 0) this.Echo(() => this.Sound("newArtifact")); break;
            case Deed.Stomp:
                if (this.cells.FirstOrDefault(x => x.Lit && x.Tile == tile) is not { } hot) break; this.busy = 15; if (this.Leads) this.Credit(who); hot.Lit = false; hot.Safe = hot.Mine = true; hot.Wet = Math.Max(hot.Wet, 6); this.Beat(hot.Mid); break;
            case Deed.Dip: if (hand.Num >= 0 && hand.Num < this.water.Length) this.water[hand.Num] = Math.Max(0, this.water[hand.Num] - 1); break;
            case Deed.Pour: if (this.Leads) this.gifts[hand.Whom] = this.gifts.GetValueOrDefault(hand.Whom) + Math.Clamp(hand.Num, 0, Share); this.Ripple(Flow.Center(tile)); break;
            default: base.Act(hand, who); break;
        }
    }
    private void Beat(Vector2 at) => this.Echo(() => { this.Sound("woodWhack"); this.Spray(at, new Color(255, 170, 60), 10, 170, .4f, glow: true, up: 60); });
    private void Ripple(Vector2 at) => this.Echo(() => { this.Sound("slosh"); this.Spray(at - new Vector2(0, 30), new Color(120, 200, 246), 16, 170, .5f, 8, up: 120); });

    public override bool IsWater(Point tile) { int i = Array.IndexOf(YardPlan.Barrels, tile); return i >= 0 && (!this.Team || this.water[i] >= 1); }
    /// <summary>No watering can needed either: beat the flames out with your jacket. Slow, one cell at a time, and it hurts a bit.</summary>
    public override bool OnAction(Point tile)
    {
        if (this.IsWater(tile) && Vector2.Distance(Flow.Center(tile), this.MyAt) < 130) { if (Can is not { } can) return false; can.WaterLeft = can.waterCanMax; this.Sound("slosh"); DelayedAction.playSoundAfterDelay("glug", 250); this.Spray(Flow.Center(tile), new Color(120, 200, 246), 8, 120, .4f, up: 120); return true; }
        var c = this.cells.FirstOrDefault(x => x.Lit && x.Tile == tile); if (c is null || Vector2.Distance(c.Mid, this.MyAt) > 130) return false; if (this.stomp > 0) return true;
        this.stomp = .7f; Me.health = Math.Max(1, Me.health - Harm(.03)); this.Do(Deed.Stomp, tile); return true;
    }

    // ───── Screen ─────

    public override string Music => this.Plan.Final ? "VolcanoMines2" : "VolcanoMines1";
    /// <summary>An empty barrel nearby matters most; while there's water and more than one pair of hands, we remind that it can be shared.</summary>
    public override string Hint => T.Get(Can is null ? "raid.fire.hint.nocan" : this.Team && this.water.All(w => w < 1) && this.Thirsty ? "raid.fire.hint.barrel" : this.Thirsty ? "raid.fire.hint.dry" : this.Team && (int)(this.Clock / 6) % 2 == 1 ? "raid.fire.hint.share" : "raid.fire.hint");
    private bool Thirsty => Can is { WaterLeft: <= 0 } && !Me.hasWateringCanEnchantment;
    public override IEnumerable<Goal> Goals()
    {
        if (this.Thirsty) { yield return new(Flow.Center(YardPlan.Barrels.OrderBy(p => this.IsWater(p) ? 0 : 1).ThenBy(p => Vector2.Distance(Flow.Center(p), this.MyAt)).First()), new Color(120, 200, 255), true); yield break; }
        foreach (var c in this.cells.Where(c => c.Lit).OrderByDescending(c => c.Burn)) yield return new(c.Mid, c.Burn > .6f ? new Color(255, 110, 70) : new Color(255, 190, 80), c.Burn > .6f);
    }
    private Vector2 EmberAt(Ember e) { float k = Math.Clamp(e.Age / e.Flight, 0, 1); return Vector2.Lerp(e.From, e.To, k) + new Vector2(0, -90 * (float)Math.Sin(k * Math.PI)); }

    public override void PaintWorld(SpriteBatch b)
    {
        base.PaintWorld(b);
        foreach (var p in YardPlan.Barrels) { Props.Shadow(b, new Vector2(p.X * 64 + 32, p.Y * 64 + 58), 5); Props.Stand(b, this.Sheet, Props.Barrel, new Vector2(p.X * 64 + 32, p.Y * 64 + 70), this.Team && !this.IsWater(p) ? new Color(170, 150, 140) : null); }
        if (this.Level("tower") > 0) { var foot = new Vector2(YardPlan.TowerFoot.X * 64 + 32, YardPlan.TowerFoot.Y * 64 + 64); Props.Shadow(b, foot, 9); Props.Stand(b, this.Sheet, Props.Tower, foot); }
        foreach (var c in this.cells)
        {
            if (c.Crate) { Props.Shadow(b, c.Foot - new Vector2(0, 8), 5); Props.Stand(b, this.Sheet, c.Charred ? Props.CratesBurnt : Props.Crates, c.Foot, Color.Lerp(Color.White, new Color(120, 100, 96), c.Charred ? 0 : c.Burn)); } else this.Soot(b, c);
            if ((c.Wet > 0 || c.Safe) && !c.Lit && !c.Charred) { var p = Game1.GlobalToLocal(Game1.viewport, c.Foot); for (int i = 0; i < 4; i++) b.Draw(Game1.staminaRect, new Rectangle((int)p.X - 28 + i * 16 + c.Tile.X * 5 % 3 * 4, (int)p.Y - 12 - (i * 7 + c.Tile.X * 3) % 4 * 8, 4, 8), null, new Color(150, 214, 250) * (c.Safe ? .85f : Math.Min(1, c.Wet / 4)), 0, Vector2.Zero, SpriteEffects.None, Props.Depth(c.Foot.Y + 4)); }
            if (c.Lit) this.Flames(b, c);
        }
        if (this.flying) Boss.Circle(b, new Vector2(this.dragon.X, 15.5f * 64), 150, Color.Black * .28f);
        foreach (var e in this.embers) if (e.Target is null && !e.Felt) { Boss.Circle(b, e.To, 64, new Color(255, 90, 40) * .25f); Boss.Circle(b, e.To, 64 * Math.Min(1, e.Age / e.Flight), new Color(255, 90, 40) * .4f); }
    }

    /// <summary>Soot on the wall grows from bottom to top with the fire and stays until the evening ends.</summary>
    private void Soot(SpriteBatch b, Cell c)
    {
        if (c.Burn <= .05f) return; var p = Game1.GlobalToLocal(Game1.viewport, c.Foot); float k = c.Charred ? 1 : c.Burn; var relief = this.Relief(c);
        for (int i = 0; i < 8; i++) { int high = (int)((84 + (c.Tile.X * 13 + i * 5) % 7 * 5 + (i + c.Tile.X) % 2 * 8) * k) / 4 * 4; bool roof = high >= relief[i]; high = Math.Min(high, relief[i]); if (high <= 0) continue; b.Draw(Game1.staminaRect, new Rectangle((int)p.X - 32 + i * 8, (int)p.Y - high, 8, high), null, new Color(26, 18, 22) * (c.Charred ? .72f : .5f), 0, Vector2.Zero, SpriteEffects.None, Props.Depth(c.Foot.Y + 1)); if (!roof) b.Draw(Game1.staminaRect, new Rectangle((int)p.X - 32 + i * 8, (int)p.Y - high - 12, 8, 12), null, new Color(26, 18, 22) * .3f, 0, Vector2.Zero, SpriteEffects.None, Props.Depth(c.Foot.Y + 1)); }
    }

    private void Flames(SpriteBatch b, Cell c)
    {
        float grow = .75f + .6f * c.Burn; int seed = c.Tile.X * 5 + c.Tile.Y * 3; float top = c.Crate ? 44 : 6;
        for (int i = 0; i < 3; i++) Props.Stand(b, Game1.mouseCursors, Props.Flame(this.Clock * 9 + seed + i * 1.7), c.Foot + new Vector2((i - 1) * 20, -(i == 1 ? top + 18 : top) + (i == 1 ? 0 : 6)), scale: 4 * grow * (i == 1 ? 1.15f : .85f), flip: (seed + i) % 2 == 0, depth: Props.Depth(c.Foot.Y + 6 + i));
        if (c.Burn > .45f && !c.Crate && this.Relief(c)[3] >= 140) Props.Stand(b, Game1.mouseCursors, Props.Flame(this.Clock * 8 + seed * 2), c.Foot + new Vector2(seed * 7 % 9 * 4 - 16, -64 - seed * 3 % 5 * 12), scale: (2.4f + seed % 3 * .5f) * grow, depth: Props.Depth(c.Foot.Y + 5));
    }

    public override void PaintTop(SpriteBatch b)
    {
        // Glow: the more is burning, the redder the night.
        float heat = this.Burning / (float)Math.Max(1, this.Total); b.Draw(Game1.staminaRect, new Rectangle(0, 0, Game1.viewport.Width, Game1.viewport.Height), new Color(255, 110, 30) * (.05f + .22f * heat));
        if (this.jet > 0 && this.jetAt != null) this.Arc(b, new Vector2(YardPlan.TowerFoot.X * 64 + 32, YardPlan.TowerFoot.Y * 64 - 60), this.jetAt.Mid);
        foreach (var e in this.embers) { if (e.Felt) continue; var at = this.EmberAt(e); Props.Stand(b, Game1.mouseCursors, Props.Flame(this.Clock * 14), at + new Vector2(0, 20), scale: 4, depth: 1); }
        if (this.flying) this.Portray(b, this.Golden ? SagaCatalog.Last : "gorislav", this.aimed.Count > 0 ? 1 : 0, this.dragon + new Vector2(0, 120), 5, this.dragonWay < 0, depth: 1, speed: 9);
        if (this.Team) for (int i = 0; i < this.water.Length; i++) this.Pails(b, YardPlan.Barrels[i], this.water[i]);
        base.PaintTop(b);
    }

    /// <summary>How many buckets are left in the barrel: full ones are blue, the next one fills before your eyes.</summary>
    private void Pails(SpriteBatch b, Point tile, float left)
    {
        int n = this.Buckets; var p = Game1.GlobalToLocal(Game1.viewport, new Vector2(tile.X * 64 + 32 - n * 10, tile.Y * 64 - 44));
        for (int i = 0; i < n; i++) { var r = new Rectangle((int)p.X + i * 20, (int)p.Y, 16, 20); int full = (int)(12 * Math.Clamp(left - i, 0, 1)) / 4 * 4; b.Draw(Game1.staminaRect, r, new Color(58, 32, 38)); b.Draw(Game1.staminaRect, new Rectangle(r.X + 4, r.Y + 4, 8, 12), new Color(120, 96, 84)); b.Draw(Game1.staminaRect, new Rectangle(r.X + 4, r.Y + 16 - full, 8, full), full >= 12 ? new Color(96, 190, 250) : new Color(70, 130, 190)); }
    }

    /// <summary>The jet from the tower: an arc of drops.</summary>
    private void Arc(SpriteBatch b, Vector2 from, Vector2 to)
    {
        float shown = Math.Min(1, (.9f - this.jet) * 4), gone = Math.Max(0, .35f - this.jet) * 3; int n = 26;
        for (int i = 0; i < n; i++) { float k = i / (float)n; if (k > shown || k < gone) continue; var p = Game1.GlobalToLocal(Game1.viewport, Vector2.Lerp(from, to, k) + new Vector2(0, -130 * (float)Math.Sin(k * Math.PI))); int size = i % 3 == 0 ? 12 : 8; b.Draw(Game1.staminaRect, new Rectangle((int)p.X / 4 * 4, (int)p.Y / 4 * 4, size, size), i % 2 == 0 ? new Color(96, 176, 236) : new Color(200, 236, 255)); }
    }
}
