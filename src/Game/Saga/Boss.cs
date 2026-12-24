using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Monsters;
using ValleyExchange.Net;

namespace ValleyExchange.Saga;

/// <summary>
/// A boss: a real game monster (hit it with swords, arrows and bombs as usual), but the movement, attacks and drawing are our own.
/// It must not end up in the save: Lair removes it before the night.
/// In co-op everyone in the lair runs the same code: the host decides and sends snapshots (<see cref="Mirror"/>), followers lay them over their own.
/// So a field without the [Local] mark goes to everyone; <see cref="Hero"/> is whoever the boss is looking at, and <see cref="Me"/> is the player at this machine: each one counts their own damage.
/// </summary>
internal abstract partial class Boss : Monster, IStage
{
    /// <summary>A strike spot shown in advance: the player must have time to get away.</summary>
    protected sealed class Hazard
    {
        public Vector2 At; public float Radius; public float Warn; public float Live; public float Age; public Color Color;
        /// <summary>What share of the boss's strength this hits with: each machine works out the health from its own armor. 0 means the circle itself doesn't wound.</summary>
        public float Share;
        /// <summary>Mine: already hit me, already played its sound, over for me.</summary>
        [Local] public bool Hit, Fired, Gone;
        /// <summary>Draws the danger itself once the warning is over; by default, a flash of the circle.</summary>
        public Action<SpriteBatch, Hazard>? Paint; public Action<Hazard>? OnStart; public Action<Farmer>? OnHit;
        /// <summary>What's visible before the hit: a falling coal, an aim beam. Ring = false removes the circle on the ground.</summary>
        public Action<SpriteBatch, Hazard>? PaintWarn; public bool Ring = true;
        /// <summary>Speed after the warning, world pixels per second: an icicle, a coin.</summary>
        public Vector2 Velocity;
        /// <summary>After how many seconds it hits the same player again; 0 means only once. For fire underfoot.</summary>
        public float Again; [Local] internal float Rest;
        public bool Started => this.Age >= this.Warn; public bool Over => this.Age >= this.Warn + this.Live;
        /// <summary>The share of the warning that has passed and the share of life after the hit.</summary>
        public float Ripe => Math.Clamp(this.Age / Math.Max(.01f, this.Warn), 0, 1); public float Spent => Math.Clamp((this.Age - this.Warn) / Math.Max(.01f, this.Live), 0, 1);
        /// <summary>The circle on the ground is squashed, and it hits exactly where it's drawn.</summary>
        public bool Covers(Vector2 p) { float x = p.X - this.At.X, y = (p.Y - this.At.Y) / Squash; return x * x + y * y < (this.Radius + 6) * (this.Radius + 6); }
    }

    /// <summary>How many times shorter than wide the circle on the ground is.</summary>
    protected const float Squash = .65f;
    private static readonly Dictionary<string, Texture2D> Masks = new();

    [field: Local] public string BossId { get; }
    [field: Local] public SagaHost Host { get; private set; } = null!;
    /// <summary>This machine runs the fight: it decides deaths and phases. A follower gets everything decided in the snapshot.</summary>
    protected bool Leads => !this.echo;
    [Local] private readonly bool echo;
    /// <summary>A snapshot has arrived: before it, a follower knows nothing about the fight.</summary>
    internal bool Ready => !this.echo || this.told; [Local] private bool told;
    /// <summary>Phase by health: 0 is above 66%, 1 above 33%, 2 the rest.</summary>
    public int Phase { get; private set; }
    public float HealthShare => Math.Clamp(this.Health / (float)Math.Max(1, this.MaxHealth), 0, 1);
    public bool Dead { get; private set; }
    /// <summary>Seconds since death and how long its scene lasts: then the lair removes the body and gives the reward.</summary>
    public float DeadFor { get; private set; }
    public virtual float DeathSeconds => 2.6f;
    /// <summary>Seconds since the fight started.</summary>
    protected internal float Clock { get; private set; }
    /// <summary>Seconds since the last hit taken: for the white flash.</summary>
    [field: Local] protected float SinceHit { get; private set; } = 9;
    protected readonly List<Hazard> Hazards = new();
    /// <summary>The fight's dice travel in the snapshot and roll the same for everyone; sparks and dust use their own, <see cref="Fun"/>.</summary>
    protected readonly Luck Dice = new((ulong)Random.Shared.NextInt64()); protected readonly Random Fun = new();
    protected Texture2D Sheet = null!;
    /// <summary>The player at this machine: the only one it can hurt.</summary>
    protected static Farmer Me => Game1.player;
    protected static Vector2 MeAt => Me.getStandingPosition();
    /// <summary>I'm in this fight, not watching it from afar.</summary>
    protected bool Here => ReferenceEquals(Me.currentLocation, this.currentLocation);
    /// <summary>Where the fight is, if it's on screen right now: sparks fly there.</summary>
    protected GameLocation? Scenery => ReferenceEquals(Game1.currentLocation, this.currentLocation) ? this.currentLocation : null;
    /// <summary>The tile the battlefield is measured from, and the seal's tile.</summary>
    internal Point Field, Seal;
    /// <summary>Top left corner of the body. Only the host writes the monster's network position, and it arrives in jerks, so followers keep their own.</summary>
    protected Vector2 Corner { get => this.corner; set { this.corner = value; if (this.Leads) this.Position = value; } }
    private Vector2 corner; [Local] private int touch, seen;
    /// <summary>How much a full-strength hit takes from me: set by the lair from my health and armor.</summary>
    [field: Local] protected int Power { get; private set; }
    /// <summary>Body size in world pixels: hits are counted by it.</summary>
    protected abstract Point BodySize { get; }
    /// <summary>Invulnerable, for example high in the sky.</summary>
    protected virtual bool Untouchable => false;
    /// <summary>How many times harder a hit lands right now: a vulnerable moment, a known weakness.</summary>
    protected virtual float Vulnerability => 1;
    protected bool KnowsWeakness => this.Leads ? this.knows = this.Host.Market.Saga.Arc?.Edges.Contains("intel") == true : this.knows;
    private bool knows;

    /// <summary>This is how the game itself creates it for a guest; the rest is in <see cref="Adopt"/> and in the first snapshot.</summary>
    protected Boss(string id) { this.BossId = id; this.echo = true; }
    protected Boss(SagaHost host, string id, string baseMonster, Vector2 tile, int health, int damage) : base(baseMonster, tile * 64f)
    {
        this.Host = host; this.BossId = id; this.corner = tile * 64f; this.Power = damage; this.MaxHealth = health; this.Health = health; this.DamageToFarmer = damage; this.resilience.Value = 0; this.missChance.Value = 0; this.Slipperiness = 99999;
        this.isGlider.Value = true; this.ignoreDamageLOS.Value = true; this.HideShadow = true; this.IsWalkingTowardPlayer = false; this.objectsToDrop.Clear(); this.ExperienceGained = 0; this.focusedOnFarmers = true;
        this.Load();
    }
    protected virtual void Load() => this.Sheet = this.Host.Mod.Helper.ModContent.Load<Texture2D>($"assets/bosses/{this.BossId}.png");
    /// <summary>A guest has met the boss: gives it pictures, the story's owner and the guest's own measure of pain. Leaves the network fields alone.</summary>
    public void Adopt(SagaHost host) { this.Host = host; this.Power = Lair.Strength(Game1.player, 1, this.BossId).Damage; this.told = false; this.Load(); }

    /// <summary>Wounds from the last fight: the right phase at once, without its intro.</summary>
    internal void Resume(double share) { this.Health = Math.Clamp((int)Math.Ceiling(this.MaxHealth * share), 1, this.MaxHealth); this.Phase = this.PhaseNow; }
    private int PhaseNow => this.HealthShare > .66f ? 0 : this.HealthShare > .33f ? 1 : 2;

    /// <summary>White silhouette of the sheet: the hit flash and the halo around a vulnerable one.</summary>
    protected Texture2D Mask
    {
        get
        {
            if (Masks.TryGetValue(this.BossId, out var mask) && !mask.IsDisposed) return mask; var px = new Color[this.Sheet.Width * this.Sheet.Height]; this.Sheet.GetData(px); for (int i = 0; i < px.Length; i++) px[i] = Color.White * (px[i].A / 255f);
            mask = new Texture2D(Game1.graphics.GraphicsDevice, this.Sheet.Width, this.Sheet.Height); mask.SetData(px); return Masks[this.BossId] = mask;
        }
    }

    /// <summary>Behavior: called every frame. seconds is the frame length.</summary>
    protected abstract void Think(float seconds);
    protected abstract void Paint(SpriteBatch b);
    /// <summary>Start of a new phase (1 or 2).</summary>
    protected virtual void OnPhase(int phase) { }

    public override Rectangle GetBoundingBox() => new((int)this.corner.X, (int)this.corner.Y, this.BodySize.X, this.BodySize.Y);
    public override bool isInvincible() => !this.Ready || this.Untouchable || this.Dead || base.isInvincible();
    /// <summary>For the host the game handles contact, for followers we do it ourselves in <see cref="Tick"/>: the boss's network damage is set from the host's armor.</summary>
    public sealed override bool OverlapsFarmerForDamage(Farmer who) => this.Leads && !this.Holds(who) && this.Grabs(who);
    protected virtual bool Grabs(Farmer who) => !this.Untouchable && !this.Dead && this.GetBoundingBox().Intersects(who.GetBoundingBox());
    /// <summary>Sets the contact damage.</summary>
    protected void Touch(int damage) { this.touch = damage; if (this.Leads) this.DamageToFarmer = damage; }
    public override bool ShouldMonsterBeRemoved() => false;
    /// <summary>The game mustn't scatter crumbs of someone else's sheet: bosses have their own sparks.</summary>
    public override void shedChunks(int number, float scale) { }
    public override void update(GameTime time, GameLocation location) { if (this.stunTime.Value > 400) this.stunTime.Value = 400; base.update(time, location); } // The ice rod doesn't switch a boss off for the whole fight.
    public override void MovePosition(GameTime time, xTile.Dimensions.Rectangle viewport, GameLocation place) { }
    /// <summary>Where the boss is drawn on the map: the health bar fades when it's behind it.</summary>
    public virtual Rectangle Figure => this.GetBoundingBox();
    public override void reloadSprite(bool onlyAppearance = false) { base.reloadSprite(onlyAppearance); if (this.Leads) this.HideShadow = true; }

    public override int takeDamage(int damage, int xTrajectory, int yTrajectory, bool isBomb, double addedPrecision, Farmer who)
    {
        // The hitter's machine counts the hit: health goes over the network by itself, and the guest tells the host who took off how much.
        if (this.Untouchable || this.Dead || !this.Ready || this.Health <= 0) return 0; int dealt = Math.Max(1, (int)(damage * this.Vulnerability)); this.seen = this.Health = Math.Max(0, this.Health - dealt); this.SinceHit = 0; this.currentLocation?.playSound("hitEnemy");
        if (this.Leads) this.Struck(who, dealt); else this.Host.Lair.Tell("hit", dealt); return dealt;
    }
    /// <summary>Host: the boss was hit. Decides whether it died or changed phase.</summary>
    internal void Struck(Farmer who, int dealt) { this.Host.Lair.Count(who, dealt); int phase = this.Phase; this.Judge(); if (!this.Dead && phase == this.Phase) this.OnBlow(); }
    private void Judge()
    {
        if (this.Dead || !this.Leads) return; int phase = this.PhaseNow; if (this.Health <= 0) { this.Dying(); this.Dead = true; this.Hazards.Clear(); this.Host.Lair.OnSlain(this); } else if (phase > this.Phase) { this.Phase = phase; this.OnPhase(phase); }
    }
    /// <summary>Hit, but still standing in the same phase; the last blow has landed, but the chapter isn't closed yet. Both on the host only.</summary>
    protected virtual void OnBlow() { }
    protected virtual void Dying() { }

    public sealed override void behaviorAtGameTick(GameTime time) { if (this.Leads) this.Tick((float)Math.Min(.05, time.ElapsedGameTime.TotalSeconds)); }

    /// <summary>A fight tick. The host gets it from the game, followers get it from the lair: for them the game doesn't run monsters.</summary>
    internal virtual void Tick(float dt)
    {
        this.Clock += dt; this.SinceHit += dt; _ = this.KnowsWeakness; if (this.Host.Lair.Shared || this.echo) { if (this.Health < this.seen) this.SinceHit = 0; this.seen = this.Health; this.Judge(); }
        if (this.Dead) { this.DeadFor += dt; this.Perish(dt); return; } if (this.Leads && !this.Host.Lair.Manned) return; this.Choose(dt); this.Think(dt);
        foreach (var h in this.Hazards.ToList())
        {
            h.Age += dt; if (!h.Started) h.Hit = h.Fired = false; else if (!h.Fired) { h.Fired = true; h.OnStart?.Invoke(h); } if (h.Started) h.At += h.Velocity * dt;
            if (h.Hit && h.Again > 0 && (h.Rest -= dt) <= 0) h.Hit = false;
            if (h.Started && !h.Hit && !h.Over && !h.Gone && this.Mortal && h.Covers(MeAt)) { h.Hit = true; h.Rest = h.Again; bool open = h.Share <= 0 || Me.CanBeDamaged(); if (h.Share > 0) Hurt((int)(this.Power * h.Share)); if (open) h.OnHit?.Invoke(Me); }
            if (h.Over || (h.Gone && this.Leads && !this.Host.Lair.Shared)) this.Hazards.Remove(h);
        }
        this.Together(dt); if (this.echo && this.touch > 0 && this.Mortal && this.Grabs(Me)) Me.takeDamage(this.touch, true, this);
    }
    /// <summary>I can be hurt right now: I'm here, on my feet and not locked in a dough lump or an ice block.</summary>
    protected bool Mortal => this.Here && Me.health > 0 && !this.Holds(Me);

    /// <summary>The snapshot has landed: finishes what the host did before us. fresh means the very first one, we don't catch up on the past.</summary>
    internal virtual void Mended(bool fresh) { this.told = true; if (this.Trouble is { Who: null }) this.Trouble = null; /* the caught player left the game*/ this.Hazards.RemoveAll(h => h is null); foreach (var h in this.Hazards) if (h.Started && h.Age - h.Warn > .2f) h.Fired = true; if (fresh) { this.seen = this.Health; this.felt = this.struck; } else this.Feel(); }

    /// <summary>Damage to the player without an "attacker": otherwise the game forgives it while the boss is invulnerable, in the sky or right after a sword hit.</summary>
    protected static void Hurt(int damage) => Me.takeDamage(Math.Max(1, damage), true, null);
    /// <summary>The death scene, every frame after the last hit.</summary>
    protected virtual void Perish(float seconds) { }
    /// <summary>We've made a deal: no need to hit it anymore.</summary>
    internal bool Leaves;
    /// <summary>Leaves in peace after a contract. True once it's gone.</summary>
    public virtual bool Depart(float seconds) => true;

    /// <summary>Places a hit with a warning: a circle grows on the ground for warn seconds, then hits with a share of the boss's strength.</summary>
    protected Hazard Mark(Vector2 at, float radius, float warn, float share, Color color, float live = .25f) { var h = new Hazard { At = at, Radius = radius, Warn = warn, Live = live, Share = share, Color = color }; this.Hazards.Add(h); return h; }

    public override void draw(SpriteBatch b) { if (!this.Ready || this.Host is null) return; this.PaintHazards(b); this.Paint(b); if (this.Trouble is { } t) this.PaintTrouble(b, t); }

    protected virtual void PaintHazards(SpriteBatch b)
    {
        foreach (var h in this.Hazards)
        {
            if (h.Gone) continue; if (h.Started) { if (h.Paint != null) h.Paint(b, h); else Circle(b, h.At, h.Radius, h.Color * (1 - h.Spent)); continue; }
            if (h.Ring)
            {   // A dark rim under the colored one: the circle shows on the reddish summer ground and on snow.
                Circle(b, h.At, h.Radius, h.Color * .26f); Circle(b, h.At, h.Radius * h.Ripe, h.Color * .4f, .00021f); Rim(b, h.At + new Vector2(0, 4), h.Radius, Color.Black * .35f, .00022f); Rim(b, h.At, h.Radius, Color.Lerp(h.Color, Color.White, (int)(h.Age * 10) % 2 == 0 && h.Ripe > .6f ? .85f : .4f) * (.8f + .2f * h.Ripe), .00023f);
            }
            h.PaintWarn?.Invoke(b, h);
        }
    }

    /// <summary>A patch on the ground in world pixels: a squashed circle of strips, so it looks game-like.</summary>
    public static void Circle(SpriteBatch b, Vector2 at, float radius, Color c, float depth = .0002f)
    {
        var p = Game1.GlobalToLocal(Game1.viewport, at); int rows = Math.Max(2, (int)(radius * Squash / 4));
        for (int i = -rows; i < rows; i++) { int w = Half(i, rows, radius); b.Draw(Game1.staminaRect, new Rectangle((int)p.X - w, (int)p.Y + i * 4, w * 2, 4), null, c, 0, Vector2.Zero, SpriteEffects.None, depth); }
    }
    /// <summary>The edge of the same patch, one game pixel wide.</summary>
    public static void Rim(SpriteBatch b, Vector2 at, float radius, Color c, float depth = .00021f)
    {
        var p = Game1.GlobalToLocal(Game1.viewport, at); int rows = Math.Max(2, (int)(radius * Squash / 4)); void Dot(int x, int y, int w) => b.Draw(Game1.staminaRect, new Rectangle((int)p.X + x, (int)p.Y + y, w, 4), null, c, 0, Vector2.Zero, SpriteEffects.None, depth);
        for (int i = -rows; i < rows; i++) { int w = Half(i, rows, radius), beyond = i < 0 ? i == -rows ? 0 : Half(i - 1, rows, radius) : i == rows - 1 ? 0 : Half(i + 1, rows, radius), edge = Math.Max(4, w - beyond); Dot(-w, i * 4, edge); Dot(w - edge, i * 4, edge); }
    }
    protected static int Half(int row, int rows, float radius) { float k = (row + .5f) / rows; return (int)(radius * Math.Sqrt(1 - k * k)) / 4 * 4; }

    /// <summary>Draws a sheet frame. The anchor point is the bottom middle of the frame, world coordinates.</summary>
    protected void Frame(SpriteBatch b, int column, int row, int width, int height, Vector2 foot, float scale = 4f, bool flip = false, Color? tint = null, float rotation = 0, float? depth = null)
    {
        var src = new Rectangle(column * width, row * height, width, height); var pos = Game1.GlobalToLocal(Game1.viewport, foot); var color = tint ?? Color.White; float z = depth ?? Math.Clamp((foot.Y + 8) / 10000f, .001f, .99f); var side = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        b.Draw(this.Sheet, pos, src, color, rotation, new Vector2(width / 2f, height), scale, side, z);
        if (this.SinceHit < .1f && !this.Dead) b.Draw(this.Mask, pos, src, new Color(255, 235, 225) * .6f, rotation, new Vector2(width / 2f, height), scale, side, z + .00001f);
    }
}
