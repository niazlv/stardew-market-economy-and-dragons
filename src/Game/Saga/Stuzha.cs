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
/// Old Rime doesn't fly away: she glides around the player low over the ground and strikes from afar: a fan of icicles, a gust of wind, a frost trap.
/// While the ice pillars stand, she heals. Smash them all and she's stunned, and that's the best moment to hit.
/// </summary>
internal sealed class Stuzha : Dragon
{
    private readonly List<IcePillar> pillars = new(); private int next; private float coldSince = -99, orbit; private bool shattered;
    public Stuzha(SagaHost host, Vector2 tile, int health, int damage) : base(host, "stuzha", tile, health, damage, Breath.Ice) { }
    public Stuzha() : base("stuzha", Breath.Ice) { }
    /// <summary>A pillar may lag behind the snapshot: we drop the empty slots, the next snapshot brings them back.</summary>
    internal override void Mended(bool fresh) { this.pillars.RemoveAll(p => p is null); base.Mended(fresh); }

    protected override void Think(float seconds)
    {
        int standing = this.pillars.Count(p => p.Standing); if (this.Leads && standing > 0) this.pillars.RemoveAll(p => !p.Standing); // The broken one is already gone from the world: it has no place in the snapshot.
        if (standing > 0) { if (this.Leads) this.mend += this.MaxHealth * .0035f * standing * seconds; if (this.mend >= 1) { int heal = (int)this.mend; this.mend -= heal; this.Health = Math.Min(this.Ceiling, this.Health + heal); } if (this.Every(.5f)) this.Threads(); }
        else if (this.pillars.Count > 0) { this.pillars.Clear(); this.coldSince = this.Clock; this.shattered = true; }
        base.Think(seconds);
    }
    private float mend;

    protected override IEnumerable<float> Round()
    {
        if (this.shattered) { this.shattered = false; foreach (float w in this.Daze(3.2f)) yield return w; }
        if (this.pillars.Count == 0 && this.Clock - this.coldSince > 16) foreach (float w in this.Freeze(2 + this.Phase)) yield return w;
        for (int i = 0; i <= (this.Phase + 1) / 2 + 1; i++)
        {
            foreach (float w in this.Glide(.95f - .1f * this.Phase)) yield return w; if (this.shattered) yield break;
            switch (this.next++ % 4)
            {
                case 0: foreach (float w in this.Fan(5 + 2 * this.Phase, .9f + .15f * this.Phase, .75f, 470 + 50 * this.Phase)) yield return w; if (this.Phase == 2) foreach (float w in this.Fan(6, .8f, .5f, 520)) yield return w; break;
                case 1: foreach (float w in this.Snare(150, 1.15f - .1f * this.Phase, 1)) yield return w; break;
                case 2:
                    // The wind drags you to where spikes are coming out of the ground.
                    var dir = this.HeroAt - this.Foot; dir = new Vector2(Math.Sign(dir.X) | 1, 0); this.Rain(6 + 4 * this.Phase, 360, 1.3f, .16f, .9f); foreach (float w in this.Gust(dir, 1.9f + .3f * this.Phase, 170 + 25 * this.Phase)) yield return w; break;
                default: foreach (float w in this.Lunge()) yield return w; break;
            }
            if (this.shattered) yield break;
        }
        foreach (float w in this.LandNear(200, .6f)) yield return w; foreach (float w in this.Rest(2.4f - .2f * this.Phase)) yield return w;
    }

    /// <summary>Glides in an arc around the player and doesn't let them get close.</summary>
    private IEnumerable<float> Glide(float seconds)
    {
        this.Shown.Add("glide"); this.orbit += this.Roll(1.1f, 2.1f) * (this.Dice.Next(3) == 0 ? -1 : 1); var to = this.HeroAt + new Vector2(MathF.Cos(this.orbit) * 270, MathF.Sin(this.orbit) * 150 - 10); this.Sound("batFlap");
        var from = this.Foot; float low = this.Alt; this.Now = Pose.Fly; this.Right = to.X > from.X; var side = new Vector2(-(to - from).Y, (to - from).X) * .22f;
        foreach (float w in this.Tween(seconds, k => { float e = k * k * (3 - 2 * k); this.Foot = Vector2.Lerp(from, to, e) + side * MathF.Sin(k * MathF.PI); this.Alt = MathHelper.Lerp(low, 44, e); if (this.Every(.1f)) this.Spark(this.Foot - new Vector2(0, this.Alt + 30)); })) yield return w; this.Face(this.HeroAt);
    }

    /// <summary>A straight dash through the player, leaving ice behind her.</summary>
    private IEnumerable<float> Lunge()
    {
        this.Shown.Add("lunge"); this.Face(this.HeroAt); var dir = this.HeroAt - this.Foot; if (dir.LengthSquared() < 1) dir = Vector2.UnitX; dir.Normalize(); var from = this.Foot; var to = this.HeroAt + dir * 300; float length = Vector2.Distance(from, to); int n = (int)(length / 70);
        for (int i = 1; i <= n; i++) this.Blaze(from + dir * i * 70, 46, .8f + i * .03f, .5f + .4f * this.Phase, Light); this.Now = Pose.Rest; this.Sound("coldSpell"); yield return .7f; this.Strike(); this.Sound("swordswipe", 300); this.Right = dir.X >= 0;
        foreach (float w in this.Tween(.42f, k => { this.Foot = Vector2.Lerp(from, to, k); this.Alt = 30; })) yield return w;
    }

    /// <summary>Raises pillars in a circle around the player, a few steps away.</summary>
    private IEnumerable<float> Freeze(int count)
    {
        this.Shown.Add("pillars"); this.Face(this.HeroAt); this.Now = Pose.Spit; this.Sound("coldSpell"); float turn = this.Roll(0, MathF.Tau); var spots = new List<Vector2>();
        for (int i = 0; i < count; i++) { float a = turn + i * MathF.Tau / count; var at = this.Ground.Spot(this.HeroAt + new Vector2(MathF.Cos(a) * 330, MathF.Sin(a) * 220), 0); if (spots.Any(s => Vector2.Distance(s, at) < 100)) continue; spots.Add(at); this.Mark(at, 52, .9f, Light, this.Alarm, .15f); }
        yield return .9f; this.Sound("frozen"); this.Host.Lair.Shake(6);
        if (this.Leads) foreach (var at in spots) { var p = new IcePillar(this.Host, at, this.KnowsWeakness ? 1 : 3); Lair.Label(p, this.Number()); this.pillars.Add(p); p.currentLocation = this.currentLocation; this.currentLocation.characters.Add(p); } this.shattered = false; yield return .3f;
    }

    /// <summary>Threads of cold from the pillars to her: you can see where the health comes from.</summary>
    private void Threads()
    {
        var heart = this.Foot - new Vector2(0, this.Alt + 80); foreach (var p in this.pillars.Where(p => p.Standing)) for (int i = 0; i < 3; i++) this.Scenery?.temporarySprites.Add(new TemporaryAnimatedSprite("TileSheets\\Projectiles", new Rectangle(32, 32, 16, 16), 900, 1, 0, p.Top - new Vector2(16, 16), false, false, .97f, .004f, Color.White, 2.4f, 0, 0, .1f) { motion = (heart - p.Top) / 50f, delayBeforeAnimationStart = i * 140 });
        if (this.Every(2)) this.Sound("healSound");
    }

    protected override IEnumerable<float> Shift(int phase)
    {
        foreach (float w in this.Roar(1)) yield return w; this.Rings(1 + phase, .95f, .34f); yield return 1.3f; if (this.pillars.Count == 0) foreach (float w in this.Freeze(2 + phase)) yield return w;
    }

    // ───── Ice block: only against several ─────

    /// <summary>Locks one player in ice. It can't be broken from inside: friends hit it, or they get out on their own after seven seconds, chilled.</summary>
    protected override int CageBlows => 5;
    protected override Plight? Vex(List<Farmer> able) => this.Catch(able, 1.6f, 7);
    protected override void OnStage(Plight t)
    {
        if (t.Stage == 1) { this.Sound("coldSpell"); return; } this.Sound(t.Stage == 2 ? "frozen" : "breakingGlass"); if (t.Stage == 2) this.Host.Lair.Shake(5);
        for (int i = 0; i < 12; i++) { float a = i * MathF.Tau / 12; this.Spark(t.At + new Vector2(MathF.Cos(a) * 56, MathF.Sin(a) * 34)); } if (t.Stage < 3) return;
        for (int i = 0; i < 5; i++) this.Scenery?.temporarySprites.Add(new TemporaryAnimatedSprite(13, t.At + new Vector2(this.Fun.Next(-64, 0), this.Fun.Next(-120, -30)), Color.White, 10, i % 2 == 0, 55) { layerDepth = (t.At.Y + 40) / 10000f, delayBeforeAnimationStart = i * 45 }); if (t.Stage == 4 && t.Mine) this.Bite(1.8);
    }
    protected override void PaintTrouble(SpriteBatch b, Plight t)
    {   // Frost draws in toward the feet: the narrower the ring, the less time there is.
        if (t.Stage != 1) return; var at = t.Who.getStandingPosition(); float k = Math.Clamp(t.Age / t.Warn, 0, 1), r = 190 - 120 * k; var c = new Color(60, 150, 245); Circle(b, at, 70, c * (.2f + .4f * k), .00012f); Rim(b, at + new Vector2(0, 4), r, Color.Black * .3f, .00013f); Rim(b, at, r, Color.Lerp(c, Color.White, .3f + .5f * k), .00014f);
        for (int i = 0; i < 8; i++) { float a = i * MathF.Tau / 8 + k * 2; var p = at + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * Squash); b.Draw(this.Host.Lair.Props, Game1.GlobalToLocal(Game1.viewport, p), new Rectangle(176, 68, 16, 17), Color.White, 0, new Vector2(8, 17), 2 + 2 * k, SpriteEffects.None, (p.Y + 4) / 10000f); }
    }

    protected override void Perish(float seconds) { foreach (var p in this.pillars) p.Break(this.Leads); this.pillars.Clear(); base.Perish(seconds); }
}

/// <summary>An ice pillar: heals Old Rime while it stands. Breaks in three hits, or in one if you know the weakness.</summary>
internal sealed class IcePillar : Monster, IStage
{
    public SagaHost Host { get; private set; } = null!; private float grown, hurt = 9; private int seen;
    public bool Standing => this.Health > 0;
    /// <summary>It stands still, so the monster's network position is enough for everyone.</summary>
    public Vector2 Foot => this.Position + new Vector2(40, 70);
    public Vector2 Top => this.Foot - new Vector2(0, 110);

    public IcePillar() { }
    public void Adopt(SagaHost host) => this.Host = host;
    public IcePillar(SagaHost host, Vector2 foot, int blows) : base("Serpent", foot - new Vector2(40, 70))
    {
        this.Host = host; this.Health = this.MaxHealth = blows; this.DamageToFarmer = 0; this.resilience.Value = 0; this.missChance.Value = 0; this.Slipperiness = 99999; this.isGlider.Value = true; this.ignoreDamageLOS.Value = true; this.HideShadow = true; this.objectsToDrop.Clear(); this.ExperienceGained = 0; this.IsWalkingTowardPlayer = false;
    }
    public override Rectangle GetBoundingBox() => new((int)this.Foot.X - 44, (int)this.Foot.Y - 76, 88, 90);
    public override bool OverlapsFarmerForDamage(Farmer who) => false;
    /// <summary>A guest doesn't remove a broken pillar themselves: otherwise the last hit would never reach the host and the pillar would heal the dragon forever.</summary>
    public override bool ShouldMonsterBeRemoved() => this.Health <= 0 && Net.Link.Leads;
    public override void MovePosition(GameTime time, xTile.Dimensions.Rectangle viewport, GameLocation place) { }
    public override void shedChunks(int number, float scale) { }
    public override void reloadSprite(bool onlyAppearance = false) { base.reloadSprite(onlyAppearance); if (this.Host != null) this.HideShadow = true; }
    public override void behaviorAtGameTick(GameTime time) { }
    /// <summary>Grows and cracks on each machine by itself: another player's hit shows in the health.</summary>
    public override void update(GameTime time, GameLocation location) { base.update(time, location); float dt = (float)time.ElapsedGameTime.TotalSeconds; this.grown += dt; this.hurt += dt; if (this.Health < this.seen) { this.hurt = 0; if (this.Health <= 0) this.Break(false); } this.seen = this.Health; }
    /// <summary>Each hit chips off a third, whatever the weapon.</summary>
    public override int takeDamage(int damage, int xTrajectory, int yTrajectory, bool isBomb, double addedPrecision, Farmer who) { this.Health -= isBomb ? this.MaxHealth : 1; this.hurt = 0; this.currentLocation?.playSound("stoneCrack"); if (this.Health <= 0) this.Break(); return 1; }
    private bool broken;
    /// <param name="loud">Everyone hears the ringing, so only the one who broke it rings.</param>
    public void Break(bool loud = true)
    {
        if (this.broken) return; this.broken = true; if (this.Health > 0 && Net.Link.Leads) this.Health = 0; var place = this.currentLocation; if (place is null) return; if (loud) place.playSound("breakingGlass"); if (place != Game1.currentLocation) return;
        for (int i = 0; i < 4; i++) place.temporarySprites.Add(new TemporaryAnimatedSprite(13, this.Foot + new Vector2(Game1.random.Next(-64, 0), Game1.random.Next(-140, -40)), Color.White, 10, i % 2 == 0, 55) { layerDepth = (this.Foot.Y + 20) / 10000f, delayBeforeAnimationStart = i * 45 });
    }

    public override void draw(SpriteBatch b)
    {
        if (this.Host is null) return; float grow = Math.Clamp(this.grown * 5, .1f, 1); int h = (int)(44 * grow); var pos = Game1.GlobalToLocal(Game1.viewport, this.Foot + new Vector2(this.hurt < .15f ? Game1.random.Next(-1, 2) * 4 : 0, 12)); bool cracked = this.Health < this.MaxHealth; float z = (this.Foot.Y + 8) / 10000f, glow = .5f + .5f * MathF.Sin(this.grown * 5);
        Boss.Circle(b, this.Foot + new Vector2(0, 6), 60, new Color(120, 210, 255) * (.22f + .16f * glow), .00013f);
        b.Draw(this.Host.Lair.Props, pos, new Rectangle(cracked ? 54 : 28, 56, 24, h), Color.White, 0, new Vector2(12, h), 4, SpriteEffects.None, z);
        if (this.MaxHealth == 1) b.Draw(this.Host.Lair.Props, pos - new Vector2(0, 200 + MathF.Round(glow * 2) * 4), new Rectangle(176, 56, 11, 10), Color.White, 0, new Vector2(5.5f, 5), 4, SpriteEffects.None, .99f);
    }
}
