using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Small brushes for the investment screens: smaller captions, check marks, ratings, levels.</summary>
internal static class Bits
{
    public static readonly Color Chosen = new(255, 222, 150), Hover = new(255, 240, 205), Bad = new(250, 196, 160);

    public static string Signed(double gold) => (Math.Round(gold) > 0 ? "+" : "") + T.Gold(gold);
    public static Color Tone(double gold) => Math.Round(gold) > 0 ? Ui.Up : Math.Round(gold) < 0 ? Ui.Down : Ui.Soft;

    /// <summary>A smaller one-line caption: first it shrinks, then it gets cut off.</summary>
    public static void Note(SpriteBatch b, string text, float x, float y, float width, Color? color = null, float scale = .8f, bool right = false)
    {
        scale = Math.Clamp(width / Math.Max(1, Ui.Size(text).X), .68f, scale);
        while (text.Length > 3 && Ui.Size(text).X * scale > width) text = text[..^4].TrimEnd() + "...";
        if (right) Ui.Right(b, text, x + width, y, color ?? Ui.Soft, scale: scale); else Ui.Text(b, text, x, y, color ?? Ui.Soft, scale: scale);
    }

    /// <summary>A list row: fill by state and a red bar on the left of the selected one.</summary>
    public static void Line(SpriteBatch b, Rectangle r, bool chosen, bool hover, bool odd = false)
    {
        Ui.Fill(b, r, chosen ? Chosen : hover ? Hover : odd ? Color.Transparent : Color.White * .18f); if (chosen) Ui.Fill(b, r.X, r.Y, 4, r.Height, Ui.Down);
    }

    public static void Check(SpriteBatch b, float x, float y, bool on, bool enabled = true) => b.Draw(Game1.mouseCursors, new Vector2((int)x, (int)y), on ? OptionsCheckbox.sourceRectChecked : OptionsCheckbox.sourceRectUnchecked, Color.White * (enabled ? 1 : .35f), 0, Vector2.Zero, 3f, SpriteEffects.None, .88f);

    /// <summary>An "input → output" arrow in pixels.</summary>
    public static void Flow(SpriteBatch b, float x, float y)
    {
        Ui.Fill(b, x, y + 6, 14, 3, Ui.Soft); for (int i = 0; i < 3; i++) Ui.Fill(b, x + 12 + i * 3, y + i * 3, 3, 15 - i * 6, Ui.Soft);
    }

    /// <summary>Five stars; the last one is filled by its fraction.</summary>
    public static void Rating(SpriteBatch b, float x, float y, double value, int px = 3)
    {
        var star = new Rectangle(346, 400, 8, 8);
        for (int i = 0; i < 5; i++)
        {
            var at = new Vector2(x + i * 9 * px, y); int part = (int)Math.Round(Math.Clamp(value - i, 0, 1) * 8); b.Draw(Game1.mouseCursors, at, star, Ui.Line * .45f, 0, Vector2.Zero, px, SpriteEffects.None, .88f);
            if (part > 0) b.Draw(Game1.mouseCursors, at, new Rectangle(star.X, star.Y, part, 8), Color.White, 0, Vector2.Zero, px, SpriteEffects.None, .89f);
        }
    }

    /// <summary>Level as squares. Returns the width taken.</summary>
    public static int Levels(SpriteBatch b, int x, int y, int level, int max)
    {
        for (int i = 0; i < max; i++) { Ui.Fill(b, x + i * 24, y, 20, 20, Ui.Ink); Ui.Fill(b, x + i * 24 + 3, y + 3, 14, 14, i < level ? new Color(240, 180, 50) : Ui.Paper); if (i < level) Ui.Fill(b, x + i * 24 + 3, y + 3, 14, 3, Color.White * .4f); }
        return max * 24 - 4;
    }
}
