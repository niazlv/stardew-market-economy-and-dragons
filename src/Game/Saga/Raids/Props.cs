using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyExchange.Saga.Raids;

/// <summary>Raid sprites: the assets/raids.png sheet and pieces of the game's own sheets.</summary>
internal static class Props
{
    public static readonly Rectangle Guard = new(0, 0, 16, 32), GuardAim = new(16, 0, 16, 32), Scarecrow = new(48, 0, 16, 32), ScarecrowLit = new(64, 0, 16, 32), Brazier = new(48, 32, 16, 32), Barrel = new(64, 32, 16, 24),
        Crates = new(80, 32, 16, 24), CratesBurnt = new(80, 56, 16, 24), Sack = new(0, 64, 16, 16), Stakes = new(16, 64, 16, 24), StakesBroken = new(32, 64, 16, 24), Icicles = new(48, 64, 16, 16), Tower = new(96, 64, 32, 64);
    /// <summary>Ice heart: sprout, grown, old.</summary>
    public static readonly Rectangle[] Heart = { new(80, 0, 24, 32), new(104, 0, 24, 32), new(0, 32, 24, 32) };
    /// <summary>Snowdrifts: big, medium, small.</summary>
    public static readonly Rectangle[] Drift = { new(16, 96, 40, 16), new(57, 96, 32, 14), new(16, 114, 22, 9) };
    /// <summary>Campfire flame, four frames.</summary>
    public static Rectangle Flame(double phase) => new(276 + (int)(phase % 4) * 12, 1985, 12, 11);
    /// <summary>Arrow to the target; points up, white: whoever draws it tints it.</summary>
    public static readonly Rectangle Pointer = new(0, 96, 11, 10);

    private static Texture2D? sheet;
    public static Texture2D Sheet(ModEntry mod) => sheet is { IsDisposed: false } ? sheet : sheet = mod.Helper.ModContent.Load<Texture2D>("assets/raids.png");

    /// <summary>Places a sprite with its feet on a world point; the lower it stands, the closer to the viewer.</summary>
    public static void Stand(SpriteBatch b, Texture2D texture, Rectangle src, Vector2 foot, Color? tint = null, float scale = 4, bool flip = false, float? depth = null, float turn = 0)
    {
        var p = Game1.GlobalToLocal(Game1.viewport, foot); if (p.X < -300 || p.Y < -100 || p.X > Game1.viewport.Width + 300 || p.Y > Game1.viewport.Height + 400) return;
        b.Draw(texture, new Vector2((int)p.X, (int)p.Y), src, tint ?? Color.White, turn, new Vector2(src.Width / 2f, src.Height), scale, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, depth ?? Depth(foot.Y));
    }
    public static float Depth(float y) => Math.Clamp(y / 10000f, .0001f, .99f);

    public static void Shadow(SpriteBatch b, Vector2 foot, float scale = 4, float alpha = 1)
    {
        var p = Game1.GlobalToLocal(Game1.viewport, foot); var r = Game1.shadowTexture.Bounds; b.Draw(Game1.shadowTexture, p, r, Color.White * alpha, 0, new Vector2(r.Center.X, r.Center.Y), scale, SpriteEffects.None, Depth(foot.Y - 6));
    }
}
