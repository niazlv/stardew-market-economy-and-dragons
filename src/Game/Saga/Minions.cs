using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Monsters;

namespace ValleyExchange.Saga;

/// <summary>Boss helpers: ordinary game monsters with a mark. The lair uses it to remove them all at once, whatever happens to the fight.</summary>
internal static class Minions
{
    private const string Mark = "ValleyExchange.Minion";
    internal static bool IsOurs(NPC npc) => npc.modData.ContainsKey(Mark);
    internal static int Count(GameLocation place) => place.characters.Count(IsOurs);

    /// <summary>Releases a helper. No loot from it: otherwise the lair would turn into a farm.</summary>
    internal static void Add(GameLocation place, Monster m, int health, int damage)
    {
        m.modData[Mark] = "1"; m.MaxHealth = m.Health = Math.Max(1, health); m.DamageToFarmer = Math.Max(1, damage); m.objectsToDrop.Clear(); m.missChance.Value = 0; m.resilience.Value = 0; m.focusedOnFarmers = true; m.currentLocation = place; place.characters.Add(m);
    }

    /// <summary>Removes all helpers; in front of the player, with a puff of smoke.</summary>
    internal static void Clear(GameLocation? place, bool puff = false)
    {
        if (place is null) return; if (puff) foreach (var m in place.characters.Where(IsOurs)) place.temporarySprites.Add(new TemporaryAnimatedSprite(5, m.Position, Color.White * .8f, 8, false, 60f)); place.characters.RemoveWhere(IsOurs);
    }
}

/// <summary>Where the boss may stand: tiles reachable on foot from the fight spot. Water, walls, trees and other people's chests don't count.</summary>
internal sealed class Footing
{
    private const int Reach = 20;
    private readonly GameLocation place; private readonly Monster body; private readonly int width, height;
    private readonly HashSet<Point> land = new(); private readonly List<Vector2> spots = new();
    public int Size => this.spots.Count;

    /// <param name="foot">Where the fight starts: the reachable ground spreads out from this point.</param>
    /// <param name="width">Sole width: a wide boss won't squeeze between trees.</param>
    public Footing(Monster body, GameLocation place, Vector2 foot, int width, int height)
    {
        this.place = place; this.body = body; this.width = width; this.height = height; var start = Tile(foot); if (!this.Walk(start)) start = Ring(start, 10).Where(this.Walk).DefaultIfEmpty(start).First();
        var queue = new Queue<Point>(); queue.Enqueue(start); this.land.Add(start);
        while (queue.Count > 0) { var t = queue.Dequeue(); foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { var n = new Point(t.X + dx, t.Y + dy); if (Math.Abs(n.X - start.X) <= Reach && Math.Abs(n.Y - start.Y) <= Reach && !this.land.Contains(n) && this.Walk(n)) { this.land.Add(n); queue.Enqueue(n); } } }
        // The boss can't be seen under tree crowns, so it stands in the open if there's enough open space.
        var free = this.land.Where(t => this.Fits(At(t), width, height)).ToList(); var open = free.Where(t => !Enumerable.Range(0, 3).Any(up => place.hasTileAt(t.X, t.Y - up, "AlwaysFront"))).ToList(); this.spots.AddRange((open.Count >= 40 ? open : free).Select(At)); if (this.spots.Count == 0) this.spots.Add(At(start));
    }

    private static Point Tile(Vector2 p) => new((int)MathF.Floor(p.X / 64), (int)MathF.Floor(p.Y / 64));
    private static Vector2 At(Point t) => new(t.X * 64 + 32, t.Y * 64 + 52);
    private static IEnumerable<Point> Ring(Point c, int far) => Enumerable.Range(1, far).SelectMany(r => Enumerable.Range(-r, 2 * r + 1).SelectMany(i => new[] { new Point(c.X + i, c.Y - r), new Point(c.X + i, c.Y + r), new Point(c.X - r, c.Y + i), new Point(c.X + r, c.Y + i) }));
    private bool Walk(Point t) => this.Fits(At(t), 44, 30);

    private bool Fits(Vector2 foot, int w, int h)
    {
        var r = new Rectangle((int)foot.X - w / 2, (int)foot.Y - h, w, h); var map = this.place.Map.Layers[0]; if (r.X < 64 || r.Y < 64 || r.Right > (map.LayerWidth - 1) * 64 || r.Bottom > (map.LayerHeight - 1) * 64) return false;
        for (int x = r.X / 64; x <= (r.Right - 1) / 64; x++) for (int y = r.Y / 64; y <= (r.Bottom - 1) / 64; y++) if (this.place.isWaterTile(x, y)) return false;
        return !this.place.isCollidingPosition(r, Game1.viewport, false, 0, false, this.body, pathfinding: false, skipCollisionEffects: true);
    }

    /// <summary>Whether the body can stand here right now.</summary>
    public bool Free(Vector2 foot) => this.land.Contains(Tile(foot)) && this.Fits(foot, this.width, this.height);
    /// <summary>Ordinary ground underfoot: you can pour a puddle and release a helper here.</summary>
    public bool Dry(Vector2 at) => this.land.Contains(Tile(at));
    /// <summary>The spot nearest to the desired one where the body fits.</summary>
    public Vector2 Nearest(Vector2 wish)
    {
        if (this.Free(wish)) return wish; var best = this.spots[0]; float score = float.MaxValue;
        foreach (var p in this.spots) { float s = Vector2.DistanceSquared(p, wish); if (s < score && this.Free(p)) { score = s; best = p; } }
        return best;
    }
    /// <summary>A random spot at a distance of from…to from the point; if it's cramped, the one nearest the circle.</summary>
    public Vector2 Around(Vector2 center, float from, float to, Random dice, Func<Vector2, bool>? fits = null)
    {
        var good = this.spots.Where(p => { float d = Vector2.Distance(p, center); return d >= from && d <= to && fits?.Invoke(p) != false; }).ToList(); if (good.Count > 0) return good[dice.Next(good.Count)];
        double a = dice.NextDouble() * Math.Tau; return this.Nearest(center + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * from);
    }
}
