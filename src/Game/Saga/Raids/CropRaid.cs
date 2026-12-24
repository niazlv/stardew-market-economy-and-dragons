using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.TerrainFeatures;
using ValleyExchange.Core;
using ValleyExchange.Net;

namespace ValleyExchange.Saga.Raids;

/// <summary>
/// Garden beds: slimes crawl toward the crops in waves and chew. Killed means repelled, finished eating means broke through. The crop itself is safe until morning: CropDamage ruins it.
/// With several players the waves come from two sides, and on a reckoning the queen arrives: if one player hits her, she splits; two, and she doesn't.
/// </summary>
internal sealed class CropRaid : Raid
{
    [Local] private readonly Dictionary<Point, HoeDirt> beds; [Local] private readonly float[] cost; [Local] private readonly Flow flow; [Local] private readonly List<Point> ring; private readonly HashSet<Point> bitten = new(); [Local] private readonly List<Vector2> crows = new();
    [Local] private readonly List<(float At, int Count)> waves = new(); private Point nest, other; [Local] private float bolt = 7; private int crowLit = -1; private float litFor;
    [Local] private Vector2 queen; private Vector2 queenFrom, queenTo; private float queenHop = 1; [Local] private bool airborne, second;
    [Local] private readonly float meal; [Local] private readonly Dictionary<long, float> mauls = new(); private float split;

    public CropRaid(SagaHost host, Brief brief, GameLocation place) : base(host, brief, place)
    {
        var plan = this.Plan;
        var farm = (Farm)place; var all = CropDamage.Beds(farm); this.cost = Flow.Costs(place); this.beds = Field(all); this.meal = 8 - 2.5f * this.Hard;
        // An empty field is still a field: the hungry ones look for the shipping bin.
        var goals = this.beds.Count > 0 ? this.beds.Keys.ToList() : Around(Utility.Vector2ToPoint(farm.GetStarterShippingBinLocation())); this.flow = new Flow(place, this.cost, goals); this.ring = this.flow.Ring(3, 4, this.cost).ToList();

        this.Total = (int)Math.Round((12 + plan.Strength * .32) * (plan.Final ? 1.3 : 1) * Factor(this.Crowd)); int count = plan.Final ? 7 : 5; float step = (this.Length - 14) / count; int left = this.Total;
        for (int i = 0; i < count; i++) { int n = i == count - 1 ? left : Math.Max(2, (int)Math.Round(this.Total * (1 + i * .25) / (count * (1 + (count - 1) * .125)))); n = Math.Min(n, left); left -= n; this.waves.Add((3 + i * step, n)); for (int k = 0; k < n; k++) this.Due.Enqueue((3 + i * step + k * .7f, 0)); }
        this.nest = this.PickNest(); this.other = this.Opposite(); this.queen = this.queenTo = this.Behind(this.nest); this.Deploy(goals); this.Summon();
    }

    /// <summary>The biggest field and what's next to it. The raid leaves far patches alone: running across the whole farm is no fun.</summary>
    private static Dictionary<Point, HoeDirt> Field(Dictionary<Point, HoeDirt> all)
    {
        var left = all.Keys.ToHashSet(); var best = new List<Point>();
        while (left.Count > 0)
        {
            var start = left.First(); var group = new List<Point> { start }; left.Remove(start);
            for (int i = 0; i < group.Count; i++) for (int dy = -3; dy <= 3; dy++) for (int dx = -3; dx <= 3; dx++) { var q = new Point(group[i].X + dx, group[i].Y + dy); if (left.Remove(q)) group.Add(q); }
            if (group.Count > best.Count) best = group;
        }
        return best.ToDictionary(p => p, p => all[p]);
    }
    private static List<Point> Around(Point p) => new() { new(p.X, p.Y + 1), new(p.X + 1, p.Y + 1) };

    /// <summary>Guards take positions around the field, scarecrows at the edge of the beds.</summary>
    private void Deploy(List<Point> goals)
    {
        var middle = new Vector2((float)goals.Average(g => g.X), (float)goals.Average(g => g.Y)) * 64 + new Vector2(32, 32);
        List<Vector2> Spread(IEnumerable<Point> tiles, int n, double turn)
        {
            var list = tiles.ToList(); var got = new List<Vector2>(); for (int i = 0; i < n && list.Count > 0; i++) { double a = turn + i * Math.Tau / n; var way = new Vector2((float)Math.Cos(a), (float)Math.Sin(a)); got.Add(list.Select(Flow.Center).OrderByDescending(c => Vector2.Dot(Vector2.Normalize(c - middle + new Vector2(.1f, .1f)), way)).First() + new Vector2(0, 28)); }
            return got.Distinct().ToList();
        }
        foreach (var at in Spread(this.flow.Ring(1.9f, 3, this.cost), this.Level("guards"), .4)) this.Sentries.Add(new Sentry { Foot = at, Reload = 3 + (float)this.Dice.NextDouble() * 2 });
        this.crows.AddRange(Spread(this.flow.Ring(1, 1.5f, this.cost), this.Level("scarecrows"), 2.2));
    }

    // ───── Waves ─────

    private List<Point> Far()
    {
        var far = (this.Plan.Final ? this.flow.Ring(7, 9.5f, this.cost) : this.flow.Ring(12, 17, this.cost)).ToList(); // Closer on a reckoning: Mother Dough has to be visible.
        return far.Count == 0 ? this.flow.Ring(6, 12, this.cost).ToList() : far;
    }
    private Point PickNest()
    {
        var far = this.Far(); if (far.Count == 0) return this.ring.Count > 0 ? this.ring[0] : new Point(40, 20);
        var heroes = this.Heroes.Select(Flow.Tile).ToList(); var fresh = far.Where(p => heroes.All(hero => Math.Abs(p.X - hero.X) + Math.Abs(p.Y - hero.Y) > 6) && Math.Abs(p.X - this.nest.X) + Math.Abs(p.Y - this.nest.Y) > 10).ToList(); if (fresh.Count == 0) fresh = far; return fresh[this.Dice.Next(fresh.Count)];
    }
    /// <summary>A second nest opposite the first: one player can't get to both in time.</summary>
    private Point Opposite() { if (!this.Team) return this.nest; var far = this.Far().OrderByDescending(p => Math.Abs(p.X - this.nest.X) + Math.Abs(p.Y - this.nest.Y)).ToList(); return far.Count == 0 ? this.nest : far[this.Dice.Next(Math.Max(1, far.Count / 6))]; }
    /// <summary>Mother Dough's spot: behind her own, farther from the field, but on level ground, not on a cliff or in bushes.</summary>
    private Vector2 Behind(Point nest) { var at = Flow.Center(nest); var inward = this.flow.Step(at); foreach (int back in new[] { 110, 75, 40 }) if (new[] { -64, 0, 64 }.All(x => this.flow.At(at - inward * back + new Vector2(x, 0)) < 200)) return at - inward * back + new Vector2(0, 24); return at; }

    [Local] private float turned = -1;
    protected override int ChiefWorth => 2;
    protected override void Arrive(int tag)
    {
        // Each wave comes from a new side, and on a reckoning Mother Dough jumps along with it.
        var wave = this.waves.LastOrDefault(w => w.At <= this.Clock + .01f); if (wave.At != this.turned) { if (this.turned >= 0) this.nest = this.PickNest(); this.other = this.Opposite(); this.turned = wave.At; this.queenFrom = this.queen; this.queenTo = this.Behind(this.nest); this.queenHop = 0; this.airborne = this.Plan.Final; this.Echo(() => this.Sound("slime")); }
        var from = this.Team && (this.second = !this.second) ? this.other : this.nest; var spots = this.flow.Ring(this.flow.At(from) - 2, this.flow.At(from) + 3, this.cost).Where(p => Math.Abs(p.X - from.X) <= 3 && Math.Abs(p.Y - from.Y) <= 3).DefaultIfEmpty(from).ToList(); var tile = spots[this.Dice.Next(spots.Count)];
        if (tag == ChiefTag) { var mother = this.Ooze(tile, this.Golden ? new Color(255, 176, 40) : new Color(196, 120, 176), 1.75f, 7 + 2 * this.Hard, .09, 58); mother.Chief = true; mother.Worth = this.ChiefWorth; this.Echo(() => this.Sound("slime")); return; }
        bool big = this.Plan.Final && this.Dice.NextDouble() < .25; double k = this.Dice.NextDouble();
        // Mother Dough's dough: from creamy to swampy. The Treasurer's servants have gilding.
        var tint = this.Golden ? new Color(255, 200 + (int)(30 * k), 60) : Color.Lerp(new Color(244, 226, 160), new Color(170, 214, 96), (float)k);
        this.Ooze(tile, tint, big ? 1.55f : .95f + .2f * (float)this.Dice.NextDouble(), big ? 3.2 : 1.1 + 1.1 * this.Hard, big ? .1 : .05 + .04 * this.Hard, big ? 78 : 92 + 40 * this.Hard);
    }
    /// <summary>Releases a slime from the ground. No bigger than 1.8: the game splits those itself.</summary>
    private Foe Ooze(Point tile, Color tint, float size, double hits, double harm, float speed)
    {
        var slime = new GreenSlime(new Vector2(tile.X, tile.Y) * 64, tint); slime.cute.Value = false; slime.Scale = size; var foe = this.Release(slime, hits, harm, speed);
        this.Echo(() => { this.Puff(Flow.Center(tile), tint * .8f); this.Spray(Flow.Center(tile), new Color(120, 84, 56), 8, 140, .5f, up: 90); }); return foe;
    }

    /// <summary>Every quarter of health the queen splits if only one person has been hitting her for the last five seconds.</summary>
    protected override void OnHit(Foe foe, long who, int dealt)
    {
        if (!foe.Chief) return; this.mauls[who] = this.Clock; float was = foe.Taken, full = foe.Body.MaxHealth / 4f; foe.Taken += dealt; if ((int)(was / full) == (int)(foe.Taken / full) || foe.Taken >= full * 4 || this.mauls.Values.Count(at => this.Clock - at < 5) > 1) return;
        var tile = Flow.Tile(foe.At); var tint = ((GreenSlime)foe.Body).color.Value; foreach (int side in new[] { -1, 1 }) this.Ooze(new Point(tile.X + side, tile.Y), tint, 1, 1.1 + 1.1 * this.Hard, .05 + .04 * this.Hard, 92 + 40 * this.Hard); this.Total += 2; this.split = 4;
        var spot = foe.At; this.Echo(() => { this.Sound("slimedead"); this.Spray(spot, tint, 26, 320, .7f, 8, up: 140); });
    }

    protected override void Steer(Foe foe, float dt)
    {
        Tame(foe); var slime = (GreenSlime)foe.Body; slime.readyToJump = -1; slime.timeSinceLastJump = 0; if (Reeling(foe)) { foe.Meal = null; foe.Ate = Math.Max(0, foe.Ate - dt * 2); return; }
        // Got smacked on the head: forgets about the bed for a moment and goes for the attacker.
        if (foe.Angry > 0 && foe.Meal is null) { var to = this.Closest(foe.At) - foe.At; if (to.Length() < 64 * 4) { this.Walk(foe, Vector2.Normalize(to + new Vector2(.1f, 0)), dt, 1.15f); slime.animateTimer = 300; return; } }
        float left = this.flow.At(foe.At); int walls = this.Level("walls");
        if (walls > 0 && !foe.Stopped && left <= 4.2f) { foe.Hold += dt; if (foe.Hold < 1.2f + 1.3f * walls) { slime.animateTimer = 300; if (this.Spark.NextDouble() < dt * 2) this.Knock(foe.At); return; } foe.Stopped = true; this.Echo(() => this.Sound("axchop")); }
        if (foe.Meal is not { } bed)
        {
            if (left <= .5f || (this.beds.Count == 0 && left <= 1.5f)) foe.Meal = this.FreeBed(foe); else { this.Walk(foe, this.flow.Step(foe.At), dt, .55f + .9f * Math.Max(0, (float)Math.Sin(foe.Age * 5 + foe.Stride))); slime.animateTimer = 300; }
            return;
        }
        var way = Flow.Center(bed) + new Vector2(0, -6) - foe.At; if (way.Length() > 10) { this.Walk(foe, Vector2.Normalize(way), dt, .8f); slime.animateTimer = 300; return; }
        slime.animateTimer = 200; this.Chew(foe, bed, dt); if (foe.Ate < this.meal) return;
        var at = foe.At; this.bitten.Add(bed); this.Lost += foe.Worth; foe.Counts = false; this.Foes.Remove(foe); this.Place.characters.Remove(foe.Body); this.Echo(() => { this.Sound("Duggy"); this.Puff(at, new Color(150, 110, 70)); this.Spray(at, new Color(110, 76, 50), 14, 170, .6f, up: 140); });
    }
    private void Knock(Vector2 at) => this.Echo(() => { this.Sound("woodWhack"); this.Spray(at, new Color(150, 104, 66), 3, 90, .4f); });
    /// <summary>Chewing: greens fly every half second.</summary>
    private void Chew(Foe foe, Point bed, float dt)
    {
        float before = foe.Ate; foe.Ate += dt; if (!this.Here || (int)(before * 2) == (int)(foe.Ate * 2)) return;
        if (this.beds.TryGetValue(bed, out var dirt)) dirt.shake((float)Math.PI / 14, (float)Math.PI / 36, this.Spark.Next(2) == 0); this.Spray(foe.At + new Vector2(0, -12), this.Spark.Next(2) == 0 ? new Color(96, 176, 60) : new Color(60, 128, 48), 5, 130, .5f, up: 110); if (this.Spark.Next(3) == 0) this.Sound("leafrustle");
    }
    protected override void Follow(Foe foe, float dt) { if (foe.Ate > 0 && foe.Ate < this.meal && foe.Meal is { } bed) this.Chew(foe, bed, dt); }

    private Point FreeBed(Foe foe)
    {
        var at = Flow.Tile(foe.At); if (this.beds.Count == 0) return at; var taken = this.Foes.Where(f => f != foe && f.Meal != null).Select(f => f.Meal!.Value).ToHashSet();
        return this.beds.Keys.Where(p => Math.Abs(p.X - at.X) <= 4 && Math.Abs(p.Y - at.Y) <= 4).OrderBy(p => Math.Abs(p.X - at.X) + Math.Abs(p.Y - at.Y) + (taken.Contains(p) ? 5 : 0) + (this.bitten.Contains(p) ? 3 : 0)).DefaultIfEmpty(at).First();
    }

    protected override void Think(float dt)
    {
        // The starter glows a little: at night you can't make out a slime without it.
        for (int i = 0; i < Math.Min(14, this.Foes.Count); i++) this.Shine($"slime{i}", this.Foes[i].At, .55f, Dough); if (this.Plan.Final) this.Shine("queen", this.queen - new Vector2(0, 90), 2.2f, Dough);
        this.queenHop = Math.Min(1, this.queenHop + dt / .9f); this.queen = Vector2.Lerp(this.queenFrom, this.queenTo, this.queenHop); if (this.airborne && this.queenHop >= 1) { this.airborne = false; var at = this.queen; this.Echo(() => { this.Sound("clubSmash"); this.Spray(at, new Color(206, 186, 130), 30, 320, .7f, 8, up: 160); }); }
        // Thunder scarecrows: the more there are, the more often. Lightning only strikes where a slime is already at a bed.
        this.litFor -= dt; this.split -= dt; int crow = this.Level("scarecrows"); if (!this.Leads || crow == 0 || this.crows.Count == 0 || (this.bolt -= dt) > 0) return;
        var prey = this.Foes.Where(f => this.flow.At(f.At) < 5).OrderByDescending(f => f.Ate).FirstOrDefault(); if (prey is null) { this.bolt = .5f; return; }
        this.bolt = 17 - 3.5f * crow; this.crowLit = Enumerable.Range(0, this.crows.Count).OrderBy(i => Vector2.DistanceSquared(this.crows[i], prey.At)).First(); this.litFor = .8f; this.Thunder(prey.At);
        foreach (var foe in this.Foes.Where(f => Vector2.Distance(f.At, prey.At) < 110).ToList()) this.Hurt(foe, foe == prey ? 1.6 : .7);
    }
    private void Thunder(Vector2 at) => this.Echo(() => { Utility.drawLightningBolt(at, this.Place); this.Sound("thunder_small"); Game1.flashAlpha = .35f; this.Spray(at, new Color(255, 244, 170), 14, 260, .4f, glow: true, up: 120); });

    // ───── Drawing ─────

    public override string Hint => T.Get(this.split > 0 ? "raid.crops.hint.split" : this.Foes.Any(f => f.Chief) ? "raid.crops.hint.chief" : this.Foes.Any(f => f.Ate > 0) ? "raid.crops.hint.eating" : this.Team ? "raid.crops.hint.two" : "raid.crops.hint");
    public override string Music => this.Plan.Final ? "cowboy_boss" : "cowboy_outlawsong";
    private Color Tint => this.Golden ? new Color(255, 214, 90) : new Color(190, 226, 110);

    public override IEnumerable<Goal> Goals()
    {
        foreach (var foe in this.Foes.OrderByDescending(f => f.Ate).ThenBy(f => this.flow.At(f.At))) yield return new(foe.At, foe.Ate > 0 ? new Color(255, 120, 90) : this.Tint, foe.Ate > 0);
        // Seasoned scouts see the next wave in advance. We only know the side until it changes, so we show the nest.
        if (this.Scouts >= 2 && this.Foes.Count == 0 && this.Coming) { yield return new(Flow.Center(this.nest), Color.White, false); if (this.Team) yield return new(Flow.Center(this.other), Color.White, false); }
    }

    public override void PaintWorld(SpriteBatch b)
    {
        base.PaintWorld(b); int walls = this.Level("walls");
        // Palisade: the higher the level, the denser the stakes. A gap is where a slime got through.
        if (walls > 0) foreach (var p in this.ring) if (walls == 3 || (walls == 2 ? (p.X + p.Y) % 3 < 2 : (p.X + p.Y) % 2 == 0)) Props.Stand(b, this.Sheet, this.Foes.Any(f => f.Stopped && f.Meal is null && Flow.Tile(f.At) == p) ? Props.StakesBroken : Props.Stakes, new Vector2(p.X * 64 + 32, p.Y * 64 + 62), scale: 3.4f);
        for (int i = 0; i < this.crows.Count; i++) { Props.Shadow(b, this.crows[i], 3); Props.Stand(b, this.Sheet, this.litFor > 0 && i == this.crowLit ? Props.ScarecrowLit : Props.Scarecrow, this.crows[i] + new Vector2(0, 4)); }
        foreach (var p in this.bitten) this.Crumbs(b, p);
        if (this.Plan.Final) { float up = (float)Math.Sin(this.queenHop * Math.PI) * 260; Props.Shadow(b, this.queen, 9 - up / 60, .8f); bool hop = this.queenHop < 1, left = this.queen.X > this.MyAt.X; var at = this.queen - new Vector2(0, up); var tint = new Color(225, 230, 235); float deep = Props.Depth(this.queen.Y);
            // The Treasurer flies over and lands, Mother Dough hops: crouches, stretches, flies, flops down. We don't mirror her: there's lettering on the beret.
            if (this.Golden) this.Portray(b, SagaCatalog.Last, hop ? 0 : 2, at, 4, left, tint, deep, 8, hop ? null : (int)(this.Clock * 2) % 2); else this.Portray(b, "kvashnya", hop ? 1 : 0, at, 4, false, tint, deep, 4, hop ? this.queenHop < .12f ? 0 : this.queenHop < .5f ? 1 : this.queenHop < .9f ? 2 : 3 : null); }
    }

    /// <summary>Scraps on the bed: tops and crumbs. What exactly died, the morning will tell.</summary>
    private void Crumbs(SpriteBatch b, Point p)
    {
        var at = Game1.GlobalToLocal(Game1.viewport, new Vector2(p.X * 64, p.Y * 64)); float depth = Props.Depth(p.Y * 64 + 58); int seed = p.X * 31 + p.Y * 17;
        for (int i = 0; i < 7; i++) { int x = (seed * (i + 3) * 7 % 13 + 1) * 4, y = (seed * (i + 5) * 11 % 8 + 6) * 4; b.Draw(Game1.staminaRect, new Rectangle((int)at.X + x, (int)at.Y + y, i % 2 == 0 ? 8 : 4, 4), null, i % 3 == 0 ? new Color(70, 48, 34) : i % 3 == 1 ? new Color(84, 140, 52) : new Color(56, 96, 40), 0, Vector2.Zero, SpriteEffects.None, depth); }
    }

    public override void PaintTop(SpriteBatch b)
    {
        base.PaintTop(b);
        foreach (var foe in this.Foes) Halo(b, foe.At - new Vector2(0, 16), 84 * foe.Body.Scale, (this.Golden ? new Color(120, 90, 10) : new Color(70, 96, 24)) * .7f);
        // How long the slime has left to chew: while the bar isn't full, the bed can still be saved.
        foreach (var foe in this.Foes) if (foe.Chief) this.Gauge(b, foe, 80 * foe.Body.Scale);
        foreach (var foe in this.Foes.Where(f => f.Ate > 0)) { var p = Game1.GlobalToLocal(Game1.viewport, foe.At + new Vector2(-24, -64 * foe.Body.Scale)); int w = (int)(40 * Math.Min(1, foe.Ate / this.meal)) / 4 * 4; b.Draw(Game1.staminaRect, new Rectangle((int)p.X, (int)p.Y, 48, 12), new Color(58, 32, 38)); b.Draw(Game1.staminaRect, new Rectangle((int)p.X + 4, (int)p.Y + 4, 40, 4), new Color(250, 226, 170)); b.Draw(Game1.staminaRect, new Rectangle((int)p.X + 4, (int)p.Y + 4, w, 4), new Color(226, 72, 48)); }
    }
}
