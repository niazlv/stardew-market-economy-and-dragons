using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace ValleyExchange.Net;

/// <summary>Mail between players: mod messages by topic. Single player uses the same calls, there's just nobody to send to.</summary>
internal sealed class Link
{
    private readonly ModEntry mod; private readonly Dictionary<string, Action<long, ModMessageReceivedEventArgs>> topics = new();
    private readonly HashSet<long> warned = new();
    /// <summary>A player connected and has our mod; a player left.</summary>
    public event Action<long>? Joined, Left;

    public Link(ModEntry mod)
    {
        this.mod = mod; var on = mod.Helper.Events.Multiplayer;
        on.ModMessageReceived += (_, e) => { if (Context.ScreenId == 0 && e.FromModID == mod.ModManifest.UniqueID && this.topics.TryGetValue(e.Type, out var act)) act(e.FromPlayerID, e); };
        on.PeerConnected += (_, e) => { if (Context.ScreenId == 0 && !e.Peer.IsSplitScreen && this.Fits(e.Peer)) this.Joined?.Invoke(e.Peer.PlayerID); };
        on.PeerDisconnected += (_, e) => { if (Context.ScreenId != 0) return; this.warned.Remove(e.Peer.PlayerID); this.Left?.Invoke(e.Peer.PlayerID); };
    }

    /// <summary>Whether this machine runs the market and fights. In single player, always.</summary>
    public static bool Leads => Context.IsMainPlayer;
    public static long Me => Game1.player.UniqueMultiplayerID;
    /// <summary>Whether a guest got this from the host, not from another guest.</summary>
    public static bool FromHost(long from) => !Leads && from == Game1.MasterPlayer.UniqueMultiplayerID;
    /// <summary>The other players online (a second player on the same screen doesn't count).</summary>
    public IEnumerable<IMultiplayerPeer> Peers => this.mod.Helper.Multiplayer.GetConnectedPlayers().Where(p => !p.IsSplitScreen);
    public bool Alone => !this.Peers.Any();
    /// <summary>How many people are playing right now, including this one.</summary>
    public int Crowd => 1 + this.Peers.Count();
    /// <summary>Everyone has our mod at the same version: only then can others' monsters be shown.</summary>
    public bool Ready => this.Peers.All(this.Fits) && !Context.IsSplitScreen;
    private bool Fits(IMultiplayerPeer peer) => peer.GetMod(this.mod.ModManifest.UniqueID)?.Version.Equals(this.mod.ModManifest.Version) == true;

    /// <summary>Whether there's someone in the game who can trade: online and with our mod.</summary>
    public bool Trades(long player) => player == Me || this.Peers.Any(p => p.PlayerID == player && this.Fits(p));

    /// <summary>Which players are locked out of fights because of the mod: name and what's missing. Each is named once.</summary>
    public IEnumerable<(string Name, bool Missing)> Misfits()
    {
        foreach (var peer in this.Peers) if (!this.Fits(peer) && Game1.GetPlayer(peer.PlayerID) is { Name.Length: > 0 } who && this.warned.Add(peer.PlayerID)) yield return (who.Name, peer.GetMod(this.mod.ModManifest.UniqueID) is null);
    }

    public void Hear<T>(string topic, Action<long, T> act) where T : notnull => this.topics[topic] = (from, e) => act(from, e.ReadAs<T>());
    /// <summary>Sends to everyone else or to one.</summary>
    public void Send<T>(string topic, T body, long? to = null)
    {
        if (!this.Alone) this.mod.Helper.Multiplayer.SendMessage(body, topic, new[] { this.mod.ModManifest.UniqueID }, to is { } id ? new[] { id } : null);
    }
}
