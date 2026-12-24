using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace ValleyExchange.Saga;

/// <summary>
/// Raid traces on the farm in the morning. Touches only farm beds under the open sky: the greenhouse, the island and pots are other places and other items.
/// The eaten bits lie in clumps from the edge: you can see where they crawled in, and the field doesn't turn into a sieve.
/// </summary>
internal static class CropDamage
{
    /// <summary>Growing farm beds. Ginger and onions that sprouted on their own don't count.</summary>
    public static Dictionary<Point, HoeDirt> Beds(Farm farm) => farm.terrainFeatures.Pairs.Where(p => p.Value is HoeDirt { crop: { } c } && !c.dead.Value && !c.forageCrop.Value).ToDictionary(p => Utility.Vector2ToPoint(p.Key), p => (HoeDirt)p.Value);

    /// <summary>Ruins a share of the growing beds under the open sky. Returns how many tiles suffered.</summary>
    public static int Apply(double share, int seed)
    {
        var farm = Game1.getFarm(); if (farm is null || share <= 0) return 0; var beds = Beds(farm); int n = Math.Min((int)Math.Round(beds.Count * Math.Min(share, .5)), beds.Count / 2); if (n <= 0) return 0;
        var rng = new Random(unchecked(seed * 48611 + 17)); var gone = Pick(beds, n, rng); foreach (var p in gone) beds[p].crop.Kill(); BreakFences(farm, gone, rng); return gone.Count;
    }

    private static HashSet<Point> Pick(Dictionary<Point, HoeDirt> beds, int n, Random rng)
    {
        // How many tiles to the edge of the field: slimes eat from the outside in.
        var depth = new Dictionary<Point, int>(); var queue = new Queue<Point>(beds.Keys.Where(p => Near(p).Any(q => !beds.ContainsKey(q)))); foreach (var p in queue) depth[p] = 0;
        while (queue.TryDequeue(out var p)) foreach (var q in Near(p)) if (beds.ContainsKey(q) && depth.TryAdd(q, depth[p] + 1)) queue.Enqueue(q);
        var precious = beds.Where(b => Precious(b.Value)).Select(b => b.Key).ToHashSet();
        // Ripe pricey crops, and ones that could merge into a giant overnight, are eaten last.
        double Cost(Point p) => depth.GetValueOrDefault(p) * .8 + rng.NextDouble() * 1.4 + (precious.Contains(p) ? 1000 : 0);

        var gone = new HashSet<Point>(); var edge = beds.Keys.OrderBy(p => p.Y).ThenBy(p => p.X).ToList(); int bites = Math.Max(1, (int)Math.Ceiling(n / 9.0));
        var front = new PriorityQueue<Point, double>(); var seen = new HashSet<Point>();
        while (gone.Count < n)
        {
            if (front.Count == 0 || (bites > 0 && gone.Count == 0))
            {   // New bite spots: along the edges, well apart from each other.
                var starts = new List<Point>(); var free = edge.Where(p => !gone.Contains(p) && !seen.Contains(p)).ToList(); var far = new int[free.Count]; // How far it is to the nearest bite.
                for (; bites > 0 && starts.Count < free.Count; bites--)
                {
                    int best = -1; double least = double.MaxValue; for (int i = 0; i < free.Count; i++) if (far[i] >= 0) { double price = Cost(free[i]) * 2 - Math.Min(12, far[i]); if (price < least) { least = price; best = i; } }
                    var next = free[best]; for (int i = 0; i < free.Count; i++) if (far[i] >= 0) { int d = Math.Abs(next.X - free[i].X) + Math.Abs(next.Y - free[i].Y); far[i] = starts.Count == 0 ? d : Math.Min(far[i], d); } starts.Add(next); far[best] = -1;
                }
                foreach (var s in starts) if (seen.Add(s)) front.Enqueue(s, Cost(s)); bites = 1; if (starts.Count == 0) break;
            }
            // A clump grows from a bite: a neighbor joins the queue with a slightly higher price.
            front.TryDequeue(out var at, out double cost); gone.Add(at); foreach (var q in Near(at)) if (beds.ContainsKey(q) && seen.Add(q)) front.Enqueue(q, Cost(q) + .25 * Math.Min(cost, 40));
        }
        return gone;
    }

    private static bool Precious(HoeDirt bed)
    {
        if (!bed.readyForHarvest()) return false; string id = bed.crop.indexOfHarvest.Value ?? ""; return (Game1.objectData.TryGetValue(id, out var data) && data.Price >= 150) || bed.crop.TryGetGiantCrops(out _);
    }

    private static IEnumerable<Point> Near(Point p) { yield return new(p.X, p.Y - 1); yield return new(p.X + 1, p.Y); yield return new(p.X, p.Y + 1); yield return new(p.X - 1, p.Y); }

    /// <summary>A couple of crooked sections next to the eaten spot. The fence isn't lost: the game draws it broken and lets you repair it with the same material.</summary>
    private static void BreakFences(Farm farm, HashSet<Point> gone, Random rng)
    {
        var near = farm.objects.Pairs.Where(p => p.Value is Fence { health.Value: > 1 } f && !f.isGate.Value && gone.Any(g => Math.Abs(g.X - p.Key.X) + Math.Abs(g.Y - p.Key.Y) <= 6)).OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X).ToList();
        for (int i = 0; i < 2 && near.Count > 0; i++) { int at = rng.Next(near.Count); ((Fence)near[at].Value).health.Value = .9f; near.RemoveAt(at); }
    }
}
