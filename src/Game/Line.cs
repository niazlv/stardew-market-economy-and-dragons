using System;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyExchange;

/// <summary>A morning line that stays longer than usual. The game inflates the icon more the longer the line has to live, so we cut the duration while drawing.</summary>
internal sealed class Line : HUDMessage
{
    public Line(string text, int icon, int seconds = 7) : base(text, icon) { this.timeLeft = seconds * 1000; }
    public override void draw(SpriteBatch b, int i, ref int heightUsed) { float left = this.timeLeft; this.timeLeft = Math.Min(left, 3000); base.draw(b, i, ref heightUsed); this.timeLeft = left; }
}
