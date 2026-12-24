using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyExchange.Saga.Raids;

/// <summary>What stands in the yard from the raid's point of view: bought buildings and free spots for barrels, crates and braziers.</summary>
internal static class YardPlan
{
    public static readonly Point[] Barrels = { new(17, 14), new(30, 17) };
    public static readonly Point TowerFoot = new(32, 17);
    private static readonly Point[] Goods = { new(13, 15), new(14, 15), new(20, 15), new(21, 15), new(27, 15), new(28, 15), new(35, 15), new(41, 15), new(42, 15), new(5, 15), new(6, 15), new(29, 21), new(30, 21), new(16, 22), new(17, 22) };
    public static readonly Point[] Braziers = { new(18, 16), new(31, 16), new(24, 23) };

    /// <summary>Buildings there's something to pay for: nobody sets someone else's empty lot on fire.</summary>
    public static List<(Rectangle Wall, Point Door)> Buildings(Brief brief)
    {
        var list = new List<(Rectangle, Point)>(); if (brief.Depot) list.Add((Yard.Depot, Yard.DepotDoor)); if (brief.Works) list.Add((Yard.Works, Yard.WorksDoor)); if (brief.Diner) list.Add((Yard.Diner, Yard.DinerDoor)); return list;
    }

    /// <summary>The bottom row of walls: the watering can reaches it from the ground.</summary>
    public static IEnumerable<Point> Facade(Rectangle wall) => Enumerable.Range(wall.X, wall.Width).Select(x => new Point(x, wall.Bottom - 1));

    /// <summary>
    /// The height of what stands in a cell, over eight strips in world pixels: 0 is bare grass, up to 192 is a wall above the fire.
    /// A level one house is narrower than its lot, so we look at the actual sprite: soot and ice mustn't hang in the air.
    /// </summary>
    public static int[] Relief(GameLocation place, Point foot)
    {
        var high = new int[8]; var open = new bool[8]; Array.Fill(open, true); var px = new Color[256]; var solid = new bool[256];
        for (int up = 0; up < 3; up++)
        {
            Array.Clear(solid); foreach (string name in new[] { "Buildings", "Buildings2", "Front" })
            {
                if (place.Map.GetLayer(name) is not { } layer || foot.X < 0 || foot.Y - up < 0 || foot.X >= layer.LayerWidth || foot.Y - up >= layer.LayerHeight || layer.Tiles[foot.X, foot.Y - up] is not { } tile) continue;
                var r = tile.TileSheet.GetTileImageBounds(tile.TileIndex);
                // No sheet (someone else's map): we treat the cell as a solid wall: better extra soot than a broken raid.
                try { Game1.content.Load<Texture2D>(tile.TileSheet.ImageSource).GetData(0, new Rectangle(r.X, r.Y, 16, 16), px, 0, 256); } catch (Exception) { Array.Fill(px, Color.White); }
                for (int i = 0; i < 256; i++) solid[i] |= px[i].A > 100;
            }
            for (int y = 15; y >= 0; y--) for (int x = 0; x < 8; x++) if (open[x]) { if (solid[y * 16 + x * 2] || solid[y * 16 + x * 2 + 1]) high[x] += 4; else open[x] = false; }
        }
        return high;
    }

    public static bool Free(GameLocation place, Point p) => place.isTilePassable(p.ToVector2()) && !place.IsTileOccupiedBy(p.ToVector2(), CollisionMask.Buildings | CollisionMask.Objects | CollisionMask.TerrainFeatures | CollisionMask.Furniture);
    public static List<Point> Crates(GameLocation place, int n) => Goods.Where(p => Free(place, p)).Take(n).ToList();
    /// <summary>The spot where the building's door will be, for the guards.</summary>
    public static Vector2 AtDoor(Point door, int side) => new(door.X * 64 + 32 + side * 78, door.Y * 64 + 58);
}
