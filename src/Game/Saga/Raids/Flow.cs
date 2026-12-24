using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;

namespace ValleyExchange.Saga.Raids;

/// <summary>
/// A distance field to the targets: every raider just goes where the number is smaller. One field for the whole crowd is cheaper than a path for each.
/// There are no walls, there is a cost: they climb fences reluctantly and squeeze through stones and trees only when there's no other way.
/// </summary>
internal sealed class Flow
{
    private const float Fence = 7, Wall = 45, Never = 100_000;
    private const CollisionMask Blocks = CollisionMask.Objects | CollisionMask.Buildings | CollisionMask.TerrainFeatures | CollisionMask.LocationSpecific;
    private readonly int w, h; private readonly float[] dist;

    /// <summary>The step cost for each cell. Computed once per raid: a forest won't grow in two minutes.</summary>
    public static float[] Costs(GameLocation place)
    {
        var size = place.Map.Layers[0].LayerSize; var cost = new float[size.Width * size.Height];
        for (int y = 0; y < size.Height; y++) for (int x = 0; x < size.Width; x++)
        {
            var tile = new Vector2(x, y); cost[y * size.Width + x] = place.objects.TryGetValue(tile, out var o) && o is Fence f ? f.isPassable() ? 1 : Fence : !place.isTilePassable(tile) || place.IsTileOccupiedBy(tile, Blocks, Blocks) || place.isWaterTile(x, y) ? Wall : 1;
        }
        return cost;
    }

    public Flow(GameLocation place, float[] cost, IEnumerable<Point> goals)
    {
        var size = place.Map.Layers[0].LayerSize; this.w = size.Width; this.h = size.Height; this.dist = new float[cost.Length]; Array.Fill(this.dist, Never); var queue = new PriorityQueue<Point, float>();
        foreach (var g in goals) if (this.Has(g)) { this.dist[g.Y * this.w + g.X] = 0; queue.Enqueue(g, 0); }
        while (queue.TryDequeue(out var p, out float d))
        {
            if (d > this.At(p)) continue;
            foreach (var (dx, dy) in Around)
            {
                var q = new Point(p.X + dx, p.Y + dy); if (!this.Has(q)) continue; float step = cost[q.Y * this.w + q.X];
                // We don't cut wall corners: otherwise a slime passes through the edge of a house.
                if (dx != 0 && dy != 0) { if (cost[p.Y * this.w + q.X] > 1 || cost[q.Y * this.w + p.X] > 1) continue; step *= 1.41f; }
                if (d + step < this.At(q)) { this.dist[q.Y * this.w + q.X] = d + step; queue.Enqueue(q, d + step); }
            }
        }
    }

    private static readonly (int, int)[] Around = { (0, -1), (1, 0), (0, 1), (-1, 0), (1, -1), (1, 1), (-1, 1), (-1, -1) };
    private bool Has(Point p) => p.X >= 0 && p.Y >= 0 && p.X < this.w && p.Y < this.h;
    /// <summary>How many steps to the target.</summary>
    public float At(Point p) => this.Has(p) ? this.dist[p.Y * this.w + p.X] : Never;
    public float At(Vector2 world) => this.At(Tile(world));
    public static Point Tile(Vector2 world) => new((int)Math.Floor(world.X / 64), (int)Math.Floor(world.Y / 64));
    public static Vector2 Center(Point tile) => new(tile.X * 64 + 32, tile.Y * 64 + 32);

    /// <summary>Where to step from this point: a unit vector, zero means already there.</summary>
    public Vector2 Step(Vector2 world)
    {
        var at = Tile(world); var best = at; float d = this.At(at);
        foreach (var (dx, dy) in Around) { var q = new Point(at.X + dx, at.Y + dy); float v = this.At(q); if (v >= d || (dx != 0 && dy != 0 && (this.At(new Point(q.X, at.Y)) >= this.At(at) + 3 || this.At(new Point(at.X, q.Y)) >= this.At(at) + 3))) continue; d = v; best = q; }
        var way = Center(best) - world; return way.LengthSquared() < 9 ? Vector2.Zero : Vector2.Normalize(way);
    }

    /// <summary>Cells that are this many steps from a target: places for spawning and for the palisade.</summary>
    public IEnumerable<Point> Ring(float from, float to, float[] cost)
    {
        for (int y = 1; y < this.h - 1; y++) for (int x = 1; x < this.w - 1; x++) { float d = this.dist[y * this.w + x]; if (d >= from && d < to && cost[y * this.w + x] <= 1) yield return new Point(x, y); }
    }
}
