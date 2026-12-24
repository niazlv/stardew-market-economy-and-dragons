using Microsoft.Xna.Framework;
using StardewValley;

namespace ValleyExchange.Saga;

/// <summary>Trade Yard: the place where the depot, workshops and restaurant stand. The coordinates are a contract between the map, raids and buildings.</summary>
internal static class Yard
{
    public const string Name = "ValleyExchange_Yard", DepotRoom = "ValleyExchange_Depot", WorksRoom = "ValleyExchange_Works", DinerRoom = "ValleyExchange_Diner";
    /// <summary>Size of the yard map in cells.</summary>
    public static readonly Point Size = new(48, 34);
    /// <summary>Buildings (cells taken by the wall) and the cells in front of their doors.</summary>
    public static readonly Rectangle Depot = new(6, 6, 10, 7), Works = new(19, 5, 11, 8), Diner = new(34, 6, 10, 7);
    public static readonly Point DepotDoor = new(10, 13), WorksDoor = new(24, 13), DinerDoor = new(38, 13);
    /// <summary>The partner's stall (3 cells) and the shared board to its right, in the gap between the workshops and the restaurant.</summary>
    public static readonly Rectangle Stall = new(30, 10, 4, 4);
    /// <summary>An open area for the fight: no walls or trees here.</summary>
    public static readonly Rectangle Open = new(3, 14, 42, 15);
    /// <summary>Exits: west to the bus stop, south and east into the forest (thieves only).</summary>
    public static readonly Point West = new(1, 18), South = new(24, 32), East = new(46, 18);
    /// <summary>The yard location, or null if it doesn't exist yet (stub, map failure).</summary>
    public static GameLocation? Place => Game1.getLocationFromName(Name);
}
