using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.BellsAndWhistles;
using ValleyExchange.Net;

namespace ValleyExchange.Saga;

/// <summary>
/// What ground bosses share: they stand only on passable ground, strikes run as scripts, crumbs fly, the body plays out its death.
/// A script is an enumeration: each step yields how many seconds to wait before the next one; zero means until the next frame.
/// </summary>
internal abstract class GroundBoss : Boss
{
    [field: Local] protected Footing Ground { get; private set; } = null!;
    /// <summary>Length of the current frame in seconds.</summary>
    [field: Local] protected float Step { get; private set; }
    /// <summary>The move that's going on now.</summary>
    internal string Doing { get; private protected set; } = "";
    /// <summary>Where the boss's target is running, in pixels per second: to aim a bit ahead.</summary>
    protected Vector2 HeroRun { get; private set; }
    private IEnumerator<float>? act; private float wait; private int turn; [Local] private Vector2 heroWas; [Local] private Farmer? ran;
    /// <summary>Where the reachable ground was measured from: from this point every machine finds it by itself and gets the same result.</summary>
    private Vector2 origin; private bool settled; [Local] private readonly Point sole; [Local] private readonly List<Bit> bits = new();

    /// <param name="sole">Width and depth of the sole: the boss uses it to find where to stand.</param>
    protected GroundBoss(SagaHost host, string id, string baseMonster, Vector2 tile, int health, int damage, Point sole) : base(host, id, baseMonster, tile, health, Math.Max(1, damage))
    {
        this.sole = sole; this.Foot = tile * 64 + new Vector2(32, 52);
    }

    protected GroundBoss(string id, Point sole) : base(id) { this.sole = sole; }

    /// <summary>Anchor point: the bottom middle of the body.</summary>
    internal Vector2 Foot { get => this.Corner + new Vector2(this.BodySize.X / 2f, this.BodySize.Y); set => this.Corner = value - new Vector2(this.BodySize.X / 2f, this.BodySize.Y); }
    protected Vector2 HeroAt => this.Hero.getStandingPosition();
    /// <summary>Head height above the anchor: speech hangs there.</summary>
    protected abstract float Tall { get; }
    public override Rectangle Figure => new((int)this.Foot.X - this.BodySize.X / 2 - 16, (int)(this.Foot.Y - this.Tall), this.BodySize.X + 32, (int)this.Tall + 20);
    /// <summary>The next move.</summary>
    protected abstract IEnumerable<float> Next();
    /// <summary>Transition to a new phase.</summary>
    protected abstract IEnumerable<float> Turn(int phase);
    /// <summary>Whether the move can be interrupted: not mid-jump and not underground.</summary>
    protected virtual bool CanTurn => true;
    /// <summary>Before the first step: an unfinished boss arrives straight in its phase, without the intro.</summary>
    protected virtual void Settle() { }
    /// <summary>Every frame of the fight: projectiles, puddles, doubles.</summary>
    protected abstract void Live();
    protected abstract void OnDeath();
    protected abstract void PaintDeath(SpriteBatch b, float seconds);
    protected abstract void PaintBody(SpriteBatch b);

    protected sealed override void OnPhase(int phase) => this.turn = phase;
    /// <summary>Drops the current move and starts another.</summary>
    protected void Interrupt(IEnumerable<float> script) { this.act = script.GetEnumerator(); this.wait = 0; }

    protected sealed override void Think(float seconds)
    {
        this.Step = seconds; if (this.Ground is null) { this.Ground = new Footing(this, this.currentLocation, this.settled ? this.origin : this.origin = this.Foot, this.sole.X, this.sole.Y); if (!this.settled) { this.settled = true; this.Foot = this.Ground.Nearest(this.Foot); this.Settle(); } }
        if (this.ran != this.Hero) { this.ran = this.Hero; this.heroWas = this.HeroAt; } // Switched victims: a jump of the gaze isn't running.
        this.HeroRun = Vector2.Lerp(this.HeroRun, (this.HeroAt - this.heroWas) / Math.Max(seconds, .001f), .2f); if (this.HeroRun.Length() > 600) this.HeroRun = Vector2.Zero; this.heroWas = this.HeroAt; this.Live();
        if (this.turn > 0 && this.CanTurn) { int phase = this.turn; this.turn = 0; this.Interrupt(this.Turn(phase)); }
        if ((this.wait -= seconds) > 0) return;
        for (int i = 0; i < 4; i++) { this.act ??= this.Next().GetEnumerator(); if (this.act.MoveNext()) { this.wait = this.act.Current; return; } this.act = null; }
    }

    internal override void Tick(float dt)
    {
        base.Tick(dt); for (int i = this.bits.Count - 1; i >= 0; i--) if (!this.bits[i].Fly(dt)) this.bits.RemoveAt(i);
    }
    [Local] private bool fallen;
    protected override void Perish(float seconds) { if (this.fallen) return; this.fallen = true; this.Touch(0); this.textAboveHeadTimer = 0; if (this.Leads) Minions.Clear(this.currentLocation, true); this.OnDeath(); }

    /// <summary>Share of the time passed, frame by frame: 0…1.</summary>
    protected IEnumerable<float> Over(float seconds) { for (float t = 0; t < seconds; t += this.Step) yield return t / seconds; yield return 1; }

    // ───── Strikes ─────

    protected static Vector2 Polar(double angle, float length) => new((float)Math.Cos(angle) * length, (float)Math.Sin(angle) * length);
    /// <summary>A step on the ground: if blocked, it slides along the obstacle. False means it stays put.</summary>
    protected bool Walk(Vector2 move)
    {
        foreach (var m in new[] { move, new Vector2(move.X, 0), new Vector2(0, move.Y) }) if (m.LengthSquared() > .01f && this.Ground.Free(this.Foot + m)) { this.Foot += m; return true; }
        return false;
    }

    /// <summary>Contact hurts only if you climb right into the body: sword fighters stand along its edge.</summary>
    protected override bool Grabs(Farmer who) { var body = this.GetBoundingBox(); body.Inflate(-body.Width / 5, -body.Height / 6); return !this.Untouchable && !this.Dead && body.Intersects(who.GetBoundingBox()); }

    // ───── Looks ─────

    protected void Sound(string cue, int? pitch = null) => this.currentLocation?.localSound(cue, null, pitch);
    protected void Shake(float power) => this.Host.Lair.Shake(power);
    protected void Bark(string key) { if (T.Has(key)) this.showTextAboveHead(T.Get(key), null, 2, 2200); }

    /// <summary>A crumb, a scrap of paper, a coin: flies, falls, bounces. With a home (Home) it flies toward it.</summary>
    protected sealed class Bit
    {
        public Vector2 At, Speed; public float High, Rise, Weight = 900, Age, Life = .8f, Spin; public int Size = 4; public Color Color = Color.White; public Texture2D? Look; public Func<Vector2>? Home; private Vector2? from;
        public bool Fly(float dt)
        {
            if ((this.Age += dt) >= this.Life) return false; if (this.Age < 0) return true;
            if (this.Home != null) { this.from ??= this.At; float k = this.Age / this.Life; this.At = Vector2.Lerp(this.from.Value, this.Home(), k * k); this.High = 40 + 90 * k * (1 - k) * 4; return true; }
            this.At += this.Speed * dt; this.High += this.Rise * dt; this.Rise -= this.Weight * dt; if (this.High < 0) { this.High = 0; this.Rise *= -.35f; this.Speed *= .5f; } return true;
        }
        public void Draw(SpriteBatch b)
        {
            if (this.Age < 0) return; var p = Game1.GlobalToLocal(Game1.viewport, this.At - new Vector2(0, this.High)); float fade = Math.Min(1, (this.Life - this.Age) / this.Life * 4), depth = Math.Clamp((this.At.Y + 10) / 10000f, .001f, .99f);
            if (this.Look is { } look) b.Draw(look, p, null, this.Color * fade, this.Spin * this.Age, new Vector2(look.Width / 2f, look.Height / 2f), 4, SpriteEffects.None, depth); else b.Draw(Game1.staminaRect, new Rectangle((int)p.X / 4 * 4, (int)p.Y / 4 * 4, this.Size, this.Size), null, this.Color * fade, 0, Vector2.Zero, SpriteEffects.None, depth);
        }
    }
    protected void Toss(Bit bit) { if (this.bits.Count < 400) this.bits.Add(bit); }
    /// <summary>Splashes in all directions.</summary>
    protected void Spray(Vector2 at, int count, float power, float high, params Color[] colors)
    {
        for (int i = 0; i < count; i++) { var v = Polar(this.Fun.NextDouble() * Math.Tau, power * (.3f + .7f * this.Fun.NextSingle())); v.Y *= Squash; this.Toss(new Bit { At = at + v * .1f, Speed = v, High = high * this.Fun.NextSingle(), Rise = power * (.5f + .9f * this.Fun.NextSingle()), Life = .5f + .5f * this.Fun.NextSingle(), Size = this.Fun.Next(3) == 0 ? 8 : 4, Color = colors[this.Fun.Next(colors.Length)] }); }
    }

    protected sealed override void Paint(SpriteBatch b)
    {
        if (this.Dead) this.PaintDeath(b, this.DeadFor); else if (this.Ground != null) this.PaintBody(b);
        foreach (var bit in this.bits) bit.Draw(b);
    }

    /// <summary>A line above the head; the health bar keeps it off the top of the screen.</summary>
    public override void drawAboveAlwaysFrontLayer(SpriteBatch b)
    {
        if (this.textAboveHeadTimer <= 0 || this.textAboveHead is null || this.Untouchable) return; var p = Game1.GlobalToLocal(Game1.viewport, this.Foot - new Vector2(0, this.Tall + 72));
        SpriteText.drawStringWithScrollCenteredAt(b, this.textAboveHead, (int)p.X, Math.Max(124, (int)p.Y), "", this.textAboveHeadAlpha, null, 1, .99f);
    }

    /// <summary>A picture from strings: a letter is a color, a dot is empty. Small things like a receipt are drawn in game pixels without files.</summary>
    protected static Texture2D Pixels(Dictionary<char, Color> ink, params string[] rows)
    {
        int w = rows.Max(r => r.Length); var data = new Color[w * rows.Length]; for (int y = 0; y < rows.Length; y++) for (int x = 0; x < rows[y].Length; x++) data[y * w + x] = ink.GetValueOrDefault(rows[y][x]);
        var t = new Texture2D(Game1.graphics.GraphicsDevice, w, rows.Length); t.SetData(data); return t;
    }

    /// <summary>A patch with a ragged edge: a puddle, a shadow. Made of several ovals in rows of 4 pixels, like everything in the game; shimmers over time.</summary>
    protected static void Blot(SpriteBatch b, Vector2 at, float radius, Color c, int seed, float depth, float time = 0)
    {
        var p = Game1.GlobalToLocal(Game1.viewport, at); int x0 = (int)p.X / 4 * 4, y0 = (int)p.Y / 4 * 4, rows = Math.Max(1, (int)(radius * Squash / 4)) + 1; Span<Vector3> lobes = stackalloc Vector3[5]; lobes[0] = new(0, 0, .8f);
        for (int i = 1; i < 5; i++) { float a = i * 1.57f + seed * 1.9f + MathF.Sin(time * .7f + i * 2) * .5f, far = .36f + .1f * MathF.Sin(seed * 3.7f + i * 2.1f); lobes[i] = new(MathF.Cos(a) * far, MathF.Sin(a) * far, .56f + .08f * MathF.Sin(seed * 1.3f + i * 4.7f + time)); }
        for (int i = -rows; i < rows; i++)
        {
            float k = (i + .5f) * 4 / (radius * Squash), left = 9, right = -9; foreach (var l in lobes) { float d = (k - l.Y) / l.Z; if (Math.Abs(d) >= 1) continue; float half = l.Z * MathF.Sqrt(1 - d * d); left = Math.Min(left, l.X - half); right = Math.Max(right, l.X + half); }
            int x = (int)MathF.Round(left * radius / 4) * 4, w = (int)MathF.Round(right * radius / 4) * 4 - x; if (w > 0) b.Draw(Game1.staminaRect, new Rectangle(x0 + x, y0 + i * 4, w, 4), null, c, 0, Vector2.Zero, SpriteEffects.None, depth);
        }
    }

    /// <summary>A golden halo and an arrow: the bosses' shared "hit now" sign for those who bought the info on the weakness.</summary>
    protected static readonly Vector2[] Sides = { new(4, 0), new(-4, 0), new(0, 4), new(0, -4) };
    protected static Color Gold(float clock) => new Color(255, 214, 92) * (.65f + .35f * MathF.Sin(clock * 9));
    protected static void Arrow(SpriteBatch b, Vector2 at, float clock) => b.Draw(Game1.mouseCursors, Game1.GlobalToLocal(Game1.viewport, at - new Vector2(0, MathF.Abs(MathF.Sin(clock * 6)) * 10)), new Rectangle(412, 495, 5, 4), Color.White, 0, new Vector2(2.5f, 4), 6, SpriteEffects.None, .99f);
    protected static void Shadow(SpriteBatch b, Vector2 at, float scale, float alpha = .8f) => b.Draw(Game1.shadowTexture, Game1.GlobalToLocal(Game1.viewport, at), Game1.shadowTexture.Bounds, Color.White * alpha, 0, new Vector2(Game1.shadowTexture.Bounds.Center.X, Game1.shadowTexture.Bounds.Center.Y), scale, SpriteEffects.None, .0004f);
}
