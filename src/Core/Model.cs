using System;
using System.Collections.Generic;

namespace ValleyExchange.Core;

/// <summary>Market industries. The order matches the filter buttons on the exchange screen.</summary>
public enum Sector { Vegetables, Fruit, Flowers, Forage, Animal, Artisan, Fish, Minerals, Materials, Cooking, Monster }

/// <summary>Immutable description of a good. Built from game data when a save loads.</summary>
public sealed class GoodDef
{
    public string Id = "";
    public int BasePrice;
    public Sector Sector;
    /// <summary>Bit mask of growing seasons (1 spring, 2 summer, 4 fall, 8 winter); 0 means the good isn't seasonal.</summary>
    public int Seasons;
    /// <summary>How many days it takes rivals to ramp output up or down.</summary>
    public int Lag = 6;
    /// <summary>Raw material: a specific good or a whole industry. Expensive raw material squeezes processing output.</summary>
    public string? InputGood;
    public Sector? InputSector;
    /// <summary>The real price depends on the ingredient inside (dried fruit, smoked fish), this holds a typical one.
    /// Such a good can't be moved between depot and bag: the prices won't match.</summary>
    public bool Flavored;
}

public sealed class GoodState
{
    /// <summary>Surplus in the market's warehouses, in days of normal demand. Negative is a shortage.</summary>
    public double Stock;
    /// <summary>Buyers' mood (logarithm), a slow random walk.</summary>
    public double Mood;
    /// <summary>Logarithm of the price rivals plan their output for; lags behind the market.</summary>
    public double Plan;
    /// <summary>Instant price adjustment for today (demand, events, noise).</summary>
    public double Bias;
    /// <summary>Smoothed player sales, in days of normal demand per day.</summary>
    public double PlayerFlow;
    /// <summary>Sold by the player today, in the same measure.</summary>
    public double SoldToday;
    /// <summary>Prices by day, in percent of the base price.</summary>
    public List<int> History = new();
}

public enum FirmPolicy { Normal, Restrict, Expand }

public sealed class FirmDef
{
    public string Id = "";
    public double InitialCap;
    /// <summary>How sharply a company changes output following the price.</summary>
    public double Reaction = 0.8;
    public Dictionary<Sector, double> Weights = new();
}

public sealed class FirmState
{
    public double SharePrice;
    public double ProfitEma;
    public double SeasonProfit;
    public int Owned;
    public double Spent;
    public FirmPolicy Policy;
    public List<int> History = new();
}

public sealed class ActiveEvent
{
    public int Id;
    public string Kind = "";
    public string? Good;
    public Sector? Sector;
    /// <summary>One company's calamity: its output is multiplied by Supply, the others aren't affected.</summary>
    public string? Firm;
    public double Demand = 1;
    public double Supply = 1;
    public int Start;
    public int End;
}

public sealed class Contract
{
    public int Id;
    public string Buyer = "";
    public string Good = "";
    public int Quantity;
    public int Delivered;
    public int MinQuality;
    /// <summary>Locked price, as a share of the base price.</summary>
    public double Factor;
    public int OfferEnd;
    /// <summary>Term in days after signing.</summary>
    public int Term;
    /// <summary>Delivery day; -1 until signed.</summary>
    public int Due = -1;
    public bool Accepted => this.Due >= 0;
    public int Left => this.Quantity - this.Delivered;
}

public sealed class Campaign
{
    public Sector Sector;
    public int Tier;
    public int End;
}

public sealed class PlayerState
{
    /// <summary>Brand reputation, 0–100.</summary>
    public double Brand;
    /// <summary>Open sales markets, 0–4.</summary>
    public int Level;
    public double RevenueToday;
    public double RevenueTotal;
    public List<int> RevenueHistory = new();
    public Dictionary<string, double> RevenueByGood = new();
    public int ContractsDone;
    public int ContractsFailed;
    public List<Contract> Contracts = new();
    public List<Campaign> Ads = new();
    public int LastPriceWar = -999;

    // Depot and own production.
    public int DepotLevel;
    public Dictionary<string, DepotLot> Depot = new();
    /// <summary>Goods not in the game right now: their mod is disabled.</summary>
    public Dictionary<string, DepotLot> Stranded = new();
    public List<PlantState> Plants = new();
    public DinerState Diner = new();
    /// <summary>Profit from workshops, restaurant and resale, today and by day.</summary>
    public double BusinessToday;
    public List<int> BusinessHistory = new();

    // Club.
    public List<string> VentureOffers = new();
    public List<Venture> Ventures = new();
    public List<Tipoff> Tips = new();
    public AuctionState? Auction;
    public Dictionary<string, int> LastUsed = new();

    /// <summary>Shares and sales: only in guests' companies, for the main one they're in the shared counters.</summary>
    public Dictionary<string, Stake> Stakes = new();
    public Dictionary<string, double> Flow = new(), Sold = new();

    /// <summary>The story is shared and lives in the main company; the others only keep their own here: damage, insurance, chronicle.</summary>
    public SagaState Saga = new();
    public FamilyState Family = new();
    public TaxState Tax = new();
}

public sealed class DepotLot
{
    public int Count;
    /// <summary>How many of them the player brought in: those can be taken for free.</summary>
    public int Own;
    /// <summary>What was paid for the bought part.</summary>
    public double Cost;
}

public sealed class PlantState
{
    public string Id = "";
    public int Level;
    public int Line;
    public bool Paused;
    /// <summary>Take raw materials only from the depot, don't buy more on the market.</summary>
    public bool DepotOnly;
    /// <summary>Store the output instead of selling it.</summary>
    public bool Store;
    public double Total;
    public int LastMade;
    public List<int> History = new();
}

public sealed class DinerState
{
    public int Level;
    public double Popularity = 20;
    public Dictionary<string, int> Menu = new();
    /// <summary>Day when a dish taken off the menu becomes new again.</summary>
    public Dictionary<string, int> Rest = new();
    public string Craving = "soup";
    public double Rating;
    public int Guests;
    public double Total;
    public Dictionary<string, int> Orders = new();
    public List<int> History = new();
    public List<Review> Reviews = new();
}

public sealed class Review { public string Who = ""; public string Dish = ""; public int Stars; public int Day; public int Text; }

public sealed class Venture
{
    public string Id = "";
    public int Stake;
    public int Start;
    public int End;
    /// <summary>0 is still running, 1 is failure, 2 is meh, 3 is success.</summary>
    public int Outcome;
    public int Payout;
}

/// <summary>Tip from the man in the cloak: news that may or may not happen.</summary>
public sealed class Tipoff { public ActiveEvent Event = new(); public int Day; public bool True; }

public sealed class AuctionState { public int Day; public List<AuctionLot> Lots = new(); }

public sealed class AuctionLot
{
    public string Item = "";
    public int Count = 1;
    public int Value;
    public int Price;
    /// <summary>"player" or a rival.</summary>
    public string Leader = "";
    public Dictionary<string, int> Limits = new();
    public List<string> Out = new();
    public int Moves;
    public bool Done;
    public string Said = "";
    public string Speaker = "";
}

/// <summary>Everything that changes and goes into the save.</summary>
public sealed class MarketState
{
    public int Version = 1;
    public int Seed;
    public int Day;
    public int NextId = 1;
    public Dictionary<string, GoodState> Goods = new();
    public Dictionary<string, FirmState> Firms = new();
    public List<ActiveEvent> Events = new();
    public List<ActiveEvent> Archive = new();
    /// <summary>Main company: the farm host's, or everyone's with a shared wallet.</summary>
    public PlayerState Player = new();
    /// <summary>Guests' companies with separate wallets and guests' families, by player number.</summary>
    public Dictionary<long, PlayerState> Partners = new();
    public Dictionary<long, FamilyState> Kin = new();
    /// <summary>How many guests played this morning: market depth depends on it.</summary>
    public int Guests;
    /// <summary>Companies' money as of the last morning: neighbors use it to see who's worth what.</summary>
    public Dictionary<long, int> Purses = new();
    public BoardState Board = new();
}

/// <summary>A guest's share block. For the main company it sits in FirmState itself, like in old saves.</summary>
public sealed class Stake { public int Owned; public double Spent; }

public sealed class MarketSettings
{
    /// <summary>Market depth: the bigger it is, the less prices drop from player sales.</summary>
    public double Depth = 1;
    /// <summary>Range of random swings.</summary>
    public double Volatility = 1;
    public bool Events = true;
    /// <summary>How often bosses and small calamities come: 0 is never, 1 is as designed.</summary>
    public double Threats;
    /// <summary>Taxes, audits and tip-offs.</summary>
    public bool Taxes;
    /// <summary>Whether reporting other players to the tax office is allowed.</summary>
    public bool Grudges = true;
}

/// <summary>What happened overnight; the game shows it to the player and moves the money.</summary>
public sealed class DayReport
{
    public List<ActiveEvent> NewEvents = new();
    public List<(string Firm, int Amount)> Dividends = new();
    public List<(Contract Contract, int Penalty)> Failed = new();
    public List<Contract> DueSoon = new();
    public List<Contract> NewOffers = new();
    public List<Venture> Ventures = new();
    public bool Auction;
    /// <summary>What happened in the story overnight, the raid result and letters due to go into the mailbox.</summary>
    public List<Chronicle> Saga = new();
    public RaidResult? Raid;
    public List<string> Letters = new();
    /// <summary>Defense upkeep and insurance premium.</summary>
    public int Upkeep;
    /// <summary>What the spouse and friends did: help around the house and news of their businesses.</summary>
    public List<FamilyNote> Family = new();
    /// <summary>Profit of workshops and restaurant; can be negative.</summary>
    public int Business;
    /// <summary>Part of Money that isn't income but a return: what the raw materials taken from the depot had cost.</summary>
    public int Returned;
    public int Money;
    /// <summary>The same report for another person of the same company: the money is already in the shared wallet, but the family is their own.</summary>
    public DayReport For(List<FamilyNote> family) { var copy = (DayReport)this.MemberwiseClone(); copy.Family = family; return copy; }
}
