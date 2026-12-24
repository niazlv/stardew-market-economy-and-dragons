using System;

namespace ValleyExchange.Core;

/// <summary>Where the deal money goes: charge the first number of the answer, credit it (the second number is how much of it is profit) or add it with its sign.</summary>
public enum Flow { None, Pay, Earn, Delta }

/// <summary>A market method the player can call from the screen, also over the network. The ledger moves money based on the answer, not the screen.
/// The ledger fills in the wallet parameter itself. Arguments are only numbers, strings and enums: they travel as a message.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DealAttribute : Attribute { public Flow Money { get; } public DealAttribute(Flow money = Flow.None) { this.Money = money; } }
