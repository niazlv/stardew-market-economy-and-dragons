using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Monsters;
using ValleyExchange.Core;
using ValleyExchange.Net;

namespace ValleyExchange.Saga.Raids;

/// <summary>
/// Sacks: shadows carry goods out of the depot and run for three exits. Catch one and the sack is back, let it get away and it's gone.
/// With several players they run in different directions at once, and a dropped sack won't come back by itself: anyone can pick it up while it lies there. During payback the leader comes out with the most valuable one.
/// </summary>
internal sealed class TheftRaid : Raid
{
    private static readonly Point[] Exits = { Yard.West, Yard.South, Yard.East };
    [Local] private readonly Flow[] flows; [Local] private readonly List<Point> doors; [Local] private readonly List<Point>[] gates;
    /// <summary>A sack without a thief. Lies means it's lying there waiting to be picked up: Rest seconds.</summary>
    private sealed class Loot { public int Num, Worth; public Vector2 From, Home; public float Age, Rest; public bool Lies; }
    private readonly List<Loot> loot = new(); [Local] private int came, sacks, way; private const float Patience = 15;
    private Vector2 taxman; private float taxSeen, dark; [Local] private float taxNext = 1.5f, darkNext = 26, stung;

    public TheftRaid(SagaHost host, Brief brief, GameLocation place) : base(host, brief, place)
    {
        var plan = this.Plan;
        var cost = Flow.Costs(place); this.flows = Exits.Select(e => new Flow(place, cost, new[] { e })).ToArray(); this.gates = this.flows.Select(f => f.Ring(2.5f, 3.5f, cost).Where(p => p.X >= Yard.Open.X && p.X < Yard.Open.Right && p.Y >= Yard.Open.Y).ToList()).ToArray();
        this.doors = YardPlan.Buildings(brief).Select(x => x.Door).ToList(); if (this.doors.Count == 0) this.doors.Add(Yard.DepotDoor);
        this.Total = (int)Math.Round((9 + plan.Strength * .2) * (plan.Final ? 1.2 : 1) * Factor(this.Crowd)); float at = 2; int left = this.Total;
        // The groups grow: loners at first, by the end they run in threes.
        var groups = new List<int>(); while (left > 0) { int n = Math.Min(left, 1 + groups.Count / 2); n = Math.Min(n, plan.Final ? 4 : 3); groups.Add(n); left -= n; }
        float step = (this.Length - 18) / groups.Count; for (int g = 0; g < groups.Count; g++) { for (int i = 0; i < groups[g]; i++) this.Due.Enqueue((at + i * .5f, g * 8 + i)); at += step; }
        for (int i = 0; i < this.Level("guards"); i++) this.Sentries.Add(new Sentry { Foot = YardPlan.AtDoor(this.doors[i % this.doors.Count], i % 2 == 0 ? 1 : -1), Reload = 3 + i });
        this.taxman = Flow.Center(new Point(24, 17)); this.Summon();
    }

    protected override int ChiefWorth => 3;
    protected override void Arrive(int tag)
    {
        // The run has to be long: from the depot it's four steps west, that's no chase.
        bool chief = tag == ChiefTag; int group = chief ? 0 : tag / 8, rank = chief ? 0 : tag % 8; var door = this.doors[(group + (this.Team ? rank : 0)) % this.doors.Count]; var ways = Enumerable.Range(0, 3).Where(i => this.flows[i].At(door) >= 17).ToList(); if (ways.Count == 0) ways = Enumerable.Range(0, 3).OrderByDescending(i => this.flows[i].At(door)).Take(1).ToList(); this.came++;
        // In pairs in one direction: nobody could catch them all if they scattered. The third and fourth run for the other exit. With several players they all scatter.
        if (rank % 2 == 0 || this.Team || !ways.Contains(this.way)) { var other = ways.Where(w => rank == 0 || w != this.way).DefaultIfEmpty(ways[0]).ToList(); this.way = other[this.Dice.Next(other.Count)]; }
        // The leader holds out twice as long as usual, but alternating hits from two players count double.
        var foe = this.Release(new ShadowBrute(new Vector2(door.X, door.Y) * 64), chief ? 7 + 3 * this.Hard : 1 + .8 * this.Hard, .05 + .03 * this.Hard, chief ? 96 : 130 + 40 * this.Hard); foe.Way = this.way; foe.Hold = chief ? 2 : 1.1f; foe.Body.Slipperiness = 4; if (chief) { foe.Chief = true; foe.Worth = this.ChiefWorth; foe.Body.Scale = 1.3f; } this.Emerge(foe.At);
        // Bailiffs without sacks: their job is to get in the way.
        if (this.came % (this.Plan.Final ? 4 : 6) == 3) { var at = this.Someone() + new Vector2(this.Dice.Next(2) == 0 ? -420 : 420, this.Dice.Next(-160, 160)); var tile = Flow.Tile(at); if (YardPlan.Free(this.Place, tile)) { var thug = this.Release(new ShadowBrute(tile.ToVector2() * 64), 1.6 + this.Hard, .07 + .04 * this.Hard, 0, counts: false); thug.Body.focusedOnFarmers = true; thug.Body.IsWalkingTowardPlayer = true; thug.Body.speed = 2; this.Fade(thug.At, null); } }
    }
    private void Smoke(Vector2 at) { this.Puff(at, new Color(90, 60, 130)); this.Spray(at, new Color(84, 60, 120), 12, 170, .6f, 8, fall: -40); }
    private void Fade(Vector2 at, string? cue) => this.Echo(() => { this.Smoke(at); if (cue != null) this.Sound(cue); });
    private void Emerge(Vector2 at) => this.Fade(at, "shadowDie");

    /// <summary>Two players hit the leader in turns: each such hit adds one more.</summary>
    protected override void OnHit(Foe foe, long who, int dealt)
    {
        if (!foe.Chief) return; bool pair = foe.By != 0 && foe.By != who && this.Clock - foe.HitAt < 4; foe.HitAt = this.Clock; if (!pair || foe.Body.Health <= 0) return;
        foe.By = who; foe.Body.takeDamage(dealt, 0, 0, false, 0, Me); var at = foe.At; this.Echo(() => { this.Sound("crit"); this.Spray(at - new Vector2(0, 40), new Color(255, 214, 90), 14, 260, .5f, 8, glow: true, up: 120); });
    }

    protected override void Steer(Foe foe, float dt)
    {
        if (!foe.Counts) return; Tame(foe); var time = Game1.currentGameTime; if (Reeling(foe)) return; if (foe.Hold > 0) { foe.Hold -= dt; foe.Body.Sprite.StopAnimation(); foe.Body.faceDirection(2); return; }
        var flow = this.flows[foe.Way]; float left = flow.At(foe.At); int walls = this.Level("walls");
        if (left <= .8f) { this.Lost += foe.Worth; this.Foes.Remove(foe); this.Place.characters.Remove(foe.Body); this.Fade(foe.At, "dwoop"); return; }
        if (walls > 0 && !foe.Stopped && left <= 3.6f) { foe.Stopped = true; foe.Hold = 1 + 1.3f * walls; this.Echo(() => this.Sound("woodWhack")); return; }
        var way = flow.Step(foe.At); var gap = foe.At - this.Closest(foe.At); float near = gap.Length();
        // Spots the chase and swerves aside, but doesn't give up on the way to the exit.
        if (near is > 1 and < 230) { var side = new Vector2(-way.Y, way.X); if (Vector2.Dot(side, gap) < 0) side = -side; way = Vector2.Normalize(way + side * .55f * (1 - near / 230)); if (this.flows[foe.Way].At(foe.At + way * 40) > left + 2) way = flow.Step(foe.At); }
        float pace = this.Plan.Final && this.taxSeen > 0 && Vector2.Distance(foe.At, this.taxman) < 380 ? 1.25f : 1; this.Walk(foe, way, dt, pace);
        var sprite = foe.Body.Sprite; switch (foe.Body.FacingDirection) { case 0: sprite.AnimateUp(time); break; case 1: sprite.AnimateRight(time); break; case 2: sprite.AnimateDown(time); break; default: sprite.AnimateLeft(time); break; }
    }

    /// <summary>With several players a beaten thief doesn't mean a saved sack yet: it has to be picked up.</summary>
    protected override void Fallen(Foe foe, bool dead) { if (!this.Team || !foe.Counts || !dead || foe.ByHelp) base.Fallen(foe, dead); }
    protected override void OnDown(Foe foe, bool dead) { if (!foe.Counts || !dead) return; this.loot.Add(new Loot { Num = ++this.sacks, Worth = foe.Worth, From = foe.At, Home = Flow.Center(this.doors[0]), Lies = this.Team && !foe.ByHelp }); this.Echo(() => this.Sound("moneyDial")); }

    protected override void Act(Hand hand, long who)
    {
        if (hand.What != Deed.Pick) { base.Act(hand, who); return; }
        if (this.loot.FirstOrDefault(l => l.Num == hand.Num) is not { Lies: true } sack) return; sack.Lies = false; sack.Age = 1.1f; this.Saved += sack.Worth; this.Credit(who, sack.Worth); this.Lift(sack.From);
    }
    private void Lift(Vector2 at) => this.Echo(() => { this.Sound("throw"); this.Spray(at, new Color(255, 214, 90), 10, 180, .5f, glow: true, up: 120); });
    private void Stow(Vector2 home) => this.Echo(() => { this.Sound("Ship"); this.Spray(home, new Color(255, 214, 90), 14, 200, .6f, glow: true, up: 120); });

    private void Haul(float dt)
    {
        foreach (var l in this.loot.ToList())
        {
            if (l.Lies)
            {
                l.Age = Math.Min(1, l.Age + dt); l.Rest += dt; if (this.Here && l.Age > .4f && Vector2.Distance(this.MyAt, l.From) < 72) this.Do(Deed.Pick, num: l.Num); if (!this.Leads || !l.Lies || l.Rest < Patience) continue;
                this.loot.Remove(l); this.Lost += l.Worth; this.Fade(l.From, "dwoop"); continue;
            }
            bool resting = l.Age < 1.1f; l.Age += dt; if (!this.Leads) continue; if (resting && l.Age >= 1.1f) this.Echo(() => this.Sound("throw")); if (l.Age >= 2.1f) { this.loot.Remove(l); this.Stow(l.Home); }
        }
    }

    protected override void Think(float dt)
    {
        this.Haul(dt);
        for (int i = 0; i < Math.Min(14, this.Foes.Count); i++) this.Shine($"thief{i}", this.Foes[i].At - new Vector2(0, 20), .7f, Violet);
        if (!this.Plan.Final) return;
        // Mr. Tithe doesn't carry sacks himself: he walks around with a lantern, urges his own on and puts out lights.
        this.taxSeen -= dt; this.dark -= dt; this.stung -= dt; if (this.taxSeen > 0) this.Shine("taxman", this.taxman + new Vector2(30, -20), 2.4f, Warm);
        // He burns each player on their own machine, but vanishes for everyone at once.
        if (this.Here && this.taxSeen > 0 && this.stung <= 0 && Vector2.Distance(this.MyAt, this.taxman) < 100) { this.stung = 3; Me.takeDamage(Harm(.06), true, null); }
        if (!this.Leads) return; if (this.taxSeen > 0 && !this.Away(this.taxman, 100)) { this.Fade(this.taxman, null); this.taxSeen = 0; this.taxNext = 4; }
        if ((this.taxNext -= dt) <= 0) { this.taxNext = 13; if (this.taxSeen > -20) this.Fade(this.taxman, null); var spots = new[] { new Point(8, 18), new Point(24, 26), new Point(40, 18), new Point(24, 17), new Point(15, 24), new Point(34, 24) }; this.taxman = spots.Select(Flow.Center).OrderBy(p => this.Away(p, 320) ? 0 : 1).ThenBy(_ => this.Dice.Next()).First(); this.taxSeen = 11.5f; this.Emerge(this.taxman); }
        if ((this.darkNext -= dt) <= 0) { this.darkNext = 24; this.dark = 5; this.Echo(() => this.Sound("ghost")); }
    }

    public override string Music => this.Plan.Final ? "cowboy_boss" : "spirits_eve";
    public override string Hint => T.Get(this.Foes.Any(f => f.Chief) ? "raid.theft.hint.chief" : this.loot.Any(l => l.Lies) ? "raid.theft.hint.sack" : "raid.theft.hint");
    public override IEnumerable<Goal> Goals() => this.loot.Where(l => l.Lies).OrderByDescending(l => l.Rest).Select(l => new Goal(l.From, new Color(255, 220, 110), l.Rest > Patience - 5)).Concat(this.Foes.Where(f => f.Counts).OrderBy(f => f.Chief ? 0 : 1).ThenBy(f => this.flows[f.Way].At(f.At)).Select(f => { float left = this.flows[f.Way].At(f.At); return new Goal(f.At, left < 9 ? new Color(255, 110, 80) : f.Chief ? new Color(255, 200, 70) : new Color(214, 176, 255), left < 9); }));

    public override void PaintWorld(SpriteBatch b)
    {
        base.PaintWorld(b);
        // The sack on the back: bounces while running and is always visible from behind.
        foreach (var foe in this.Foes) if (foe.Counts) { int dir = foe.Body.FacingDirection; float bob = foe.Hold > 0 ? 0 : (float)Math.Abs(Math.Sin(this.Clock * 11 + foe.Stride)) * 8; var at = foe.At + new Vector2(dir == 1 ? -26 : dir == 3 ? 26 : 0, -18 - bob); Props.Stand(b, this.Sheet, Props.Sack, at, foe.Chief ? Gilt : null, foe.Chief ? 5.4f : 3.6f, dir == 1, depth: Props.Depth(foe.At.Y + (dir == 0 ? 40 : dir == 2 ? -20 : 24))); }
        if (this.Level("walls") > 0) for (int i = 0; i < 3; i++) foreach (var p in this.gates[i]) Props.Stand(b, this.Sheet, this.Foes.Any(f => f.Way == i && f.Stopped && f.Hold <= 0) ? Props.StakesBroken : Props.Stakes, new Vector2(p.X * 64 + 32, p.Y * 64 + 62));
        foreach (var l in this.loot.Where(l => l.Age < 1.1f))
        {
            float hop = Math.Max(0, (float)Math.Sin(Math.Min(1, l.Age / .45f) * Math.PI)) * 50; Props.Shadow(b, l.From + new Vector2(0, 14), 4);
            // About to be hauled off: the sack shakes and blinks.
            bool late = l.Lies && l.Rest > Patience - 5; if (late && (int)(this.Clock * 6) % 3 == 0) continue; Props.Stand(b, this.Sheet, Props.Sack, l.From + new Vector2(late ? (float)Math.Sin(this.Clock * 40) * 3 : 0, 20 - hop), l.Worth > 1 ? Gilt : null, l.Worth > 1 ? 5.4f : 4);
        }
        if (this.Plan.Final && this.taxSeen > 0) { Props.Shadow(b, this.taxman + new Vector2(0, 30), 6); 
            // Rises out of a shadow and leaves into it: the "melted" row forwards and backwards.
            float shown = 11.5f - this.taxSeen, edge = Math.Min(shown, this.taxSeen); int? melt = edge < .6f ? 3 - (int)(edge / .15f) : null; bool left = this.taxman.X > this.MyAt.X; var at = this.taxman + new Vector2(0, 40);
            if (this.Golden) this.Portray(b, SagaCatalog.Last, 2, at, 4, left, still: (int)(this.Clock * 2) % 2); else this.Portray(b, "mytar", melt is null ? 0 : 2, at, 4, left, speed: 4, still: melt); }
    }

    private static readonly Color Gilt = new(255, 214, 110);
    public override void PaintTop(SpriteBatch b)
    {
        foreach (var l in this.loot) if (l.Lies) Halo(b, l.From, 90 + 10 * (float)Math.Sin(this.Clock * 5), new Color(150, 110, 20) * .8f); foreach (var foe in this.Foes) if (foe.Chief) this.Gauge(b, foe, 136);
        foreach (var foe in this.Foes) Halo(b, foe.At - new Vector2(0, 28), 105, new Color(84, 44, 150) * .8f);
        if (this.dark > 0) { float a = Math.Min(1, Math.Min(this.dark, 5 - this.dark) * 1.6f) * .55f; b.Draw(Game1.staminaRect, new Rectangle(0, 0, Game1.viewport.Width, Game1.viewport.Height), new Color(14, 8, 30) * a); foreach (var foe in this.Foes) { var p = Game1.GlobalToLocal(Game1.viewport, foe.At + new Vector2(0, -52)); foreach (int x in new[] { -12, 8 }) b.Draw(Game1.staminaRect, new Rectangle((int)p.X + x, (int)p.Y, 6, 6), new Color(255, 236, 140) * (a * 1.7f)); } }
        foreach (var l in this.loot.Where(l => l.Age >= 1.1f)) { float k = Math.Min(1, l.Age - 1.1f); k = k * k * (3 - 2 * k); Props.Stand(b, this.Sheet, Props.Sack, Vector2.Lerp(l.From, l.Home, k) + new Vector2(0, 20 - 220 * (float)Math.Sin(k * Math.PI)), l.Worth > 1 ? Gilt : null, depth: 1); }
        base.PaintTop(b);
    }
}
