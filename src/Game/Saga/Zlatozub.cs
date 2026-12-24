using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Net;

namespace ValleyExchange.Saga;

/// <summary>
/// Goldfang the Treasurer. First a heavy tread: golden breath, rings from tail slams, a rain of coins. Then the sky, like Ashton's, then wind and traps, like Old Rime's, all golden.
/// Fallen coins can be picked up; while the player is being greedy, the dragon takes aim. At half health he offers a contract once.
/// </summary>
internal sealed class Zlatozub : Dragon
{
    private sealed class Coin { public Vector2 At; public float Left; public int Worth, No; }
    private readonly List<Coin> coins = new(); private int next, tempted; private bool asked, ripe; [Local] private readonly HashSet<long> answered = new();
    public Zlatozub(SagaHost host, Vector2 tile, int health, int damage) : base(host, "zlatozub", tile, health, damage, Breath.Gold) { }
    public Zlatozub() : base("zlatozub", Breath.Gold) { }
    public override float DeathSeconds => 3.8f;

    protected override void Think(float seconds)
    {
        base.Think(seconds);
        foreach (var c in this.coins.ToList())
        {
            if ((c.Left -= seconds) <= 0) this.coins.Remove(c); else if (this.Mortal && !this.Taken.Contains(c.No) && Vector2.Distance(c.At, MeAt) < 52) { this.Taken.Add(c.No); this.Tell("coin", c.No); this.Sound("moneyDial"); this.currentLocation?.debris.Add(new Debris(c.Worth, MeAt - new Vector2(0, 90), new Color(255, 220, 80), 1, Me)); }
        }
    }
    /// <summary>The coin goes to whoever the host heard about first: the host pays it too.</summary>
    internal override void Heard(Farmer who, string what, int n)
    {
        if (what == "gold") { this.Answer(who, n > 0); return; } if (what != "coin") { base.Heard(who, what, n); return; } if (this.coins.Find(c => c.No == n) is not { } coin) return; this.coins.Remove(coin);
        if (who == Me) Me.Money += coin.Worth; else this.Host.Exchange.Ledger.Move(who.UniqueMultiplayerID, coin.Worth, coin.Worth);
    }

    protected override IEnumerable<float> Round()
    {
        if (!this.asked && this.HealthShare <= .5f) foreach (float w in this.Offer()) yield return w;
        if (this.ripe && this.tempted < this.Phase) foreach (float w in this.Tempt()) yield return w;
        if (this.Phase == 0)
        {
            foreach (float w in this.Hop()) yield return w; int kind = this.next++ % 3;
            if (kind == 0) foreach (float w in this.Spew(3, .9f, 6, 1, 1)) yield return w;
            else if (kind == 1) { this.Now = Pose.Spit; this.Rings(3, .8f, .36f); this.Slam(12); yield return 1.9f; }
            else { this.Now = Pose.Spit; this.Shower(10); yield return 2.1f; }
        }
        else if (this.Phase == 1)
        {
            foreach (float w in this.TakeOff(300)) yield return w; int kind = this.next++ % 3;
            if (kind == 0) { for (int i = 0; i < 2; i++) { foreach (float w in this.Dive(.65f, .82f)) yield return w; this.Rings(1, .6f, 0); yield return .3f; if (i == 0) foreach (float w in this.TakeOff(300, .4f)) yield return w; } foreach (float w in this.Daze(1.5f)) yield return w; }
            else if (kind == 1) { foreach (float w in this.Strip(new Vector2(this.HeroAt.X > this.Foot.X ? 1 : -1, this.Roll(-.2f, .2f)), .8f, 1.6f)) yield return w; foreach (float w in this.Strip(new Vector2(this.Roll(-.2f, .2f), 1), .8f, 1.6f)) yield return w; }
            else { this.Shower(13); yield return 1.2f; foreach (float w in this.Dive(.6f, .85f)) yield return w; }
            if (this.Alt > 20) foreach (float w in this.LandNear(220)) yield return w; foreach (float w in this.Fan(7, 1.1f, .7f, 480)) yield return w;
        }
        else
        {
            foreach (float w in this.Hop()) yield return w; int kind = this.next++ % 4;
            if (kind == 0) { foreach (float w in this.Snare(150, 1, 1)) yield return w; foreach (float w in this.Fan(9, 1.3f, .7f, 520)) yield return w; }
            else if (kind == 1) { this.Shower(14); foreach (float w in this.Gust(new Vector2(this.HeroAt.X > this.Foot.X ? 1 : -1, 0), 2.1f, 190)) yield return w; }
            else if (kind == 2) { foreach (float w in this.TakeOff(300, .5f)) yield return w; foreach (float w in this.Dive(.6f, .75f)) yield return w; this.Rings(2, .55f, .32f); foreach (float w in this.Daze(1.6f)) yield return w; }
            else { foreach (float w in this.Spew(4, 1.2f, 6, .9f, 1)) yield return w; foreach (float w in this.Spew(2, .6f, 6, .7f, .8f)) yield return w; }
        }
        foreach (float w in this.Rest(3f - .25f * this.Phase)) yield return w;
    }

    /// <summary>A heavy leap closer to the player; the landing spot is marked.</summary>
    private IEnumerable<float> Hop()
    {
        this.Shown.Add("hop"); this.Face(this.HeroAt); this.Now = Pose.Rest; var to = this.Ground.Spot(this.HeroAt + new Vector2(this.HeroAt.X > this.Foot.X ? -190 : 190, 10)); this.Mark(to, 120, .8f, Light, this.Alarm, .12f); yield return .25f; this.Sound("batFlap"); var from = this.Foot; this.Now = Pose.Fly; this.Right = to.X > from.X;
        foreach (float w in this.Tween(.55f, k => { this.Foot = Vector2.Lerp(from, to, k); this.Alt = 170 * MathF.Sin(k * MathF.PI); })) yield return w; this.Alt = 0; this.Face(this.HeroAt); this.Slam(11); this.Now = Pose.Rest; yield return .15f;
    }

    /// <summary>A rain of coins: some stay on the ground, pick them up if you're brave.</summary>
    private void Shower(int count)
    {
        int had = this.Hazards.Count; this.Rain(count, 360, 1.05f, .11f, .35f); this.Shown.Add("coins");
        foreach (var h in this.Hazards.Skip(had).Where((_, i) => i % 2 == 0)) { var land = h.OnStart; h.OnStart = x => { land?.Invoke(x); if (this.Ground.Free(x.At) && this.coins.Count < 12) this.coins.Add(new Coin { At = x.At, Left = 4.5f, Worth = this.Dice.Next(4, 13) * 5, No = this.Number() }); }; }
    }

    /// <summary>Sits down and offers a contract. The menu pauses the fight, and answering "fight" only makes him angry.</summary>
    private IEnumerable<float> Offer()
    {
        this.asked = true; this.Aloof = true; this.Hazards.Clear(); foreach (float w in this.LandNear(240)) yield return w; this.Now = Pose.Rest; yield return .7f; bool refused = false;
        float patience = this.Host.Lair.Patience;
        if (this.Host.Lair.Parley(() => refused = true)) { this.Shown.Add("parley"); yield return .1f;
            // The menu was closed with no answer (by a key or another mod): that's 'fight' too, not an endless wait. In co-op the menu doesn't pause the game: we wait, but no longer than our patience.
            for (float t = 0; !refused && (t < patience || this.Host.Lair.Leaving); t += .1f) yield return .1f; this.Host.Lair.Party = 0; foreach (float w in this.Roar(1)) yield return w; this.Rings(2, .8f, .34f); yield return .9f; }
        this.Aloof = false;
    }

    // ───── Discord: only against several ─────

    /// <summary>Time to tempt; the script starts the trick itself once it finishes its circle. Once per phase: the talks would get old if more frequent.</summary>
    protected override Plight? Vex(List<Farmer> able) { this.ripe = this.tempted < this.Phase; return null; }
    /// <summary>Secretly offers each player gold to leave. Take it and you're gone until morning, and it gets easier for the dragon: the health set for everyone stays. If all refuse, he's so surprised he stays open twice as long.</summary>
    private IEnumerable<float> Tempt()
    {
        this.ripe = false; this.tempted = this.Phase; this.Aloof = true; this.Hazards.Clear(); foreach (float w in this.LandNear(240)) yield return w; this.Now = Pose.Rest; this.Shown.Add("discord");
        if (this.Leads) { this.answered.Clear(); this.Trouble = new Plight { Who = this.Hero, All = true, At = this.Foot, Warn = 1.6f, Limit = 14, Gold = Math.Clamp((this.Host.Market.Saga.Arc?.Demand ?? 0) * 3 / 100, 2_000, 15_000) }; }
        yield return .4f; while (this.Trouble is { Stage: < 3 }) yield return .1f; bool stood = this.Trouble is { Stage: 3 }; this.Aloof = false; if (stood) { this.Sound("clubhit"); foreach (float w in this.Rest(6)) yield return w; } else { foreach (float w in this.Roar(1)) yield return w; this.Rings(2, .8f, .34f); yield return .9f; }
    }
    private void Answer(Farmer who, bool take)
    {
        if (this.Trouble is not { Stage: 2 } t || !this.answered.Add(who.UniqueMultiplayerID) || !take) return; t.Names += (t.Names == "" ? "" : ", ") + who.Name; this.Host.Lair.Buy(who, t.Gold);
    }
    private bool Heard(Plight t) => this.Host.Lair.Able.All(f => this.answered.Contains(f.UniqueMultiplayerID));
    protected override bool Rescued(Plight t) => t.Names == "" && (this.Heard(t) || t.Age >= t.Limit - .1f);
    protected override bool Doomed(Plight t) => t.Names != "" && this.Heard(t);
    protected override void OnStage(Plight t)
    {
        if (t.Stage == 1) this.Sound("coin"); else if (t.Stage == 2) this.Host.Lair.Bribe(t.Gold, t.Limit - .6f, take => this.Tell("gold", take ? 1 : 0)); else this.Sound(t.Stage == 3 ? "reward" : "purchase");
    }
    protected override void PaintTrouble(SpriteBatch b, Plight t)
    {
        if (t.Stage > 2) return; foreach (var who in this.currentLocation.farmers) for (int i = 0; i < 3; i++) { float a = this.Clock * 3 + i * MathF.Tau / 3; b.Draw(this.Host.Lair.Props, Game1.GlobalToLocal(Game1.viewport, who.getStandingPosition() + new Vector2(MathF.Cos(a) * 34, -128 + MathF.Sin(a) * 10)), new Rectangle(80 + (int)(this.Clock * 12 + i) % 4 * 10, 56, 10, 10), Color.White, 0, new Vector2(5, 5), 4, SpriteEffects.None, .98f); }
    }

    protected override IEnumerable<float> Shift(int phase) { foreach (float w in this.Roar(1.1f)) yield return w; this.Rings(1 + phase, .9f, .33f); this.Shower(6 + 4 * phase); yield return 1.8f; }

    protected override void Perish(float seconds)
    {
        if (this.DeadFor > .5f && this.Every(.07f)) this.Scenery?.temporarySprites.Add(new TemporaryAnimatedSprite { texture = this.Host.Lair.Props, sourceRect = new Rectangle(80, 56, 10, 10), sourceRectStartingPos = new Vector2(80, 56), animationLength = 4, interval = 60, totalNumberOfLoops = 12, position = this.Foot + new Vector2(this.Fling(-120, 120), -90), scale = 4, layerDepth = 1, motion = new Vector2(this.Fling(-5, 5), this.Fling(-13, -7)), acceleration = new Vector2(0, .42f) });
        base.Perish(seconds);
    }

    protected override void Paint(SpriteBatch b)
    {
        foreach (var c in this.coins.Where(c => !this.Taken.Contains(c.No))) { var pos = Game1.GlobalToLocal(Game1.viewport, c.At); float alpha = c.Left < 1 ? (int)(c.Left * 10) % 2 == 0 ? .35f : 1 : 1; b.Draw(this.Host.Lair.Props, pos, new Rectangle(112, 68, 16, 9), Color.White * alpha, 0, new Vector2(8, 9), 3, SpriteEffects.None, (c.At.Y + 2) / 10000f); }
        base.Paint(b);
    }
}
