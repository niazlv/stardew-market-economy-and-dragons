using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyExchange.Saga;

/// <summary>
/// Ashton: sky and ground in turns. You can't reach him in the sky: circles, a dive, a strip of fire, coals. Then he lands to catch his breath, and that's when to hit.
/// With each phase there are more strikes from the sky and a shorter breather.
/// </summary>
internal sealed class Gorislav : Dragon
{
    private int next;
    public Gorislav(SagaHost host, Vector2 tile, int health, int damage) : base(host, "gorislav", tile, health, damage, Breath.Fire) { }
    public Gorislav() : base("gorislav", Breath.Fire) { }

    protected override IEnumerable<float> Round()
    {
        foreach (float w in this.TakeOff(300)) yield return w; foreach (float w in this.Circle(1.7f - .35f * this.Phase)) yield return w;
        for (int i = 0; i <= this.Phase; i++) foreach (float w in this.FromAbove(this.next++ % 3)) yield return w;
        foreach (float w in this.LandNear(210)) yield return w;
        // On the ground, a jet of fire: you get behind him and hit.
        foreach (float w in this.Spew(1 + this.Phase, .5f * this.Phase, 5, .85f, .8f)) yield return w;
        foreach (float w in this.Rest(3.1f - .3f * this.Phase)) yield return w;
    }

    /// <summary>Circles above the player: only the shadow is visible.</summary>
    private IEnumerable<float> Circle(float seconds)
    {
        this.Shown.Add("circle"); float turn = MathF.Atan2(this.Foot.Y - this.HeroAt.Y, this.Foot.X - this.HeroAt.X), dir = this.Dice.Next(2) == 0 ? 1 : -1;
        foreach (float w in this.Tween(seconds, _ =>
        {
            turn += dir * this.Dt * 3.1f; var to = this.HeroAt + new Vector2(MathF.Cos(turn) * 330, MathF.Sin(turn) * 200); this.Right = to.X > this.Foot.X; this.Foot = Vector2.Lerp(this.Foot, to, 1 - MathF.Pow(.01f, this.Dt)); this.Alt = 300 + 24 * MathF.Sin(this.Clock * 2);
            if (this.Every(.42f)) this.Sound("batFlap"); if (this.Every(.12f)) this.Spark(this.Foot - new Vector2(0, this.Alt + 60));
        })) yield return w;
    }

    private IEnumerable<float> FromAbove(int kind)
    {
        if (kind == 0)
        {   // Dives; at the end of the fight twice, and fire flies out from the hit. If he misses, he spends a second getting out of the crater.
            for (int i = 0; i < (this.Phase == 2 ? 2 : 1); i++) { foreach (float w in this.Dive(.7f, .85f - .08f * this.Phase)) yield return w; if (this.Phase > 0) this.Rings(1, .55f, 0); if (this.Phase == 2 && i == 0) { yield return .35f; foreach (float w in this.TakeOff(300, .4f)) yield return w; } }
            foreach (float w in this.Daze(1.3f)) yield return w; foreach (float w in this.TakeOff(300, .45f)) yield return w;
        }
        else if (kind == 1)
        {   // A strip; from the last phase, a cross.
            var dir = this.HeroAt - this.Foot; dir = Math.Abs(dir.X) >= Math.Abs(dir.Y) ? new Vector2(Math.Sign(dir.X) | 1, this.Roll(-.25f, .25f)) : new Vector2(this.Roll(-.3f, .3f), Math.Sign(dir.Y) | 1); float burn = 1.2f + .5f * this.Phase;
            foreach (float w in this.Strip(dir, .8f, burn)) yield return w; if (this.Phase == 2) foreach (float w in this.Strip(new Vector2(-dir.Y, dir.X), .75f, burn)) yield return w;
        }
        else
        {   // Coals pour down while he circles.
            this.Rain(9 + 5 * this.Phase, 380, 1.05f, .12f - .015f * this.Phase); foreach (float w in this.Circle(1.9f + .3f * this.Phase)) yield return w;
        }
    }

    // ───── Ember: only against several ─────

    /// <summary>How far the blast reaches and how close you need to get to the water.</summary>
    private const float Burst3 = 200, Dip = 84;
    /// <summary>Marks one player: in four seconds there's a blast around them. They should carry the ember away from their friends, or better, put it out in a meltwater puddle.</summary>
    protected override Plight? Vex(List<Farmer> able)
    {
        var t = this.Catch(able, 1.4f, 4); var from = t.At; var rest = able.Where(f => f != t.Who).Select(f => f.getStandingPosition()).ToList(); var best = Vector2.Zero; float score = float.MinValue;
        for (int i = 0; i < 24; i++) { float far = 260 + 70 * (i / 8); var at = this.Ground.Spot(from + new Vector2(MathF.Cos(i * MathF.PI / 4 + i / 8 * .4f) * far, MathF.Sin(i * MathF.PI / 4 + i / 8 * .4f) * far * .8f), 0); float gap = Vector2.Distance(at, from), s = Math.Min(400, rest.Min(r => Vector2.Distance(r, at))) - Math.Abs(gap - 360) * 1.5f; if (s > score) { score = s; best = at; } }
        t.Refuge = best; return t;
    }
    protected override bool Rescued(Plight t)
    {
        var at = t.Who.getStandingPosition(); if (Far(at, t.Refuge) < Dip) return true; var tile = t.Who.TilePoint; for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) if (this.currentLocation.isWaterTile(tile.X + x, tile.Y + y)) return true; return false;
    }
    protected override void OnStage(Plight t)
    {
        if (t.Stage == 1) this.Sound("furnace"); else if (t.Stage == 2) this.Sound("fireball");
        else if (t.Stage == 3) { this.Sound("steam"); this.Sound("waterSlosh"); for (int i = 0; i < 9; i++) this.Scenery?.temporarySprites.Add(Lair.Smoke(t.At + new Vector2(this.Fling(-50, 50), this.Fling(-60, 0)), Color.White, .8f, 4.5f, new Vector2(this.Fling(-.5f, .5f), -1.6f))); }
        else
        {
            this.Sound("explosion"); this.Host.Lair.Shake(16); this.Burst(t.At, 18, 5); for (int i = 0; i < 9; i++) { float a = i * MathF.Tau / 9, r = i == 0 ? 0 : 110; this.Scenery?.temporarySprites.Add(new TemporaryAnimatedSprite(362, 55, 6, 1, t.At + new Vector2(MathF.Cos(a) * r - 32, MathF.Sin(a) * r * Squash - 48), false, i % 2 == 0) { layerDepth = 1, scale = 1.8f, delayBeforeAnimationStart = i * 25, color = new Color(255, 196, 110) }); this.Spark(t.At + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * Squash)); }
            if (MeIn(t.At, Burst3)) this.Bite(2.1);
        }
    }
    protected override void PaintTrouble(SpriteBatch b, Plight t)
    {
        if (t.Stage > 2) return; var at = t.Who.getStandingPosition(); float k = t.Stage == 1 ? 0 : Math.Clamp(t.Age / t.Limit, 0, 1); bool blink = (int)(t.Age * (4 + 10 * k)) % 2 == 0; var red = new Color(226, 44, 20);
        // Meltwater puddle: run here.
        var pool = t.Refuge; Circle(b, pool, Dip + 6, new Color(18, 44, 96) * .8f, .00011f); Circle(b, pool, Dip - 2, new Color(74, 150, 226), .00012f); Circle(b, pool - new Vector2(10, 10), Dip * .62f, new Color(140, 204, 250), .00013f); for (int i = 0; i < 4; i++) { float a = this.Clock * .8f + i * 1.7f; Circle(b, pool + new Vector2(MathF.Cos(a) * 40, MathF.Sin(a) * 20), 10, Color.White * .75f, .00014f); }
        b.Draw(this.Host.Lair.Props, Game1.GlobalToLocal(Game1.viewport, pool - new Vector2(0, 74 + MathF.Round(MathF.Sin(this.Clock * 6) * 2) * 4)), new Rectangle(176, 56, 11, 10), new Color(150, 220, 255), 0, new Vector2(5.5f, 5), 4, SpriteEffects.None, .98f);
        Circle(b, at, Burst3, red * (.12f + .16f * k), .00015f); Rim(b, at + new Vector2(0, 4), Burst3, Color.Black * .35f, .00016f); Rim(b, at, Burst3, Color.Lerp(red, Color.White, blink ? .7f : .15f), .00017f);
        int f = (int)(this.Clock * 9) % 4; b.Draw(Game1.mouseCursors, Game1.GlobalToLocal(Game1.viewport, at - new Vector2(0, 118)), new Rectangle(276 + f * 12, 1985, 12, 11), blink && k > .5f ? new Color(255, 220, 200) : Color.White, 0, new Vector2(6, 11), 5 + 2 * k, SpriteEffects.None, .98f);
    }

    protected override IEnumerable<float> Shift(int phase) { foreach (float w in this.Roar(.9f)) yield return w; this.Rings(1 + phase, .9f, .32f); yield return 1.2f; }
}
