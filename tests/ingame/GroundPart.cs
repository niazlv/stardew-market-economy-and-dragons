// Fights with ground bosses: Ground is Mother Dough in the forest, Ground2 is Mr. Tithe in the backwoods. The bot hits with the real damageMonster and steps out of warnings.
using System; using System.Collections.Generic; using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley; using StardewValley.Monsters;
using ValleyExchange.Core; using ValleyExchange.Saga;
namespace ExchangeHarness;

public sealed partial class ModEntry
{
    IEnumerable<int> Ground() => this.Duel("kvashnya", "Forest", 1200, new[] { new[] { "slam", "stuck", "spit" }, new[] { "split", "slam", "stuck", "spit" }, new[] { "split", "slam", "stuck", "volley", "boil" } });
    IEnumerable<int> Ground2() => this.Duel("mytar", "Backwoods", 1900, new[] { new[] { "throw", "vanish", "strike", "summon" }, new[] { "turn", "doubles", "caught", "throw", "strike", "summon" }, new[] { "turn", "doubles", "stunned", "throw", "strike" } });

    /// The middle of the location's biggest empty spot: that's where the lair should be.
    static Vector2 OpenSpot(GameLocation place)
    {
        int w = place.Map.Layers[0].LayerWidth, h = place.Map.Layers[0].LayerHeight; var clear = new bool[w, h]; for (int x = 2; x < w - 2; x++) for (int y = 2; y < h - 2; y++) clear[x, y] = place.CanSpawnCharacterHere(new Vector2(x, y)) && !place.isWaterTile(x, y) && !place.hasTileAt(x, y, "AlwaysFront");
        var best = Vector2.Zero; int most = -1; for (int x = 10; x < w - 10; x++) for (int y = 8; y < h - 8; y++) { if (!clear[x, y]) continue; int n = 0; for (int i = -8; i <= 8; i++) for (int j = -6; j <= 6; j++) if (clear[x + i, y + j]) n++; if (n > most) { most = n; best = new Vector2(x, y); } }
        return best;
    }

    IEnumerable<int> Duel(string id, string where, int time, string[][] moves)
    {
        foreach (int w in this.Start()) yield return w; var p = Game1.player; var host = this.market.Saga!; if (id == "mytar") { Game1.season = Season.Fall; Game1.setGraphicsForSeason(); }
        Game1.timeOfDay = time - 10; Game1.warpFarmer(where, 20, 20, 2); for (int i = 0; i < 300 && (Game1.currentLocation?.Name != where || Game1.fadeToBlack || Game1.isWarping); i++) yield return 1; var place = Game1.currentLocation!; if (Game1.eventUp) { Game1.CurrentEvent?.exitEvent(); yield return 60; }
        var spot = OpenSpot(place); var by = new[] { new Vector2(0, 4), new Vector2(0, -4), new Vector2(4, 0), new Vector2(-4, 0), new Vector2(0, 3), new Vector2(3, 0) }.First(v => place.CanSpawnCharacterHere(spot + v) && place.CanSpawnCharacterHere(spot + v / 2)); p.Position = (spot + by) * 64; Game1.performTenMinuteClockUpdate(); yield return 40; Say($"spot {where} {spot}, time {Game1.timeOfDay}");
        host.Market.BeginArc(id, host.Market.State.Day, new DayReport()); var arc = host.Market.Saga.Arc!; arc.LairFrom = host.Market.State.Day; arc.Edges.Clear(); p.maxHealth = p.health = 160; p.Money = 50_000; p.CurrentToolIndex = 0; Bag(ItemRegistry.Create("(W)13"));
        var boss = Meet(host, id, spot, place); boss.MaxHealth = boss.Health = 1500; var kv = boss as Kvashnya; var my = boss as Mytar; int lastHits = 0; float quiet = 0; var watch = System.Diagnostics.Stopwatch.StartNew(); var land = new Footing(boss, place, boss.Foot, 120, 44); Say($"ground: {land.Size} spots in {watch.Elapsed.TotalMilliseconds:0.0} ms");

        var seen = new[] { new HashSet<string>(), new HashSet<string>(), new HashSet<string>() }; var queue = new List<(float At, string Name)>(); var shots = new HashSet<string>(); string was = ""; int bad = 0, crowd = 0, alien = 0, hits = 0, hurts = 0, early = 0, badFine = 0, fines = 0, fakes = 0, plain = 0, soft = 0, sharp = 0, flood = 0, wet = 0; float swing = 0, puddle = 0, slimed = 0, stuns = 0; bool passive = true, slowOk = false; int cash = p.Money, purse = p.Money, life = p.health; float now = 0, since = 0, stand = 0, fight = 0; var blame = new List<string>(); Vector2 stood = Vector2.Zero;
        for (int t = 0; t < 60 * 118 && !boss.Dead; t++)
        {
            // The game updates a background window less than 60 times a second, so we count real time.
            float dt = (float)Game1.currentGameTime.ElapsedGameTime.TotalSeconds; now += dt;
            // Observation.
            string doing = boss.Doing; if (doing != was) { was = doing; since = now; seen[boss.Phase].Add(doing); foreach (var (delay, tag) in Moments(doing)) { string name = $"{id}-{boss.Phase}-{tag}"; if (shots.Add(name)) queue.Add((now + delay / 60f, name)); } }
            bool aloft = kv?.Airborne == true || my?.Below == true; if (!aloft) { var tile = new Vector2((int)boss.Foot.X / 64, (int)(boss.Foot.Y - 10) / 64); if (!place.isTilePassable(tile) || place.isWaterTile((int)tile.X, (int)tile.Y) || place.IsTileOccupiedBy(tile, CollisionMask.Objects | CollisionMask.TerrainFeatures | CollisionMask.Buildings, CollisionMask.All)) { bad++; stood = tile; } }
            var others = place.characters.Where(c => c is Monster && c != boss).ToList(); crowd = Math.Max(crowd, others.Count); alien += others.Count(c => !Minions.IsOurs(c)); if (p.health < life) { hurts++; if (passive) early++; else blame.Add($"{doing}{(others.Any(o => Vector2.Distance(o.getStandingPosition(), p.getStandingPosition()) < 80) ? "+помощник" : "")}{(boss.OverlapsFarmerForDamage(p) ? "+тело" : "")} -{life - p.health}"); } if (p.health < 60) p.health = p.maxHealth; life = p.health;
            if (p.temporarySpeedBuff < -.3f && kv != null) puddle += dt; if (p.hasBuff("13")) { slimed += dt; if (p.getMovementSpeed() < 4) slowOk = true; } if (my?.Stunned == true) stuns += dt; if (p.Money < cash) { fines++; int took = cash - p.Money; if (took > 2000 || took > cash / 50) badFine++; if (fines == 2) { p.Money += 950_000; purse += 950_000; } } cash = p.Money;
            // First it stands still: everything that should hit, hits. Then it fights.
            if (passive) { stand += dt; if (stand > 40 || (early > 1 && moves[0].All(seen[0].Contains) && (kv != null ? puddle > .2f && slowOk : fines > 1))) { passive = false; Say($"clock: check {now:0.0}, boss {typeof(Boss).GetProperty("Clock", Any)!.GetValue(boss):0.0}, on the wall {watch.Elapsed.TotalSeconds:0.0}, ticks {t}"); Say($"stood {stand:0} s: hits {early}, in slime {slimed:0.0} s, in a puddle {puddle:0.0} s, fines {fines}"); } }
            else
            {
                fight += dt; if (boss.Phase == 2) { if (!arc.Edges.Contains("intel")) arc.Edges.Add("intel"); }
                var at = p.getStandingPosition(); var prey = others.OrderBy(c => Vector2.Distance(c.getStandingPosition(), at)).FirstOrDefault(c => Vector2.Distance(c.getStandingPosition(), at) < 120); var goal = aloft ? at : boss.Foot + Vector2.Normalize(at - boss.Foot + new Vector2(.1f, .1f)) * (kv != null ? 128 : 92); float speed = p.getMovementSpeed();
                float Risk(Vector2 v) => kv?.Threat(v) ?? my!.Threat(v); float Cost(Vector2 dir) { var box = p.GetBoundingBox(); box.Offset((int)(dir.X * speed), (int)(dir.Y * speed)); if (dir != Vector2.Zero && place.isCollidingPosition(box, Game1.viewport, true, 0, false, p)) return 1e9f; var near = at + dir * 30; var far = at + dir * 110; float body = !aloft && Vector2.Distance(near, boss.Foot) < (kv != null ? 104 : 70) ? 300 : 0; return Math.Max(0, Risk(near)) * 900 + Math.Max(0, Risk(far)) * 700 + body + Vector2.Distance(near, goal) * .8f; }
                var way = Enumerable.Range(0, 16).Select(i => new Vector2((float)Math.Cos(i * Math.PI / 8), (float)Math.Sin(i * Math.PI / 8))).Append(Vector2.Zero).OrderBy(Cost).First(); if (way != Vector2.Zero) p.Position += way * speed;
                var target = prey?.getStandingPosition() ?? boss.Foot - new Vector2(0, 40); p.faceGeneralDirection(target); swing -= dt;
                bool ready = moves[boss.Phase].All(seen[boss.Phase].Contains); bool finish = ready && (kv is null || boss.Phase < 2 || (flood >= 90 && sharp > 0)); float line = boss.Phase == 0 ? .68f : boss.Phase == 1 ? .35f : kv != null ? .07f : .03f; var dirTo = target - at; if (dirTo.Length() > 1) dirTo.Normalize(); var area = new Rectangle((int)(at.X + dirTo.X * 56) - 52, (int)(at.Y + dirTo.Y * 56) - 52, 104, 104);
                if (swing <= 0 && (doing != "doubles" || now - since > 1.7f) && Vector2.Distance(target, at) < 190 && (finish || prey != null || boss.HealthShare > line || (kv != null && boss.Phase == 2 && sharp == 0 && doing == "stuck"))) { swing = .43f; int before = boss.Health; bool weak = doing == "stuck", knows = arc.Edges.Contains("intel"); if (place.damageMonster(area, 25, 25, false, p) && boss.Health < before && !boss.Dead) { hits++; int dealt = before - boss.Health; if (!weak) plain = Math.Max(plain, dealt); else if (knows) sharp = Math.Max(sharp, dealt); else soft = Math.Max(soft, dealt); } }
                // Flood: puddles never exceed the limit, and extra ones dry up instead of freezing the game (it happened).
                if (kv != null && boss.Phase == 2 && ready && flood < 90) { flood++; typeof(Kvashnya).GetMethod("Pour", Any)!.Invoke(kv, new object[] { boss.Foot + new Vector2(flood % 9 * 10 - 40, 0), 12f }); wet = Math.Max(wet, ((System.Collections.IEnumerable)typeof(Kvashnya).GetField("puddles", Any)!.GetValue(kv)!).Cast<object>().Count(x => (float)x.GetType().GetField("Life")!.GetValue(x)! - (float)x.GetType().GetField("Age")!.GetValue(x)! > 1.2f)); }
                // Hit the decoy on purpose once.
                if (my is { Phantoms: > 0, Below: false } && fakes == 0 && seen[boss.Phase].Contains("doubles")) { var phantoms = (System.Collections.IList)typeof(Mytar).GetField("phantoms", Any)!.GetValue(my)!; var fake = (Vector2)phantoms[0]!.GetType().GetField("Foot")!.GetValue(phantoms[0])!; int n = my.Phantoms, papers = my.Receipts, whole = boss.Health; place.damageMonster(new Rectangle((int)fake.X - 10, (int)fake.Y - 60, 20, 20), 20, 30, false, p); fakes = my.Phantoms == n - 1 && my.Receipts == papers + 3 && boss.Health == whole ? 1 : -1; queue.Add((now + .2f, $"{id}-pop")); }
            }
            // Nobody hits anybody for a long time: log who got stuck where.
            if (hits != lastHits) { lastHits = hits; quiet = now; } else if (!passive && now - quiet > 12) { quiet = now; this.shot = $"{id}-stuck-{(int)now}"; Say($"lull at {now:0} s: boss {boss.Foot} {doing} {boss.HealthShare:P0}, invulnerable {boss.isInvincible()}, hero {p.getStandingPosition()}, helpers {string.Join(" ", others.Select(o => $"{o.getStandingPosition()}:{((Monster)o).Health}"))}, menu {Game1.activeClickableMenu?.GetType().Name}, can move {p.CanMove}"); p.Position = land.Nearest(boss.Foot + new Vector2(0, 90)) - new Vector2(32, 48); } // The bot can't get around a cliff: we lead it there ourselves.
            if (queue.FirstOrDefault(q => q.At <= now) is { Name: not null } due) { queue.Remove(due); this.shot = due.Name; } yield return 0;
        }
        Say($"fight {fight:0} s, hits on the boss {hits}, hits missed {hurts - early}, passed {watch.Elapsed.TotalSeconds:0} s, moves: " + string.Join(" | ", seen.Select(s => string.Join(" ", s))));
        Say("got hit by: " + string.Join(", ", blame.GroupBy(x => x).Select(g => $"{g.Key} x{g.Count()}"))); Check("boss beaten", boss.Dead, $"left {boss.HealthShare:P0}, phase {boss.Phase}"); Check("the lair learned of the victory", typeof(Lair).GetProperty("Active", Any) != null && typeof(Lair).GetField("site", Any) != null ? host.Market.Saga.Arc is null : typeof(Lair).GetField("Slain", Any)?.GetValue(host.Lair) == boss); for (int f = 0; f < 3; f++) Check($"phase {f}: all moves", moves[f].All(seen[f].Contains), string.Join(" ", moves[f].Except(seen[f])));
        Check("damage goes through", early > 0, $"{early}"); Check("the boss only stands on passable ground", bad == 0, $"{bad} {stood}"); int cap = kv != null ? Kvashnya.MaxBrood : Mytar.MaxBailiffs; Check("no more helpers than the limit", crowd > 0 && crowd <= cap, $"to {crowd} of {cap}"); Check("all helpers are tagged", alien == 0);
        if (kv != null) { Check("sourdough slows you down", slimed > 0 && slowOk, $"{slimed:0.0} s"); Check("the puddle holds you", puddle > 0, $"{puddle:0.0} s"); Check("no more puddles than the limit", flood > 60 && wet == 7, $"to {wet} for {flood} spills"); Check("a stuck one takes harder hits, twice as hard if you know the weakness", soft > plain && sharp == plain * 2, $"usually {plain}, stuck {soft}, with knowledge {sharp}"); }
        else { Check("the receipts write off gold in measure", fines > 0 && badFine == 0, $"{fines} times"); Check("the gold came back on victory", p.Money == purse && my!.Bag == 0 && arc.Hoard.Gold == 0, $"{p.Money} of {purse}"); Check("the double was dispelled and snapped back", fakes == 1); Check("the real one is stunned", stuns > 1, $"{stuns:0.0} s"); }
        yield return 8; this.shot = $"{id}-death-1"; yield return 24; this.shot = $"{id}-death-2"; yield return 30; this.shot = $"{id}-death-3"; yield return 60; Check("the helpers left along with it", !place.characters.Any(Minions.IsOurs)); if (typeof(Lair).GetField("site", Any) is null) { place.characters.Remove(boss); yield break; }
        for (int i = 0; i < 600 && place.characters.Contains(boss); i++) yield return 1; yield return 30; this.shot = $"{id}-loot"; yield return 3; Check("the lair tidied up after the fight", !place.characters.Any(c => c is Monster) && !Game1.currentLightSources.Keys.Any(k => k.StartsWith("ValleyExchange.lair.mytar"))); Check("trophies dropped", place.debris.Count > 0 || p.Items.Count(i => i != null) > 1);
    }

    /// The real lair puts the boss on the seal itself; with a stub the test does it.
    static GroundBoss Meet(SagaHost host, string id, Vector2 spot, GameLocation place)
    {
        if (typeof(Lair).GetField("site", Any) is { } site) { site.SetValue(host.Lair, (Point?)spot.ToPoint()); typeof(Lair).GetMethod("Begin", Any)!.Invoke(host.Lair, null); return (GroundBoss)place.characters.First(c => c is GroundBoss); }
        GroundBoss boss = id == "mytar" ? new Mytar(host, spot, 1500, 24) : new Kvashnya(host, spot, 1500, 24); place.characters.Add(boss); return boss;
    }

    /// At which frames of a move to take screenshots.
    static IEnumerable<(int, string)> Moments(string doing) => doing switch
    {
        "crouch" => new[] { (24, "crouch") }, "air" => new[] { (22, "air") }, "slam" => new[] { (2, "slam"), (16, "ring") }, "stuck" => new[] { (30, "stuck") }, "spit" => new[] { (24, "spit"), (75, "puddle") }, "volley" => new[] { (50, "volley") }, "boil" => new[] { (66, "boil"), (95, "boil-pop") }, "split" => new[] { (40, "split"), (80, "split-fly"), (130, "brood") },
        "aim" => new[] { (14, "aim") }, "throw" => new[] { (4, "throw"), (24, "fan") }, "vanish" => new[] { (12, "vanish") }, "pools" => new[] { (44, "pools") }, "strike" => new[] { (6, "strike"), (30, "after") }, "summon" => new[] { (50, "summon"), (95, "bailiffs") }, "doubles" => new[] { (45, "doubles"), (90, "doubles-throw") }, "stunned" => new[] { (40, "stunned") }, "turn" => new[] { (10, "turn") }, "crawl" => new[] { (40, "crawl") }, "drift" => new[] { (50, "drift") }, _ => Array.Empty<(int, string)>(),
    };
}
