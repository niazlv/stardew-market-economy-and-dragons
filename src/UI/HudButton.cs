using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using ValleyExchange.Core;

namespace ValleyExchange.UI;

/// <summary>The exchange button under the clock: the bars show the market mood over the week, the dot means fresh news or an order.</summary>
internal static class HudButton
{
    public static Rectangle Bounds => new((int)Game1.dayTimeMoneyBox.position.X + 148, (int)Game1.dayTimeMoneyBox.position.Y + 240, 48, 48);

    public static void Draw(SpriteBatch b, Market market)
    {
        if (Game1.eventUp || Game1.farmEvent != null || !Game1.displayHUD) return;
        var r = Bounds; bool hover = r.Contains(Game1.getMouseX(true), Game1.getMouseY(true));
        var raid = market.NextRaid is { Firm: null } next ? next : null; int left = raid is null ? 0 : raid.Day - market.State.Day; bool alarm = market.RaidTonight != null && Game1.timeOfDay >= 1800 && Game1.currentGameTime.TotalGameTime.TotalSeconds % 1 < .5;
        Ui.Button(b, r, alarm ? new Color(255, 120, 90) : hover ? Color.White : new Color(255, 240, 215));
        int[] bars = { 9, 15, 12, 21 }; for (int i = 0; i < bars.Length; i++) Ui.Fill(b, r.X + 11 + i * 7, r.Bottom - 12 - bars[i], 5, bars[i], i == 3 ? Ui.Up : Ui.Gold);
        var s = market.State; bool fresh = s.Events.Any(e => e.Start == s.Day) || market.Me.Contracts.Any(c => c.Accepted && c.Due - s.Day <= 1);
        if (fresh) { Ui.Fill(b, r.Right - 14, r.Y + 2, 12, 12, Ui.Ink); Ui.Fill(b, r.Right - 12, r.Y + 4, 8, 8, new Color(240, 70, 50)); }
        if (raid != null)
        {   // Countdown of days to the raid; on the day itself, an exclamation mark.
            string text = left > 0 ? $"{left}" : "!"; int w = Math.Max(24, (int)(Ui.Size(text).X * .8f) + 12); var badge = new Rectangle(r.X - 10, r.Bottom - 18, w, 26); Ui.Fill(b, badge, Ui.Ink); badge.Inflate(-2, -2); Ui.Fill(b, badge, left <= 1 ? new Color(240, 70, 50) : new Color(250, 200, 90)); if (left > 0) Ui.Center(b, text, badge.Center.X, badge.Y, left <= 1 ? Color.White : Ui.Ink, scale: .8f); else { Ui.Fill(b, badge.Center.X - 2, badge.Y + 4, 4, 9, Color.White); Ui.Fill(b, badge.Center.X - 2, badge.Bottom - 7, 4, 4, Color.White); } // The font's "!" is thinner than a hair.
        }
        if (hover) IClickableMenu.drawHoverText(b, Ui.Safe(Ui.Small, raid is null ? T.Get("hud.button") : $"{T.Get("hud.button")}\n{(left > 0 ? T.Get("hud.raid.soon", new { days = T.Days(left) }) : T.Get("hud.raid.tonight"))}"), Ui.Small);
    }
}
