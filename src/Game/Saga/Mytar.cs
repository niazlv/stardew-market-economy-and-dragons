using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Monsters;
using ValleyExchange.Net;

namespace ValleyExchange.Saga;

/// <summary>
/// Mr. Tithe: a shadow in a top hat with a lantern and a sack. Keeps his distance, throws receipts, sinks into the ground and comes out of another shadow,
/// calls bailiffs. At two thirds and one third of health he doubles up: the real one has a lit lantern.
/// </summary>
internal sealed class Mytar : GroundBoss
{
    /// <summary>There are never more bailiffs at once.</summary>
    internal const int MaxBailiffs = 3;
    /// <summary>A receipt takes no more than a fiftieth of the wallet and no more than this amount.</summary>
    internal const int MaxFine = 2_000;
    private static readonly Color Dark = new(26, 14, 44), Violet = new(92, 58, 140), Glow = new(255, 214, 110), Paper = new(255, 246, 214), Ink = new(91, 43, 42);

    private sealed class Receipt { public Vector2 At, Run; public float Age, Life, Spin; public int No; }
    /// <summary>A shadow on the ground that someone will come out of. Lantern: a lantern flickers in the depths, so the real one will come out.</summary>
    private sealed class Pool { public Vector2 At; public float Age, Life, Radius; public bool Lantern, Eyes; public int Seed; }
    /// <summary>A double. Not a monster but a picture with a body to hit: there's nothing to get into the save.</summary>
    private sealed class Phantom { public Vector2 Foot; public int No; }

    private readonly List<Receipt> papers = new(); private readonly List<Pool> pools = new(); private readonly List<Phantom> phantoms = new(); private readonly List<(Vector2 From, Vector2 Way)> aims = new();
    private int beat, found, side = 1; private float show = 1, stun; [Local] private float guard, wisp; private bool below; private (int Row, int Column)? pose; private Texture2D? phantomSheet;

    /// <summary>How much gold receipts have taken in this fight. It comes back on victory.</summary>
    internal int Bag => this.bags.Values.Sum();
    /// <summary>How much from whom: everyone has their own wallet. After victory this holds what was returned.</summary>
    private readonly Dictionary<long, int> bags = new(), returned = new();
    internal int Phantoms => this.phantoms.Count;
    internal int Receipts => this.papers.Count;
    internal bool Below => this.below;
    internal bool Stunned => this.stun > 0;

    public Mytar(SagaHost host, Vector2 tile, int health, int damage) : base(host, "mytar", "Shadow Brute", tile, health, damage, new Point(52, 30)) { }
    public Mytar() : base("mytar", new Point(52, 30)) { }
    protected override void Load()
    {
        base.Load(); var help = this.Host.Mod.Helper; if (File.Exists(Path.Combine(help.DirectoryPath, "assets", "bosses", "mytar_phantom.png"))) this.phantomSheet = help.ModContent.Load<Texture2D>("assets/bosses/mytar_phantom.png");
    }
    protected override Point BodySize => new(96, 168);
    protected override float Tall => 244;
    protected override bool Untouchable => this.below;
    protected override bool CanTurn => !this.below;
    protected override float Vulnerability => this.stun > 0 ? 1.6f : 1;
    internal float Threat(Vector2 at) => Math.Max(this.Hazards.Where(h => !h.Over).Select(h => 1 - (Far(at, h.At) - h.Radius) / 60).DefaultIfEmpty(0).Max(), this.papers.Select(p => { var to = at - p.At; var way = Vector2.Normalize(p.Run); float along = Vector2.Dot(to, way); return along < -20 || along > 260 ? 0 : 1 - (Math.Abs(to.X * way.Y - to.Y * way.X) - 44) / 40; }).DefaultIfEmpty(0).Max());

    // ───── Rhythm ─────

    protected override IEnumerable<float> Next()
    {
        foreach (float w in this.Drift(this.Phase switch { 0 => 1.5f, 1 => 1.2f, _ => .9f })) yield return w; int now = this.beat++;
        var act = this.Phase == 0
            ? (now % 5) switch { 0 or 2 => this.Throw(), 3 => this.Summon(), _ => this.Blink() }
            : (now % 6) switch { 0 or 3 => this.Throw(), 1 or 4 => this.Blink(), 2 => this.Summon(), _ => this.Doubles() };
        if (this.Phase > 0 && now % 6 == 5) this.Bark("bark.mytar.doubles"); foreach (float w in act) yield return w;
    }

    /// <summary>Circles at a distance. If you get right up close, he backs off, but slower than the player.</summary>
    private IEnumerable<float> Drift(float seconds)
    {
        this.Doing = "drift"; this.pose = null; if (this.Dice.Next(3) == 0) this.side = -this.side;
        foreach (float _ in this.Over(seconds)) { this.Hover(1); yield return 0; }
        if (Vector2.Distance(this.Foot, this.HeroAt) > 640) foreach (float w in this.Blink()) yield return w;
    }
    private void Hover(float pace)
    {
        var to = this.HeroAt - this.Foot; float far = to.Length(); if (far < 1) to = Vector2.UnitX; to = Vector2.Normalize(to); var way = new Vector2(-to.Y, to.X) * this.side * .8f + to * Math.Clamp((far - 250) / 90, -1, 1);
        if (!this.Walk(way * (118 + 26 * this.Phase) * pace * this.Step)) this.side = -this.side;
    }

    // ───── Receipts ─────

    /// <summary>A fan of receipts. Where they'll fly is shown by a dotted line on the ground while he winds up.</summary>
    private IEnumerable<float> Throw()
    {
        int fan = this.Phase switch { 0 => 3, _ => 5 }, waves = this.Phase == 2 ? 2 : 1; this.Doing = "aim"; if (this.Dice.Next(2) == 0) this.Bark("bark.mytar.throw"); this.Sound("book_read");
        for (int wave = 0; wave < waves; wave++)
        {
            int count = wave == 0 ? fan : fan - 1; double at = this.Toward(this.HeroAt + this.HeroRun * .2f); this.aims.Clear(); for (int i = 0; i < count; i++) this.aims.Add((this.Foot, Polar(at + (i - (count - 1) / 2f) * .3f, 1)));
            foreach (float k in this.Over(wave == 0 ? .55f : .4f)) { this.pose = (1, k < .6f ? 0 : 1); yield return 0; }
            this.Doing = "throw"; this.pose = (1, 2); this.Release(this.aims); this.aims.Clear(); yield return .14f; this.pose = (1, 3); yield return .16f;
        }
        yield return .25f; this.pose = null;
    }
    private double Toward(Vector2 at) => Math.Atan2(at.Y - this.Foot.Y, at.X - this.Foot.X);
    private void Release(IEnumerable<(Vector2 From, Vector2 Way)> ways) { this.Sound("throw"); this.Sound("shwip"); foreach (var (from, way) in ways) this.papers.Add(new Receipt { At = from + way * 40, Run = way * 330, Life = 2.1f, Spin = this.Dice.NextSingle() * 6, No = this.Number() }); }

    /// <summary>Takes the fine into the sack. The sack counts as the chapter's loot: if Mr. Tithe runs off with it, you can win it back another time. Another player's wallet is moved by the host's ledger.</summary>
    private void Fine(Farmer who)
    {
        int gold = Toll(who); if (gold <= 0) return; if (who == Me) Me.Money -= gold; else this.Host.Exchange.Ledger.Move(who.UniqueMultiplayerID, -gold, 0); this.bags[who.UniqueMultiplayerID] = this.bags.GetValueOrDefault(who.UniqueMultiplayerID) + gold; if (this.LootOf(who.UniqueMultiplayerID) is { } loot) loot.Gold += gold;
    }
    /// <summary>What this chapter took from the company this player belongs to.</summary>
    private Core.Hoard? LootOf(long who) { var market = this.Host.Market; return market.Saga.Arc is { } arc ? market.As(who, () => market.HoardOf(arc)) : null; }
    private static int Toll(Farmer who) => Math.Min(MaxFine, Purse.Of(who.UniqueMultiplayerID) / 50);
    /// <summary>A fine on me: the coins fly to him right away, and the host changes the wallet.</summary>
    private void Charge()
    {
        int gold = Toll(Me); this.Tell("fine"); if (gold <= 0) return;
        this.currentLocation.debris.Add(new Debris("-" + T.Num(gold), 1, MeAt - new Vector2(0, 96), Color.Gold, 1, 0)); this.Sound("Pickup_Coin15", 700); for (int i = 0; i < 7; i++) this.Toss(new Bit { At = MeAt + new Vector2(this.Fun.Next(-20, 21), 0), Age = -.05f * i, Life = .6f, Look = Coin, Home = () => this.Foot });
    }
    /// <summary>We give back the sack before the victory: after that the lair closes the chapter and counts the loot.</summary>
    protected override void Dying()
    {
        if (this.Bag <= 0) return;
        foreach (var (who, gold) in this.bags) { this.returned[who] = gold; if (this.LootOf(who) is { } loot) loot.Gold = Math.Max(0, loot.Gold - gold); if (who == Link.Me) Purse.Receive(gold, 0); else this.Host.Exchange.Ledger.Move(who, gold, 0); } this.bags.Clear(); this.Refund();
    }
    [Local] private bool refunded;
    private void Refund()
    {
        if (this.refunded || !this.returned.TryGetValue(Link.Me, out int gold)) return; this.refunded = true; this.currentLocation.debris.Add(new Debris("+" + T.Num(gold), 1, MeAt - new Vector2(0, 96), Color.Gold, 1, 0)); this.Sound("purchase");
        for (int i = 0; i < 26; i++) this.Toss(new Bit { At = this.Foot + new Vector2(this.Fun.Next(-60, 61), this.Fun.Next(-20, 21)), Age = -.03f * i, Life = .8f, Look = Coin, Home = () => MeAt });
    }
    /// <summary>A guest slashed a receipt, dispelled a double, got fined: it happened on their side, and the host records it.</summary>
    internal override void Heard(Farmer who, string what, int n)
    {
        if (what == "fine") this.Fine(who); else if (what == "cut") this.papers.RemoveAll(r => r.No == n); else if (what == "pop" && this.phantoms.Find(p => p.No == n) is { } p) this.Pop(p, who); else base.Heard(who, what, n);
    }

    // ───── Shadows ─────

    private IEnumerable<float> Sink()
    {
        this.Doing = "vanish"; this.Sound("shadowpeep", 500); this.pools.Add(new Pool { At = this.Foot, Life = .8f, Radius = 52, Seed = this.Dice.Next(99) });
        foreach (float k in this.Over(.42f)) { this.pose = (2, Math.Min(3, (int)(k * 4))); this.show = 1 - k; yield return 0; }
        this.below = true; this.show = 0; this.Wisps(this.Foot, 10);
    }
    private IEnumerable<float> Rise(Vector2 at)
    {
        this.Foot = at; this.below = false; this.Sound("shadowHit", 300); this.Wisps(at, 14); foreach (float k in this.Over(.26f)) { this.pose = (2, Math.Max(0, 3 - (int)(k * 4))); this.show = k; yield return 0; } this.show = 1; this.pose = null;
    }
    private void Wisps(Vector2 at, int n) { for (int i = 0; i < n; i++) this.Toss(new Bit { At = at + new Vector2(this.Fun.Next(-44, 45), this.Fun.Next(-14, 15)), High = this.Fun.Next(0, 60), Rise = 60 + this.Fun.Next(90), Weight = 0, Speed = new Vector2(this.Fun.Next(-30, 31), 0), Life = .5f + this.Fun.NextSingle() * .5f, Size = this.Fun.Next(2) == 0 ? 8 : 4, Color = this.Fun.Next(3) == 0 ? Violet : Dark }); }

    /// <summary>Sinks into the ground and strikes from a shadow underfoot. From the second phase there are several shadows: all of them strike, and he comes out of the one with the lantern.</summary>
    private IEnumerable<float> Blink()
    {
        foreach (float w in this.Sink()) yield return w; yield return .3f; float warn = 1.05f - .08f * this.Phase; var spots = new List<Vector2> { this.Ground.Nearest(this.HeroAt + this.HeroRun * .2f) };
        for (int i = 0; i < (this.Phase == 0 ? 0 : this.Phase + 1); i++) spots.Add(this.Ground.Around(this.HeroAt, 130, 300, this.Dice, p => spots.All(s => Vector2.Distance(s, p) > 130)));
        int mine = this.Dice.Next(spots.Count); this.Doing = "pools"; this.Sound("ghost", 400); for (int i = 0; i < spots.Count; i++) { var at = spots[i]; this.pools.Add(new Pool { At = at, Life = warn + .35f, Radius = 84, Lantern = i == mine, Eyes = true, Seed = this.Dice.Next(99) }); this.Mark(at, 84, warn, 0, Violet, .1f).OnStart = _ => { this.Blast(at, 84, .8); this.Wisps(at, 16); this.Spray(at, 10, 200, 20, Dark, Violet); }; }
        yield return warn; this.Doing = "strike"; this.Shake(4); this.Sound("shadowDie", 900); foreach (float w in this.Rise(spots[mine])) yield return w; yield return .7f;
    }

    private IEnumerable<float> Summon()
    {
        int count = Math.Min(this.Phase == 0 ? 1 : 2, MaxBailiffs - Minions.Count(this.currentLocation)); if (count <= 0) { foreach (float w in this.Throw()) yield return w; yield break; }
        this.Doing = "summon"; this.Bark("bark.mytar.summon"); this.pose = (1, 0); this.Sound("cast"); var spots = new List<Vector2>();
        for (int i = 0; i < count; i++)
        {
            var at = this.Ground.Around(this.HeroAt, 150, 300, this.Dice, p => spots.All(s => Vector2.Distance(s, p) > 100)); spots.Add(at); this.pools.Add(new Pool { At = at, Life = 1.5f, Radius = 50, Eyes = true, Seed = this.Dice.Next(99) });
            this.Mark(at, 46, 1.1f, 0, Violet, .1f).OnStart = _ => { if (Minions.Count(this.currentLocation) >= MaxBailiffs) return; this.Wisps(at, 14); this.Sound("shadowHit"); if (this.Leads) Minions.Add(this.currentLocation, new ShadowBrute(at - new Vector2(32, 44)), Math.Clamp(this.MaxHealth / 30, 30, 96), Math.Clamp(this.Power / 3, 4, 12)); };
        }
        yield return 1.15f; this.pose = null; yield return .4f;
    }

    // ───── Doubles ─────

    /// <summary>Forms a circle with doubles and does the same things as them. The lantern gives away the real one.</summary>
    private IEnumerable<float> Doubles()
    {
        this.found = 0; int extra = this.Phase == 1 ? 2 : 3;
        for (int round = 0; round < 3 && (round == 0 || this.phantoms.Count > 0); round++)
        {
            int count = round == 0 ? extra : this.phantoms.Count; foreach (float w in this.Sink()) yield return w;
            this.phantoms.Clear(); var center = this.HeroAt; double turn = this.Dice.NextDouble() * Math.Tau; int mine = this.Dice.Next(count + 1); var spots = new List<Vector2>();
            for (int i = 0; i <= count; i++) { var wish = this.Ground.Nearest(center + Polar(turn + i * Math.Tau / (count + 1), 240) * new Vector2(1, .85f)); if (spots.Any(s => Vector2.Distance(s, wish) < 90)) wish = this.Ground.Around(center, 170, 380, this.Dice, p => spots.All(s => Vector2.Distance(s, p) > 110)); spots.Add(wish); this.pools.Add(new Pool { At = wish, Life = 1.1f, Radius = 56, Eyes = true, Lantern = this.KnowsWeakness && i == mine, Seed = this.Dice.Next(99) }); }
            this.Sound("ghost", 600); yield return .75f; this.Doing = "doubles"; for (int i = 0; i <= count; i++) if (i != mine) { this.phantoms.Add(new Phantom { Foot = spots[i], No = this.Number() }); this.Wisps(spots[i], 8); }
            foreach (float w in this.Rise(spots[mine])) yield return w;
            for (int volley = 0; volley < 2 && this.phantoms.Count > 0; volley++)
            {
                this.pose = null; foreach (float _ in this.Over(.85f)) { this.Circle(); yield return 0; }
                foreach (float k in this.Over(.6f)) { this.pose = (1, k < .6f ? 0 : 1); this.aims.Clear(); foreach (var from in this.phantoms.Select(p => p.Foot).Append(this.Foot)) { var way = this.HeroAt - from; if (way.Length() > 1) this.aims.Add((from, Vector2.Normalize(way))); } yield return 0; }
                this.pose = (1, 2); this.Release(this.aims); this.aims.Clear(); yield return .16f; this.pose = (1, 3); yield return .2f;
            }
        }
        foreach (var p in this.phantoms) this.Wisps(p.Foot, 12); this.phantoms.Clear(); this.pose = null; yield return .4f;
    }
    /// <summary>A round dance around the player: all step alike, whoever's blocked by a tree stands still.</summary>
    private void Circle()
    {
        Vector2 Way(Vector2 foot) { var to = this.HeroAt - foot; float far = Math.Max(1, to.Length()); to /= far; return (new Vector2(-to.Y, to.X) * this.side + to * Math.Clamp((far - 240) / 80, -.6f, .6f)) * 96 * this.Step; }
        this.Walk(Way(this.Foot)); foreach (var p in this.phantoms) { var next = p.Foot + Way(p.Foot); if (this.Ground.Free(next)) p.Foot = next; }
    }

    private Rectangle Box(Vector2 foot) => new((int)foot.X - this.BodySize.X / 2, (int)foot.Y - this.BodySize.Y, this.BodySize.X, this.BodySize.Y);
    /// <summary>A dispelled double snaps back: a point-blank receipt, but with a delay so you can jump away.</summary>
    private void Pop(Phantom p, Farmer who)
    {
        this.phantoms.Remove(p); this.guard = .45f; this.Puff(p); var way = who.getStandingPosition() - p.Foot; way = way.Length() > 1 ? Vector2.Normalize(way) : Vector2.UnitY;
        foreach (float turn in new[] { -.22f, 0, .22f }) this.papers.Add(new Receipt { At = p.Foot - way * 60, Run = Vector2.Transform(way, Matrix.CreateRotationZ(turn)) * 300, Life = 1.6f, Age = -.3f, No = this.Number() });
    }
    private void Puff(Phantom p) { this.Wisps(p.Foot, 22); this.Sound("shadowDie", 700); this.Bark("bark.mytar.wrong"); }
    /// <summary>A double was hit. For a guest it melts at once, and snaps back when the host finds out.</summary>
    private void Dispel(Phantom p) { if (this.Leads) { this.Pop(p, Me); return; } this.Taken.Add(p.No); this.guard = .45f; this.Puff(p); this.Tell("pop", p.No); }
    /// <summary>The doubles I still see.</summary>
    private IEnumerable<Phantom> Seen => this.phantoms.Where(p => !this.Taken.Contains(p.No));

    private IEnumerable<float> Stun(float seconds)
    {
        this.Doing = "stunned"; foreach (var p in this.phantoms) this.Wisps(p.Foot, 16); this.phantoms.Clear(); this.aims.Clear(); this.stun = seconds; this.show = 1; this.Bark("bark.mytar.stunned"); this.Sound("crit"); this.Shake(5); this.Spray(this.Foot, 18, 220, 120, Paper, Glow);
        while (this.stun > 0) { this.pose = (3, 1); yield return 0; } this.pose = null; this.beat = 0;
    }
    /// <summary>Found three times in a row without hints: the trick failed, the doubles melt.</summary>
    private IEnumerable<float> Caught() { this.Doing = "caught"; foreach (var p in this.phantoms) this.Wisps(p.Foot, 16); this.phantoms.Clear(); this.aims.Clear(); this.show = 1; this.pose = (3, 0); this.Sound("shadowHit"); yield return .7f; this.pose = null; }

    protected override IEnumerable<float> Turn(int phase)
    {
        this.beat = 0; this.stun = 0; this.show = 1; this.phantoms.Clear(); this.aims.Clear(); this.Doing = "turn"; this.pose = (3, 0); this.Sound("shadowDie", 300); this.Shake(6); this.Spray(this.Foot, 24, 260, 120, Dark, Violet, Paper); yield return .5f; foreach (float w in this.Doubles()) yield return w;
    }

    // ───── Joint liability: only against several ─────

    /// <summary>Chains two players together. The chain breaks if they move apart; not broken in seven seconds, both pay.</summary>
    protected override Plight? Vex(List<Farmer> able)
    {
        var t = this.Catch(able, 1.4f, 7); t.Other = able.Where(f => f != t.Who).ElementAt(this.Fun.Next(able.Count - 1)); t.Reach = Math.Clamp(Vector2.Distance(t.At, t.Other.getStandingPosition()) + 192, 6 * 64, 12 * 64); return t;
    }
    protected override bool Rescued(Plight t) => Vector2.Distance(t.Who.getStandingPosition(), t.Other!.getStandingPosition()) > t.Reach;
    protected override void OnStage(Plight t)
    {
        if (t.Stage == 1) { this.Sound("cast"); this.Bark("bark.mytar.chain"); return; } if (t.Other is null) return; var (a, z) = (t.Who.getStandingPosition(), t.Other.getStandingPosition()); this.Sound(t.Stage == 2 ? "hammer" : t.Stage == 3 ? "breakingGlass" : "shadowDie", t.Stage == 2 ? 700 : 500);
        for (int i = 0; i <= 8; i++) this.Spray(Vector2.Lerp(a, z, i / 8f), t.Stage == 2 ? 2 : 5, 130, 50, Violet, new Color(170, 170, 190), Dark); if (t.Stage != 4) return; this.Shake(8); if (t.Mine) { this.Bite(1.3); this.Charge(); }
    }
    protected override void PaintTrouble(SpriteBatch b, Plight t)
    {
        if (t.Stage > 2 || t.Other is null) return; Vector2 a = t.Who.getStandingPosition() - new Vector2(0, 34), z = t.Other.getStandingPosition() - new Vector2(0, 34); float far = Vector2.Distance(a, z), strain = Math.Clamp(far / t.Reach, 0, 1), sag = 46 * (1 - strain); int n = Math.Max(2, (int)(far / 30)); var way = z - a; float turn = MathF.Atan2(way.Y, way.X); bool hot = t.Stage == 2 && (strain > .8f || t.Age > t.Limit - 2) && (int)(this.Clock * 10) % 2 == 0;
        // Before the hit the chain only shows faintly: it grows from both toward the middle.
        float shown = t.Stage == 1 ? Math.Clamp(t.Age / t.Warn, 0, 1) : 1; for (int i = 0; i <= n; i++)
        {
            float k = i / (float)n; if (Math.Min(k, 1 - k) * 2 > shown) continue; var p = Vector2.Lerp(a, z, k) + new Vector2(0, sag * 4 * k * (1 - k) + (hot ? this.Fun.Next(-1, 2) * 4 : 0)); float depth = Math.Clamp((MathHelper.Lerp(a.Y, z.Y, k) + 60) / 10000f, .001f, .99f);
            Shadow(b, Vector2.Lerp(a, z, k) + new Vector2(0, 38), 1.2f, .45f); b.Draw(this.Host.Lair.Extras, Game1.GlobalToLocal(Game1.viewport, p), i % 2 == 0 ? new Rectangle(96, 0, 11, 7) : new Rectangle(96, 8, 11, 3), (hot ? new Color(255, 170, 170) : Color.White) * (t.Stage == 1 ? .6f : 1), turn, i % 2 == 0 ? new Vector2(5.5f, 3.5f) : new Vector2(5.5f, 1.5f), 4, SpriteEffects.None, depth);
        }
    }

    // ───── Hits on him ─────

    /// <summary>The game brings every swing here: it also cuts flying receipts and dispels doubles.</summary>
    public override bool TakesDamageFromHitbox(Rectangle area)
    {
        if (this.Dead) return false; foreach (var r in this.papers.Where(r => r.Age > 0 && !this.Taken.Contains(r.No) && area.Contains((int)r.At.X, (int)r.At.Y - 40)).ToList()) this.Shred(r);
        bool real = !this.below && base.TakesDamageFromHitbox(area); if (!real && this.guard <= 0 && !this.below && this.Seen.FirstOrDefault(p => Box(p.Foot).Intersects(area)) is { } fake) this.Dispel(fake); return real;
    }
    /// <summary>The receipt is gone: on the host, for everyone; on a guest, for them only so far.</summary>
    private void Drop(Receipt r) { if (this.Leads) this.papers.Remove(r); else { this.Taken.Add(r.No); this.Tell("cut", r.No); } }
    private void Shred(Receipt r) { this.Drop(r); this.Sound("cut"); this.Spray(r.At, 8, 130, 60, Paper, Ink); }

    public override int takeDamage(int damage, int xTrajectory, int yTrajectory, bool isBomb, double addedPrecision, Farmer who)
    {
        int dealt = base.takeDamage(damage, xTrajectory, yTrajectory, isBomb, addedPrecision, who); if (dealt > 0) { this.Sound("shadowHit"); this.Spray(this.Foot - new Vector2(0, 4), 6, 150, 110, Dark, Violet, Paper); } return dealt;
    }
    /// <summary>The real one among the doubles was hit. If you know the weakness he's stunned at once, otherwise it takes three hits to break him off.</summary>
    protected override void OnBlow() { if (this.phantoms.Count == 0) return; if (this.KnowsWeakness) this.Interrupt(this.Stun(2)); else if (++this.found >= 3) this.Interrupt(this.Caught()); }

    // ───── Every frame ─────

    protected override void Live()
    {
        float dt = this.Step; this.guard -= dt; this.stun = Math.Max(0, this.stun - dt); this.Touch(this.stun > 0 || this.show < 1 ? 0 : Math.Max(1, this.Power / 2)); foreach (var p in this.pools) p.Age += dt; this.pools.RemoveAll(p => p.Age >= p.Life);
        foreach (var r in this.papers.ToList())
        {
            r.Age += dt; if (r.Age <= 0) continue; r.At += r.Run * dt; if (r.Life - r.Age < .5f) r.Run *= 1 - 3 * dt; var tile = new Point((int)r.At.X / 64, (int)r.At.Y / 64);
            if (r.Age >= r.Life || !this.currentLocation.isTileOnMap(tile.X, tile.Y) || (this.currentLocation.hasTileAt(tile.X, tile.Y, "Buildings") && !this.currentLocation.isTilePassable(new Vector2(tile.X, tile.Y)))) { this.papers.Remove(r); this.Spray(r.At, 4, 70, 30, Paper); continue; }
            if (this.Mortal && !this.Taken.Contains(r.No) && Vector2.Distance(r.At, MeAt) < 36 && this.Harm(.35)) { this.Drop(r); this.Charge(); this.Spray(r.At, 8, 150, 50, Paper, new Color(200, 60, 60)); }
        }
        // Arrows and slingshot stones dispel doubles too: the game doesn't know about them, we check ourselves.
        if (this.Leads && this.phantoms.Count > 0 && this.guard <= 0 && !this.below) foreach (var shot in this.currentLocation.projectiles.Where(p => p.damagesMonsters.Value).ToList()) if (this.phantoms.FirstOrDefault(p => Box(p.Foot).Intersects(shot.getBoundingBox())) is { } fake) { shot.destroyMe = true; this.Pop(fake, shot.theOneWhoFiredMe.Get(this.currentLocation) as Farmer ?? this.Hero); break; }
        if (!this.below && (this.wisp -= dt) < 0) { this.wisp = .13f; foreach (var at in this.Seen.Select(p => p.Foot).Append(this.Foot)) this.Toss(new Bit { At = at + new Vector2(this.Fun.Next(-30, 31), 0), High = this.Fun.Next(4, 24), Rise = 40, Weight = 0, Life = .6f, Color = this.Fun.Next(2) == 0 ? Dark : Violet, Size = this.Fun.Next(2) == 0 ? 8 : 4 }); }
        // Underground, the lantern shows through the shadow he'll come out of.
        if (!this.below) this.Lamp(this.LampAt(this.Foot), 1.6f); else if (this.pools.FirstOrDefault(p => p.Lantern && p.Age > .3f) is { } mine) this.Lamp(mine.At, (this.KnowsWeakness ? 1 : .55f) + .1f * MathF.Sin(this.Clock * 12)); else this.Lamp(Vector2.Zero, 0);
    }

    private const string LampId = "ValleyExchange.lair.mytar";
    /// <summary>In the evening the lantern really gives light. If the player leaves the location, the game puts it out itself.</summary>
    private void Lamp(Vector2 at, float radius)
    {
        if (radius < .1f || this.currentLocation != Game1.currentLocation) { Game1.currentLightSources.Remove(LampId); return; }
        if (Game1.currentLightSources.TryGetValue(LampId, out var light)) { light.position.Value = at; light.radius.Value = radius; } else Game1.currentLightSources[LampId] = new LightSource(LampId, LightSource.sconceLight, at, radius, new Color(0, 60, 150), LightSource.LightContext.None, 0L, this.currentLocation.NameOrUniqueName);
    }
    /// <summary>The lantern burns out along with its owner.</summary>
    protected override void Perish(float seconds) { base.Perish(seconds); this.Lamp(this.LampAt(this.Foot), 1.6f * Math.Clamp((2.2f - this.DeadFor) / 1.2f, 0, 1)); }

    protected override void OnDeath() { this.Refund(); this.papers.Clear(); this.pools.Clear(); this.phantoms.Clear(); this.aims.Clear(); this.Doing = "dead"; this.show = 1; this.pose = (3, 2); this.Shake(7); this.Sound("shadowDie"); this.Sound("ghost", 200); this.Wisps(this.Foot, 40); this.Spray(this.Foot, 40, 330, 150, Paper, Glow, Dark); }

    // ───── Drawing ─────

    private static Texture2D? receiptArt, coinArt, starArt;
    private static Texture2D ReceiptArt => receiptArt ??= Pixels(new() { ['k'] = Ink, ['w'] = Paper, ['s'] = new(226, 206, 160), ['g'] = new(150, 120, 104), ['r'] = new(206, 52, 60), ['R'] = new(148, 30, 48) },
        "kkkkkkkk..", "kwwwwwwkk.", "kwgggwwskk", "kwwwwwwwwk", "kwgggggwwk", "kwwwwwwwwk", "kwggwwrrwk", "kwwwwrrRRk", "kwggwwRRsk", "kwwwwwwssk", "kwkkwwkkwk", "kk..kk..kk");
    private static Texture2D Coin => coinArt ??= Pixels(new() { ['o'] = new(132, 74, 20), ['y'] = new(255, 206, 60), ['w'] = new(255, 246, 170), ['d'] = new(222, 146, 32) }, ".oooo.", "oyywyo", "oywydo", "oywydo", "oyyddo", ".oooo.");
    private static Texture2D StarArt => starArt ??= Pixels(new() { ['o'] = new(150, 84, 24), ['y'] = new(255, 220, 90), ['w'] = Color.White }, "..o..", ".oyo.", "oywyo", ".oyo.", "..o..");

    private bool Left(Vector2 foot) => this.HeroAt.X < foot.X;
    /// <summary>Where the lantern is on the frame: sheet pixels from the top left corner.</summary>
    private static readonly Point[,] Lamps = { { new(38, 39), new(39, 40), new(38, 39), new(38, 38) }, { new(35, 42), new(34, 42), new(40, 43), new(39, 42) }, { new(38, 42), new(38, 48), new(39, 53), new(37, 52) }, { new(39, 37), new(38, 47), new(39, 52), new(40, 55) } };
    private (int Row, int Column) Shot => this.pose ?? (this.SinceHit < .15f ? (3, 0) : (0, (int)(this.Clock * 6) % 4));
    private Vector2 LampAt(Vector2 foot) { var (row, column) = this.Shot; var p = Lamps[row, column]; return foot + new Vector2((p.X - 23.5f) * (this.Left(foot) ? -4 : 4), (p.Y - 64) * 4 + this.Bob - 6); }
    private float Bob => MathF.Sin(this.Clock * 3.2f) * 6;

    protected override void PaintHazards(SpriteBatch b)
    {
        foreach (var p in this.pools)
        {
            float open = Math.Min(Math.Min(1, p.Age * 5), Math.Max(0, (p.Life - p.Age) * 4)), r = p.Radius * open; if (r < 8) continue; Blot(b, p.At, r + 8, Violet * .55f, p.Seed, .00012f, this.Clock * 3); Blot(b, p.At, r, Dark * .95f, p.Seed, .00013f, this.Clock * 3); var at = Game1.GlobalToLocal(Game1.viewport, p.At); int x = (int)at.X / 4 * 4, y = (int)at.Y / 4 * 4;
            void Dot(int dx, int dy, int w, int h, Color c, float depth) => b.Draw(Game1.staminaRect, new Rectangle(x + dx, y + dy, w, h), null, c * open, 0, Vector2.Zero, SpriteEffects.None, depth);
            if (p.Eyes && p.Age > .25f && (p.Age * 1.7f + p.Seed) % 1.6f > .12f) { Dot(-20, -8, 16, 8, Glow, .00015f); Dot(8, -8, 16, 8, Glow, .00015f); Dot(-16, -8, 8, 4, Color.White, .00016f); Dot(12, -8, 8, 4, Color.White, .00016f); }
            if (p.Lantern && p.Age > .3f) { float f = .6f + .4f * MathF.Sin(this.Clock * (this.KnowsWeakness ? 14 : 9)); Halo(b, p.At + new Vector2(0, 12), this.KnowsWeakness ? 5 : 3, Glow * f * (this.KnowsWeakness ? .9f : .55f), .00017f); Dot(-4, 4, 8, 16, Color.White, .00018f); Dot(-8, 8, 16, 8, Glow, .00018f); }
        }
        // The aim dots run from Mr. Tithe: you can see where it'll fly.
        foreach (var (from, way) in this.aims) for (int i = 0; i < 11; i++) { float d = 64 + i * 40 + this.Clock * 110 % 40; var at = Game1.GlobalToLocal(Game1.viewport, from + way * d); float turn = MathF.Atan2(way.Y, way.X), fade = Math.Min(1, (d - 50) / 40) * Math.Clamp((500 - d) / 160, 0, 1); b.Draw(Game1.staminaRect, at, null, Ink * (.75f * fade), turn, new Vector2(.5f), new Vector2(26, 12), SpriteEffects.None, .0003f); b.Draw(Game1.staminaRect, at, null, Paper * fade, turn, new Vector2(.5f), new Vector2(18, 4), SpriteEffects.None, .00031f); }
        base.PaintHazards(b);
        foreach (var r in this.papers)
        {
            if (this.Taken.Contains(r.No)) continue; float high = 40 + MathF.Sin(this.Clock * 9 + r.Spin) * 5, flap = r.Age < 0 ? 1 : MathF.Cos(r.Age * 11 + r.Spin), fade = Math.Clamp((r.Life - r.Age) * 4, 0, 1); Shadow(b, r.At, 1.8f, .5f * fade);
            b.Draw(ReceiptArt, Game1.GlobalToLocal(Game1.viewport, r.At - new Vector2(0, high)), null, Color.White * fade, MathF.Sin(r.Age * 7 + r.Spin) * .35f, new Vector2(5, 6), new Vector2(4 * (.35f + .65f * Math.Abs(flap)), 4), SpriteEffects.None, Math.Clamp((r.At.Y + 30) / 10000f, .001f, .99f));
        }
    }
    /// <summary>A soft spot of light from a game sheet.</summary>
    private static void Halo(SpriteBatch b, Vector2 at, float scale, Color c, float depth) => b.Draw(Game1.mouseCursors, Game1.GlobalToLocal(Game1.viewport, at), new Rectangle(88, 1779, 30, 30), c, 0, new Vector2(15, 15), scale, SpriteEffects.None, depth);

    private void Silhouette(SpriteBatch b, Vector2 foot, int column, int row, bool fake)
    {
        var place = foot + new Vector2(0, this.Bob - 6); float depth = Math.Clamp((foot.Y + 8) / 10000f, .001f, .99f); Shadow(b, foot - new Vector2(0, 2), 4.6f, .8f * this.show); var sheet = fake && this.phantomSheet != null ? this.phantomSheet : this.Sheet; var tint = fake ? (this.phantomSheet != null ? Color.White : new Color(190, 150, 255)) * .85f : Color.White; float seen = Math.Clamp(this.show * 1.4f, 0, 1); bool marked = !fake && this.KnowsWeakness && (this.phantoms.Count > 0 || this.stun > 0);
        void Print(Texture2D from, Vector2 shift, Color c, float over) => b.Draw(from, Game1.GlobalToLocal(Game1.viewport, place) + shift, new Rectangle(column * 48, row * 64, 48, 64), c * seen, 0, new Vector2(24, 64), 4, this.Left(foot) ? SpriteEffects.FlipHorizontally : SpriteEffects.None, depth + over);
        if (marked) foreach (var off in Sides) Print(this.Mask, off, Gold(this.Clock), -2e-5f); Print(sheet, Vector2.Zero, tint, 0); if (!fake && this.SinceHit < .1f) Print(this.Mask, Vector2.Zero, new Color(255, 235, 225) * .6f, 1e-5f); if (marked) Arrow(b, foot - new Vector2(0, this.Tall + 14), this.Clock);
        if (fake || this.show < 1 || row == 3) return; float f = .8f + .2f * MathF.Sin(this.Clock * 11) * MathF.Sin(this.Clock * 7.3f); Halo(b, this.LampAt(foot), 3.4f * f, Glow * .55f, depth + 1e-5f);
        if (marked && this.phantoms.Count > 0) Halo(b, foot - new Vector2(0, 100), 9 + MathF.Sin(this.Clock * 6), Glow * .5f, depth - 3e-5f);
    }

    protected override void PaintBody(SpriteBatch b)
    {
        if (this.below) return; var (row, column) = this.Shot; foreach (var p in this.Seen) this.Silhouette(b, p.Foot, column, row, true); this.Silhouette(b, this.Foot, column, row, false);
        if (this.stun > 0) for (int i = 0; i < 4; i++) { double a = this.Clock * 5 + i * Math.Tau / 4; b.Draw(StarArt, Game1.GlobalToLocal(Game1.viewport, this.Foot + new Vector2((float)Math.Cos(a) * 52, -238 + (float)Math.Sin(a) * 16)), null, Color.White, 0, new Vector2(2.5f), 4, SpriteEffects.None, Math.Clamp((this.Foot.Y + 8) / 10000f, 0, .98f) + (Math.Sin(a) > 0 ? 1e-4f : -1e-4f)); }
    }

    protected override void PaintDeath(SpriteBatch b, float s)
    {
        if (s > 2.4f) return; if (s > .6f) this.pose = (3, 3); float melt = Math.Clamp((s - 1.3f) / 1.1f, 0, 1); Blot(b, this.Foot, Math.Min(1, s * 1.5f) * 76, Dark * (.9f * (1 - melt)), 7, .00013f, this.Clock * 2);
        b.Draw(this.Sheet, Game1.GlobalToLocal(Game1.viewport, this.Foot), new Rectangle(this.Shot.Column * 48, 192, 48, 64), Color.White * (1 - melt), 0, new Vector2(24, 64), 4, this.Left(this.Foot) ? SpriteEffects.FlipHorizontally : SpriteEffects.None, Math.Clamp((this.Foot.Y + 8) / 10000f, .001f, .99f));
    }
}
