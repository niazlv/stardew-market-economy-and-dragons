using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Monsters;
using ValleyExchange.Net;

namespace ValleyExchange.Saga;

/// <summary>
/// Mother Dough: a huge ball of starter. She jumps and sends out a wave, spits starter, pours puddles, at two thirds and one third
/// of health lets the little ones go, getting thinner and meaner. After the last jump she sticks to the ground: that's when to hit her.
/// </summary>
internal sealed class Kvashnya : GroundBoss
{
    /// <summary>There are never more little ones at once.</summary>
    internal const int MaxBrood = 5;
    private const int MaxPuddles = 7;
    private static readonly Color Dough = new(240, 220, 172), Crust = new(178, 132, 84), Edge = new(112, 74, 52), Sour = new(206, 210, 120), Foam = new(255, 248, 224), Alarm = new(226, 88, 52);

    private sealed class Glob { public Vector2 From, To; public float Age, Flight, Peak; public bool Child; }
    private sealed class Puddle { public Vector2 At; public float Radius, Age, Life; public int Seed; }
    /// <summary>The wave from a slam. While Age is below zero, only the edge it'll reach is visible on the ground.</summary>
    private sealed class Ring { public Vector2 At; public float Age, Reach, Radius; public double[] Gaps = Array.Empty<double>(); [Local] public bool Hit; }

    private readonly List<Glob> globs = new(); private readonly List<Puddle> puddles = new(); private readonly List<Ring> rings = new();
    private int beat; private float grow = 1, high; [Local] private float bubble; private bool weak; private (int Row, int Column)? pose;
    /// <summary>A springy body: stretch above zero means drawn out, below means squashed; it swings back to zero by itself.</summary>
    private float stretch, bounce, swell = 1;

    public Kvashnya(SagaHost host, Vector2 tile, int health, int damage) : base(host, "kvashnya", "Green Slime", tile, health, damage, new Point(120, 44)) { }
    public Kvashnya() : base("kvashnya", new Point(120, 44)) { }
    protected override Point BodySize => new((int)(176 * this.grow), (int)(136 * this.grow));
    protected override float Tall => 214 * this.grow + this.high;
    protected override bool Untouchable => this.high > 48;
    protected override bool CanTurn => this.high <= 0;
    protected override float Vulnerability => !this.weak ? 1 : this.KnowsWeakness ? 2 : 1.3f;
    internal bool Airborne => this.high > 0;
    internal int Puddles => this.puddles.Count;
    /// <summary>Where a strike is about to fall or roll to: so the check can dodge like a player.</summary>
    internal float Threat(Vector2 at) => Math.Max(this.Hazards.Where(h => !h.Over).Select(h => 1 - (Far(at, h.At) - h.Radius) / 60).DefaultIfEmpty(0).Max(), this.rings.Where(r => !r.Hit).Select(r => Far(at, r.At) > r.Reach + 30 || InGap(r, at, .75f) || (r.Age > 0 && Far(at, r.At) < r.Radius - 40) ? 0 : 1f).DefaultIfEmpty(0).Max());

    // ───── Rhythm ─────

    protected override IEnumerable<float> Next()
    {
        foreach (float w in this.Crawl(this.Phase switch { 0 => 1.4f, 1 => 1.1f, _ => .8f })) yield return w; int now = this.beat++;
        var act = this.Phase switch
        {
            0 => now % 2 == 0 ? this.Slams(1) : this.Spit(2, 1),
            1 => now % 2 == 0 ? this.Slams(2) : this.Spit(2, 3),
            _ => (now % 4) switch { 1 => this.Volley(7), 3 => this.Boil(), _ => this.Slams(3) },
        };
        foreach (float w in act) yield return w;
    }

    /// <summary>Crawls toward the player in jerks, like a snail.</summary>
    private IEnumerable<float> Crawl(float seconds)
    {
        this.Doing = "crawl"; this.pose = null; float squelch = 0;
        foreach (float _ in this.Over(seconds))
        {
            var to = this.HeroAt - this.Foot; float push = Math.Max(0, MathF.Sin(this.Clock * 6)); if (to.Length() > 150) this.Walk(Vector2.Normalize(to) * push * (120 + 50 * this.Phase) * this.Step); this.stretch += (push * .1f - .05f) * this.Step * 6;
            if ((squelch -= this.Step) < 0) { squelch = 1.05f; this.Sound("slime", 500 - this.Phase * 60); } yield return 0;
        }
    }

    /// <summary>Several jumps in a row. Only the last one has a wave with gaps: it also glues her to the ground.</summary>
    private IEnumerable<float> Slams(int count)
    {
        for (int i = 0; i < count; i++) foreach (float w in this.Jump(i == 0 ? .6f : .32f, .86f - .07f * this.Phase, i == count - 1)) yield return w;
        foreach (float w in this.Stuck(this.KnowsWeakness ? 2.6f : 1.5f)) yield return w;
    }

    private IEnumerable<float> Jump(float crouch, float flight, bool last)
    {
        this.Doing = "crouch"; this.pose = (1, 0); this.Sound("slimeHit", 400);
        foreach (float k in this.Over(crouch)) { this.stretch = -.22f * k + MathF.Sin(this.Clock * 55) * .02f * k; yield return 0; }
        Vector2 from = this.Foot, wish = this.HeroAt + this.HeroRun * .22f; if (Vector2.Distance(from, wish) > 560) wish = from + Vector2.Normalize(wish - from) * 560; var aim = this.Ground.Nearest(wish); float radius = 118 * this.grow;
        this.Mark(aim, radius, flight, 0, Alarm, .12f); this.rings.Add(new Ring { At = aim, Age = -flight, Reach = !last ? 178 : this.Phase == 0 ? 236 : 330, Gaps = last && this.Phase > 0 ? this.Gaps(3) : Array.Empty<double>() });
        this.Doing = "air"; this.Sound("dwop", 300); this.stretch = .3f; this.bounce = 0; this.Spray(from, 12, 170, 10, Dough, Crust);
        foreach (float k in this.Over(flight)) { this.Foot = Vector2.Lerp(from, aim, k); this.high = 4 * 210 * k * (1 - k) + .01f; this.pose = (1, k < .22f ? 1 : 2); this.stretch = MathHelper.Lerp(.26f, .08f, k); yield return 0; }
        this.Doing = "slam"; this.Foot = aim; this.high = 0; this.pose = (1, 3); this.stretch = -.36f; this.bounce = 0; this.Blast(aim, radius, 1); this.Shake(last ? 9 : 6); this.Sound("thudStep", 200); this.Sound("clubSmash"); this.Sound("slimedead", 500); this.Spray(aim, 26, 300, 20, Dough, Crust, Foam);
        this.Scenery?.temporarySprites.Add(new TemporaryAnimatedSprite(5, aim + new Vector2(-120, -44), Color.White * .7f, 8, false, 50f)); this.Scenery?.temporarySprites.Add(new TemporaryAnimatedSprite(5, aim + new Vector2(56, -44), Color.White * .7f, 8, true, 50f));
        if (!last && this.Phase == 2) this.Pour(aim, 60); yield return last ? .22f : .3f;
    }
    private double[] Gaps(int count) { double at = this.Dice.NextDouble() * Math.Tau; return Enumerable.Range(0, count).Select(i => at + Math.Tau * i / count).ToArray(); }

    private IEnumerable<float> Stuck(float seconds)
    {
        this.Doing = "stuck"; this.weak = true; if (this.Dice.Next(2) == 0) this.Bark("bark.kvashnya.stuck"); float tug = .4f;
        foreach (float k in this.Over(seconds)) { this.pose = (2, 2 + (int)(this.Clock * 5) % 2); if ((tug -= this.Step) < 0) { tug = .42f; this.bounce += 2.4f; this.Sound("slimeHit", 700); this.Spray(this.Foot, 4, 110, 8, Dough, Sour); } yield return 0; }
        this.weak = false; this.pose = null; this.bounce += 3; this.Sound("dwop", 900); this.Spray(this.Foot, 10, 160, 10, Dough, Crust);
    }

    /// <summary>A starter spit: one blob or a fan.</summary>
    private IEnumerable<float> Spit(int times, int fan)
    {
        for (int t = 0; t < times; t++)
        {
            this.Doing = "puff"; this.pose = (2, 0); this.Sound("gulp"); foreach (float k in this.Over(.42f)) { this.swell = 1 + .1f * k; yield return 0; }
            this.Doing = "spit"; this.pose = (2, 1); this.swell = 1; this.bounce -= 3; this.Sound("croak", 300); Vector2 aim = this.HeroAt + this.HeroRun * .35f - this.Foot; if (aim.Length() > 620) aim *= 620 / aim.Length();
            for (int i = 0; i < fan; i++) this.Throw(this.Foot + Vector2.Transform(aim, Matrix.CreateRotationZ((i - (fan - 1) / 2f) * .42f)), .92f); yield return .55f;
        }
        this.pose = null; yield return .25f;
    }

    /// <summary>A burst: blob after blob to where the player is now. If someone's already stuck, she aims past them: finishing them off isn't fair.</summary>
    private IEnumerable<float> Volley(int count)
    {
        this.Doing = "puff"; this.pose = (2, 0); this.Sound("gulp"); foreach (float k in this.Over(.55f)) { this.swell = 1 + .16f * k; yield return 0; }
        for (int i = 0; i < count; i++)
        {
            this.Doing = "volley"; this.pose = (2, i % 2); this.swell = 1.16f - .16f * i / count; this.bounce -= 1.6f; this.Sound("croak", 500 + i * 60); this.Throw(this.HeroAt + (this.Hero.hasBuff(Buff.slimed) ? Polar(this.Dice.NextDouble() * Math.Tau, 130 + this.Dice.Next(80)) : this.HeroRun * .3f + Polar(this.Dice.NextDouble() * Math.Tau, this.Dice.Next(50))), .95f); yield return .22f;
        }
        this.swell = 1; this.pose = null; yield return .6f;
    }

    /// <summary>Proofing: swells up as big as the whole forest and bursts into a wave and a rain of blobs. Then takes a long time to recover.</summary>
    private IEnumerable<float> Boil()
    {
        const float warn = 1.35f; this.Doing = "boil"; this.Bark("bark.kvashnya.boil"); this.pose = (1, 0); this.Mark(this.Foot, 176, warn, 0, Alarm, .12f); this.rings.Add(new Ring { At = this.Foot, Age = -warn, Reach = 380, Gaps = this.Gaps(3) }); this.Sound("bubbles");
        foreach (float k in this.Over(warn)) { this.swell = 1 + .3f * k + MathF.Sin(this.Clock * 45) * .025f * k; this.bubble -= this.Step * 6 * k; yield return 0; }
        this.swell = 1; this.stretch = -.3f; this.Blast(this.Foot, 176, .9); this.Shake(10); this.Sound("explosion", 600); this.Sound("slimedead"); this.Spray(this.Foot, 40, 380, 60, Dough, Crust, Foam); double turn = this.Dice.NextDouble() * Math.Tau;
        for (int i = 0; i < 6; i++) this.Throw(this.Foot + Polar(turn + i * Math.Tau / 6, 250) * new Vector2(1, .8f), .9f); yield return .25f; foreach (float w in this.Stuck(this.KnowsWeakness ? 2.4f : 1.4f)) yield return w;
    }

    /// <summary>New phase: lets the little ones go and gets thinner.</summary>
    protected override IEnumerable<float> Turn(int phase)
    {
        this.Doing = "split"; this.weak = false; this.swell = 1; this.beat = 0; this.pose = (3, 0); this.Sound("slimedead", 200); this.Sound("bubbles");
        foreach (float k in this.Over(1)) { this.stretch = MathF.Sin(this.Clock * 38) * .07f * k; this.swell = 1 + .14f * k; yield return 0; }
        int brood = Math.Min(phase == 1 ? 3 : 4, MaxBrood - Minions.Count(this.currentLocation)); double turn = this.Dice.NextDouble() * Math.Tau; this.Shake(7); this.Sound("slimeHit"); this.Spray(this.Foot, 30, 320, 60, Dough, Foam, Sour);
        for (int i = 0; i < brood; i++) this.Throw(this.Ground.Nearest(this.Foot + Polar(turn + i * Math.Tau / brood, 210)), .8f, child: true);
        float was = this.grow, now = phase == 1 ? .875f : .75f; foreach (float k in this.Over(.4f)) { this.Resize(MathHelper.Lerp(was, now, k)); this.swell = 1.14f - .14f * k; yield return 0; } this.pose = null; this.bounce = 3; yield return .5f;
    }
    /// <summary>Changes size without moving the sole.</summary>
    private void Resize(float to) { var foot = this.Foot; this.grow = to; this.Foot = foot; }

    protected override void Settle() => this.Resize(this.Phase switch { 0 => 1, 1 => .875f, _ => .75f });

    // ───── Every frame ─────

    private void Throw(Vector2 to, float flight, bool child = false)
    {
        this.globs.Add(new Glob { From = this.Foot, To = to, Flight = flight, Peak = 130 + Vector2.Distance(this.Foot, to) * .12f, Child = child }); this.Mark(to, child ? 44 : 60, flight, 0, child ? Dough : new Color(214, 170, 40), .1f);
    }

    protected override void Live()
    {
        float dt = this.Step; this.Touch(this.weak || this.Doing is "split" or "crouch" ? 0 : Math.Max(1, this.Power / 2));
        this.bounce += (-this.stretch * 260 - this.bounce * 9) * dt; this.stretch = Math.Clamp(this.stretch + this.bounce * dt, -.42f, .42f);
        foreach (var g in this.globs.ToList()) if ((g.Age += dt) >= g.Flight) { this.globs.Remove(g); this.Land(g); }
        foreach (var r in this.rings.ToList())
        {
            r.Age += dt; if (r.Age <= 0) continue; r.Radius = 40 + r.Age * 430; if (r.Radius > r.Reach) { this.rings.Remove(r); continue; }
            if (r.Hit || !this.Mortal || Math.Abs(Far(MeAt, r.At) - r.Radius) > 26 || InGap(r, MeAt, 1)) continue; r.Hit = true; if (this.Harm(.6)) { var away = MeAt - r.At; if (away.Length() > 1) { away.Normalize(); Me.setTrajectory((int)(away.X * 9), (int)(-away.Y * 9)); } }
        }
        foreach (var p in this.puddles.ToList()) { p.Age += dt; if (p.Age >= p.Life) { this.puddles.Remove(p); continue; } if (this.Mortal && MeIn(p.At, p.Radius * Spread(p) - 12)) Me.temporarySpeedBuff = Me.hasBuff(Buff.slimed) ? -.4f : -2.4f; }
        // Bubbles rise out of the dough; the meaner she is, the more often.
        if ((this.bubble -= dt) < 0 && this.high <= 0) { this.bubble = .5f - .14f * this.Phase; this.Toss(new Bit { At = this.Foot + new Vector2(this.Fun.Next(-60, 61) * this.grow, 2), High = this.Fun.Next(60, 130) * this.grow, Rise = 26, Weight = 0, Speed = new Vector2(this.Fun.Next(-12, 13), 0), Life = .7f, Look = Bubble }); }
    }

    private static float Spread(Puddle p) => Math.Min(Math.Min(1, p.Age * 5), Math.Max(0, (p.Life - p.Age) / 1.2f)); 
    private void Pour(Vector2 at, float radius)
    {
        if (!this.Ground.Dry(at)) return; var fresh = this.puddles.Where(p => p.Life - p.Age > 1.2f).ToList(); for (int i = 0; i <= fresh.Count - MaxPuddles; i++) fresh[i].Life = fresh[i].Age + 1.1f; // Extra ones dry up, oldest first.
        this.puddles.Add(new Puddle { At = at, Radius = radius, Life = 9, Seed = this.Dice.Next(100) });
    }

    private void Land(Glob g)
    {
        this.Spray(g.To, g.Child ? 8 : 14, 190, 6, g.Child ? Dough : Sour, Foam, Crust); this.Sound(g.Child ? "slime" : "slimeHit", 900);
        if (g.Child)
        {
            if (!this.Leads || Minions.Count(this.currentLocation) >= MaxBrood) return; var kid = new GreenSlime(g.To - new Vector2(32, 40), new Color(255, 232, 110)) { readyToMate = int.MaxValue }; kid.cute.Value = false; Minions.Add(this.currentLocation, kid, Math.Clamp(this.MaxHealth / 40, 20, 140), Math.Clamp(this.Power / 3, 3, 16)); return;
        }
        this.Blast(g.To, 60, .45, sour: true); this.Pour(g.To, 58);
    }

    /// <summary>The game's "slimed" debuff, with the same leniencies as with ordinary slimes.</summary>
    protected override void Spoil() { if (Game1.random.Next(11) < Me.Immunity || Me.hasBuff(Buff.squidInkRavioli) || Me.hasTrinketWithID("BasiliskPaw")) return; Me.applyBuff(Buff.slimed); this.Sound("slime"); }

    public override int takeDamage(int damage, int xTrajectory, int yTrajectory, bool isBomb, double addedPrecision, Farmer who)
    {
        int dealt = base.takeDamage(damage, xTrajectory, yTrajectory, isBomb, addedPrecision, who); if (dealt > 0) { this.bounce -= this.weak ? 3.2f : 1.8f; this.Sound("slimeHit", 600); this.Spray(Vector2.Lerp(this.Foot, who.getStandingPosition(), .35f), this.weak ? 9 : 5, 170, 60, Dough, Crust, Foam); } return dealt;
    }

    // ───── Sourdough: only against several ─────

    /// <summary>Drags one player into the dough. The others have six seconds to knock them out, or she grows on them.</summary>
    protected override int CageBlows => 4;
    protected override Plight? Vex(List<Farmer> able) => this.Catch(able, 1.6f, 6);
    protected override void Lost(Plight t) => this.Health = Math.Max(this.Health, Math.Min(this.Ceiling, this.Health + (int)(this.MaxHealth * .06f)));
    protected override void OnStage(Plight t)
    {
        if (t.Stage == 1) { this.Sound("bubbles"); this.Bark("bark.kvashnya.dough"); } else if (t.Stage == 2) { this.Sound("gulp"); this.Sound("slimedead", 700); this.Shake(4); this.Spray(t.At, 22, 200, 20, Dough, Crust, Foam); }
        else { this.Sound(t.Stage == 3 ? "slimedead" : "gulp", 900); this.Spray(t.At, 34, 280, 60, Dough, Crust, Foam); if (t.Stage == 4) { this.bounce += 4; this.Sound("healSound"); for (int i = 0; i < 18; i++) this.Toss(new Bit { At = t.At + new Vector2(this.Fun.Next(-40, 41), 0), Age = -.03f * i, Life = .7f, Size = 8, Color = Foam, Home = () => this.Foot }); if (t.Mine) this.Bite(1.2); } }
    }
    protected override void PaintTrouble(SpriteBatch b, Plight t)
    {
        if (t.Stage != 1) return; var at = t.Who.getStandingPosition(); float k = Math.Clamp(t.Age / t.Warn, 0, 1), r = 26 + 46 * k; Blot(b, at, r + 6, Edge * .8f, 3, .00012f, this.Clock * 4); Blot(b, at, r, Crust, 3, .00013f, this.Clock * 4); Blot(b, at - new Vector2(0, 5), r - 5, Dough, 3, .00014f, this.Clock * 4);
        // It stretches toward them from Mother Dough herself: you can see who is after whom.
        for (float d = 60; d < Vector2.Distance(this.Foot, at) * k; d += 34) { var p = this.Foot + Vector2.Normalize(at - this.Foot) * d; Blot(b, p, 20, Edge * .7f, (int)d, .00012f); Blot(b, p, 15, Dough, (int)d, .00013f); }
    }

    protected override void OnDeath() { this.globs.Clear(); this.rings.Clear(); this.puddles.Clear(); this.high = 0; this.weak = false; this.Doing = "dead"; this.Shake(8); this.Sound("slimedead", 100); this.Sound("bubbles"); this.Spray(this.Foot, 50, 340, 90, Dough, Crust, Foam); }

    // ───── Drawing ─────

    private static Texture2D? bubbleArt, globArt;
    private static Texture2D Bubble => bubbleArt ??= Pixels(new() { ['o'] = Crust, ['.'] = default, ['w'] = Foam, ['d'] = Dough * .6f }, ".ooo.", "owddo", "odddo", "odddo", ".ooo.");
    private static Texture2D GlobArt => globArt ??= Pixels(new() { ['o'] = new(120, 104, 44), ['s'] = new(170, 172, 84), ['m'] = Sour, ['w'] = new(240, 242, 186), ['.'] = default },
        "...oooo...", ".oommmmoo.", ".omwwmmmo.", "ommwwmmmmo", "ommmmmmmmo", "ommmmmmmso", "osmmmmmsso", ".ossmmsso.", ".oossssoo.", "...oooo...");

    protected override void PaintHazards(SpriteBatch b)
    {
        foreach (var p in this.puddles)
        {
            float r = p.Radius * Spread(p); if (r < 6) continue; Blot(b, p.At, r + 6, Edge * .8f, p.Seed, .00012f); Blot(b, p.At, r, new Color(176, 176, 88), p.Seed, .00013f); Blot(b, p.At - new Vector2(0, 5), r - 5, Sour, p.Seed, .00014f); Blot(b, p.At - new Vector2(r * .2f, r * .16f), r * .42f, new Color(232, 234, 164), p.Seed + 3, .000145f);
            float pop = (p.Age * .8f + p.Seed * .37f) % 1; var at = p.At + new Vector2(((p.Seed * 7 + (int)(p.Age * .8f + p.Seed * .37f) * 13) % 9 - 4) * r * .13f, 0); if (r > 30) b.Draw(Bubble, Game1.GlobalToLocal(Game1.viewport, at), null, Color.White * (1 - pop * pop), 0, new Vector2(2.5f), 1 + 3 * pop, SpriteEffects.None, .00015f);
        }
        base.PaintHazards(b); foreach (var r in this.rings) this.PaintRing(b, r); foreach (var g in this.globs) this.PaintGlob(b, g);
    }

    private static bool InGap(Ring r, Vector2 at, float wide) { double a = Math.Atan2((at.Y - r.At.Y) / Squash, at.X - r.At.X); return r.Gaps.Any(g => Math.Abs(Math.IEEERemainder(a - g, Math.Tau)) < .44 * wide); }

    /// <summary>Before the strike, a dotted line along the wave's edge with gaps; after, a running wall of dough.</summary>
    private void PaintRing(SpriteBatch b, Ring r)
    {
        bool wave = r.Age > 0; float radius = wave ? r.Radius : r.Reach; int n = (int)(Math.Tau * radius / (wave ? 9 : 26)); float fade = wave ? Math.Clamp((r.Reach - r.Radius) / 60, .25f, 1) : .8f;
        for (int i = 0; i < n; i++)
        {
            double a = Math.Tau * i / n + (wave ? 0 : this.Clock * .3f); var at = r.At + Polar(a, radius) * new Vector2(1, Squash); if (InGap(r, at, 1)) continue; var p = Game1.GlobalToLocal(Game1.viewport, at); int x = (int)p.X / 4 * 4, y = (int)p.Y / 4 * 4; float depth = Math.Clamp(at.Y / 10000f, .001f, .99f);
            void Box(int dx, int dy, int w, int h, Color c) => b.Draw(Game1.staminaRect, new Rectangle(x + dx, y + dy, w, h), null, c * fade, 0, Vector2.Zero, SpriteEffects.None, depth + (dy + 40) * 1e-7f);
            if (!wave) { b.Draw(Game1.staminaRect, new Rectangle(x - 4, y, 12, 4), null, Alarm, 0, Vector2.Zero, SpriteEffects.None, .0003f); b.Draw(Game1.staminaRect, new Rectangle(x - 4, y + 4, 12, 4), null, Edge * .6f, 0, Vector2.Zero, SpriteEffects.None, .0003f); continue; }
            int lift = 12 + (int)(MathF.Sin(i * 1.7f + this.Clock * 20) * 1.5f + 1.5f) * 4; Box(-8, 0, 16, 4, Edge); Box(-8, -lift, 16, lift, Dough); Box(-8, -4, 16, 4, Crust); Box(-8, -lift - 4, 16, 4, i % 3 == 0 ? Foam : Crust);
        }
        // The gap is visible in advance: a light path from the center to the edge.
        if (!wave) foreach (double g in r.Gaps) for (float d = 90; d < r.Reach; d += 28) { var p = Game1.GlobalToLocal(Game1.viewport, r.At + Polar(g, d) * new Vector2(1, Squash)); b.Draw(Game1.staminaRect, new Rectangle((int)p.X / 4 * 4 - 4, (int)p.Y / 4 * 4 - 4, 8, 8), null, Foam * .75f, 0, Vector2.Zero, SpriteEffects.None, .0003f); }
    }

    private void PaintGlob(SpriteBatch b, Glob g)
    {
        float k = g.Age / g.Flight, up = 70 * this.grow * (1 - k) + 4 * g.Peak * k * (1 - k); var at = Vector2.Lerp(g.From, g.To, k); Shadow(b, at, 2.4f, .6f); float wob = MathF.Sin(g.Age * 22) * .14f;
        b.Draw(GlobArt, Game1.GlobalToLocal(Game1.viewport, at - new Vector2(0, up)), null, g.Child ? new Color(255, 236, 196) : Color.White, 0, new Vector2(5, 5), new Vector2(4 * (1 + wob), 4 * (1 - wob)) * (g.Child ? 1.25f : 1), SpriteEffects.None, Math.Clamp((at.Y + 60) / 10000f, .001f, .99f));
    }

    protected override void PaintBody(SpriteBatch b)
    {
        float air = Math.Clamp(this.high / 210, 0, 1); Circle(b, this.Foot - new Vector2(0, 26 * this.grow * (1 - air)), (120 - 40 * air) * this.grow, Color.Black * .36f, .00039f); var (row, column) = this.SinceHit < .12f && this.high <= 0 && this.Doing is "crawl" ? (3, 0) : this.pose ?? (0, (int)(this.Clock * 5) % 4);
        bool open = this.weak && this.KnowsWeakness;
        if (open) foreach (var off in Sides) this.Jelly(b, this.Mask, column, row, 1, Gold(this.Clock), off, -2e-5f); this.Jelly(b, this.Sheet, column, row, 1, Color.White, Vector2.Zero, 0); if (this.SinceHit < .1f) this.Jelly(b, this.Mask, column, row, 1, new Color(255, 235, 225) * .6f, Vector2.Zero, 1e-5f); if (open) Arrow(b, this.Foot - new Vector2(0, this.Tall + 14), this.Clock);
    }

    /// <summary>A body of strips: the top lags behind the bottom, so the dough wobbles instead of sliding like cardboard.</summary>
    private void Jelly(SpriteBatch b, Texture2D sheet, int column, int row, float tall, Color tint, Vector2 shift, float over)
    {
        const int band = 4; float size = 4 * this.grow * this.swell, sx = size * (1 - this.stretch * .75f), sy = size * (1 + this.stretch) * tall, sway = 3 + Math.Min(8, Math.Abs(this.bounce) * 1.6f); var at = Game1.GlobalToLocal(Game1.viewport, this.Foot + new Vector2(0, 18 * this.grow - this.high)) + shift; float depth = Math.Clamp((this.Foot.Y + 8) / 10000f, .001f, .99f) + over;
        for (int y = 0; y < 64; y += band)
        {
            float up = 64 - y; int top = (int)MathF.Round(at.Y - up * sy), bottom = (int)MathF.Round(at.Y - (up - band) * sy), x = (int)MathF.Round(at.X - 32 * sx + MathF.Sin(this.Clock * 4.5f + y * .13f) * sway * up / 64); if (bottom > top) b.Draw(sheet, new Rectangle(x, top, (int)MathF.Round(64 * sx), bottom - top), new Rectangle(column * 64, row * 64 + y, 64, band), tint, 0, Vector2.Zero, SpriteEffects.None, depth);
        }
    }

    protected override void PaintDeath(SpriteBatch b, float s)
    {
        if (s > 2.6f) return; float melt = Math.Clamp((s - 1.5f) / 1.1f, 0, 1); var pool = this.Foot + new Vector2(0, 2); float wide = (110 + 70 * MathF.Sqrt(Math.Min(1, s / 1.2f))) * this.grow, seen = 1 - melt; Blot(b, pool, wide + 6, Edge * seen, 5, .00012f); Blot(b, pool, wide, Crust * seen, 5, .00013f); Blot(b, pool - new Vector2(0, 5), wide - 6, Dough * seen, 5, .00014f); Blot(b, pool + new Vector2(wide * .34f, wide * .3f), wide * .2f, Foam * seen, 2, .000145f); this.stretch = 0; this.Jelly(b, this.Sheet, Math.Min(3, 1 + (int)(s / .45f)), 3, 1 - .5f * melt, Color.White * (1 - melt), Vector2.Zero, 0);
    }
}
