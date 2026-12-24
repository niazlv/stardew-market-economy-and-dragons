using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyExchange.Net;

/// <summary>A field each machine has its own of: not part of the snapshot.</summary>
[AttributeUsage(AttributeTargets.Field)]
internal sealed class LocalAttribute : Attribute { }

/// <summary>Dice with one number inside: they travel in the snapshot, so everyone rolls the same afterwards.</summary>
internal sealed class Luck : Random
{
    private ulong state;
    public Luck(ulong seed) { this.state = seed * 0x9E3779B97F4A7C15UL + 0x1234567; }
    private ulong Step() { ulong z = this.state += 0x9E3779B97F4A7C15UL; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); }
    protected override double Sample() => (this.Step() >> 11) * (1.0 / (1UL << 53));
    public override double NextDouble() => this.Sample();
    public override int Next() => (int)(this.Step() >> 33);
    public override int Next(int max) => (int)(this.Sample() * max);
    public override int Next(int min, int max) => min + (int)(this.Sample() * ((long)max - min));
    public override float NextSingle() => (this.Step() >> 40) * (1f / (1 << 24));
}

/// <summary>
/// A snapshot of a live object with everything it references: strike lists, started scripts (yield), delayed actions (lambdas).
/// The host writes, the others read it over the same kind of object on their side: in place, without swapping out parts they already know.
/// Works only if everyone has the same mod build: types and methods are named after it.
/// Foreign types (except numbers, strings, vectors and collections) aren't captured: a reference to the game world travels as a name, and machine things (textures, the host itself) are each one's own.
/// </summary>
internal sealed class Mirror
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    private static readonly Assembly Ours = typeof(Mirror).Assembly;
    private static readonly Dictionary<Type, FieldInfo[]> Shapes = new();
    private enum Tag : byte { Null, Seen, New, Local, Farmer, Place, Npc, Act }

    /// <summary>What each machine has its own of: the story host, the lair, the arena. A reference to such a type reads as "your own".</summary>
    private readonly Dictionary<Type, Func<object?>> locals; private readonly List<Type> own; private readonly Func<string, NPC?> npc; private readonly Func<NPC, string?> nameOf;
    private readonly Dictionary<object, int> ids = new(ReferenceEqualityComparer.Instance); private readonly Dictionary<int, object> objects = new(); private int next = 1;
    private readonly HashSet<int> met = new(); private BinaryWriter w = null!; private BinaryReader r = null!; private readonly List<Action> later = new();

    /// <param name="npc">A monster by its tag and a tag by monster: the monsters themselves travel through the game's netcode.</param>
    public Mirror(Dictionary<Type, Func<object?>> locals, Func<string, NPC?> npc, Func<NPC, string?> nameOf) { this.locals = locals; this.own = locals.Keys.OrderBy(t => t.FullName, StringComparer.Ordinal).ToList(); this.npc = npc; this.nameOf = nameOf; }

    // ───── Outward ─────

    public byte[] Write(object root)
    {
        using var memory = new MemoryStream(); using (var pack = new DeflateStream(memory, CompressionLevel.Fastest, true)) using (this.w = new BinaryWriter(pack)) { this.met.Clear(); this.WriteRef(root); }
        this.Forget(); return memory.ToArray();
    }

    /// <summary>Applies a snapshot to the same kind of object. Throws if the snapshot comes from a different build.</summary>
    public void Read(byte[] data, object root)
    {
        using var pack = new DeflateStream(new MemoryStream(data), CompressionMode.Decompress); using (this.r = new BinaryReader(pack)) { this.met.Clear(); this.later.Clear(); this.ReadRef(root.GetType(), root); }
        foreach (var act in this.later) act(); this.Forget();
    }

    private void Forget()
    {
        foreach (var (thing, id) in this.ids.Where(p => !this.met.Contains(p.Value)).ToList()) { this.ids.Remove(thing); this.objects.Remove(id); }
    }

    // ───── What goes into the snapshot ─────

    private static FieldInfo[] Shape(Type type)
    {
        if (Shapes.TryGetValue(type, out var known)) return known; var list = new List<FieldInfo>();
        // We don't take what's inherited from game classes: the game itself carries the monster's health and position.
        for (var t = type; t != null && t != typeof(object) && (t.Assembly == Ours || type.IsValueType); t = t.BaseType)
            list.AddRange(t.GetFields(Fields).Where(f => f.GetCustomAttribute<LocalAttribute>() is null && !Skipped(f.FieldType)).OrderBy(f => f.MetadataToken));
        return Shapes[type] = list.ToArray();
    }
    /// <summary>Textures and foreign dice don't travel: every machine has plenty of its own.</summary>
    private static bool Skipped(Type t) => typeof(GraphicsResource).IsAssignableFrom(t) || t == typeof(SpriteBatch) || t == typeof(Random) || typeof(TemporaryAnimatedSprite).IsAssignableFrom(t);

    private static bool Plain(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string);
    private static Type? ItemOf(Type t) => t.IsArray ? t.GetElementType() : t.IsGenericType && (t.GetGenericTypeDefinition() is var g) && (g == typeof(List<>) || g == typeof(HashSet<>) || g == typeof(Queue<>)) ? t.GetGenericArguments()[0]
        : t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Dictionary<,>) ? typeof(KeyValuePair<,>).MakeGenericType(t.GetGenericArguments()) : null;
    private static Exception Alien(Type t) => new NotSupportedException($"The fight snapshot can't carry {t}. Mark the field [Local] or replace it: a list and an index instead of an enumerator.");

    // ───── Writing ─────

    private void WriteValue(Type declared, object? value)
    {
        if (Nullable.GetUnderlyingType(declared) is { } inner) { this.w.Write(value != null); if (value != null) this.WriteValue(inner, value); return; }
        if (declared == typeof(string)) { this.w.Write(value != null); if (value != null) this.w.Write((string)value); return; }
        if (Plain(declared)) { this.WritePlain(declared, value!); return; }
        if (declared.IsValueType) { foreach (var f in Shape(declared)) this.WriteValue(f.FieldType, f.GetValue(value)); return; }
        this.WriteRef(value);
    }

    private void WritePlain(Type t, object v)
    {
        if (t.IsEnum) { this.w.Write(Convert.ToInt32(v)); return; }
        switch (v) { case bool x: this.w.Write(x); break; case int x: this.w.Write(x); break; case float x: this.w.Write(x); break; case double x: this.w.Write(x); break; case long x: this.w.Write(x); break; case ulong x: this.w.Write(x); break; case uint x: this.w.Write(x); break; case byte x: this.w.Write(x); break; case short x: this.w.Write(x); break; case char x: this.w.Write(x); break; default: throw Alien(t); }
    }

    private void WriteRef(object? value)
    {
        if (value is null) { this.w.Write((byte)Tag.Null); return; } var type = value.GetType();
        if (this.ids.TryGetValue(value, out int id) && this.met.Contains(id)) { this.w.Write((byte)Tag.Seen); this.w.Write7BitEncodedInt(id); return; }
        // The first is the captured object itself: it's a monster too, but it travels whole.
        bool root = this.met.Count == 0;
        if (!root && this.own.FindIndex(t => t.IsAssignableFrom(type)) is >= 0 and var local) { this.w.Write((byte)Tag.Local); this.w.Write((byte)local); return; }
        if (value is Farmer who) { this.w.Write((byte)Tag.Farmer); this.w.Write(who.UniqueMultiplayerID); return; }
        if (value is GameLocation place) { this.w.Write((byte)Tag.Place); this.w.Write(place.NameOrUniqueName); return; }
        if (!root && value is NPC body) { this.w.Write((byte)Tag.Npc); this.w.Write(this.nameOf(body) ?? ""); return; }
        if (value is Delegate act)
        {
            var calls = act.GetInvocationList(); this.w.Write((byte)Tag.Act); this.w.Write(calls.Length);
            foreach (var call in calls) { if (call.Method.Module.Assembly != Ours) throw Alien(type); this.w.Write(call.Method.MetadataToken); this.WriteType(call.Method.DeclaringType!); this.WriteRef(call.Target); } return;
        }
        if (id == 0) { this.ids[value] = id = this.next++; this.objects[id] = value; }
        this.met.Add(id); this.w.Write((byte)Tag.New); this.w.Write7BitEncodedInt(id); this.WriteType(type);
        if (ItemOf(type) is { } item) { var all = ((IEnumerable)value).Cast<object?>().ToList(); this.w.Write7BitEncodedInt(all.Count); foreach (var x in all) this.WriteValue(item, x); return; }
        if (type.Assembly != Ours) throw Alien(type); foreach (var f in Shape(type)) this.WriteValue(f.FieldType, f.GetValue(value));
    }

    private void WriteType(Type t)
    {
        // Our own type goes by its number in the build; collections by kind and contents.
        if (t.Assembly == Ours) { this.w.Write((byte)1); this.w.Write((t.IsGenericType ? t.GetGenericTypeDefinition() : t).MetadataToken); var args = t.GetGenericArguments(); this.w.Write((byte)args.Length); foreach (var a in args) this.WriteType(a); return; }
        if (t.IsArray) { this.w.Write((byte)2); this.WriteType(t.GetElementType()!); return; }
        if (t.IsGenericType) { this.w.Write((byte)3); this.w.Write(NumberOf(t.GetGenericTypeDefinition())); var args = t.GetGenericArguments(); this.w.Write((byte)args.Length); foreach (var a in args) this.WriteType(a); return; }
        this.w.Write((byte)4); this.w.Write(NumberOf(t));
    }

    // ───── Reading ─────

    private object? ReadValue(Type declared, object? now)
    {
        if (Nullable.GetUnderlyingType(declared) is { } inner) return this.r.ReadBoolean() ? this.ReadValue(inner, now) : null;
        if (declared == typeof(string)) return this.r.ReadBoolean() ? this.r.ReadString() : null;
        if (Plain(declared)) return this.ReadPlain(declared);
        if (declared.IsValueType) { object box = now ?? Activator.CreateInstance(declared)!; foreach (var f in Shape(declared)) f.SetValue(box, this.ReadValue(f.FieldType, f.GetValue(box))); return box; }
        return this.ReadRef(declared, now);
    }

    private object ReadPlain(Type t)
    {
        if (t.IsEnum) return Enum.ToObject(t, this.r.ReadInt32());
        return Type.GetTypeCode(t) switch { TypeCode.Boolean => this.r.ReadBoolean(), TypeCode.Int32 => this.r.ReadInt32(), TypeCode.Single => this.r.ReadSingle(), TypeCode.Double => this.r.ReadDouble(), TypeCode.Int64 => this.r.ReadInt64(), TypeCode.UInt64 => this.r.ReadUInt64(), TypeCode.UInt32 => this.r.ReadUInt32(), TypeCode.Byte => this.r.ReadByte(), TypeCode.Int16 => this.r.ReadInt16(), TypeCode.Char => this.r.ReadChar(), _ => throw Alien(t) };
    }

    private object? ReadRef(Type declared, object? now)
    {
        switch ((Tag)this.r.ReadByte())
        {
            case Tag.Null: return null;
            case Tag.Seen: return this.objects[this.r.Read7BitEncodedInt()];
            case Tag.Local: return this.locals[this.own[this.r.ReadByte()]]();
            case Tag.Farmer: return Game1.GetPlayer(this.r.ReadInt64()) ?? Game1.player;
            case Tag.Place: return Game1.getLocationFromName(this.r.ReadString());
            case Tag.Npc: return this.npc(this.r.ReadString());
            case Tag.Act:
                Delegate? sum = null; for (int n = this.r.ReadInt32(); n > 0; n--) { int token = this.r.ReadInt32(); var owner = this.ReadType(); var method = (MethodInfo)owner.Module.ResolveMethod(token, owner.GetGenericArguments(), null)!; var target = this.ReadRef(owner, null); sum = Delegate.Combine(sum, Delegate.CreateDelegate(declared, target, method)); }
                return sum;
        }
        int id = this.r.Read7BitEncodedInt(); var type = this.ReadType(); this.met.Add(id);
        // Known objects are edited in place; unknown ones are first tried against what's already in this field.
        if (!this.objects.TryGetValue(id, out var it) || it.GetType() != type) { it = now != null && now.GetType() == type && !type.IsArray && !this.ids.ContainsKey(now) ? now : type.IsArray ? null : ItemOf(type) != null ? Activator.CreateInstance(type)! : RuntimeHelpers.GetUninitializedObject(type); if (it != null) this.Bind(id, it); }
        if (ItemOf(type) is { } item)
        {
            int count = this.r.Read7BitEncodedInt(); if (type.IsArray) { var row = it as Array; if (row is null || row.Length != count) { row = Array.CreateInstance(item, count); this.Bind(id, row); } for (int i = 0; i < count; i++) row.SetValue(this.ReadValue(item, null), i); return row; }
            // A hit may have been born here before the snapshot with it arrived: new ones are matched in order against ours that have no number yet. That keeps their 'already hit' marks alive.
            var spare = item.IsValueType || it is not IList ? null : ((IEnumerable)it).Cast<object?>().Where(x => x != null && !this.ids.ContainsKey(x)).ToList();
            var all = new object?[count]; for (int i = 0; i < count; i++) { all[i] = this.ReadValue(item, spare?.FirstOrDefault()); if (spare != null && all[i] is { } took) spare.Remove(took); } Fill(it!, type, all); return it;
        }
        foreach (var f in Shape(type)) f.SetValue(it, this.ReadValue(f.FieldType, f.GetValue(it))); return it;
    }

    private void Bind(int id, object it) { if (this.objects.TryGetValue(id, out var old)) this.ids.Remove(old); this.objects[id] = it; this.ids[it] = id; }

    private static void Fill(object it, Type type, object?[] all)
    {
        type.GetMethod("Clear", Type.EmptyTypes)!.Invoke(it, null);
        if (it is IDictionary map) { foreach (var pair in all) { var t = pair!.GetType(); map.Add(t.GetProperty("Key")!.GetValue(pair)!, t.GetProperty("Value")!.GetValue(pair)); } return; }
        if (it is IList list) { foreach (var x in all) list.Add(x); return; }
        var add = type.GetMethod(type.GetGenericTypeDefinition() == typeof(Queue<>) ? "Enqueue" : "Add")!; foreach (var x in all) add.Invoke(it, new[] { x });
    }

    private Type ReadType()
    {
        switch (this.r.ReadByte())
        {
            case 1: { var t = Ours.ManifestModule.ResolveType(this.r.ReadInt32()); int n = this.r.ReadByte(); var args = new Type[n]; for (int i = 0; i < n; i++) args[i] = this.ReadType(); return n == 0 ? t : t.MakeGenericType(args); }
            case 2: return this.ReadType().MakeArrayType();
            case 3: { var t = Known[this.r.ReadByte()]; var args = new Type[this.r.ReadByte()]; for (int i = 0; i < args.Length; i++) args[i] = this.ReadType(); return t.MakeGenericType(args); }
            default: return Known[this.r.ReadByte()];
        }
    }

    /// <summary>Of the foreign types only collections, numbers and vectors travel, and only as an index in this list: the message comes over the network, and type names are longer than the numbers themselves.</summary>
    private static readonly Type[] Known =
    {
        typeof(bool), typeof(byte), typeof(short), typeof(char), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(string), typeof(Vector2), typeof(Point), typeof(Rectangle), typeof(Color),
        typeof(List<>), typeof(HashSet<>), typeof(Queue<>), typeof(Dictionary<,>), typeof(KeyValuePair<,>), typeof(Nullable<>), typeof(ValueTuple<,>), typeof(ValueTuple<,,>), typeof(ValueTuple<,,,>), typeof(ValueTuple<,,,,>), typeof(ValueTuple<,,,,,>), typeof(Farmer),
    };
    private static byte NumberOf(Type t) => Array.IndexOf(Known, t) is >= 0 and var n ? (byte)n : throw Alien(t);
}
