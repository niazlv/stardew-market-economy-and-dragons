using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Monsters;
using ValleyExchange.Core;
using ValleyExchange.Net;

namespace ValleyExchange.Saga.Raids;

/// <summary>What the scene is built from. The host takes it from the market, the guest gets it with the snapshot: it doesn't build a raid from its own market copy.</summary>
internal sealed record Brief(int No, RaidPlan Plan, string Boss, Dictionary<string, int> Levels, bool Depot, bool Works, bool Diner, int Crowd)
{
    public static Brief Of(Market market, RaidPlan plan, int no, int crowd)
    {
        // The yard is shared: trouble comes to the houses of all companies.
        bool Any(Func<PlayerState, bool> has) => market.Houses.Any(h => market.As(h, () => has(market.Me))); return new(no, plan, market.Saga.Arc?.Boss ?? SagaCatalog.Last, SagaCatalog.Defenses.ToDictionary(d => d.Id, d => market.DefenseOn(d.Id) ? market.DefenseLevel(d.Id) : 0), Any(p => p.DepotLevel > 0), Any(p => p.Plants.Count > 0), Any(p => p.Diner.Level > 0), crowd);
    }
}

/// <summary>
/// A raid with several players. The host decides: who came, what caught fire, who was killed. Between snapshots the others only continue the movement already started.
/// The guest's hands work right away: they do the same thing the host will do, and after each snapshot replay on top of it everything the host hasn't heard about yet.
/// </summary>
internal abstract partial class Raid
{
    /// <summary>What a player did. Hello means "I'm here, this is how much health I have".</summary>
    public enum Deed : byte { Hello, Hit, Splash, Stomp, Dip, Pour, Pick, Strike }
    public sealed record Hand(int No, Deed What, int X, int Y, float Power, int Num, bool Dead, long Whom);
    /// <summary>Sparks and sound of a decision: the host sees them at once, the others get them with the next snapshot.</summary>
    private sealed class Ring { public long Who; public int Hand, Part; public Action Show = null!; }

    /// <summary>Leads: this machine decides; Here: its player is standing here; Watched: there's someone to send snapshots to.</summary>
    [Local] public bool Leads = true, Here, Watched;
    [Local] public Action<Hand>? Post; [Local] private readonly Mirror mirror;
    private readonly List<Ring> rings = new(); private readonly Dictionary<long, int> heard = new();
    [Local] private readonly List<Hand> pending = new(); [Local] private readonly HashSet<(int Hand, int Part)> mimed = new(); [Local] private readonly Dictionary<long, int> vigor = new();
    [Local] private int hands, part; [Local] private Hand? now; [Local] private long author; [Local] private bool mute, met;

    /// <summary>How many players are in the raid: the most there were at once. Someone leaving doesn't make the raid weaker.</summary>
    public int Crowd { get; private set; }
    /// <summary>Rules for several players: none in single player.</summary>
    protected bool Team => this.Crowd > 1;
    protected static double Factor(int crowd) => 1 + .6 * (crowd - 1);
    /// <summary>Who beat off how much. The host counts.</summary>
    [Local] public readonly Dictionary<long, int> Deeds = new();
    protected void Credit(long who, int n = 1) { if (who != 0 && n > 0) this.Deeds[who] = this.Deeds.GetValueOrDefault(who) + n; }

    public static Raid Make(SagaHost host, Brief brief, GameLocation place) => brief.Plan.Threat switch { Threat.Crops => new CropRaid(host, brief, place), Threat.Fire => new FireRaid(host, brief, place), Threat.Theft => new TheftRaid(host, brief, place), _ => new FrostRaid(host, brief, place) };

    // ───── People ─────

    /// <summary>Where everyone currently in the raid is standing: the monsters look at them.</summary>
    [Local] protected readonly List<Vector2> Heroes = new();
    private void Muster() { this.Heroes.Clear(); foreach (var who in this.Place.farmers) this.Heroes.Add(Utility.PointToVector2(who.StandingPixel)); if (this.Heroes.Count == 0) this.Heroes.Add(this.MyAt); }
    protected Vector2 Closest(Vector2 at) => this.Heroes.Count == 1 ? this.Heroes[0] : this.Heroes.MinBy(h => Vector2.DistanceSquared(h, at));
    protected Vector2 Someone() => this.Heroes.Count == 1 ? this.Heroes[0] : this.Heroes[this.Dice.Next(this.Heroes.Count)];
    protected bool Away(Vector2 at, float far) => this.Heroes.All(h => Vector2.Distance(h, at) > far);

    /// <summary>One more arrived: the next waves are bigger, those already here stay as they were.</summary>
    public void Enlist(int crowd) { while (this.Crowd < crowd) { this.Crowd++; this.Swell(Factor(this.Crowd) / Factor(this.Crowd - 1)); this.Summon(); } }
    protected virtual void Swell(double times)
    {
        var due = this.Due.ToList(); int more = (int)Math.Round(due.Count * (times - 1)); for (int i = more - 1; i >= 0; i--) { var (at, tag) = due[(int)((i + .5) * due.Count / more)]; due.Add((at + .25f, tag == ChiefTag ? 0 : tag + 1)); }
        this.Reorder(due); this.Total += more;
    }
    private void Reorder(List<(float At, int Tag)> due) { due.Sort(); this.Due.Clear(); foreach (var d in due) this.Due.Enqueue(d); }

    /// <summary>With several players the chief also comes during payback: he's worth ChiefWorth ordinary ones.</summary>
    protected const int ChiefTag = 1000; [Local] private bool summoned; protected virtual int ChiefWorth => 0;
    protected void Summon() { if (this.summoned || !this.Team || !this.Plan.Final || this.ChiefWorth == 0 || this.Clock > this.Length * .8f) return; this.summoned = true; this.Total += this.ChiefWorth; var due = this.Due.ToList(); due.Add((Math.Max(this.Clock + 3, this.Length * .45f), ChiefTag)); this.Reorder(due); }

    // ───── Hands ─────

    /// <summary>This machine's player did something. A guest shows it on their side at once and sends it to the host.</summary>
    protected void Do(Deed what, Point tile = default, float power = 0, int num = 0, bool dead = false, long whom = 0)
    {
        var hand = new Hand(++this.hands, what, tile.X, tile.Y, power, num, dead, whom); if (!this.Leads) { this.pending.Add(hand); this.Post?.Invoke(hand); } this.Play(hand, Link.Me, false);
    }
    /// <summary>The host heard the guest.</summary>
    public void Take(Hand hand, long who) { this.heard[who] = hand.No; this.Play(hand with { Power = Math.Clamp(hand.Power, 0, hand.What is Deed.Strike ? 4 : 1_000_000) }, who, false); }
    private void Play(Hand hand, long who, bool quiet) { this.now = hand; this.author = who; this.part = 0; this.mute = quiet; try { this.Act(hand, who); } finally { this.now = null; this.author = 0; this.mute = false; } }

    /// <summary>What the hands' work changes. The guest calls the same thing for display, so decisions inside are only for Leads.</summary>
    protected virtual void Act(Hand hand, long who)
    {
        if (!this.Leads) return; if (hand.What == Deed.Hello) this.vigor[who] = (int)hand.Power;
        else if (hand.What == Deed.Hit && this.Foes.FirstOrDefault(f => f.Num == hand.Num) is { } foe) { this.OnHit(foe, who, (int)hand.Power); foe.By = who; foe.Slain |= hand.Dead; }
    }
    /// <summary>A raider was wounded; By still holds whoever hit before.</summary>
    protected virtual void OnHit(Foe foe, long who, int dealt) { }

    /// <summary>Raiders' health before the swing and the tally after: this shows who wounded whom, whatever they hit with.</summary>
    public Dictionary<int, int> Vitals() => this.Foes.ToDictionary(f => f.Num, f => f.Body.Health);
    public void Tally(Dictionary<int, int> before, Farmer? who)
    {
        foreach (var foe in this.Foes.ToList()) if (before.TryGetValue(foe.Num, out int was) && foe.Body.Health < was)
        {
            if (who is null || who.IsLocalPlayer) this.Do(Deed.Hit, power: was - foe.Body.Health, num: foe.Num, dead: foe.Body.Health <= 0);
            else if (this.Leads) this.Play(new Hand(0, Deed.Hit, 0, 0, was - foe.Body.Health, foe.Num, foe.Body.Health <= 0, 0), who.UniqueMultiplayerID, false);
        }
    }

    /// <summary>Shows a decision. What the guest already showed when hitting doesn't sound a second time for them.</summary>
    protected void Echo(Action show)
    {
        if (this.mute) return; int at = this.part++;
        if (this.Leads) { if (this.Watched) this.rings.Add(new Ring { Who = this.author, Hand = this.now?.No ?? 0, Part = at, Show = show }); if (this.Here) show(); }
        else if (this.now != null) { this.mimed.Add((this.now.No, at)); show(); }
    }

    // ───── Snapshot ─────

    public byte[] Write() { var data = this.mirror.Write(this); this.rings.Clear(); return data; }

    public void Read(byte[] data)
    {
        this.mirror.Read(data, this); this.Foes.RemoveAll(f => f.Body is null); // The monster itself is still on the way: it will come with the next snapshot.
        int done = this.heard.GetValueOrDefault(Link.Me); if (!this.met) this.hands = done; this.pending.RemoveAll(h => h.No <= done); foreach (var hand in this.pending) this.Play(hand, Link.Me, true);
        if (this.met) foreach (var ring in this.rings) if (ring.Who != Link.Me || !this.mimed.Contains((ring.Hand, ring.Part))) ring.Show(); this.mimed.RemoveWhere(m => m.Hand <= done);
        if (this.met) return; this.met = true; this.Do(Deed.Hello, power: Game1.player.maxHealth);
    }

    private Mirror Glass() => new(new() { [typeof(SagaHost)] = () => this.Host }, mark => this.Place.characters.FirstOrDefault(c => c.modData.TryGetValue(Mark, out string own) && own == mark), body => body.modData.TryGetValue(Mark, out string own) ? own : null);
}
