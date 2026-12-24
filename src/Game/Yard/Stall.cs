using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;
using ValleyExchange.Saga;

namespace ValleyExchange.Courtyard;

/// <summary>A close one's stall: grows along with their business. Facades draws the stall itself, here it's whose business to show, the owner and the talk.</summary>
internal sealed class Stall
{
    private readonly ModEntry mod; public Stall(ModEntry mod) => this.mod = mod;
    private Market? Market => this.mod.Exchange?.Market;
    private static readonly int[] Free = Array.Empty<int>();

    /// <summary>Awning color and goods: the first icon also goes on the sign.</summary>
    private static readonly Dictionary<string, (Color Tint, int[] Goods)> Kinds = new()
    {
        ["florist"] = (new(232, 88, 130), new[] { 591, 595, 597, 376, 593 }), ["gallery"] = (new(120, 90, 190), new[] { 106, 100, 103, 113, 104 }), ["books"] = (new(60, 110, 170), new[] { 102, 79, 102, 842, 102 }), ["tailor"] = (new(200, 70, 160), new[] { 428, 440, 428, 440, 428 }),
        ["clinic"] = (new(60, 160, 150), new[] { 349, 351, 773, 349, 351 }), ["gadgets"] = (new(90, 120, 140), new[] { 787, 122, 112, 787, 338 }), ["school"] = (new(224, 160, 50), new[] { 102, 79, 102, 79, 102 }), ["band"] = (new(200, 60, 60), new[] { 123, 119, 108, 464, 463 }),
        ["studio"] = (new(70, 70, 110), new[] { 108, 787, 108, 464, 787 }), ["poultry"] = (new(222, 150, 70), new[] { 176, 180, 174, 182, 178 }), ["gym"] = (new(80, 170, 70), new[] { 403, 351, 253, 78, 403 }), ["caves"] = (new(110, 80, 60), new[] { 66, 60, 64, 68, 70 }),
        ["shadow"] = (new(70, 50, 100), new[] { 305, 769, 768, 305, 769 }), ["bees"] = (new(240, 180, 40), new[] { 340, 340, 340, 340, 340 }), ["fishstand"] = (new(60, 140, 210), new[] { 128, 130, 145, 136, 131 }), ["tearoom"] = (new(110, 160, 90), new[] { 614, 223, 222, 614, 221 }),
        ["antiques"] = (new(150, 110, 60), new[] { 124, 121, 100, 117, 126 }),
    };

    /// <summary>Whose business is on display: the spouse first, then the biggest, and if all have closed, for another month whatever stands boarded up.</summary>
    private Shop? Shown => this.Market is { } m ? m.Family.Shops.Where(s => s.Level >= 0 || m.State.Day - s.Day < 28).OrderByDescending(s => s.Level >= 0).ThenByDescending(s => s.Owner == m.Family.Spouse).ThenByDescending(s => s.Level).ThenBy(s => s.Opened).FirstOrDefault() : null;

    /// <summary>Drawing levels: 0 is vacant, 1 is being prepared, 2–4 are sizes, 5 is a clearance sale, 6 is boarded up.</summary>
    public Look Look()
    {
        if (this.Shown is not { } s) return new(0, Harm.None, false, Free); var (tint, goods) = Kinds.GetValueOrDefault(s.Kind, (new Color(216, 67, 58), new[] { 434, 434, 434, 434, 434 }));
        return new(s.Level < 0 ? 6 : s.Level == 0 ? 1 : s.RedDays > 0 ? 5 : s.Level + 1, Harm.None, false, goods, tint);
    }

    /// <summary>The owner behind the stall by day; if the real one is here right now, we don't draw a second.</summary>
    private NPC? Keeper => this.Shown is { Level: > 0 } s && Game1.timeOfDay is >= 1000 and < 1700 && !Utility.isFestivalDay() && Game1.getCharacterFromName(s.Owner) is { } npc && npc.currentLocation != Game1.currentLocation ? npc : null;

    public void Draw(SpriteBatch b)
    {
        if (this.Keeper is not { } npc) return; double t = Game1.currentGameTime.TotalGameTime.TotalSeconds; int look = ((int)(t / 3.5) % 6) switch { 2 => 1, 4 => 3, _ => 2 };
        // Depth is behind the front tiles of the stall: the owner stands between the counter and the awning.
        People.Draw(b, npc, new Vector2((Yard.Stall.X + 1) * 64, (Yard.Stall.Y + 3) * 64 + 12), look, 32, (Yard.Stall.Y * 64 - 16) / 10000f);
    }

    public bool Talk()
    {
        var m = this.Market!; if (this.Shown is not { } s) { Game1.drawObjectDialogue(T.Get("yard.stall.free")); return true; }
        string name = NPC.GetDisplayName(s.Owner), shop = T.Get($"shop.{s.Kind}.name"); object tokens = new { name, shop, day = T.Date(s.Day) };
        if (s.Level < 0) Game1.drawObjectDialogue(T.Get("yard.stall.closed", tokens));
        else if (s.Level == 0) Game1.drawObjectDialogue(T.Get("yard.stall.soon", tokens));
        else if (this.Keeper is not { } npc) Game1.drawObjectDialogue(T.Get("yard.stall.away", tokens));
        else People.Say(npc, T.Get($"yard.stall.{(s.RedDays > 0 ? "crisis" : m.Fed(s) ? "fed" : s.Focus)}.{m.State.Day % 2}", tokens));
        return true;
    }

    /// <summary>Shared board: all close ones' businesses, one line each, then the "Family" tab.</summary>
    public bool ReadBoard()
    {
        var shops = this.Market!.Family.Shops.Where(s => s.Level >= 0).ToList();
        string Line(Shop s) => T.Get(s.Level == 0 ? "yard.board.soon" : s.RedDays > 0 ? "yard.board.crisis" : "yard.board.open", new { shop = T.Get($"shop.{s.Kind}.name"), name = NPC.GetDisplayName(s.Owner), day = T.Date(s.Day), n = s.Level });
        // The window fits a heading and four lines, the other businesses go on the next pages.
        if (shops.Count == 0) Game1.drawObjectDialogue(T.Get("yard.board.empty")); else Game1.drawObjectDialogue(shops.Select(Line).Chunk(4).Select(page => T.Get("yard.board") + "^" + string.Join("^", page)).ToList());
        this.mod.OpenLater(Tab.Family); return true;
    }
}

/// <summary>Villagers on show: we draw them as a sprite, while the villager lives their own life and doesn't know.</summary>
internal static class People
{
    /// <summary>Column of the first foot on the sheet by facing: up, right, down, left.</summary>
    private static readonly int[] Row = { 2, 1, 0, 3 };

    /// <param name="feet">Bottom left corner of the sprite in the world, if it stood at full height.</param>
    /// <param name="shown">How many top rows of the sprite are visible: seated ones have their legs under the table.</param>
    public static void Draw(SpriteBatch b, NPC npc, Vector2 feet, int facing, int shown, float depth, float step = 0)
    {
        if (npc.Sprite?.Texture is not { } sheet) return; int w = npc.Sprite.SpriteWidth, h = npc.Sprite.SpriteHeight, frame = step > 0 ? (int)(step * 6) % 4 : 0; shown = Math.Min(shown, h);
        var from = new Rectangle(frame * w, Row[facing] * h, w, shown); if (from.Bottom > sheet.Height) from.Y = 0;
        b.Draw(sheet, Game1.GlobalToLocal(Game1.viewport, feet - new Vector2((w - 16) * 2, h * 4)), from, Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, depth);
    }

    public static void Say(NPC npc, string text) => Game1.DrawDialogue(new Dialogue(npc, null, text));
}
