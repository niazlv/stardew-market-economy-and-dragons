using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;
using ValleyExchange.Saga;

namespace ValleyExchange.Courtyard;

/// <summary>The tax inspector in the yard: by day stands at the building being checked today and writes in a notebook. It's a sprite, not a villager.</summary>
internal sealed class Inspector
{
    private const string Folder = "assets/inspector/";
    private readonly ModEntry mod; private Texture2D? walk, tape, face; private bool looked;
    public Inspector(ModEntry mod) => this.mod = mod;

    /// <summary>Where to shuffle around at each building: cells to the side of the door, so as not to block it.</summary>
    private static readonly Dictionary<string, Point[]> Posts = new() { ["depot"] = new Point[] { new(12, 13), new(14, 13), new(8, 13) }, ["plants"] = new Point[] { new(26, 13), new(28, 13), new(22, 13) }, ["diner"] = new Point[] { new(36, 13), new(40, 13) }, ["trades"] = new Point[] { new(33, 14), new(34, 14) }, ["family"] = new Point[] { new(32, 14), new(30, 14) } };

    private void Load()
    {
        if (this.looked && this.walk is not { IsDisposed: true }) return; this.looked = true;
        Texture2D? Get(string file) => File.Exists(Path.Combine(this.mod.Helper.DirectoryPath, Folder + file)) ? this.mod.Helper.ModContent.Load<Texture2D>(Folder + file) : null; this.walk = Get("walk.png"); this.tape = Get("tape.png"); this.face = Get("portraits.png");
    }

    private (Vector2 Feet, int Facing, bool Walking)? Where => this.mod.Exchange?.Market.Tax.Audit is { } a && Posts.TryGetValue(a.Target, out var posts) && Game1.timeOfDay is >= 900 and < 1800 && !Utility.isFestivalDay()
        ? Crew.Round(posts.Select(p => new Vector2(p.X * 64, (p.Y + 1) * 64 - 4)).ToList(), 11) : null;

    public void Draw(SpriteBatch b, IReadOnlyDictionary<string, Look> looks)
    {
        var m = this.mod.Exchange!.Market; void Door(Point door, int width) => this.Tape(b, new Vector2(door.X * 64 + 32 - width * 64, (door.Y - 1) * 64 - 8), width, (door.Y * 64 - 2) / 10000f);
        if (m.DepotSealed && looks["depot"].Level > 0) Door(Yard.DepotDoor, 1); if (YardHost.Sealed(m, "diner")) Door(Yard.DinerDoor, 1); if (m.Me.Plants.Any(p => YardHost.Sealed(m, p.Id))) Door(Yard.WorksDoor, 1);
        if (this.Where is not { } w) return; float depth = (w.Feet.Y - 4) / 10000f; this.Load();
        if (this.walk is null) { Crew.Draw(b, "inspector", w.Feet, w.Walking ? w.Facing : 2, w.Walking, depth); return; }
        // Writes standing: a notebook, now and then a seal.
        double t = Rooms.Now; int frame = w.Walking ? w.Facing switch { 2 => 0, 1 => 4, 0 => 8, _ => 12 } + (int)(t * 6) % 4 : t % 11 > 9.4 ? 18 + (t % 11 > 10.2 ? 1 : 0) : 16 + (int)(t * 2.5) % 2;
        b.Draw(Game1.shadowTexture, Game1.GlobalToLocal(Game1.viewport, w.Feet + new Vector2(32, -6)), Game1.shadowTexture.Bounds, Color.White, 0f, Game1.shadowTexture.Bounds.Center.ToVector2(), 4f, SpriteEffects.None, depth - 1e-5f);
        b.Draw(this.walk, Game1.GlobalToLocal(Game1.viewport, w.Feet - new Vector2(0, 128)), new Rectangle(frame % 4 * 16, frame / 4 * 32, 16, 32), Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, depth);
    }

    /// <summary>Paper tape, count pieces of two cells each. A plain stripe until there's an artist's drawing.</summary>
    public void Tape(SpriteBatch b, Vector2 at, int count, float depth)
    {
        this.Load(); for (int i = 0; i < count; i++)
        {
            var spot = Game1.GlobalToLocal(Game1.viewport, at + new Vector2(i * 128, 0)); if (this.tape != null) { b.Draw(this.tape, spot, null, Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, depth); continue; }
            void Bar(int x, int y, int w, int h, Color c, float d) => b.Draw(Game1.staminaRect, spot + new Vector2(x, y) * 4f, null, c, 0f, Vector2.Zero, new Vector2(w, h) * 4f, SpriteEffects.None, d);
            Bar(0, 4, 32, 7, new Color(90, 60, 50), depth); Bar(0, 5, 32, 5, new Color(250, 240, 214), depth + 1e-6f); for (int x = 2; x < 32; x += 8) Bar(x, 5, 4, 5, new Color(200, 60, 50), depth + 2e-6f);
        }
    }

    public bool Talk(Vector2 tile)
    {
        if (this.Where is not { } w || !new Rectangle((int)w.Feet.X, (int)w.Feet.Y - 128, 64, 128).Contains((tile * 64f + new Vector2(32)).ToPoint())) return false;
        string text = T.Get($"inspector.yard.{Game1.random.Next(6)}"); this.Load(); if (this.face is null) { Game1.drawObjectDialogue(text); return true; }
        // A speaker only for the portrait window: we don't add it to any location.
        const string name = "ValleyExchange_Inspector"; Game1.npcDialogues ??= new(); Game1.npcDialogues[name] = new Stack<Dialogue>();
        People.Say(new NPC { Name = name, Portrait = this.face, displayName = T.Get("inspector.name") }, text); return true;
    }
}
