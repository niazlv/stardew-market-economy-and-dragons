using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Monsters;
using ValleyExchange.Net;

namespace ValleyExchange.Saga;

/// <summary>Our body on the battlefield: for a guest the game creates it empty, the lair provides the pictures and the story's owner.</summary>
internal interface IStage { SagaHost Host { get; } void Adopt(SagaHost host); }

/// <summary>
/// A boss against several players: whom it sees, what each one has done, and a team trick you can't escape alone.
/// The host decides; what happened to me is counted by my machine, from the snapshot, once.
/// </summary>
internal abstract partial class Boss
{
    // ───── Instant hits and small stuff underfoot ─────

    /// <summary>A hit that happens at once, with no circle on the ground. By its number a follower knows what it has already taken and what it hasn't.</summary>
    private sealed class Bang { public int No; public Vector2 At; public float Radius, Left; public double Share; public bool Sour; }
    private readonly List<Bang> bangs = new(); private int struck, numbers; [Local] private int felt;

    /// <summary>Distance along the ground, accounting for the squashed patches.</summary>
    protected static float Far(Vector2 a, Vector2 b) { var d = a - b; d.Y /= Squash; return d.Length(); }
    protected static bool MeIn(Vector2 at, float radius) => Far(MeAt, at) < radius + 8;
    /// <summary>Hits me with a share of the boss's strength if I'm vulnerable right now.</summary>
    protected bool Harm(double share) { if (!Me.CanBeDamaged()) return false; Hurt((int)(this.Power * share)); return true; }
    /// <summary>Punishment: the short invulnerability after a hit doesn't save you from it.</summary>
    protected void Bite(double share) { if (!this.Mortal) return; Me.temporarilyInvincible = false; Hurt((int)(this.Power * share)); }
    protected void Blast(Vector2 at, float radius, double share, bool sour = false) { this.bangs.Add(new Bang { No = ++this.struck, At = at, Radius = radius, Share = share, Sour = sour, Left = .6f }); this.Feel(); }
    private void Feel()
    {
        foreach (var b in this.bangs) { if (b.No <= this.felt) continue; this.felt = b.No; if (!this.Mortal || !MeIn(b.At, b.Radius)) continue; this.Harm(b.Share); if (b.Sour) this.Spoil(); }
    }
    /// <summary>What else a sour hit does to me.</summary>
    protected virtual void Spoil() { }

    /// <summary>Numbers of the small stuff I've already picked up or slashed. The host will remove it for everyone, and until then only I don't see it.</summary>
    [Local] protected readonly HashSet<int> Taken = new();
    protected int Number() => ++this.numbers;
    /// <summary>Tells the host what happened to me; for the host it happens right away.</summary>
    protected void Tell(string what, int n = 0) { if (this.Leads) this.Heard(Me, what, n); else this.Host.Lair.Tell(what, n); }
    internal virtual void Heard(Farmer who, string what, int n) { }

    // ───── Whom it sees ─────

    private Farmer? prey; [Local] private float swap;
    /// <summary>The one the boss is aiming at. In single player it's always the player.</summary>
    protected Farmer Hero => this.prey ?? Me;
    internal Farmer Prey => this.Hero;

    /// <summary>Every 6–10 seconds the host picks a victim again: more often whoever hit more, and whoever is hiding farthest away.</summary>
    private void Choose(float dt)
    {
        if (!this.Leads) return; var lair = this.Host.Lair; if (!lair.Shared) { this.prey = null; return; } var able = lair.Able.Where(f => !this.Holds(f)).ToList(); if (able.Count == 0) able = lair.Able; if (able.Count == 0) return;
        this.swap -= dt; if (this.prey != null && this.swap > 0 && able.Contains(this.prey)) return; this.swap = 6 + 4 * this.Fun.NextSingle(); var mid = Utility.PointToVector2(this.GetBoundingBox().Center); var far = able.MaxBy(f => Vector2.Distance(f.getStandingPosition(), mid)); float all = Math.Max(1, able.Sum(lair.Heat));
        var odds = able.Select(f => (1 + 3 * lair.Heat(f) / all + (f == far ? 1 : 0)) * (f == this.prey ? .35f : 1)).ToList(); float roll = this.Fun.NextSingle() * odds.Sum(); int i = 0; while (i < able.Count - 1 && (roll -= odds[i]) > 0) i++; this.prey = able[i];
    }

    // ───── Team trick ─────

    /// <summary>
    /// Trouble that one or two players are in. Stages: 1 is the warning, 2 is holding, 3 is rescued, 4 is too late.
    /// The host changes the stage, and each machine, on noticing a new one, rings, sparks and hits its own player by itself.
    /// </summary>
    internal sealed class Plight
    {
        public Farmer Who = null!; public Farmer? Other; public Vector2 At, Refuge; public float Age, Warn, Limit, Reach; public int Stage = 1, Gold; public string Names = ""; [Local] public int Shown;
        /// <summary>Shared trouble: not tied to anyone.</summary>
        public bool All;
        public bool Mine => this.All || this.Who.UniqueMultiplayerID == Link.Me || this.Other?.UniqueMultiplayerID == Link.Me;
    }
    internal Plight? Trouble { get; private protected set; }
    /// <summary>Seconds until the next team trick. Counts only while the boss has two or more enemies and the first third of its health is gone.</summary>
    internal float Calm = 7;
    /// <summary>How many hits the dough lump or ice block around the caught player takes; 0 means a team trick without one.</summary>
    protected virtual int CageBlows => 0;
    [Local] private Cage? cage;
    /// <summary>Locked in: can't walk, but hits don't reach them either.</summary>
    internal bool Holds(Farmer who) => this.CageBlows > 0 && this.Trouble is { Stage: 2 } t && t.Who.UniqueMultiplayerID == who.UniqueMultiplayerID;
    /// <summary>Heals no higher than the start of the current phase: progress isn't undone.</summary>
    protected int Ceiling => (int)(this.MaxHealth * (this.Phase == 0 ? 1f : this.Phase == 1 ? .66f : .33f));

    /// <summary>Starts a team trick; null means it can't right now.</summary>
    protected virtual Plight? Vex(List<Farmer> able) => null;
    protected Plight Catch(List<Farmer> able, float warn, float limit) { var who = able[this.Fun.Next(able.Count)]; return new Plight { Who = who, At = who.getStandingPosition(), Warn = warn, Limit = limit }; }
    /// <summary>Whether they were rescued is up to the host.</summary>
    protected virtual bool Rescued(Plight t) => this.CageBlows > 0 && this.cage is not { Health: > 0 };
    /// <summary>No rescue is possible anymore, though there's still time.</summary>
    protected virtual bool Doomed(Plight t) => false;
    /// <summary>Too late: what the boss itself gets. Host only; hurting the players is done by <see cref="OnStage"/>.</summary>
    protected virtual void Lost(Plight t) { }
    /// <summary>A new stage, for everyone in the lair.</summary>
    protected virtual void OnStage(Plight t) { }
    protected virtual void PaintTrouble(SpriteBatch b, Plight t) { }

    private void Together(float dt)
    {
        for (int i = this.bangs.Count - 1; i >= 0; i--) if ((this.bangs[i].Left -= dt) <= 0) this.bangs.RemoveAt(i);
        if (this.Trouble is { } t) { t.Age += dt; if (this.Leads) this.Rule(t); }
        else if (this.Leads && this.Phase > 0 && this.Host.Lair is { Shared: true, Able: { Count: > 1 } able } && (this.Calm -= dt) <= 0) { this.Calm = 3; this.Trouble = this.Vex(able); }
        if (this.Trouble is not { } now) return; if (now.Shown != now.Stage) { now.Shown = now.Stage; if (this.Here) this.OnStage(now); } if (!this.Here || !this.Holds(Me)) return;
        // Locked in, you can't walk, but the boss's helpers can't bite through dough and ice either.
        Me.Position += now.At - MeAt; Me.temporarilyInvincible = true; Me.temporaryInvincibilityTimer = 0; Me.currentTemporaryInvincibilityDuration = 1200; Me.flashDuringThisTemporaryInvincibility = false;
    }

    private void Rule(Plight t)
    {
        bool Able(Farmer? f) => f is null || this.Host.Lair.Able.Contains(f);
        // Left, fell or quit the game: the trouble ended with them. Only one left: same thing, there's nobody to rescue them.
        if (t.Stage <= 2 && !t.All && !(Able(t.Who) && Able(t.Other) && this.Host.Lair.Able.Count > 1)) { this.Release(12); return; }
        if (t.Stage == 1 && t.Age >= t.Warn) { this.Turn(t, 2); if (this.CageBlows > 0) { this.cage = new Cage(this.Host, this.BossId, t.Who, this.CageBlows); this.cage.currentLocation = this.currentLocation; this.currentLocation.characters.Add(this.cage); } }
        else if (t.Stage == 2 && this.Rescued(t)) { this.Turn(t, 3); this.Uncage(); }
        else if (t.Stage == 2 && (t.Age >= t.Limit || this.Doomed(t))) { this.Turn(t, 4); this.Uncage(); this.Lost(t); }
        else if (t.Stage > 2 && t.Age > 2.6f) this.Release(17 + 9 * this.Fun.NextSingle()); // Together with the trick itself it comes out to once every 25–35 seconds.
    }
    private void Turn(Plight t, int stage) { t.Stage = stage; t.Age = 0; if (stage == 2 || this.CageBlows == 0) t.At = t.Who.getStandingPosition(); }
    private protected void Release(float calm) { this.Uncage(); this.Trouble = null; this.Calm = calm; }
    private void Uncage() { if (this.cage is { } c) this.currentLocation?.characters.Remove(c); this.cage = null; }
}

/// <summary>A dough lump or an ice block around the caught player. A real monster, so it can be hit with ordinary weapons; who is inside is in its mark, which travels over the network. You can't break yourself out from inside.</summary>
internal sealed class Cage : Monster, IStage
{
    private const string Mark = "ValleyExchange.Cage"; private float grown, hurt = 9; private int seen; private string? kind; private long inside;
    public SagaHost Host { get; private set; } = null!;
    public Cage() { }
    public void Adopt(SagaHost host) => this.Host = host;
    public Cage(SagaHost host, string kind, Farmer inside, int blows) : base("Serpent", inside.getStandingPosition() - new Vector2(40, 70))
    {
        this.Host = host; this.modData[Mark] = $"{kind} {inside.UniqueMultiplayerID}"; this.Health = this.MaxHealth = blows; this.DamageToFarmer = 0; this.resilience.Value = 0; this.missChance.Value = 0; this.Slipperiness = 99999; this.isGlider.Value = true; this.ignoreDamageLOS.Value = true; this.HideShadow = true; this.objectsToDrop.Clear(); this.ExperienceGained = 0; this.IsWalkingTowardPlayer = false;
    }
    private void Who() { if (this.kind != null || !this.modData.TryGetValue(Mark, out string mark)) return; var part = mark.Split(' '); this.kind = part[0]; this.inside = long.Parse(part[1]); }
    public Vector2 Foot => this.Position + new Vector2(40, 70);
    public override Rectangle GetBoundingBox() => new((int)this.Foot.X - 52, (int)this.Foot.Y - 84, 104, 104);
    public override bool OverlapsFarmerForDamage(Farmer who) => false;
    /// <summary>Only the host removes it. On a guest the game would throw a broken lump out at once, and the last hit would never reach the host.</summary>
    public override bool ShouldMonsterBeRemoved() => false;
    public override void MovePosition(GameTime time, xTile.Dimensions.Rectangle viewport, GameLocation place) { }
    public override void shedChunks(int number, float scale) { }
    public override void behaviorAtGameTick(GameTime time) { }
    public override void reloadSprite(bool onlyAppearance = false) { base.reloadSprite(onlyAppearance); if (this.Host != null) this.HideShadow = true; }
    /// <summary>The swinger's machine counts the swing: the caught player's own sword doesn't touch the lump.</summary>
    public override bool TakesDamageFromHitbox(Rectangle area) { this.Who(); return this.inside != Link.Me && base.TakesDamageFromHitbox(area); }
    public override int takeDamage(int damage, int xTrajectory, int yTrajectory, bool isBomb, double addedPrecision, Farmer who)
    {
        this.Who(); if (this.inside == who.UniqueMultiplayerID) return 0; this.Health = Math.Max(0, this.Health - (isBomb ? 3 : 1)); this.currentLocation?.playSound(this.kind == "stuzha" ? "stoneCrack" : "slimeHit"); return 1;
    }
    public override void update(GameTime time, GameLocation location) { base.update(time, location); float dt = (float)time.ElapsedGameTime.TotalSeconds; this.grown += dt; this.hurt += dt; if (this.Health < this.seen) this.hurt = 0; this.seen = this.Health; }

    public override void draw(SpriteBatch b)
    {
        this.Who(); if (this.Host is null || this.kind is null) return; bool ice = this.kind == "stuzha"; int left = Math.Max(0, this.Health), torn = left >= this.MaxHealth ? 0 : left * 2 > this.MaxHealth ? 1 : 2; float grow = Math.Clamp(this.grown * 5, .15f, 1), wob = ice ? 0 : MathF.Sin(this.grown * 7) * .03f + Math.Max(0, .18f - this.hurt) * .9f;
        var foot = this.Foot + new Vector2(this.hurt < .15f && ice ? Game1.random.Next(-1, 2) * 4 : 0, 26); float z = (this.Foot.Y + 26) / 10000f; int h = (int)(38 * grow);
        b.Draw(this.Host.Lair.Extras, Game1.GlobalToLocal(Game1.viewport, foot), new Rectangle(torn * 32, ice ? 40 : 0, 32, h), Color.White, 0, new Vector2(16, h), new Vector2(4 * (1 + wob), 4 * (1 - wob)), SpriteEffects.None, z);
        // How many hits are left: one dash each above the lump.
        for (int i = 0; i < this.MaxHealth; i++) { var p = Game1.GlobalToLocal(Game1.viewport, foot + new Vector2((i - this.MaxHealth / 2f) * 20, -188)); b.Draw(Game1.staminaRect, new Rectangle((int)p.X, (int)p.Y, 16, 16), null, new Color(58, 30, 26), 0, Vector2.Zero, SpriteEffects.None, .98f); b.Draw(Game1.staminaRect, new Rectangle((int)p.X + 4, (int)p.Y + 4, 8, 8), null, i < left ? ice ? new Color(130, 215, 255) : new Color(250, 214, 120) : new Color(110, 78, 66), 0, Vector2.Zero, SpriteEffects.None, .981f); }
    }
}
