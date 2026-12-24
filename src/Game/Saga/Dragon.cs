using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Projectiles;
using ValleyExchange.Net;

namespace ValleyExchange.Saga;

/// <summary>
/// A dragon: shared wings, shadow, strikes and death. Each one's fight is a <see cref="Round"/> script: an enumeration that yields pauses in seconds
/// (0 means until the next frame). A phase change cuts the round off and plays <see cref="Shift"/>.
/// </summary>
internal abstract class Dragon : Boss
{
    /// <summary>What the dragon attacks with: it sets the warning color, flame, sparks and sound.</summary>
    protected enum Breath { Fire, Ice, Gold }
    protected enum Pose { Fly, Strike, Rest, Spit, Stun }

    /// <summary>The point on the ground under the dragon and the height above it.</summary>
    protected Vector2 Foot; protected float Alt; protected bool Right = true; protected Pose Now = Pose.Fly;
    /// <summary>Opened up: hits hurt more. Highlighted for those who know the weakness.</summary>
    protected bool Open;
    /// <summary>Ramming: only then does the body itself hurt, otherwise you couldn't get near a sitting dragon.</summary>
    protected bool Ram;
    /// <summary>An intro scene or a contract: it can't be hit.</summary>
    protected bool Aloof;
    [field: Local] protected float Dt { get; private set; }
    protected Breath Kind;
    /// <summary>Names of moves as they're shown: to check that each one happens.</summary>
    [Local] internal readonly HashSet<string> Shown = new();
    private IEnumerator<float>? script; private float wait, strike, away; private bool shifted; [Local] private float veil = 1; [Local] private bool landedDead;

    private const float Reach = 130, High = 430, ScaleUp = 4;
    protected const int Wide = 96, Tall = 64;

    protected Dragon(SagaHost host, string id, Vector2 tile, int health, int damage, Breath kind) : base(host, id, "Serpent", tile, health, damage) { this.Kind = kind; this.Foot = tile * 64 + new Vector2(32, 32); this.Alt = High + 200; this.Aloof = true; this.Settle(); }
    protected Dragon(string id, Breath kind) : base(id) { this.Kind = kind; }

    protected sealed override Point BodySize => new(232, 136);
    protected override bool Untouchable => this.Aloof || this.Alt > Reach;
    protected override float Vulnerability => this.Now == Pose.Stun ? this.KnowsWeakness ? 2f : 1.5f : this.Open ? this.KnowsWeakness ? 1.6f : 1.15f : this.Alt > 20 ? .8f : 1;
    protected override bool Grabs(Farmer who) => this.Ram && this.Alt < Reach && base.Grabs(who);

    protected Arena Ground => this.Host.Lair.Ground;
    protected Vector2 HeroAt => this.Hero.getStandingPosition();
    /// <summary>The maw: everything flies out of it.</summary>
    protected Vector2 Mouth => this.Foot + new Vector2(this.Right ? 150 : -150, -96 - this.Alt);
    /// <summary>Shares of strength: a normal hit and a heavy one.</summary>
    protected const float Light = .75f, Heavy = 1.2f;
    protected Color Tone => this.Kind switch { Breath.Fire => new Color(226, 44, 20), Breath.Ice => new Color(40, 130, 240), _ => new Color(236, 140, 0) };
    /// <summary>Warning color: it clashes with the ground instead of blending in. Gold doesn't show on autumn grass, so the Treasurer's is crimson; everyone's traps are lilac.</summary>
    protected Color Alarm => this.Kind switch { Breath.Fire => new Color(214, 30, 24), Breath.Ice => new Color(30, 100, 235), _ => new Color(206, 20, 74) };
    private static readonly Color Trap = new(132, 58, 226);
    protected static float Roll(Random dice, float from, float to) => from + (float)dice.NextDouble() * (to - from);
    protected float Roll(float from, float to) => Roll(this.Dice, from, to);
    /// <summary>The same for looks: doesn't touch the shared dice.</summary>
    protected float Fling(float from, float to) => Roll(this.Fun, from, to);
    protected static Vector2 Turn(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    // ───── Script ─────

    /// <summary>One cycle of the fight. When it ends, it starts again.</summary>
    protected abstract IEnumerable<float> Round();
    /// <summary>Intro to a new phase.</summary>
    protected virtual IEnumerable<float> Shift(int phase) => this.Roar(1.1f);
    protected override void OnPhase(int phase) => this.shifted = true;

    protected override void Think(float seconds)
    {
        this.Dt = seconds; this.strike += seconds; if (this.shifted) { this.shifted = false; this.Open = this.Ram = this.Aloof = false; this.Hazards.RemoveAll(h => !h.Started); this.script = this.Shift(this.Phase).GetEnumerator(); this.wait = 0; }
        this.wait -= seconds; this.script ??= this.Arrive().GetEnumerator();
        for (int guard = 0; this.wait <= 0 && guard < 8; guard++) { if (!this.script.MoveNext()) { this.Open = this.Ram = false; this.script = this.Round().GetEnumerator(); continue; } if (this.script.Current <= 0) { this.wait = 0; break; } this.wait += this.script.Current; }
        this.Settle(); this.Host.Lair.Light("boss", this.Foot - new Vector2(0, this.Alt + 90), 3.2f, Color.Lerp(this.Tone, Color.White, .62f));
        bool behind = this.Alt < 40 && MeAt.Y < this.Foot.Y - 24 && MeAt.Y > this.Foot.Y - 230 && Math.Abs(MeAt.X - this.Foot.X) < 170; this.veil = Math.Clamp(this.veil + (behind ? -1 : 1) * seconds * 3, .5f, 1);
    }
    private void Settle() => this.Corner = new Vector2(this.Foot.X - this.BodySize.X / 2f, this.Foot.Y - this.Alt - this.BodySize.Y + 24);

    /// <summary>Calls step every frame with the share of the path, 0…1.</summary>
    protected IEnumerable<float> Tween(float seconds, Action<float> step) { for (float t = 0; t < seconds; t += this.Dt) { step(t / seconds); yield return 0; } step(1); }
    protected IEnumerable<float> Fly(Vector2 to, float alt, float seconds, bool face = true)
    {
        var from = this.Foot; float low = this.Alt; this.Now = Pose.Fly; if (face && Math.Abs(to.X - from.X) > 24) this.Right = to.X > from.X;
        return this.Tween(seconds, k => { float e = k * k * (3 - 2 * k); this.Foot = Vector2.Lerp(from, to, e); this.Alt = MathHelper.Lerp(low, alt, e); });
    }
    protected void Face(Vector2 at) { if (Math.Abs(at.X - this.Foot.X) > 16) this.Right = at.X > this.Foot.X; }
    protected void Strike() { this.Now = Pose.Strike; this.strike = 0; }

    private IEnumerable<float> Arrive()
    {
        var to = this.Ground.Spot(this.HeroAt + new Vector2(this.HeroAt.X <= this.Foot.X ? 270 : -270, 0)); this.Foot = to + new Vector2(this.HeroAt.X < to.X ? 420 : -420, 0); this.Alt = High + 160; this.Sound("batFlap");
        foreach (float w in this.Fly(to, 0, 1.3f)) yield return w; this.Face(this.HeroAt); this.Slam(14); foreach (float w in this.Roar(1f)) yield return w; this.Aloof = false;
    }

    /// <summary>A roar: a ring of dust, the screen shakes, standing around the dragon is dangerous.</summary>
    protected IEnumerable<float> Roar(float seconds)
    {
        this.Face(this.HeroAt); this.Now = Pose.Spit; this.Sound("terraria_boneSerpent", this.Kind == Breath.Ice ? 1700 : this.Kind == Breath.Gold ? 700 : 1100); this.Host.Lair.Shake(12);
        foreach (float w in this.Tween(seconds, k => { if (this.Alt > 0) this.Alt = Math.Max(0, this.Alt - 700 * this.Dt); if (this.Every(.09f)) this.Burst(this.Foot, 5, 3.2f); })) yield return w;
    }
    protected IEnumerable<float> TakeOff(float alt = 260, float seconds = .6f) { this.Sound("batFlap"); this.Burst(this.Foot, 8, 2.4f); return this.Fly(this.Foot + new Vector2(this.Right ? 50 : -50, 0), alt, seconds, face: false); }
    /// <summary>Lands next to the player, somewhere they can walk to it.</summary>
    protected IEnumerable<float> LandNear(float distance, float seconds = .75f)
    {
        var side = this.Foot.X < this.HeroAt.X ? -1 : 1; var to = this.Ground.Spot(this.HeroAt + new Vector2(side * distance, 16)); this.Sound("batFlap");
        foreach (float w in this.Fly(to, 0, seconds)) yield return w; this.Face(this.HeroAt); this.Slam(4);
    }
    /// <summary>A breather on the ground: a window to hit.</summary>
    protected IEnumerable<float> Rest(float seconds) { this.Shown.Add("rest"); this.Now = Pose.Rest; this.Open = true; yield return seconds + (this.KnowsWeakness ? 1f : 0); this.Open = false; }
    protected IEnumerable<float> Daze(float seconds) { this.Shown.Add("stun"); this.Ram = false; this.Now = Pose.Stun; this.Open = true; this.Sound("clubhit"); foreach (float w in this.Tween(seconds, _ => this.Alt = Math.Max(0, this.Alt - 900 * this.Dt))) yield return w; this.Open = false; }

    // ───── Strikes ─────

    /// <summary>A dive: the shadow catches up with the player, freezes, and warn seconds later the dragon drops into the circle.</summary>
    protected IEnumerable<float> Dive(float chase, float warn, float radius = 128)
    {
        this.Shown.Add("dive"); this.Now = Pose.Fly; this.Sound("serpentHit"); float low = this.Alt;
        foreach (float w in this.Tween(chase, k => { this.Alt = MathHelper.Lerp(low, High, Math.Min(1, k * 2)); this.Foot = Vector2.Lerp(this.Foot, this.HeroAt, 1 - MathF.Pow(.004f, this.Dt)); })) yield return w;
        var spot = this.HeroAt; var from = this.Foot; this.Mark(spot, radius, warn, Heavy, this.Alarm, .16f).OnStart = _ => { this.Alt = 0; this.Slam(16); }; this.Sound("cacklingWitch", 400); const float fall = .24f;
        foreach (float w in this.Tween(warn - fall, k => this.Foot = Vector2.Lerp(from, spot, Math.Min(1, k * 2)))) yield return w; this.Strike(); this.Sound("swordswipe", 500);
        foreach (float w in this.Tween(fall, k => this.Alt = High * (1 - k * k))) yield return w; this.Alt = 0;
    }

    /// <summary>A strip: fire runs in a straight line through the player, the dragon flies above it. Step aside.</summary>
    protected IEnumerable<float> Strip(Vector2 dir, float warn, float burn)
    {
        this.Shown.Add("strip"); dir.Normalize(); var mid = this.HeroAt; const int n = 17; const float step = 72, pace = .04f; this.Right = dir.X >= 0;
        foreach (float w in this.Fly(mid - dir * step * n * .62f, 170, .55f)) yield return w; this.Right = dir.X >= 0; this.Sound("furnace");
        for (int i = 0; i < n; i++) this.Blaze(mid + dir * ((i - (n - 1) / 2f) * step), 50, warn + i * pace, burn, Light);
        yield return warn - .2f; this.Strike(); this.Sound("flameSpell"); var from = this.Foot; var to = mid + dir * step * n * .62f;
        foreach (float w in this.Tween(n * pace + .3f, k => { this.Foot = Vector2.Lerp(from, to, k); this.Alt = 150; this.strike = .2f; })) yield return w;
    }

    /// <summary>Rain: one per player and a scatter around. Each piece is visible in flight.</summary>
    protected void Rain(int count, float spread, float warn, float gap, float burn = .5f)
    {
        this.Shown.Add("rain"); this.Sound("fireball");
        for (int i = 0; i < count; i++) { float a = this.Roll(0, MathF.Tau), r = MathF.Sqrt(this.Roll(0, 1)) * spread; var at = this.HeroAt + (i % 5 == 0 ? Vector2.Zero : new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * .8f)); this.Drop(at, 58, warn + i * gap, burn); }
    }
    private void Drop(Vector2 at, float radius, float warn, float burn)
    {
        var h = this.Blaze(at, radius, warn, burn, Light); var start = h.OnStart; h.OnStart = x => { start?.Invoke(x); this.Host.Lair.Shake(3); }; float spin = this.Roll(-5, 5);
        h.PaintWarn = (b, x) =>
        {   // Falls at a slant for the last half second: you can see what's coming and where.
            float left = x.Warn - x.Age; if (left > .55f) return; float k = left / .55f; var pos = Game1.GlobalToLocal(Game1.viewport, x.At + new Vector2(140 * k, -620 * k));
            if (this.Kind == Breath.Fire) b.Draw(Projectile.projectileSheet, pos, new Rectangle(32, 16, 16, 16), Color.White, x.Age * spin, new Vector2(8, 8), 4, SpriteEffects.None, .98f);
            else if (this.Kind == Breath.Ice) b.Draw(this.Host.Lair.Props, pos, new Rectangle(0, 56, 24, 9), Color.White, MathF.PI * .57f, new Vector2(20, 4.5f), 4, SpriteEffects.None, .98f);
            else b.Draw(this.Host.Lair.Props, pos, new Rectangle(80 + (int)(x.Age * 12) % 4 * 10, 56, 10, 10), Color.White, 0, new Vector2(5, 5), 4, SpriteEffects.None, .98f);
        };
    }

    /// <summary>Breath from the ground in a fan: rays of patches from the maw toward the player, farther ones later.</summary>
    protected IEnumerable<float> Spew(int rays, float arc, int reach, float warn, float burn)
    {
        this.Shown.Add("breath"); this.Face(this.HeroAt); this.Now = Pose.Rest; var from = this.Foot + new Vector2(this.Right ? 120 : -120, -8); var to = this.HeroAt - from; float aim = MathF.Atan2(to.Y, Math.Abs(to.X) + 60); aim = Math.Clamp(aim, -.8f, .8f); this.Sound("furnace");
        for (int r = 0; r < rays; r++) for (int i = 0; i < reach; i++) { float a = aim + (rays == 1 ? 0 : (r / (rays - 1f) - .5f) * arc); var dir = new Vector2(MathF.Cos(a) * (this.Right ? 1 : -1), MathF.Sin(a)); this.Blaze(from + dir * (30 + i * 76), 42 + i * 5, warn + i * .07f, burn, Light); }
        yield return warn - .12f; this.Now = Pose.Spit; this.Sound("flameSpell"); this.Host.Lair.Shake(5); yield return reach * .07f + .45f; this.Now = Pose.Rest;
    }

    /// <summary>Rings outward from the body, each with a gap on the gap side.</summary>
    protected void Rings(int waves, float warn, float pace)
    {
        this.Shown.Add("ring"); float gap = this.Roll(0, MathF.Tau); this.Sound("boulderCrack");
        for (int w = 0; w < waves; w++) { float r = 170 + w * 120; int n = (int)(MathF.Tau * r / 104); gap += this.Roll(-.7f, .7f); for (int i = 0; i < n; i++) { float a = i * MathF.Tau / n, off = Math.Abs(MathHelper.WrapAngle(a - gap)); if (off * r < 130) continue; this.Blaze(this.Foot + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * .72f), 50, warn + w * pace, .45f, Light); } }
    }

    /// <summary>A fan of projectiles from the maw; aim beams are visible in advance.</summary>
    protected IEnumerable<float> Fan(int count, float arc, float warn, float speed)
    {
        this.Shown.Add("fan"); this.Face(this.HeroAt); this.Now = this.Alt > 20 ? Pose.Fly : Pose.Rest; var from = this.Mouth; var ground = new Vector2(from.X, this.Foot.Y - 20); float aim = MathF.Atan2(this.HeroAt.Y - ground.Y, this.HeroAt.X - ground.X); this.Sound("crystal");
        for (int i = 0; i < count; i++)
        {
            var dir = Turn(aim + (count == 1 ? 0 : (i / (count - 1f) - .5f) * arc)); var h = this.Mark(ground + dir * 20, 20, warn, Light, this.Tone, 1.9f); h.Velocity = dir * speed; h.Ring = false; float lift = ground.Y - from.Y;
            h.PaintWarn = (b, x) => { for (int s = 2; s < 15; s++) { float glow = Math.Clamp(x.Ripe * 1.6f - s * .05f, 0, 1); Circle(b, x.At + dir * s * 46, 9, this.Alarm * (.6f * glow), .00022f); } };
            h.Paint = (b, x) =>
            {   // Flies at chest height and descends: the shadow on the ground shows where it'll catch you.
                float up = Math.Max(26, lift * (1 - x.Spent * 5)); var pos = Game1.GlobalToLocal(Game1.viewport, x.At - new Vector2(0, up)); Circle(b, x.At, 16, Color.Black * .28f, .00022f);
                if (this.Kind == Breath.Ice) b.Draw(this.Host.Lair.Props, pos, new Rectangle(0, 56, 24, 9), Color.White, MathF.Atan2(dir.Y, dir.X), new Vector2(12, 4.5f), 4, SpriteEffects.None, (x.At.Y + 40) / 10000f);
                else if (this.Kind == Breath.Gold) b.Draw(this.Host.Lair.Props, pos, new Rectangle(80 + (int)(x.Age * 14) % 4 * 10, 56, 10, 10), Color.White, 0, new Vector2(5, 5), 4, SpriteEffects.None, (x.At.Y + 40) / 10000f);
                else b.Draw(Projectile.projectileSheet, pos, new Rectangle(32, 16, 16, 16), Color.White, x.Age * 6, new Vector2(8, 8), 4, SpriteEffects.None, (x.At.Y + 40) / 10000f);
            };
            h.OnHit = _ => h.Gone = true;
        }
        yield return warn; if (this.Now == Pose.Fly) this.Strike(); else this.Now = Pose.Spit; this.Sound(this.Kind == Breath.Ice ? "coldSpell" : "coin"); yield return .35f; if (this.Now == Pose.Spit) this.Now = Pose.Rest;
    }

    /// <summary>A trap circle: whoever didn't get out freezes for a moment, in ice or in gold.</summary>
    protected IEnumerable<float> Snare(float radius, float warn, float hold)
    {
        this.Shown.Add("snare"); this.Face(this.HeroAt); this.Sound("debuffSpell"); var h = this.Mark(this.HeroAt, radius, warn, Light, Trap, .35f);
        h.OnStart = x => { this.Sound(this.Kind == Breath.Ice ? "frozen" : "purchase"); for (int i = 0; i < 14; i++) { float a = i * MathF.Tau / 14; this.Spark(x.At + new Vector2(MathF.Cos(a) * radius, MathF.Sin(a) * radius * Squash)); } };
        h.Paint = (b, x) => { Circle(b, x.At, radius, h.Color * (.8f * (1 - x.Spent))); for (int i = 0; i < 9; i++) { float a = i * MathF.Tau / 9; this.Spike(b, x.At + new Vector2(MathF.Cos(a) * radius * .8f, MathF.Sin(a) * radius * .52f), 1 - x.Spent); } };
        h.OnHit = who => { who.applyBuff(new Buff("19", duration: (int)(hold * 1000))); this.held = hold; this.heldKind = this.Kind; }; yield return warn + .3f;
    }
    [Local] private float held; [Local] private Breath heldKind;

    /// <summary>A gust: the wind drags the player, walking against it is twice as hard.</summary>
    protected IEnumerable<float> Gust(Vector2 dir, float seconds, float force)
    {
        this.Shown.Add("gust"); dir.Normalize(); this.Now = Pose.Fly; this.Sound("wind"); foreach (float w in this.Tween(.6f, _ => this.Streak(dir, 1))) yield return w; this.Sound("windstorm");
        foreach (float w in this.Tween(seconds, k => { this.Streak(dir, 3); this.Push(dir * force * this.Dt * Math.Min(1, 4 * Math.Min(k, 1 - k) + .2f)); })) yield return w;
    }
    private void Push(Vector2 by)
    {
        if (!this.Mortal || Me.isRidingHorse() || !Game1.shouldTimePass()) return; foreach (var part in new[] { new Vector2(by.X, 0), new Vector2(0, by.Y) }) { var box = Me.GetBoundingBox(); box.Offset((int)MathF.Round(part.X * 2), (int)MathF.Round(part.Y * 2)); if (this.currentLocation?.isCollidingPosition(box, Game1.viewport, true, 0, false, Me) == false) Me.Position += part; }
    }
    private void Streak(Vector2 dir, int n)
    {
        for (int i = 0; i < n; i++) { var at = new Vector2(Game1.viewport.X + this.Fling(-100, Game1.viewport.Width + 100), Game1.viewport.Y + this.Fling(-60, Game1.viewport.Height + 60)) - dir * 200; this.Scenery?.temporarySprites.Add(new TemporaryAnimatedSprite("LooseSprites\\Cursors", new Rectangle(372, 1956, 10, 10), at, false, .03f, this.Kind == Breath.Ice ? Color.White : new Color(255, 240, 190)) { alpha = .7f, vectorScale = new Vector2(Math.Abs(dir.X) > .5f ? 9 : .8f, Math.Abs(dir.X) > .5f ? .8f : 9), scale = 1, motion = dir * 26, layerDepth = 1, drawAboveAlwaysFront = true }); }
    }

    /// <summary>An elemental patch: a warning, then for burn seconds it burns, pricks or glitters and hits anyone in it.</summary>
    protected Hazard Blaze(Vector2 at, float radius, float warn, float burn, float share)
    {
        var h = this.Mark(at, radius, warn, share, this.Alarm, burn); h.Again = 1; var kind = this.Kind; int seed = this.Dice.Next(1000);
        h.OnStart = x => { if (Vector2.Distance(x.At, MeAt) < 700 && this.Every(.05f)) this.Sound(kind == Breath.Fire ? "flameSpellHit" : kind == Breath.Ice ? "breakingGlass" : "coin"); this.Spark(x.At); if (kind == Breath.Fire) this.Spark(x.At); };
        h.Paint = (b, x) =>
        {
            float alpha = Math.Clamp((1 - x.Spent) * 3, 0, 1); Circle(b, x.At, x.Radius, this.Tone * (.34f * alpha)); int n = x.Radius > 46 ? 5 : 3;
            for (int i = 0; i < n; i++)
            {
                float a = i * MathF.Tau / n + seed; var at = x.At + new Vector2(MathF.Cos(a) * x.Radius * .58f, MathF.Sin(a) * x.Radius * .36f) * (i == 0 ? 0 : 1); float grow = Math.Clamp((x.Age - x.Warn) * 9, .3f, 1) * alpha;
                if (kind == Breath.Fire) { int f = (int)((x.Age * 9) + i * 2 + seed) % 4; b.Draw(Game1.mouseCursors, Game1.GlobalToLocal(Game1.viewport, at), new Rectangle(276 + f * 12, 1985, 12, 11), Color.White * alpha, 0, new Vector2(6, 10), 4 * (.6f + .4f * grow), SpriteEffects.None, (at.Y + 4) / 10000f); }
                else this.Spike(b, at, grow, kind);
            }
        };
        return h;
    }
    private void Spike(SpriteBatch b, Vector2 at, float grow, Breath? kind = null)
    {   // A spike grows out of the ground: we show the top of the sheet, the bottom is still underground.
        int h = Math.Clamp((int)(17 * grow), 0, 17); if (h > 0) b.Draw(this.Host.Lair.Props, Game1.GlobalToLocal(Game1.viewport, at), new Rectangle((kind ?? this.Kind) == Breath.Ice ? 176 : 194, 68, 16, h), Color.White, 0, new Vector2(8, h), 4, SpriteEffects.None, (at.Y + 4) / 10000f);
    }

    // ───── Sparks, sounds ─────

    protected void Sound(string cue, int? pitch = null) { if (Game1.currentLocation == this.currentLocation || this.currentLocation is null) Game1.playSound(cue, pitch); }
    [Local] private readonly Dictionary<string, float> beats = new();
    /// <summary>True no more than once per seconds: for sparks and sounds.</summary>
    protected bool Every(float seconds, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) { string key = line.ToString(); if (this.beats.TryGetValue(key, out float at) && this.Clock - at < seconds && this.Clock >= at) return false; this.beats[key] = this.Clock; return true; }
    protected void Slam(float shake) { this.Host.Lair.Shake(shake); this.Sound(shake > 8 ? "explosion" : "thudStep"); this.Burst(this.Foot, shake > 8 ? 16 : 8, shake > 8 ? 4 : 2.2f); }
    /// <summary>A ring of dust from the body.</summary>
    protected void Burst(Vector2 at, int n, float speed)
    {
        float turn = this.Fling(0, MathF.Tau); var dust = this.Kind == Breath.Ice ? new Color(225, 240, 255) : this.Kind == Breath.Gold ? new Color(255, 236, 170) : new Color(196, 170, 150);
        for (int i = 0; i < n; i++) { float a = turn + i * MathF.Tau / n; var dir = new Vector2(MathF.Cos(a), MathF.Sin(a) * Squash); this.Scenery?.temporarySprites.Add(Lair.Smoke(at + dir * 60, dust, .75f, 4, dir * speed * this.Fling(.7f, 1.2f))); }
    }
    /// <summary>An elemental spark going up.</summary>
    protected void Spark(Vector2 at)
    {
        var from = at + new Vector2(this.Fling(-34, 34), this.Fling(-30, 10)); var place = this.Scenery; if (place is null) return; float z = Math.Clamp((from.Y + 40) / 10000f, .001f, .99f);
        if (this.Kind == Breath.Fire) place.temporarySprites.Add(new TemporaryAnimatedSprite("LooseSprites\\Cursors", new Rectangle(276, 1965, 8, 8), 70, 7, 0, from, false, this.Fun.Next(2) == 0, z, .012f, Color.White, 4, -.02f, 0, 0) { motion = new Vector2(this.Fling(-.8f, .8f), this.Fling(-2.6f, -1.2f)) });
        else if (this.Kind == Breath.Ice) place.temporarySprites.Add(new TemporaryAnimatedSprite("TileSheets\\animations", new Rectangle(0, 832, 64, 64), 60, 9, 0, from - new Vector2(32, 32), false, false, z, 0, Color.White, 1, 0, 0, 0));
        else place.temporarySprites.Add(new TemporaryAnimatedSprite("TileSheets\\animations", new Rectangle(0, 640, 64, 64), 70, 8, 0, from - new Vector2(32, 40), false, false, z, 0, new Color(255, 226, 90), 1, 0, 0, 0));
    }

    // ───── Death and departure ─────

    protected override void Perish(float seconds)
    {
        this.Dt = seconds; this.Alt = Math.Max(0, this.Alt - 620 * seconds); this.Settle(); if (this.Alt <= 0 && !this.landedDead) { this.landedDead = true; this.Slam(16); this.Sound("terraria_boneSerpent", 300); }
        if (this.DeadFor < this.DeathSeconds - .5f && this.Every(.13f)) { var at = this.Foot + new Vector2(this.Fling(-130, 130), this.Fling(-150, 0) - this.Alt); this.Scenery?.temporarySprites.Add(new TemporaryAnimatedSprite(362, 55, 6, 1, at - new Vector2(32, 32), false, this.Fun.Next(2) == 0) { layerDepth = 1, scale = this.Fling(.9f, 1.6f), color = this.Kind switch { Breath.Fire => new Color(255, 196, 110), Breath.Ice => new Color(196, 232, 255), _ => new Color(255, 226, 120) } }); this.Spark(at); this.Host.Lair.Shake(5); if (this.Every(.4f)) this.Sound("explosion"); }
        if (this.DeadFor > this.DeathSeconds - .5f && this.Every(.1f)) this.Burst(this.Foot - new Vector2(0, 40), 9, 3);
    }

    /// <summary>A deal was struck: folds its wings in a bow and flies away.</summary>
    public override bool Depart(float seconds)
    {
        this.Dt = seconds; this.Aloof = true; this.Open = this.Ram = false; this.Hazards.Clear(); this.away += seconds; if (this.away < 1.1f) { this.Now = Pose.Rest; return false; } if (this.Now != Pose.Fly) { this.Now = Pose.Fly; this.Sound("batFlap"); this.Burst(this.Foot, 12, 3); }
        this.Alt += seconds * (200 + 500 * (this.away - 1.1f)); this.Foot.X += (this.Right ? 1 : -1) * seconds * 260; this.Settle(); return this.away > 3.2f;
    }

    // ───── Drawing ─────

    /// <summary>In the sky the dragon is drawn above the treetops, on the ground in the usual depth order.</summary>
    protected bool Aloft => this.Alt > 90;
    protected override void Paint(SpriteBatch b)
    {
        this.Shade(b); if (!this.Aloft) this.Body(b, null); this.PaintHeld(b);
    }
    /// <summary>Shadow: on the ground a narrow strip under the belly, in flight a patch that shows where the dragon really is.</summary>
    private void Shade(SpriteBatch b)
    {
        float up = Math.Clamp(this.Alt / 90, 0, 1); int rows = (int)MathHelper.Lerp(5, 10, up); float radius = Math.Max(66, MathHelper.Lerp(118, 112, up) - this.Alt * .09f), fade = this.Dead ? Math.Clamp((this.DeathSeconds - this.DeadFor) / .7f, 0, 1) : this.veil; var p = Game1.GlobalToLocal(Game1.viewport, this.Foot + new Vector2(0, -6 * (1 - up))); var c = Color.Black * (Math.Clamp(.36f - this.Alt * .0004f, .18f, .36f) * fade);
        for (int i = -rows; i < rows; i++) { int w = Half(i, rows, radius); b.Draw(Game1.staminaRect, new Rectangle((int)p.X - w, (int)p.Y + i * 4, w * 2, 4), null, c, 0, Vector2.Zero, SpriteEffects.None, .00012f); }
    }
    public override void drawAboveAllLayers(SpriteBatch b) { if (this.Aloft) this.Body(b, 1); }

    public override Rectangle Figure => new((int)this.Foot.X - 170, (int)(this.Foot.Y - this.Alt) - 230, 340, 230);
    private void Body(SpriteBatch b, float? depth)
    {
        int row, col; float bob = 0, alpha = this.veil;
        if (this.Dead) { row = 3; col = this.Alt > 0 ? 0 : Math.Clamp(1 + (int)((this.DeadFor - .3f) / ((this.DeathSeconds - .3f) / 3)), 1, 3); alpha = Math.Clamp((this.DeathSeconds - this.DeadFor) / .7f, 0, 1); }
        else if (this.SinceHit < .16f && this.Alt <= 20 && this.Now is Pose.Rest) (row, col) = (3, 0);
        else (row, col) = this.Now switch { Pose.Fly => (0, (int)(this.Clock * 7) % 4), Pose.Strike => (1, Math.Min(3, (int)(this.strike * 12))), Pose.Rest => (2, (int)(this.Clock * 2.4f) % 2), Pose.Spit => (2, 2), _ => (2, 3) };
        if (this.Now == Pose.Fly && !this.Dead) bob = MathF.Sin(this.Clock * 5) * 7; var foot = this.Foot - new Vector2(0, this.Alt + bob); bool weak = this.Open && this.KnowsWeakness && !this.Dead; float z = depth ?? Math.Clamp((this.Foot.Y + 8) / 10000f, .001f, .99f);
        if (weak)
        {   // Those who know the weakness see a halo (white on the golden dragon) and an arrow: hit now.
            var pos = Game1.GlobalToLocal(Game1.viewport, foot); var src = new Rectangle(col * Wide, row * Tall, Wide, Tall); var halo = (this.Kind == Breath.Gold ? Color.White : new Color(255, 214, 70)) * (.6f + .4f * MathF.Sin(this.Clock * 9));
            foreach (var off in new[] { new Vector2(4, 0), new Vector2(-4, 0), new Vector2(0, 4), new Vector2(0, -4) }) b.Draw(this.Mask, pos + off, src, halo, 0, new Vector2(Wide / 2f, Tall), ScaleUp, this.Right ? SpriteEffects.None : SpriteEffects.FlipHorizontally, z - .00001f);
            b.Draw(this.Host.Lair.Props, pos - new Vector2(0, 262 + MathF.Round(MathF.Sin(this.Clock * 6) * 2) * 4), new Rectangle(176, 56, 11, 10), Color.White, 0, new Vector2(5.5f, 5), 4, SpriteEffects.None, .99f);
        }
        this.Frame(b, col, row, Wide, Tall, foot, ScaleUp, !this.Right, Color.White * alpha, 0, z);
        if (this.Now == Pose.Stun && !this.Dead) for (int i = 0; i < 4; i++) { float a = this.Clock * 4 + i * MathF.Tau / 4; b.Draw(Game1.mouseCursors, Game1.GlobalToLocal(Game1.viewport, foot + new Vector2((this.Right ? 90 : -90) + MathF.Cos(a) * 54, -190 + MathF.Sin(a) * 18)), new Rectangle(338 + 8, 400, 8, 8), Color.White, 0, new Vector2(4, 4), 4, SpriteEffects.None, .985f); }
    }

    /// <summary>A block around the frozen player.</summary>
    private void PaintHeld(SpriteBatch b) { if (this.held <= 0) return; this.held -= (float)Game1.currentGameTime.ElapsedGameTime.TotalSeconds; var at = MeAt + new Vector2(0, 14); b.Draw(this.Host.Lair.Props, Game1.GlobalToLocal(Game1.viewport, at), new Rectangle(this.heldKind == Breath.Ice ? 130 : 152, 56, 20, 30), Color.White, 0, new Vector2(10, 30), 4, SpriteEffects.None, (at.Y + 20) / 10000f); }
}
