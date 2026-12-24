using System;
using System.Collections.Generic;

namespace ValleyExchange.Core;

/// <summary>Family and close friends: help around the house and their own businesses.</summary>
public sealed class FamilyState
{
    /// <summary>Internal name of the spouse or roommate; empty means the player lives alone.</summary>
    public string Spouse = "";
    public int Hearts;
    /// <summary>Day they started living together: at first the partner is settling in.</summary>
    public int Since;
    /// <summary>What is entrusted: 0 is nothing, 1 is household and defense, 2 also trading from the depot.</summary>
    public int Trust = 1;
    public int LastHelp = -999;
    public List<Shop> Shops = new();
    /// <summary>When the person will dare to open a business again after closing.</summary>
    public Dictionary<string, int> Rest = new();
    public Dictionary<string, int> Failures = new();
    public List<FamilyNote> Diary = new();
}

/// <summary>A business the villager runs. The player can help, but it isn't their call.</summary>
public sealed class Shop
{
    public string Owner = "";
    public string Kind = "";
    /// <summary>0 is preparing to open, 1–3 is the size, -1 is closed.</summary>
    public int Level;
    /// <summary>Opening day while preparing; closing day if closed.</summary>
    public int Day;
    public int Opened;
    public double Cash;
    /// <summary>How sound the venture is: not shown to the player, guessed from revenue.</summary>
    public double Idea = 1;
    /// <summary>Fame 0–100.</summary>
    public double Fame = 15;
    public double Wave;
    /// <summary>The owner's experience: with each mistake there are fewer of them.</summary>
    public double Skill;
    /// <summary>What the owner bets on: price, quality, thrift.</summary>
    public string Focus = "quality";
    /// <summary>Effect of good or bad advice.</summary>
    public double Boost;
    public int BoostEnd = -1;
    public int SuppliesEnd = -1;
    public int LastHelped = -999;
    /// <summary>How much the player has worn out their welcome with help; fades on its own.</summary>
    public double Care;
    public int RedDays;
    /// <summary>What the player invested and their share of the profit.</summary>
    public int Stake;
    public double Share;
    public int Paid;
    public double WeekProfit;
    public double Total;
    public List<int> History = new();
}

/// <summary>A family diary line. Text is in i18n under the key family.{Key}, the game handles gender.</summary>
public sealed class FamilyNote
{
    public int Day;
    public string Key = "";
    public string Who = "";
    /// <summary>Kind of business, good or workshop in question.</summary>
    public string Kind = "";
    public int Gold;
    public int Count;
    /// <summary>1 is good, 0 is just news, -1 is bad.</summary>
    public int Mood;
}
