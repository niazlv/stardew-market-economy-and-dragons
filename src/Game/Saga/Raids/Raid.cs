using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.Tools;
using ValleyExchange.Core;
using ValleyExchange.Net;

namespace ValleyExchange.Saga.Raids;

/// <summary>
/// One evening raid: its own time, its own score, its own visitors. The subclass decides who comes, what they want and what counts as saved.
/// The monsters are the game's ordinary classes, but we drive them ourselves; everything else (fire, ice, sacks, arrows) lives only here and can't end up in a save.
/// A field with no mark goes to the other players in the snapshot, a [Local] one is each machine's own. How they play together is in RaidNet.cs.
/// </summary>
internal abstract partial class Raid
{
    /// <summary>A tag on each of our monsters: cleanup finds them by it, and the guest's snapshot by the number in it.</summary>
    public const string Mark = "ValleyExchange.Raid";

    /// <summary>A raider. Body is the game's monster, the rest is our intentions for it.</summary>
    protected sealed class Foe
    {
        public int Num, Way, Worth = 1; public Monster Body = null!; public bool Counts = true, Stopped, Chief; public float Hold, Ate, Stride; public Point? Meal;
        /// <summary>Only the host knows this. By is who hit last, Slain means a guest reported finishing it off, Missing is how long we've been waiting for that word.</summary>
        [Local] public float Speed, Age, Angry, Missing, Taken, HitAt; [Local] public bool ByHelp, Slain; [Local] public int Health; [Local] public long By;
        public Vector2 At => Utility.PointToVector2(this.Body.StandingPixel);
    }
    protected sealed class Sentry { public Vector2 Foot; public float Aim; public bool Flip; [Local] public float Reload; }
    private sealed class Bolt { public Vector2 From, To; public float Age, Flight; [Local] public Foe? Target; }
    private sealed class Mote { public Vector2 At, Go; public float Fall, Life, Age, Size; public Color Tint; public bool Glow; }
    /// <summary>Where the arrow should point. Loud means urgent, the arrow blinks.</summary>
    public readonly record struct Goal(Vector2 At, Color Tint, bool Loud);

    [Local] protected readonly SagaHost Host; [Local] public readonly RaidPlan Plan; [Local] public readonly GameLocation Place; [Local] public readonly string Who; [Local] public readonly int No;
    /// <summary>Dice for decisions travel in the snapshot, dice for sparks are each player's own.</summary>
    protected readonly Luck Dice; [Local] protected readonly Random Spark = new(); protected readonly List<Foe> Foes = new(); protected readonly List<Sentry> Sentries = new(); protected readonly List<Rectangle> Solids = new();
    private readonly List<Bolt> bolts = new(); [Local] private readonly List<Mote> motes = new(); [Local] private readonly HashSet<string> lit = new(), shining = new(); private int blow; [Local] private int numbers;
    /// <summary>Who else comes and when; what the mark means is up to the subclass.</summary>
    [Local] protected readonly Queue<(float At, int Tag)> Due = new();
    /// <summary>Whether anyone else is coming: the guest doesn't know the schedule itself.</summary>
    protected bool Coming { get; private set; } = true;

    /// <summary>Scene seconds: 0 is seven in the evening. A game hour is 42 seconds.</summary>
    public float Clock { get; protected set; }
    public float Length { get; protected init; }
    public int Total { get; protected set; }
    public int Saved { get; protected set; }
    public int Lost { get; protected set; }
    /// <summary>How much the defense took on itself. The core has already counted it, so it doesn't go into the player's score, neither plus nor minus.</summary>
    public int Helped { get; protected set; }
    /// <summary>Raid fury from 0 to 1.</summary>
    protected readonly float Hard;
    protected bool Golden => this.Who == SagaCatalog.Last;
    /// <summary>This machine's player: the one who gets hurt and gets the hints. Who the monsters look at is in Heroes.</summary>
    protected static Farmer Me => Game1.player;
    protected Vector2 MyAt => Utility.PointToVector2(Game1.player.StandingPixel);

    /// <summary>The share beaten off personally: 0…1.</summary>
    public virtual double Score => this.Total <= this.Helped ? this.Saved > 0 ? 1 : 0 : Math.Clamp(this.Saved / (double)(this.Total - this.Helped), 0, 1);
    /// <summary>What the bar on screen shows.</summary>
    public virtual double Meter => this.Score;
    public virtual bool Decided => this.Saved + this.Lost + this.Helped >= this.Total;
    public bool Over => this.Decided || this.Clock >= this.Length + this.Grace;
    /// <summary>How many seconds after the last wave we wait for the player to finish off the rest.</summary>
    protected virtual float Grace => 25;
    public string Key => this.Plan.Threat.ToString().ToLowerInvariant();
    public virtual string Hint => T.Get($"raid.{this.Key}.hint");
    public virtual string Music => "cowboy_outlawsong";
    /// <summary>Late guests aren't chased: whoever arrived long ago has already taken their share.</summary>
    protected virtual bool Fleeting => true;

    protected Raid(SagaHost host, Brief brief, GameLocation place)
    {
        var plan = brief.Plan; this.levels = brief.Levels; this.Crowd = Math.Max(1, brief.Crowd); this.No = brief.No;
        this.Host = host; this.Plan = plan; this.Place = place; this.Who = brief.Boss; this.Dice = new Luck((ulong)(plan.Day * 7919L + (int)plan.Threat)); this.mirror = this.Glass(); this.Muster();
        this.Hard = (float)Math.Clamp((plan.Strength - 10) / 55, 0, 1); this.Length = plan.Final ? 140 : 105;
    }

    /// <summary>Defense as of the start of the raid: whatever was switched along the way only counts tomorrow.</summary>
    protected int Level(string defense) => this.levels[defense];
    [Local] private readonly Dictionary<string, int> levels;
    public int Scouts => this.Level("scouts");
    private int HelpCap => (int)Math.Ceiling(this.Total * .3);
    protected bool HelpLeft => this.Helped < this.HelpCap;

    /// <summary>What one hit from the player is worth, on average for the raid: we measure raiders' health in hits, not numbers, so that a newbie and a veteran fight equally long.</summary>
    protected int Blow { get { if (this.Leads) this.blow = this.Place.farmers.Any() ? (int)Math.Round(this.Place.farmers.Average(BlowOf)) : BlowOf(Me); return Math.Max(1, this.blow); } }
    private static int BlowOf(Farmer who)
    {
        double best = 5; foreach (var item in who.Items) if (item is MeleeWeapon w && !w.isScythe()) best = Math.Max(best, (w.minDamage.Value + w.maxDamage.Value) / 2.0 * (1 + who.buffs.AttackMultiplier));
        return (int)Math.Ceiling(best + who.Attack * 3);
    }
    /// <summary>Hurts this machine's player: as a share of their own health.</summary>
    protected static int Harm(double part) => Math.Max(2, (int)(Me.maxHealth * part));
    /// <summary>A monster has one touch damage for everyone, so we take the average health.</summary>
    private int Touch(double part) => Math.Max(2, (int)(this.Place.farmers.Select(f => f.IsLocalPlayer ? f.maxHealth : this.vigor.GetValueOrDefault(f.UniqueMultiplayerID, 100)).DefaultIfEmpty(Me.maxHealth).Average() * part));

    // ───── Tick ─────

    public void Tick(float dt)
    {
        this.Clock += dt; this.Muster(); if (this.Leads) this.Lead(dt); else foreach (var foe in this.Foes) this.Follow(foe, dt);
        this.Think(dt); this.Guard(dt); this.Drift(dt); this.Glow();
    }

    /// <summary>What only the host decides and moves: who came, who was killed, where they're going.</summary>
    private void Lead(float dt)
    {
        while (this.Due.Count > 0 && this.Due.Peek().At <= this.Clock) { var (at, tag) = this.Due.Dequeue(); if (this.Clock - at > 10 && this.Fleeting) this.Lost += tag == ChiefTag ? this.ChiefWorth : 1; else this.Arrive(tag); }
        this.Coming = this.Due.Count > 0;
        foreach (var foe in this.Foes.ToList())
        {
            foe.Age += dt; bool dead = foe.Body.Health <= 0 || foe.Slain, gone = !this.Place.characters.Contains(foe.Body);
            // A guest finished off and removed a monster on their side, while word of the hit is still on the way: we wait, or we won't know whose credit it is.
            if (gone && !dead && !this.Host.Link.Alone) { if ((foe.Missing += dt) < .7f) continue; dead = true; }
            if (dead || gone) { this.Foes.Remove(foe); if (foe.Slain) this.Place.characters.Remove(foe.Body); this.Fallen(foe, dead); this.OnDown(foe, dead); continue; }
            if (foe.Body.Health < foe.Health) foe.Angry = 1.6f; foe.Health = foe.Body.Health; foe.Angry -= dt; this.Steer(foe, dt);
        }
    }
    /// <summary>Counts a beaten one.</summary>
    protected virtual void Fallen(Foe foe, bool dead) { if (!foe.Counts) return; if (dead && !foe.ByHelp) { this.Saved += foe.Worth; this.Credit(foe.By, foe.Worth); } else this.Helped += foe.Worth; }

    /// <summary>The next one on the schedule has arrived.</summary>
    protected abstract void Arrive(int tag);
    /// <summary>Runs for everyone: movement and looks on each machine, decisions only under Leads.</summary>
    protected abstract void Think(float dt);
    protected abstract void Steer(Foe foe, float dt);
    /// <summary>What the guest shows on someone else's monster between snapshots.</summary>
    protected virtual void Follow(Foe foe, float dt) { }
    protected virtual void OnDown(Foe foe, bool dead) { }

    /// <summary>Everyone left: the visitors vanish from the world, but not from the score.</summary>
    public virtual void Leave() { foreach (var foe in this.Foes) this.Place.characters.Remove(foe.Body); this.Dim(); }
    /// <summary>Someone came back after this many seconds. While nobody was there, the visitors went about their business.</summary>
    public virtual void Return(float gap)
    {
        this.Clock += gap; if (gap > 12) { foreach (var foe in this.Foes) if (foe.Counts) this.Lost += foe.Worth; this.Foes.Clear(); }
        foreach (var foe in this.Foes) { foe.Body.currentLocation = this.Place; if (!this.Place.characters.Contains(foe.Body)) this.Place.characters.Add(foe.Body); }
    }
    /// <summary>The end: whatever isn't settled is lost.</summary>
    public virtual void Settle() { this.Lost = Math.Max(0, this.Total - this.Saved - this.Helped); }
    public void Dispose(bool smoke)
    {
        foreach (var foe in this.Foes) { if (smoke && this.Place.characters.Contains(foe.Body)) this.Puff(foe.At, Color.White * .7f); if (this.Leads) this.Place.characters.Remove(foe.Body); }
        this.Foes.Clear(); this.Dim();
    }

    // ───── Visitors ─────

    /// <summary>Releases a monster into the world. Hits is how many player hits it can take.</summary>
    protected Foe Release(Monster body, double hits, double harm, float speed, bool counts = true)
    {
        body.MaxHealth = body.Health = Math.Max(1, (int)Math.Ceiling(this.Blow * hits)); body.DamageToFarmer = this.Touch(harm); body.resilience.Value = 0; body.missChance.Value = 0; body.jitteriness.Value = 0; body.objectsToDrop.Clear(); body.ExperienceGained = Math.Max(1, body.ExperienceGained / 2);
        int num = ++this.numbers; body.modData[Mark] = $"{this.Key}.{num}"; body.currentLocation = this.Place; body.initializedForLocation = true; this.Place.characters.Add(body);
        var foe = new Foe { Num = num, Body = body, Counts = counts, Speed = speed * (.9f + .2f * (float)this.Dice.NextDouble()), Health = body.Health, Stride = (float)this.Dice.NextDouble() * 6 }; this.Foes.Add(foe); return foe;
    }

    /// <summary>Switches off the monster's own will: from here on we drive it.</summary>
    protected static void Tame(Foe foe)
    {
        var m = foe.Body; m.IsWalkingTowardPlayer = false; m.focusedOnFarmers = false; m.moveTowardPlayerThreshold.Value = 0; m.addedSpeed = 0; m.speed = 1;
        m.SetMovingUp(false); m.SetMovingDown(false); m.SetMovingLeft(false); m.SetMovingRight(false);
    }

    /// <summary>Knocked back by a hit: while flying, it doesn't walk.</summary>
    protected static bool Reeling(Foe foe) => Math.Abs(foe.Body.xVelocity) + Math.Abs(foe.Body.yVelocity) > 1.2f;

    protected void Walk(Foe foe, Vector2 way, float dt, float pace = 1)
    {
        if (way == Vector2.Zero) return;
        // We push the crowd apart so a dozen slimes don't clump into one.
        foreach (var other in this.Foes) if (other != foe) { var gap = foe.At - other.At; float d = gap.LengthSquared(); if (d is > .01f and < 40 * 40) way += gap / (float)Math.Sqrt(d) * .6f; }
        if (way.LengthSquared() > 1) way.Normalize(); foe.Body.Position += way * foe.Speed * pace * dt; foe.Body.FacingDirection = Math.Abs(way.X) > Math.Abs(way.Y) ? way.X > 0 ? 1 : 3 : way.Y > 0 ? 2 : 0;
    }

    /// <summary>A defense hit. It can finish one off only while it hasn't taken its share: it mustn't win for the player.</summary>
    protected void Hurt(Foe foe, double blows)
    {
        int damage = Math.Max(1, (int)(this.Blow * blows)); if (foe.Counts && damage >= foe.Body.Health && !this.HelpLeft) damage = foe.Body.Health - 1; if (damage <= 0 || foe.Body.Health <= 0) return;
        foe.ByHelp = damage >= foe.Body.Health; int dealt = foe.Body.takeDamage(damage, 0, 0, false, 0, Me); this.Place.debris.Add(new Debris(Math.Max(1, dealt), foe.At + new Vector2(8, -16), new Color(160, 200, 255), 1f, foe.Body));
    }

    // ───── Guards ─────

    private void Guard(float dt)
    {
        int level = this.Level("guards");
        foreach (var s in this.Sentries)
        {
            s.Aim -= dt; if (!this.Leads || (s.Reload -= dt) > 0) continue; var target = this.Foes.Where(f => f.Age > .8f && f.Body.Health > 0 && Vector2.Distance(f.At, s.Foot) < 64 * 9).OrderBy(f => Vector2.DistanceSquared(f.At, s.Foot)).FirstOrDefault(); if (target is null) { s.Reload = .3f; continue; }
            s.Reload = 5.6f - .8f * level + (float)this.Dice.NextDouble(); s.Aim = .7f; s.Flip = target.At.X < s.Foot.X; var from = s.Foot + new Vector2(s.Flip ? -20 : 20, -44); this.bolts.Add(new Bolt { From = from, To = target.At, Target = target, Flight = Vector2.Distance(from, target.At) / 900f + .05f }); this.Echo(() => this.Sound("Cowboy_gunshot"));
        }
        foreach (var bolt in this.bolts.ToList()) { bolt.Age += dt; if (!this.Leads) continue; bool alive = bolt.Target != null && this.Foes.Contains(bolt.Target); if (alive) bolt.To = bolt.Target!.At; if (bolt.Age < bolt.Flight) continue; this.bolts.Remove(bolt); if (alive) this.Hurt(bolt.Target!, .5 + .15 * level); }
    }

    // ───── Sparks, light, sound ─────

    protected void Spray(Vector2 at, Color tint, int n, float speed, float life, float size = 4, float fall = 300, bool glow = false, float up = 0)
    {
        if (!this.Here || this.motes.Count > 700) return;
        for (int i = 0; i < n; i++) { double a = this.Spark.NextDouble() * Math.Tau; float v = speed * (.3f + .7f * (float)this.Spark.NextDouble()); this.motes.Add(new Mote { At = at, Go = new Vector2((float)Math.Cos(a) * v, (float)Math.Sin(a) * v * .6f - up), Fall = fall, Life = life * (.6f + .4f * (float)this.Spark.NextDouble()), Size = size, Tint = tint, Glow = glow }); }
    }
    private void Drift(float dt) { for (int i = this.motes.Count - 1; i >= 0; i--) { var m = this.motes[i]; m.Age += dt; if (m.Age >= m.Life) { this.motes.RemoveAt(i); continue; } m.Go.Y += m.Fall * dt; m.At += m.Go * dt; } }

    protected void Puff(Vector2 at, Color tint, int kind = 5) { if (this.Here) this.Place.temporarySprites.Add(new TemporaryAnimatedSprite(kind, at - new Vector2(32, 40), tint, 8, Game1.random.Next(2) == 0, 60f) { layerDepth = Props.Depth(at.Y + 40) }); }
    protected void Sound(string cue) { if (this.Here) this.Place.localSound(cue); }

    /// <summary>Light for this frame. What isn't asked for again goes out.</summary>
    protected void Shine(string id, Vector2 at, float radius, Color tint)
    {
        if (!this.Here) return; string key = $"{Mark}.{id}"; this.shining.Add(key);
        if (Game1.currentLightSources.TryGetValue(key, out var light)) { light.position.Value = at; light.radius.Value = radius; } else Game1.currentLightSources[key] = new LightSource(key, LightSource.sconceLight, at, radius, tint, LightSource.LightContext.None, 0, this.Place.NameOrUniqueName);
    }
    private void Glow() { foreach (string key in this.lit) if (!this.shining.Contains(key)) Game1.currentLightSources.Remove(key); this.lit.Clear(); this.lit.UnionWith(this.shining); this.shining.Clear(); }
    public void Dim() { foreach (string key in this.lit) Game1.currentLightSources.Remove(key); this.lit.Clear(); this.shining.Clear(); }
    /// <summary>Light colors in the game are subtracted: orange fire is written as blue, cold ice as orange.</summary>
    protected static readonly Color Warm = new Color(0, 60, 120) * .55f, Cold = new Color(110, 60, 0) * .35f, Violet = new Color(60, 90, 0) * .3f, Dough = new Color(20, 0, 90) * .4f;

    // ───── Game hooks ─────

    /// <summary>A tool hit a cell. True means the hit is ours.</summary>
    public virtual bool OnTool(Tool tool, Point tile) => false;
    /// <summary>A weapon swing, explosion or projectile.</summary>
    public virtual void OnSwing(Rectangle area, int min, int max, bool bomb) { }
    public virtual bool OnAction(Point tile) => false;
    public virtual bool IsWater(Point tile) => false;
    /// <summary>Barrels and crates are solid, but we don't lock in whoever is already inside.</summary>
    public bool Blocks(Rectangle box) { foreach (var s in this.Solids) if (s.Intersects(box) && !s.Intersects(Me.GetBoundingBox())) return true; return false; }

    // ───── Drawing ─────

    protected Texture2D Sheet => Props.Sheet(this.Host.Mod);
    public abstract IEnumerable<Goal> Goals();

    /// <summary>Inside the world, mixed with people and trees: depth decides the order.</summary>
    public virtual void PaintWorld(SpriteBatch b)
    {
        foreach (var s in this.Sentries) { Props.Shadow(b, s.Foot); Props.Stand(b, this.Sheet, s.Aim > 0 ? Props.GuardAim : Props.Guard, s.Foot + new Vector2(s.Aim is > .5f ? s.Flip ? 4 : -4 : 0, 4), flip: s.Flip); }
    }

    /// <summary>Over the world and the darkness: arrows, sparks, everything that glows.</summary>
    public virtual void PaintTop(SpriteBatch b)
    {
        foreach (var bolt in this.bolts) { if (bolt.Age > bolt.Flight) continue; float k = Math.Clamp(bolt.Age / bolt.Flight, 0, 1); var way = bolt.To - bolt.From; var p = Game1.GlobalToLocal(Game1.viewport, bolt.From + way * k); float turn = (float)Math.Atan2(way.Y, way.X); b.Draw(Game1.staminaRect, p, null, new Color(70, 44, 36), turn, new Vector2(.5f, .5f), new Vector2(32, 6), SpriteEffects.None, 1); b.Draw(Game1.staminaRect, p, null, new Color(214, 190, 140), turn, new Vector2(.5f, .5f), new Vector2(28, 3), SpriteEffects.None, 1); }
        foreach (var m in this.motes) { var p = Game1.GlobalToLocal(Game1.viewport, m.At); float left = 1 - m.Age / m.Life; int size = m.Size > 4 && left < .5f ? (int)m.Size / 2 : (int)m.Size; b.Draw(Game1.staminaRect, new Rectangle((int)p.X / 4 * 4, (int)p.Y / 4 * 4, size, size), m.Tint * (m.Glow ? 1 : Math.Min(1, left * 2))); }
    }

    /// <summary>Health bar above the chief: you can see that two players get it done faster.</summary>
    protected void Gauge(SpriteBatch b, Foe foe, float up)
    {
        var p = Game1.GlobalToLocal(Game1.viewport, foe.At + new Vector2(-40, -up)); int w = (int)(72 * Math.Clamp(foe.Body.Health / (float)Math.Max(1, foe.Body.MaxHealth), 0, 1)) / 4 * 4;
        b.Draw(Game1.staminaRect, new Rectangle((int)p.X, (int)p.Y, 80, 16), new Color(58, 32, 38)); b.Draw(Game1.staminaRect, new Rectangle((int)p.X + 4, (int)p.Y + 4, 72, 8), new Color(110, 70, 70)); b.Draw(Game1.staminaRect, new Rectangle((int)p.X + 4, (int)p.Y + 4, w, 8), new Color(232, 84, 60));
    }

    /// <summary>A colored glow over the darkness. The game's light only removes the night, and on reddish ground any color comes out yellow; we have to add blue and purple ourselves.</summary>
    protected static void Halo(SpriteBatch b, Vector2 at, float radius, Color tint)
    {
        var t = Game1.sconceLight; var p = Game1.GlobalToLocal(Game1.viewport, at); b.Draw(t, p, null, new Color(tint.R, tint.G, tint.B, (byte)0), 0, new Vector2(t.Width / 2f, t.Height / 2f), radius * 2 / t.Width, SpriteEffects.None, 1);
    }

    /// <summary>A boss in the background: a sheet of four frames in a row. The anchor is the bottom middle.</summary>
    protected void Portray(SpriteBatch b, string id, int row, Vector2 foot, float scale = 4, bool flip = false, Color? tint = null, float? depth = null, float speed = 6, int? still = null)
    {
        var sheet = this.Host.Mod.Helper.ModContent.Load<Texture2D>($"assets/bosses/{id}.png"); int w = id switch { "kvashnya" => 64, "mytar" => 48, _ => 96 }; int frame = still ?? (int)(this.Clock * speed) % (sheet.Width / w); Props.Stand(b, sheet, new Rectangle(frame * w, row * 64, w, 64), foot, tint, scale, flip, depth);
    }
}
