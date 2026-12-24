using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyExchange.Core;

namespace ValleyExchange.Courtyard;

/// <summary>Depot: the shelves hold the same as the exchange's list, and just as much space is taken.</summary>
internal sealed class DepotRoom
{
    private const int PerRack = 9;
    private readonly Rooms rooms; public DepotRoom(Rooms rooms) => this.rooms = rooms;
    private string[] slots = Array.Empty<string>(); private string stamp = ""; private int next;

    /// <summary>Shelf layout: each good gets slots by its share, but at least one.</summary>
    private string[] Slots()
    {
        if (Game1.ticks < this.next) return this.slots; this.next = Game1.ticks + 20; // Three times a second is enough.
        var m = this.rooms.Market; var depot = m.Me.Depot; int total = this.rooms.Plan("depot").Racks.Length * PerRack; string now = $"{total}|{m.DepotSize}|{string.Join(",", depot.Select(l => $"{l.Key}:{l.Value.Count}"))}"; if (now == this.stamp) return this.slots;
        this.stamp = now; double per = Math.Max(1, m.DepotSize) / (double)total; var list = new List<string>();
        var shares = depot.Where(l => l.Value.Count > 0).Select(l => (Id: l.Key, Cells: Math.Max(1, (int)Math.Round(l.Value.Count / per)))).OrderByDescending(l => l.Cells).ThenBy(l => l.Id, StringComparer.Ordinal).ToList();
        foreach (var (id, cells) in shares) list.AddRange(Enumerable.Repeat(id, Math.Min(cells, total - list.Count)));
        return this.slots = list.ToArray();
    }

    public void Draw(SpriteBatch b)
    {
        var plan = this.rooms.Plan("depot"); var slots = this.Slots(); var look = this.rooms.Looks["depot"];
        for (int r = 0; r < plan.Racks.Length; r++)
        {
            var at = new Vector2(plan.Racks[r].X * 64, (plan.Racks[r].Y + 1) * 64 - 240); float depth = ((plan.Racks[r].Y + 1) * 64 - 12) / 10000f; this.rooms.Prop(b, "rack", at, depth);
            for (int i = 0; i < PerRack && r * PerRack + i < slots.Length; i++) Rooms.Item(b, slots[r * PerRack + i], at + new Vector2(3 + i % 3 * 13, 4 + i / 3 * 18) * 4f, depth + 1e-5f * (1 + i % 3));
        }
        if (look.Harm != Harm.None) this.rooms.Prop(b, look.Harm == Harm.Fire ? "soot" : "frost", new Vector2(64, 64), .9f, Color.White * .6f, new Rectangle(0, 0, (Game1.currentLocation.Map.Layers[0].LayerWidth - 2) * 16, 96));
        if (Game1.timeOfDay is >= 700 and < 2000) { var row = plan.Racks.Where(p => p.Y == plan.Racks[0].Y).Select(p => new Vector2(p.X * 64 + 64, (p.Y + 2) * 64)).ToList(); var (feet, facing, walking) = Crew.Round(row, 3); Crew.Draw(b, "clerk", feet, facing, walking, (feet.Y - 4) / 10000f); }
    }

    public bool Read(int rack)
    {
        var m = this.rooms.Market; var here = this.Slots().Skip(rack * PerRack).Take(PerRack).Distinct().ToList(); string used = T.Get("yard.rack.used", new { n = T.Num(m.DepotUsed), size = T.Num(m.DepotSize) });
        Game1.drawObjectDialogue((here.Count == 0 ? T.Get("yard.rack.empty") : string.Join(", ", here.Take(6).Select(id => $"{T.Good(id)}: {T.Num(m.Me.Depot[id].Count)}")) + ".") + "^" + used); return true;
    }
}
