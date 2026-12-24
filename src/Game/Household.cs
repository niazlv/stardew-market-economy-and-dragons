using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using ValleyExchange.Core;
using SObject = StardewValley.Object;

namespace ValleyExchange;

/// <summary>The family in the game world: who the player lives with, help around the farm, gifts and talks. What happens and how well is up to the core (Family.cs).</summary>
internal sealed class Household
{
    /// <summary>Active from the morning: the "Family" tab depends on this too.</summary>
    public static bool Enabled { get; private set; } = true;
    private const string GiftsKey = "ValleyExchange/gifts", ToldKey = "ValleyExchange/told/";
    /// <summary>Seasonal finds and dishes anyone can manage.</summary>
    private static readonly string[][] Finds = { new[] { "16", "18", "20", "22" }, new[] { "396", "398", "402" }, new[] { "404", "406", "408", "410" }, new[] { "412", "414", "416", "418" } };
    private static readonly string[] Dishes = { "194", "195", "196", "199", "210", "211", "216", "224" }, Junk = { "167", "168" };
    private const string Burnt = "382";
    /// <summary>What to mention first when there's a lot of news. The start of the key is compared.</summary>
    private static readonly string[] Weight = { "closed", "crisis", "opened", "plans", "guard", "shrank", "grew", "share", "trade", "slip", "luck", "joined", "helped", "ignored", "repair", "feed", "water", "clear", "cook", "forage", "diner", "word", "turn" };
    /// <summary>This only makes sense to say on the same day.</summary>
    private static readonly string[] Fleeting = { "guard", "feed", "water", "clear", "cook", "forage", "diner", "word", "repair" };

    private readonly ModEntry mod; private readonly Market market; private readonly Exchange exchange;
    /// <summary>Lines waiting for a talk today.</summary>
    private readonly Dictionary<string, Dialogue> lines = new();
    /// <summary>What was brought along with the note: for the icon in the morning line.</summary>
    private readonly Dictionary<FamilyNote, (Item Icon, bool Waits)> brought = new();

    private FamilyState Family => this.market.Family;
    public Household(ModEntry mod, Exchange exchange) { this.mod = mod; this.exchange = exchange; this.market = exchange.Market; }

    // ───── Who's around ─────

    /// <summary>Adult villagers the player is friends with. No list of names: characters from other mods get in by themselves.</summary>
    public static List<(string Name, int Hearts)> Close(int from = 8, Farmer? who = null)
    {
        var p = who ?? Game1.player; string? home = p.getSpouse()?.Name; var list = new Dictionary<string, int>();
        Utility.ForEachVillager(n =>
        {
            if (n.Name != home && n.Age != NPC.child && n.CanSocialize && p.friendshipData.TryGetValue(n.Name, out var f) && !f.IsDivorced() && f.Points >= from * 250) list[n.Name] = f.Points / 250;
            return true;
        });
        return list.OrderByDescending(l => l.Value).ThenBy(l => l.Key, StringComparer.Ordinal).Select(l => (l.Key, l.Value)).ToList();
    }

    /// <summary>Every morning before the day is calculated, and right after loading: the core must know who each player lives with and is friends with.</summary>
    public void Meet()
    {
        Enabled = this.mod.HostRules.Family; this.lines.Clear(); this.brought.Clear();
        if (Net.Link.Leads) foreach (long id in this.market.State.Kin.Keys.ToList().Prepend(Net.Link.Me)) this.market.As<object?>(id, () => { this.Introduce(Game1.GetPlayer(id) ?? Game1.player); return null; });
    }
    /// <summary>Family was switched on or off in the middle of the day.</summary>
    public void Switch() { if (Enabled != this.mod.HostRules.Family) this.Meet(); }
    private void Introduce(Farmer who)
    {
        if (!Enabled) { this.market.SetHousehold("", 0, Array.Empty<(string, int)>()); return; }
        var home = who.getSpouse(); this.market.SetHousehold(home?.Name ?? "", home is null ? 0 : who.getFriendshipHeartLevelForNPC(home.Name), Close(8, who));
    }

    // ───── Morning ─────

    /// <summary>Money from the report is already paid out with the rest; here are the hands-on chores and news lines.</summary>
    public void StartDay(DayReport report)
    {
        if (!Enabled) return; int today = this.market.State.Day;
        foreach (var note in report.Family.Where(n => n.Day == today && FamilyCatalog.Chores.Contains(Job(n.Key))).ToList())
        {
            string was = note.Key; this.Do(note); if (!Net.Link.Leads) this.exchange.Ledger.Tell(nameof(Market.Amend), note.Who, was, note.Key, note.Kind, note.Count);
        }
        if (report.Raid?.Guards.Contains(this.market.MyName) == true && this.Family.Spouse != "") { var note = new FamilyNote { Day = today, Key = "guarded", Who = this.Family.Spouse, Mood = 1 }; report.Family.Add(note); this.exchange.Ledger.Tell(nameof(Market.Jot), note.Who, note.Key, note.Mood); }
        if (this.Family.Spouse == "") this.HandOver();
        if (!this.mod.Config.MorningNews) return;

        // No more than two family lines per morning: the rest is in the journal.
        var says = new List<HUDMessage>();
        foreach (var note in report.Family.Where(n => n.Day == today).OrderBy(n => Rank(n.Key)))
        {
            var line = new Line(Text(note), note.Key is "closed" or "crisis" ? HUDMessage.error_type : note.Mood > 0 ? HUDMessage.achievement_type : HUDMessage.newQuest_type);
            says.Add(line); if (!this.brought.TryGetValue(note, out var gift)) continue;
            line.messageSubject = gift.Icon; line.number = gift.Icon.Stack; if (gift.Waits) says.Add(new Line(T.Get("family.waits", new { who = NameOf(note.Who), good = gift.Icon.DisplayName }), HUDMessage.newQuest_type));
        }
        foreach (var line in says.Take(2)) Game1.addHUDMessage(line);
    }

    private static string Job(string key) => key.EndsWith("-bad") ? key[..^4] : key;
    private static int Rank(string key) { int i = Array.FindIndex(Weight, key.StartsWith); return i < 0 ? Weight.Length : i; }

    // ───── Texts ─────

    public static string NameOf(string who) => Game1.getCharacterFromName(who)?.displayName ?? who;
    /// <summary>A journal line or spoken line. Where gender matters in Russian, the key has .m and .f variants.</summary>
    /// <param name="key">Key without gender; by default, a journal line.</param>
    public static string Text(FamilyNote n, string? key = null)
    {
        key ??= "family." + n.Key; string sex = Game1.getCharacterFromName(n.Who)?.Gender == Gender.Female ? ".f" : ".m"; if (T.Has(key + sex)) key += sex;
        string what = Named(n.Kind); return T.Get(key, new { who = NameOf(n.Who), shop = what, good = what, gold = T.Gold(n.Gold), n = n.Count });
    }
    private static string Named(string kind) => kind == "" ? "" : FamilyCatalog.Shops.Any(s => s.Id == kind) ? T.Get($"shop.{kind}.name") : kind == "diner" ? T.Get("kin.diner") : T.Has($"plant.{kind}.name") ? T.Get($"plant.{kind}.name") : ItemRegistry.Exists("(O)" + kind) ? T.Good(kind) : kind;

    // ───── Help around the farm ─────

    /// <summary>What can't be done today (rain, winter, the game already watered everything) is swapped for something doable: the journal note is fixed along with the chore.</summary>
    private void Do(FamilyNote note)
    {
        bool good = !note.Key.EndsWith("-bad"); string wanted = Job(note.Key); var rng = Utility.CreateDaySaveRandom(48611); var order = FamilyCatalog.Chores.OrderBy(_ => rng.Next()).Prepend(wanted).ToList(); int limit = Math.Max(10, note.Count);
        foreach (string job in order) if (good ? this.Work(job, note, rng, limit) : this.Fumble(job, note, rng)) return;
    }

    private bool Work(string job, FamilyNote note, Random rng, int limit)
    {
        var farm = Game1.getFarm(); note.Key = job; note.Kind = "";
        switch (job)
        {
            case "water":
                note.Count = 0; foreach (var dirt in Dry(farm).Take(limit)) { if (dirt.Pot != null) dirt.Pot.Water(); else dirt.state.Value = 1; note.Count++; }
                if (note.Count > 0) NPC.hasSomeoneWateredCrops = true; return note.Count > 0;
            case "feed":
                note.Count = 0; foreach (var (home, tile) in Hungry(farm)) { if (GameLocation.GetHayFromAnySilo(farm) is not { } hay) break; home.objects.Add(tile, hay); note.Count++; }
                if (note.Count > 0) { NPC.hasSomeoneFedTheAnimals = true; return true; }
                // Nobody to feed or nothing to feed them: the pet's bowl and a couple of minutes of petting.
                if (NPC.hasSomeoneFedThePet || Utility.getAllPets().FirstOrDefault() is not { } pet) return false;
                foreach (var bowl in farm.buildings.OfType<StardewValley.Buildings.PetBowl>()) bowl.watered.Value = true; NPC.hasSomeoneFedThePet = true;
                if (!pet.grantedFriendshipForPet.Value) { pet.grantedFriendshipForPet.Value = true; pet.friendshipTowardFarmer.Value = Math.Min(1000, pet.friendshipTowardFarmer.Value + 12); }
                note.Key = "feed-pet"; note.Kind = pet.displayName; note.Count = 1; return true;
            case "forage": { var finds = Finds[(int)Game1.season]; note.Kind = finds[rng.Next(finds.Length)]; note.Count = 1 + rng.Next(3); this.Give(note, ItemRegistry.Create("(O)" + note.Kind, note.Count)); return true; }
            case "cook": note.Kind = Dishes[rng.Next(Dishes.Length)]; note.Count = 1; this.Give(note, ItemRegistry.Create("(O)" + note.Kind)); return true;
            case "clear":
            {
                var litter = Litter(farm).Take(limit).ToList(); if (litter.Count == 0) return false; int wood = 0, stone = 0, weeds = 0;
                foreach (var (tile, o) in litter) { if (o.IsTwig()) wood++; else if (o.IsWeeds()) weeds++; else stone++; farm.objects.Remove(tile); }
                // What gets cleared isn't lost: wood, stone and fiber go to the player.
                note.Count = litter.Count; this.Give(note, new[] { ("388", wood), ("390", stone), ("771", weeds / 2) }.Where(m => m.Item2 > 0).Select(m => ItemRegistry.Create("(O)" + m.Item1, m.Item2)).ToArray()); return true;
            }
        }
        return false;
    }

    /// <summary>Mishaps are funny and harmless: nothing breaks and nothing is used up.</summary>
    private bool Fumble(string job, FamilyNote note, Random rng)
    {
        var farm = Game1.getFarm(); if (job switch { "water" => !Dry(farm).Any(), "feed" => !Hungry(farm).Any(), "clear" => !Litter(farm).Any(), _ => false }) return false;
        note.Key = job + "-bad"; note.Kind = ""; note.Count = 0; string? junk = job switch { "forage" => Junk[rng.Next(Junk.Length)], "cook" => Burnt, _ => null };
        if (junk != null) { note.Kind = junk; note.Count = 1; this.Give(note, ItemRegistry.Create("(O)" + junk)); }
        return true;
    }

    private static float FromDoor(Farm farm, Vector2 tile) => Vector2.DistanceSquared(tile, farm.GetMainFarmHouseEntry().ToVector2());

    /// <summary>Dry beds and pots, starting from the porch. Empty if it's raining, winter or the game has already sent someone with a watering can.</summary>
    private static List<HoeDirt> Dry(Farm farm) => farm.IsRainingHere() || farm.IsWinterHere() || NPC.hasSomeoneWateredCrops ? new()
        : farm.terrainFeatures.Values.OfType<HoeDirt>().Concat(farm.objects.Values.OfType<IndoorPot>().Select(p => p.hoeDirt.Value)).Where(d => d.needsWatering() && !d.isWatered()).OrderBy(d => FromDoor(farm, d.Tile)).ToList();

    /// <summary>Empty spots in the feeding troughs: no more than the animals in the building. Empty if the game has already fed everyone.</summary>
    private static List<(AnimalHouse Home, Vector2 Tile)> Hungry(Farm farm)
    {
        var list = new List<(AnimalHouse, Vector2)>(); if (NPC.hasSomeoneFedTheAnimals) return list;
        foreach (var building in farm.buildings)
        {
            if (building.daysOfConstructionLeft.Value > 0 || building.GetIndoors() is not AnimalHouse home || home.animalsThatLiveHere.Count == 0) continue;
            var layer = home.Map.Layers[0]; var troughs = new List<Vector2>(); for (int x = 0; x < layer.LayerWidth; x++) for (int y = 0; y < layer.LayerHeight; y++) if (home.doesTileHaveProperty(x, y, "Trough", "Back") != null) troughs.Add(new(x, y));
            int need = home.animalsThatLiveHere.Count - troughs.Count(t => home.objects.ContainsKey(t)); if (need > 0) list.AddRange(troughs.Where(t => !home.objects.ContainsKey(t)).Take(need).Select(t => (home, t)));
        }
        return list;
    }

    /// <summary>Weeds, twigs and plain stones, starting from the porch. Ore rocks, trees, grass and anything the player placed don't count.</summary>
    private static List<(Vector2 Tile, SObject Object)> Litter(Farm farm) => farm.objects.Pairs.Where(p => p.Value.IsWeeds() || p.Value.IsTwig() || p.Value.IsBreakableStone() && p.Value.ItemId is "343" or "450").OrderBy(p => FromDoor(farm, p.Key)).Select(p => (p.Key, p.Value)).ToList();

    // ───── Gifts ─────

    /// <summary>Puts it in the bag, and whatever doesn't fit the spouse holds until you talk.</summary>
    private void Give(FamilyNote note, params Item[] items)
    {
        if (items.Length == 0) return; var icon = items.MaxBy(i => i.Stack)!; var shown = icon.getOne(); shown.Stack = icon.Stack; var kept = this.Kept(); var before = Game1.hudMessages.ToList();
        bool waits = false; foreach (var item in items) if (Game1.player.addItemToInventory(item) is { Stack: > 0 } left) { kept[left.ItemId] = kept.GetValueOrDefault(left.ItemId) + left.Stack; waits = true; }
        Game1.hudMessages.RemoveAll(h => !before.Contains(h)); // The news line itself will show the item.
        if (waits) this.Keep(kept); this.brought[note] = (shown, waits);
    }

    /// <summary>Held items are stored in the player's save: they survive the night, a reload and even a divorce.</summary>
    private Dictionary<string, int> Kept() => Game1.player.modData.TryGetValue(GiftsKey, out string saved) ? saved.Split(',').Select(s => s.Split(':')).Where(s => s.Length == 2 && int.TryParse(s[1], out _)).ToDictionary(s => s[0], s => int.Parse(s[1])) : new();
    private void Keep(Dictionary<string, int> gifts) { if (gifts.Count == 0) Game1.player.modData.Remove(GiftsKey); else Game1.player.modData[GiftsKey] = string.Join(",", gifts.Select(g => $"{g.Key}:{g.Value}")); }

    private void HandOver()
    {
        var kept = this.Kept(); if (kept.Count == 0) return;
        foreach (var (id, count) in kept.ToList())
        {
            int left = Game1.player.addItemToInventory(ItemRegistry.Create("(O)" + id, count))?.Stack ?? 0; if (left > 0) kept[id] = left; else kept.Remove(id);
        }
        this.Keep(kept);
    }

    // ───── Talks ─────

    /// <summary>Before a talk, puts the news on top of the day's usual lines. Erases nothing: the character says the rest afterwards.</summary>
    public void BeforeTalk(NPC npc, Farmer who)
    {
        if (!Enabled || !who.IsLocalPlayer || !who.CanMove || npc.IsInvisible || npc.isSleeping.Value || Game1.eventUp || npc.TemporaryDialogue != null) return;
        bool home = npc.Name == this.Family.Spouse; if (home) this.HandOver();
        if (!this.lines.TryGetValue(npc.Name, out var line))
        {
            if (this.News(npc) is not { } news) return;
            line = this.lines[npc.Name] = new Dialogue(npc, null, news.Text) { onFinish = () => { Game1.player.modData[ToldKey + npc.Name] = news.Mark; this.lines.Remove(npc.Name); } };
        }
        if (npc.CurrentDialogue.Contains(line)) return;
        // A child's birth and anniversaries matter more: then the news goes under the game's lines and is said second.
        if (home && npc.shouldSayMarriageDialogue.Value && !Important(npc, who))
            while (npc.currentMarriageDialogue.Count > 0)
            {
                var own = npc.currentMarriageDialogue[^1]; if (own == npc.marriageDefaultDialogue.Value) npc.marriageDefaultDialogue.Value = null;
                npc.currentMarriageDialogue.RemoveAt(npc.currentMarriageDialogue.Count - 1); npc.CurrentDialogue.Push(own.GetDialogue(npc));
            }
        npc.CurrentDialogue.Push(line);
    }

    private static bool Important(NPC npc, Farmer who) => who.GetSpouseFriendship()?.DaysUntilBirthing == 0 || npc.daysAfterLastBirth >= 0 || npc.currentMarriageDialogue.Any(d => d.DialogueKey == Game1.currentSeason + "_" + Game1.dayOfMonth);

    /// <summary>The most important news this person hasn't told yet. The "told" mark is the day and the number of their notes for that day.</summary>
    private (string Text, string Mark)? News(NPC npc)
    {
        int today = this.market.State.Day, day = -1, count = 0; if (Game1.player.modData.TryGetValue(ToldKey + npc.Name, out string told) && told.Split(':') is { Length: 2 } parts) { int.TryParse(parts[0], out day); int.TryParse(parts[1], out count); }
        var notes = this.Family.Diary.Where(n => n.Who == npc.Name && n.Day > today - 3).Reverse().GroupBy(n => n.Day).SelectMany(g => g.Select((n, i) => (Note: n, Index: i))).ToList(); if (notes.Count == 0) return null;
        var fresh = notes.Where(x => (x.Note.Day > day || x.Note.Day == day && x.Index >= count) && (x.Note.Day == today || !Fleeting.Any(x.Note.Key.StartsWith))).Select(x => x.Note).ToList(); if (fresh.Count == 0) return null;
        var best = fresh.OrderBy(n => Rank(n.Key)).ThenByDescending(n => n.Day).First(); int seed = best.Day + npc.Name.Sum(c => c);
        for (int i = 0; i < 2; i++) { string key = $"family.say.{best.Key}.{(seed + i) % 2}"; if (T.Has(key) || T.Has(key + ".m") || T.Has(key + ".f")) return (Text(best, key), $"{notes[^1].Note.Day}:{notes[^1].Index + 1}"); }
        return null;
    }
}
