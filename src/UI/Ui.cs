using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>Brushes of the exchange screen: frames, text, icons, charts. All in the game's own palette and pixel.</summary>
internal static class Ui
{
    public static readonly Color Ink = new(86, 22, 12), Soft = new(134, 84, 50), Up = new(38, 122, 42), Down = new(178, 38, 30), Gold = new(190, 116, 10), Paper = new(255, 236, 190), Line = new(214, 143, 84);
    private static readonly Rectangle RowBox = new(384, 396, 15, 15), ButtonBox = new(432, 439, 9, 9);
    private static readonly Dictionary<SpriteFont, HashSet<char>> Known = new();
    private static readonly Dictionary<char, string> Spare = new() { ['—'] = "-", ['–'] = "-", ['−'] = "-", ['×'] = "x", ['…'] = "...", ['«'] = "\"", ['»'] = "\"", ['→'] = ">", ['·'] = "-", ['\u00A0'] = " " };

    public static SpriteFont Small => Game1.smallFont;
    public static SpriteFont Big => Game1.dialogueFont;

    public static readonly Dictionary<string, Color> FirmColors = new()
    {
        ["player"] = new(226, 72, 48), ["joja"] = new(58, 98, 178), ["grampleton"] = new(104, 156, 52), ["winery"] = new(142, 60, 132), ["dairy"] = new(232, 180, 70), ["fleet"] = new(48, 150, 160), ["calico"] = new(150, 100, 66), ["neighbors"] = new(196, 112, 150),
    };
    public static readonly Dictionary<Sector, string> SectorIcons = new()
    {
        [Sector.Vegetables] = "190", [Sector.Fruit] = "400", [Sector.Flowers] = "595", [Sector.Forage] = "257", [Sector.Animal] = "184", [Sector.Artisan] = "348",
        [Sector.Fish] = "698", [Sector.Minerals] = "72", [Sector.Materials] = "334", [Sector.Cooking] = "206", [Sector.Monster] = "766",
    };

    /// <summary>People colors by number order: the farm host is red, like "You" in single player.</summary>
    public static readonly Color[] People = { new(226, 72, 48), new(58, 112, 186), new(74, 146, 66), new(206, 150, 40), new(142, 72, 150), new(48, 150, 160), new(200, 104, 140), new(120, 90, 66) };

    public static Color Person(Market m, long id) => People[id == 0 ? 0 : (1 + Math.Max(0, m.State.Kin.Keys.OrderBy(k => k).ToList().IndexOf(id))) % People.Length];

    public static Color Trend(double ratio) => ratio > 1.005 ? Up : ratio < .995 ? Down : Soft;

    // ───── Text ─────

    /// <summary>Replaces characters the game font lacks: otherwise it throws an exception.</summary>
    public static string Safe(SpriteFont font, string text)
    {
        if (!Known.TryGetValue(font, out var chars)) Known[font] = chars = font.Characters.ToHashSet();
        if (text.All(c => c == '\n' || chars.Contains(c))) return text;
        var sb = new StringBuilder();
        foreach (char c in text) if (c == '\n' || chars.Contains(c)) sb.Append(c); else sb.Append(Spare.GetValueOrDefault(c, "?"));
        return sb.ToString();
    }

    public static Vector2 Size(string text, SpriteFont? font = null) { font ??= Small; return font.MeasureString(Safe(font, text)); }

    public static void Text(SpriteBatch b, string text, float x, float y, Color? color = null, SpriteFont? font = null, float scale = 1f)
    {
        font ??= Small; Utility.drawTextWithShadow(b, Safe(font, text), font, new Vector2((int)x, (int)y), color ?? Ink, scale);
    }

    public static void Right(SpriteBatch b, string text, float right, float y, Color? color = null, SpriteFont? font = null, float scale = 1f) => Text(b, text, right - Size(text, font).X * scale, y, color, font, scale);
    public static void Center(SpriteBatch b, string text, float cx, float y, Color? color = null, SpriteFont? font = null, float scale = 1f) => Text(b, text, cx - Size(text, font).X * scale / 2, y, color, font, scale);

    /// <summary>Writes on one line: first squeezes a bit, then cuts off with an ellipsis.</summary>
    public static void Fit(SpriteBatch b, string text, float x, float y, float width, Color? color = null, SpriteFont? font = null)
    {
        float full = Size(text, font).X, scale = Math.Clamp(width / Math.Max(1, full), .8f, 1f);
        while (text.Length > 3 && Size(text, font).X * scale > width) text = text[..^4].TrimEnd() + "...";
        Text(b, text, x, y + (1 - scale) * 14, color, font, scale);
    }

    /// <summary>A large heading in the game's sign font; if it doesn't fit, the regular one.</summary>
    public static void Title(SpriteBatch b, string text, int x, int y, int width, Color? color = null)
    {
        if (TitleWidth(text) <= width) SpriteText.drawString(b, text, x, y, color: color ?? Ink); else Fit(b, text, x, y + 10, width, color);
    }
    public static int TitleWidth(string text) => SpriteText.getWidthOfString(text);

    /// <summary>A wrapped paragraph. Returns the height.</summary>
    public static int Wrap(SpriteBatch b, string text, float x, float y, int width, Color? color = null, bool draw = true)
    {
        string wrapped = Game1.parseText(Safe(Small, text), Small, width); if (draw) Text(b, wrapped, x, y, color);
        return (int)Small.MeasureString(wrapped).Y;
    }

    // ───── Shapes ─────

    public static void Fill(SpriteBatch b, Rectangle r, Color c) => b.Draw(Game1.staminaRect, r, c);
    public static void Fill(SpriteBatch b, float x, float y, float w, float h, Color c) => Fill(b, new Rectangle((int)x, (int)y, (int)w, (int)h), c);
    public static void Row(SpriteBatch b, Rectangle r, Color? tint = null) => IClickableMenu.drawTextureBox(b, Game1.mouseCursors, RowBox, r.X, r.Y, r.Width, r.Height, tint ?? Color.White, 4f, false);
    public static void Button(SpriteBatch b, Rectangle r, Color tint) => IClickableMenu.drawTextureBox(b, Game1.mouseCursors, ButtonBox, r.X, r.Y, r.Width, r.Height, tint, 4f, false);

    /// <summary>A sunken field for a chart or list.</summary>
    public static void Well(SpriteBatch b, Rectangle r)
    {
        Fill(b, r, Line); r.Inflate(-4, -4); Fill(b, r, Paper); Fill(b, r.X, r.Y, r.Width, 4, new Color(236, 200, 140));
    }

    public static void Item(SpriteBatch b, string id, float x, float y, float size, float alpha = 1f)
    {
        var data = ItemRegistry.GetDataOrErrorItem("(O)" + id); var src = data.GetSourceRect();
        float scale = size / Math.Max(src.Width, src.Height); var pos = new Vector2(x, y);
        b.Draw(data.GetTexture(), pos + new Vector2(-3, 3), src, Color.Black * .25f * alpha, 0, Vector2.Zero, scale, SpriteEffects.None, .85f);
        b.Draw(data.GetTexture(), pos, src, Color.White * alpha, 0, Vector2.Zero, scale, SpriteEffects.None, .86f);
    }

    public static void Coin(SpriteBatch b, float x, float y) => b.Draw(Game1.mouseCursors, new Vector2(x, y), new Rectangle(193, 373, 9, 10), Color.White, 0, Vector2.Zero, 3f, SpriteEffects.None, .9f);

    /// <summary>A pixel arrow: up, down or a dash.</summary>
    public static void Arrow(SpriteBatch b, float x, float y, double ratio, int px = 3)
    {
        var c = Trend(ratio); int dir = ratio > 1.005 ? 1 : ratio < .995 ? -1 : 0;
        if (dir == 0) { Fill(b, x, y + 2 * px, 5 * px, px, c); return; }
        for (int i = 0; i < 3; i++) Fill(b, x + (2 - i) * px, y + (dir > 0 ? i : 3 - i) * px + px / 2, (1 + 2 * i) * px, px, c);
    }

    public static void Stars(SpriteBatch b, int quality, float x, float y)
    {
        if (quality <= 0) return;
        b.Draw(Game1.mouseCursors, new Vector2(x, y), quality < 4 ? new Rectangle(338 + (quality - 1) * 8, 400, 8, 8) : new Rectangle(346, 392, 8, 8), Color.White, 0, Vector2.Zero, 3f, SpriteEffects.None, .9f);
    }

    // ───── Charts ─────

    /// <summary>A stepped polyline, like everything in the game. No axes: for list rows.</summary>
    public static void Spark(SpriteBatch b, IReadOnlyList<int> data, Rectangle r, int days, Color? color = null)
    {
        int from = Math.Max(0, data.Count - days), n = data.Count - from; if (n < 2) return;
        int min = int.MaxValue, max = int.MinValue; for (int i = from; i < data.Count; i++) { min = Math.Min(min, data[i]); max = Math.Max(max, data[i]); }
        // Don't inflate a narrow range: otherwise a dull good looks wild.
        int pad = Math.Max(0, Math.Max(20, max / 8) - (max - min)) / 2; min -= pad; max += pad;
        var c = color ?? Trend(data[^1] / (double)Math.Max(1, data[from]));
        Steps(b, data, from, n, r, min, max, c, 3);
    }

    private static void Steps(SpriteBatch b, IReadOnlyList<int> data, int from, int n, Rectangle r, double min, double max, Color c, int thick)
    {
        float step = r.Width / (float)n; int prev = -1; double span = Math.Max(1, max - min);
        for (int i = 0; i < n; i++)
        {
            int x = r.X + (int)(i * step), w = Math.Max(1, r.X + (int)((i + 1) * step) - x), y = r.Bottom - thick - (int)((data[from + i] - min) / span * (r.Height - thick));
            Fill(b, x, y, w, thick, c);
            if (prev >= 0 && prev != y) Fill(b, x, Math.Min(prev, y), thick, Math.Abs(prev - y) + thick, c);
            prev = y;
        }
    }

    /// <summary>A big chart with a grid, seasons and the value under the cursor.</summary>
    /// <param name="baseline">Level of the dashed line ("usual price"); null for none.</param>
    /// <param name="fromZero">Scale from zero: revenue needs it, share price is hurt by it.</param>
    public static string? Chart(SpriteBatch b, IReadOnlyList<int> data, Rectangle box, int lastDay, Func<double, string> label, double? baseline, Color line, Point mouse, bool fromZero = false)
    {
        Well(b, box); if (data.Count < 2) { Center(b, T.Get("chart.empty"), box.Center.X, box.Center.Y - 16, Soft); return null; }
        double min = data.Min(), max = data.Max(); if (baseline is { } z) { min = Math.Min(min, z); max = Math.Max(max, z); } if (fromZero) min = Math.Min(0, min);
        double air = Math.Max(4, (max - min) * .1); max += air; if (!fromZero) min -= air;
        int axis = (int)Math.Max(Size(label(max)).X, Size(label(min)).X) * 8 / 10 + 12;
        var r = new Rectangle(box.X + 12, box.Y + 14, box.Width - 24 - axis, box.Height - 28); float step = r.Width / (float)data.Count;
        int Y(double v) => r.Bottom - 4 - (int)((v - min) / (max - min) * (r.Height - 4));

        for (int i = 0; i < data.Count; i++) // Season borders.
        {
            int day = lastDay - data.Count + 1 + i; if (((day % 28) + 28) % 28 != 0 || i == 0) continue;
            for (int y = r.Y; y < r.Bottom; y += 12) Fill(b, r.X + i * step, y, 2, 6, Line * .8f);
        }
        if (baseline is { } level) for (int x = r.X; x < r.Right; x += 14) Fill(b, x, Y(level), 8, 2, Soft * .8f);
        for (int i = 0; i < data.Count; i++) { int x = r.X + (int)(i * step), w = r.X + (int)((i + 1) * step) - x, y = Y(data[i]); Fill(b, x, y, w, r.Bottom - y, line * .16f); }
        Steps(b, data, 0, data.Count, r, min, max, line, 4);
        Text(b, label(max - air), r.Right + 8, r.Y - 6, Soft, scale: .8f); Text(b, label(min + (fromZero ? 0 : air)), r.Right + 8, r.Bottom - 22, Soft, scale: .8f);
        if (!r.Contains(mouse)) return null;
        int at = Math.Clamp((int)((mouse.X - r.X) / step), 0, data.Count - 1), when = lastDay - data.Count + 1 + at;
        Fill(b, r.X + at * step + step / 2 - 1, r.Y, 2, r.Height, Ink * .4f); Fill(b, r.X + at * step + step / 2 - 5, Y(data[at]) - 3, 10, 10, Ink);
        return $"{T.Get("season." + Market.SeasonOf(when))} {(((when % 28) + 28) % 28) + 1}: {label(data[at])}";
    }

    /// <summary>A market share bar with labels.</summary>
    public static void Shares(SpriteBatch b, List<(string Firm, double Share)> shares, Rectangle r)
    {
        Fill(b, r, Ink); float x = r.X + 4; int w = r.Width - 8;
        foreach (var (firm, share) in shares) { Fill(b, x, r.Y + 4, (float)Math.Ceiling(share * w), r.Height - 8, FirmColors[firm]); Fill(b, x, r.Y + 4, (float)Math.Ceiling(share * w), 4, Color.White * .25f); x += (float)(share * w); }
    }

    public static void Meter(SpriteBatch b, Rectangle r, double part, Color c)
    {
        Fill(b, r, Ink); r.Inflate(-4, -4); Fill(b, r, Paper); r.Width = (int)(r.Width * Math.Clamp(part, 0, 1)); Fill(b, r, c); Fill(b, r.X, r.Y, r.Width, 4, Color.White * .3f);
    }
}
