// Two games on one network: host (Host… parts) and guest (Guest…) run in separate processes and sync through files in the run folder.
using System; using System.Collections.Generic; using System.IO; using System.Linq;
using Microsoft.Xna.Framework; using StardewModdingAPI; using StardewValley; using StardewValley.Menus; using StardewValley.Network;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    static Multiplayer Net => (Multiplayer)typeof(Game1).GetField("multiplayer", Any)!.GetValue(null)!;
    static string Mark(string name) => Path.Combine(Out, $"mark-{Environment.GetEnvironmentVariable("GROUP")}-{name}");
    static readonly int Port = int.TryParse(Environment.GetEnvironmentVariable("PORT"), out int port) ? port : 24642;
    /// Own port so pairs don't get in each other's way; for the host, the guest's address is written in full.
    static void MovePort() => new HarmonyLib.Harmony("harness.port").Patch(System.Reflection.Assembly.Load("Lidgren.Network").GetType("Lidgren.Network.NetPeerConfiguration")!.GetProperty("Port")!.GetSetMethod(), new HarmonyLib.HarmonyMethod(typeof(ModEntry).GetMethod("SetPort", Any)));
    static void SetPort(ref int value) { if (value == 24642) value = Port; }
    static void Tell(string name, string text = "") => File.WriteAllText(Mark(name), text);
    /// Waits for a signal from the second game.
    IEnumerable<int> Hear(string name, int seconds = 90) { for (int i = 0; i < seconds * 6; i++) { if (File.Exists(Mark(name))) yield break; yield return 10; } throw new Exception("не дождались знака " + name); }

    /// Host: a new farm with cabins, a LAN server, waits for guests.
    IEnumerable<int> Hosting(int guests = 1, bool separate = false)
    {
        Game1.startingCabins = guests; Game1.cabinsSeparate = false; foreach (int w in this.Start()) yield return w;
        Game1.player.team.useSeparateWallets.Value = separate;
        MovePort(); Game1.options.enableServer = true; Game1.multiplayerMode = 2; Net.StartServer(); Tell("server"); for (int i = 0; i < 600 && Game1.otherFarmers.Count < guests; i++) yield return 10;
        this.Check("guests joined", Game1.otherFarmers.Count == guests, $"{Game1.otherFarmers.Count} of {guests}");
    }

    IEnumerable<int> Joining(string name = "Гость")
    {
        while (this.tick < 90 || Game1.activeClickableMenu is not TitleMenu) yield return 5; LocalizedContentManager.CurrentLanguageCode = LocalizedContentManager.LanguageCode.ru;
        foreach (int w in this.Hear("server", 120)) yield return w;
        var menu = new FarmhandMenu(Net.InitClient(new LidgrenClient("127.0.0.1:" + Port))); TitleMenu.subMenu = menu; for (int i = 0; i < 400 && menu.MenuSlots.Count == 0; i++) yield return 5;
        this.Check("the host is found", menu.MenuSlots.Count > 0, $"slots {menu.MenuSlots.Count}"); menu.MenuSlots[0].Activate(); yield return 30;
        // The game shows the character creation screen already in someone else's world.
        for (int i = 0; i < 600 && (!Context.IsWorldReady || Game1.activeClickableMenu is CharacterCustomization || !Game1.player.isCustomized.Value); i++)
        {
            if (Game1.activeClickableMenu is CharacterCustomization c) { Game1.player.Name = name; Game1.player.favoriteThing.Value = "Рынок"; typeof(CharacterCustomization).GetField("nameBox", Any)?.GetValue(c)?.GetType().GetProperty("Text")!.SetValue(typeof(CharacterCustomization).GetField("nameBox", Any)!.GetValue(c), name); ((StardewValley.Menus.TextBox)typeof(CharacterCustomization).GetField("favThingBox", Any)!.GetValue(c)!).Text = "Рынок"; typeof(CharacterCustomization).GetMethod("optionButtonClick", Any)!.Invoke(c, new object[] { "OK" }); }
            yield return 5;
        }
        this.Check("the guest is in the world", Context.IsWorldReady && !Context.IsMainPlayer, $"{Game1.currentLocation?.NameOrUniqueName}"); foreach (int w in this.Calm()) yield return w;
    }

    /// Checking the method: will our monster reach the guest by itself, through the game's own means.
    IEnumerable<int> HostSend()
    {
        foreach (int w in this.Hosting()) yield return w; foreach (int w in this.Hear("guest-farm")) yield return w; var farm = Game1.getFarm(); var probe = new Probe(new Vector2(70, 20)); farm.characters.Add(probe); probe.Health = 500; Tell("probe"); foreach (int w in this.Hear("probe-hit")) yield return w; yield return 60;
        this.Check("the host sees the guest's hit", probe.Health == 460, $"health {probe.Health}"); this.Check("the host drives the monster even when not nearby", probe.Ticks > 60, $"frames {probe.Ticks}, host in {Game1.currentLocation.Name}"); farm.characters.Remove(probe); Tell("host-done"); foreach (int w in this.Hear("guest-done")) yield return w;
    }
    IEnumerable<int> GuestSend()
    {
        foreach (int w in this.Joining()) yield return w; Game1.warpFarmer("Farm", 70, 24, 0); while (Game1.currentLocation.Name != "Farm" || Game1.fadeToBlack) yield return 5; Tell("guest-farm"); foreach (int w in this.Hear("probe")) yield return w; Probe? p = null; for (int i = 0; i < 60 && p is null; i++) { p = Game1.currentLocation.characters.OfType<Probe>().FirstOrDefault(); yield return 5; }
        this.Check("the monster arrived as its own class", p != null, string.Join(", ", Game1.currentLocation.characters.Select(c => c.GetType().Name))); if (p is null) { Tell("probe-hit"); yield break; } this.Check("health arrived", p.Health == 500, $"{p.Health}"); int from = p.Ticks; yield return 60; this.Check("it doesn't drive itself on the guest", p.Ticks == from, $"frames {p.Ticks - from}"); p.takeDamage(40, 0, 0, false, 0, Game1.player); Tell("probe-hit"); foreach (int w in this.Hear("host-done")) yield return w; yield return 30;
        this.Check("the guest sees the host's cleanup", !Game1.currentLocation.characters.OfType<Probe>().Any()); Tell("guest-done");
    }
    IEnumerable<int> HostMeet() { foreach (int w in this.Hosting()) yield return w; foreach (int w in this.Hear("guest-done")) yield return w; this.shot = "net-host"; yield return 10; Tell("host-done"); }
    IEnumerable<int> GuestMeet() { foreach (int w in this.Joining()) yield return w; this.shot = "net-guest"; yield return 10; Tell("guest-done"); foreach (int w in this.Hear("host-done")) yield return w; }
}

/// A trial monster from another assembly: to check network transfer.
public sealed class Probe : StardewValley.Monsters.Monster
{
    public int Ticks; public Probe() { } public Probe(Vector2 tile) : base("Green Slime", tile * 64) { this.missChance.Value = 0; this.resilience.Value = 0; }
    public override void behaviorAtGameTick(GameTime time) => this.Ticks++; public override void MovePosition(GameTime time, xTile.Dimensions.Rectangle v, GameLocation l) { }
    public override int takeDamage(int damage, int x, int y, bool bomb, double precision, Farmer who) { this.Health -= damage; return damage; }
}
