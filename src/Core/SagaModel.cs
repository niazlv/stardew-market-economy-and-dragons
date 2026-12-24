using System.Collections.Generic;

namespace ValleyExchange.Core;

/// <summary>What suffers from a calamity: beds, depot and workshops from fire, depot and wallet from thieves, workshops and restaurant from frost.</summary>
public enum Threat { Crops, Fire, Theft, Frost }

/// <summary>The "Dragon's Debt" story: seals, current chapter, defense, insurance, chronicle.</summary>
public sealed class SagaState
{
    /// <summary>Bosses whose part of the contract the player already has.</summary>
    public List<string> Seals = new();
    /// <summary>How the story ended: "", "slain", "buyout" or "partner".</summary>
    public string Ending = "";
    public ArcState? Arc;
    /// <summary>Number of the season for which it's already decided whether there's a chapter.</summary>
    public int DecidedSeason = -1;
    public Dictionary<string, BossRecord> Records = new();

    public Dictionary<string, int> Defense = new();
    /// <summary>Mothballed: doesn't help, doesn't get in the way and costs nothing.</summary>
    public List<string> Off = new();
    public string Insurance = "";
    /// <summary>How many times insurance already paid: the more, the higher the premium. Forgotten over time.</summary>
    public double Claims;

    /// <summary>What is broken and until which day: workshop id or "diner".</summary>
    public Dictionary<string, int> Down = new();
    public int LastCalamity = -99;
    public int CalamitiesThisSeason;
    public List<Chronicle> Chronicle = new();
}

/// <summary>Demand and Finale are from the last chapter: old letters must stay readable after it too.</summary>
public sealed class BossRecord { public int Met; public int Slain; public int Paid; public int Stood; public int Demand; public int Finale; public Hoard Hoard = new(); public Dictionary<long, Hoard> Hoards = new(); }

/// <summary>The loot. A victory returns it to the owner.</summary>
public sealed class Hoard { public int Gold; public Dictionary<string, int> Goods = new(); }

/// <summary>Chapter: about two weeks from omen to reckoning.</summary>
public sealed class ArcState
{
    public string Boss = "";
    public int Start;
    public List<RaidPlan> Raids = new();
    /// <summary>The lair is open from this day until the reckoning.</summary>
    public int LairFrom;
    /// <summary>Tribute demand; 0 means not sent yet.</summary>
    public int Demand;
    public int DemandDay;
    public bool Haggled;
    public bool Redirected;
    /// <summary>Boss health between fights: wounds don't heal at once.</summary>
    public double Health = 1;
    public int Fights;
    public List<string> Edges = new();
    public Hoard Hoard = new();
    /// <summary>Loot taken from guests' companies: each gets their own back.</summary>
    public Dictionary<long, Hoard> Hoards = new();
    /// <summary>Contributions to the shared buyout by company. If not enough is raised, they're returned.</summary>
    public Dictionary<long, int> Chips = new();
}

public sealed class RaidPlan
{
    /// <summary>The raid starts in the evening of this day, and losses are counted the next morning.</summary>
    public int Day;
    public Threat Threat;
    public double Strength;
    public bool Final;
    public bool Decoy;
    /// <summary>Company the raid was redirected to.</summary>
    public string? Firm;
    /// <summary>Share of the raid repelled by the player in person: 0…1. Null means they didn't go out.</summary>
    public double? Fought;
    /// <summary>Share the spouse took on.</summary>
    public double Kin;
    public bool Done;
    /// <summary>What share of the raid was repelled in the end.</summary>
    public double Repelled;
    /// <summary>Whose spouses went out to stand guard.</summary>
    public List<long> Guards = new();
}

/// <summary>What to expect from a raid with the current defense. Shares are of what there is now.</summary>
public sealed record RaidForecast(double Defense, double Strength, double Repelled, double DepotShare, int DepotGold, int Gold, double CropShare, int PlantDays);

public sealed class RaidResult
{
    /// <summary>A boss or a small calamity.</summary>
    public string Source = "";
    public Threat Threat;
    public bool Final;
    public double Repelled;
    /// <summary>Share of outdoor beds that got eaten: applied by the game.</summary>
    public double CropShare;
    /// <summary>Whose spouses stood guard this night: player numbers, 0 is the farm host.</summary>
    public List<long> Guards = new();
    /// <summary>How many beds were actually eaten: written by the game.</summary>
    public int Plots;
    public int GoldLost;
    public int GoodsValue;
    public Dictionary<string, int> Goods = new();
    public int PlantDays;
    public List<string> Broken = new();
    public int Insurance;
    public string? Firm;
    public bool Decoyed;
}

/// <summary>A chronicle line. Text is in i18n under the key chron.{Key}.</summary>
public sealed class Chronicle { public int Day; public string Key = ""; public string Boss = ""; public string Firm = ""; public int Gold; public double Share; public int Days; }
