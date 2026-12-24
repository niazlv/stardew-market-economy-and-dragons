using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace ValleyExchange.Courtyard;

/// <summary>What a calamity turned the building into.</summary>
internal enum Harm { None, Fire, Frost }
/// <param name="Shut">Boarded up until repaired.</param>
/// <param name="Icons">Signs: one per built workshop; for the stall, a sign with the goods behind it.</param>
/// <param name="Tint">Color of the stall awning.</param>
internal sealed record Look(int Level, Harm Harm, bool Shut, int[] Icons, Color Tint = default)
{
    public string Key => $"{this.Level}{this.Harm}{this.Shut}{string.Join(",", this.Icons)}{this.Tint.PackedValue}";
}

/// <summary>
/// Builds a tile sheet with facades from the game's own sprites using assets/yard/facades.json (written by tools/yard/facades.py).
/// The yard map is always the same, only this image changes: level, snow, soot, night windows.
/// </summary>
internal sealed class Facades
{
    /// <summary>A sheet of 37 x 29 cells: day, night below it, further down the well, barrels, cart and the partner's stall.</summary>
    private const int Width = 37 * 16, Height = 29 * 16, Band = 192;
    public static readonly Dictionary<string, int> Column = new() { ["depot"] = 0, ["works"] = 12, ["diner"] = 25 };

    private readonly IModHelper helper; private readonly Dictionary<string, List<Plan>> plans = new(); private readonly Dictionary<string, Rectangle> props = new();
    private sealed record Op(string Source, Rectangle From, Point To, bool Flip, int Stripe);
    /// <summary>A facade of one level. Pixels are from the left edge of the wall and the top of the strip, 16 per cell.</summary>
    internal sealed class Plan
    {
        public int Width; public Rectangle? Door;
        public List<(Rectangle Area, bool Fire)> Night = new(); public List<Point> Lights = new(), Smoke = new(); public List<(Point At, bool Framed)> Slots = new(); public List<(int From, int To, int Y)> Eaves = new();
        internal object Ops = null!;
    }

    public Facades(IModHelper helper)
    {
        this.helper = helper; using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(helper.DirectoryPath, "assets", "yard", "facades.json")));
        static int[] Ints(JsonElement e) => e.EnumerateArray().Select(v => v.GetInt32()).ToArray();
        foreach (var part in doc.RootElement.EnumerateObject())
        {
            if (part.Name == "props") { foreach (var p in part.Value.EnumerateObject()) { var r = Ints(p.Value); this.props[p.Name] = new(r[0], r[1], r[2], r[3]); } continue; }
            this.plans[part.Name] = part.Value.EnumerateArray().Select(f =>
            {
                List<int[]> List(string key) => f.GetProperty(key).EnumerateArray().Select(Ints).ToList(); Point At(int[] v) => new(v[0], v[1]);
                var plan = new Plan { Width = f.GetProperty("w").GetInt32(), Night = List("night").Select(v => (new Rectangle(v[0], v[1], v[2], v[3]), v[4] == 1)).ToList(), Lights = List("lights").Select(At).ToList(), Smoke = List("smoke").Select(At).ToList(), Slots = List("slots").Select(v => (At(v), v[2] == 1)).ToList(), Eaves = List("eaves").Select(v => (v[0], v[1], v[2])).ToList() };
                if (f.GetProperty("door") is { ValueKind: JsonValueKind.Array } door) { var d = Ints(door); plan.Door = new(d[0], d[1], d[2], d[3]); }
                plan.Ops = f.GetProperty("ops").EnumerateArray().Select(o => new Op(o[0].GetString()!, new(o[1].GetInt32(), o[2].GetInt32(), o[3].GetInt32(), o[4].GetInt32()), new(o[5].GetInt32(), o[6].GetInt32()), o[7].GetString()!.Contains('f'), o[7].GetString() switch { "t1" => 1, "t2" => 2, _ => 0 })).ToList();
                return plan;
            }).ToList();
        }
    }

    public Plan For(string building, int level) { var list = this.plans[building]; return list[Math.Clamp(level, 0, list.Count - 1)]; }

    // ───── Assembly ─────

    private sealed class Picture
    {
        public readonly int W, H; public readonly Color[] Px;
        public Picture(int w, int h) { this.W = w; this.H = h; this.Px = new Color[w * h]; }
        public Picture(Texture2D t) : this(t.Width, t.Height) => t.GetData(this.Px);

        /// <summary>Lays a piece on top. The game's colors are already multiplied by transparency. inside means only where something is drawn.</summary>
        public void Blit(Picture src, Rectangle from, int dx, int dy, bool flip = false, bool inside = false, Color? paint = null)
        {
            for (int y = 0; y < from.Height; y++) for (int x = 0; x < from.Width; x++)
            {
                int tx = dx + x, ty = dy + y, sx = from.X + (flip ? from.Width - 1 - x : x), sy = from.Y + y; if (tx < 0 || ty < 0 || tx >= this.W || ty >= this.H || sx >= src.W || sy >= src.H) continue;
                var s = src.Px[sy * src.W + sx]; if (s.A == 0) continue; if (paint is { } c) s = Repaint(s, c); ref var d = ref this.Px[ty * this.W + tx]; if (inside && d.A < 128) continue; int k = 255 - s.A;
                d = new Color(Math.Min(255, s.R + d.R * k / 255), Math.Min(255, s.G + d.G * k / 255), Math.Min(255, s.B + d.B * k / 255), Math.Min(255, s.A + d.A * k / 255));
            }
        }
        public void Fill(Color c, int dx, int dy, int w, int h) { for (int y = Math.Max(0, dy); y < Math.Min(this.H, dy + h); y++) for (int x = Math.Max(0, dx); x < Math.Min(this.W, dx + w); x++) this.Px[y * this.W + x] = c; }
    }

    /// <summary>The yard sheet for a season. looks is how each building looks right now.</summary>
    public Texture2D Sheet(string season, IReadOnlyDictionary<string, Look> looks)
    {
        var sheet = new Picture(Width, Height); var sources = new Dictionary<string, Picture>();
        Picture Source(string name)
        {
            string asset = name.Replace("spring_", season + "_"); if (sources.TryGetValue(asset, out var p)) return p;
            return sources[asset] = new Picture(name == "props" ? this.helper.ModContent.Load<Texture2D>("assets/yard/props.png") : this.helper.GameContent.Load<Texture2D>(asset));
        }
        Picture Build(string building, Look look, bool night)
        {
            var plan = this.For(building, look.Level); var im = new Picture(plan.Width + 32, Band); var own = Source("props"); void Prop(string name, int x, int y, bool inside = false) => im.Blit(own, this.props[name], x, y, inside: inside);
            foreach (var op in (List<Op>)plan.Ops) if (op.Source[0] == '#') im.Fill(new Color(Convert.ToByte(op.Source[1..3], 16), Convert.ToByte(op.Source[3..5], 16), Convert.ToByte(op.Source[5..7], 16)), op.To.X + 16, op.To.Y, op.From.Width, op.From.Height); else im.Blit(Source(op.Source), op.From, op.To.X + 16, op.To.Y, op.Flip, paint: op.Stripe switch { 1 => look.Tint, 2 => Cream, _ => null });
            foreach (var ((slot, framed), icon) in plan.Slots.Zip(look.Icons)) { int pad = framed ? 2 : 0; if (framed) Prop("small", slot.X + 16, slot.Y); im.Blit(Source("Maps/springobjects"), Game1.getSourceRectForStandardTileSheet(Game1.objectSpriteSheet, icon, 16, 16), slot.X + 16 + pad, slot.Y + pad); }
            if (look.Level > 0 && look.Harm != Harm.None)
            {
                Prop(look.Harm == Harm.Fire ? "soot" : "frost", 0, 0, true); int n = 0;
                if (look.Harm == Harm.Frost) foreach (var (from, to, y) in plan.Eaves) for (int x = from; x < to; x += 100) { var ice = this.props[n++ % 2 == 0 ? "ice1" : "ice2"]; ice.Width = Math.Min(ice.Width, to - x); im.Blit(own, ice, x + 16, y); }
            }
            if (look.Shut && plan.Door is { } door)
            {
                foreach (var (name, at) in new[] { ("plank+", .22), ("plank-", .5), ("plank", .82) }) { var r = this.props[name]; Prop(name, door.X + 16 + (door.Width - r.Width) / 2, door.Y + (int)(door.Height * at) - r.Height / 2 + (name == "plank" ? 4 : 0)); }
                Prop("repair", door.Center.X + 6, door.Center.Y - 8);
            }
            else if (night && look.Harm == Harm.None) foreach (var (area, fire) in plan.Night) for (int y = area.Y; y < area.Bottom; y++) for (int x = area.X + 16; x < area.Right + 16; x++) { ref var p = ref im.Px[y * im.W + x]; p = Glow(p, fire); }
            return im;
        }
        foreach (var (building, column) in Column) for (int night = 0; night < 2; night++) { var im = Build(building, looks[building], night == 1); sheet.Blit(im, new(0, 0, im.W, im.H), column * 16, night * Band); }
        var extra = Build("extra", new Look(0, Harm.None, false, Array.Empty<int>()), false); sheet.Blit(extra, new(16, 0, 192, 80), 0, 2 * Band); sheet.Blit(Build("stall", looks["stall"], false), new(16, 0, 64, 80), 12 * 16, 2 * Band);
        var texture = new Texture2D(Game1.graphics.GraphicsDevice, Width, Height); texture.SetData(sheet.Px); return texture;
    }

    private static readonly Color Cream = new(255, 241, 220);
    /// <summary>Awning stripe in another color: only the brightness of the original remains.</summary>
    private static Color Repaint(Color p, Color to) { float v = Math.Max(p.R, Math.Max(p.G, p.B)) / 224f, shine = 510 * Math.Max(0, v - 1); int C(int c) => (int)Math.Min(255, c * v + shine); return new Color(C(to.R), C(to.G), C(to.B), (int)p.A); }

    /// <summary>Blue glass turns warm at night, and fire shows in the dark doorway of the forge.</summary>
    private static Color Glow(Color p, bool fire)
    {
        int sum = p.R + p.G + p.B; if (p.A < 40) return p;
        if (fire) return sum < 60 ? new Color(235, 130 - sum / 3, 40) : sum < 105 ? new Color(250, 178, 70) : p;
        if (p.B < 95 || p.B < p.R + 12) return p; float v = sum / 765f; return new Color((int)(150 + 105 * v), (int)(84 + 150 * v), (int)(30 + 95 * v * v));
    }
}
