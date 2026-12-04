using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace Protodef.Converters;

/// <summary>How a ProtoDef construct appears in <c>protocol.json</c>.</summary>
internal enum ProtodefForm
{
    /// <summary>A bare string that names a leaf node (<c>varint</c>, <c>bool</c>, …).</summary>
    Primitive,

    /// <summary>A bare string that names a fixed-width number (<c>u8</c>, <c>li32</c>, …).</summary>
    Number,

    Container,
    BitField,
    BitFlags,
    Buffer,
    Mapper,
    Array,
    Option,
    PrefixedString,
    Switch,
    CustomSwitch,
    TopBitSetTerminatedArray,
    RegistryEntryHolder,
    RegistryEntryHolderSet,
    Loop
}

/// <summary>
/// One ProtoDef type name: how it is spelled, how the reader treats it, the node it builds and,
/// for numbers, the CLR type it maps to. This is the single table the reader, the writer and
/// <see cref="ProtodefTypeAnalyzer"/> share; adding a construct means adding one entry here.
/// </summary>
internal sealed class ProtodefTypeName
{
    public ProtodefTypeName(
        string name,
        ProtodefForm form,
        Type? nodeType = null,
        string? clrName = null,
        bool signed = false,
        ByteOrder order = ByteOrder.BigEndian,
        Func<ProtodefType>? create = null,
        string[]? aliases = null)
    {
        Name = name;
        Form = form;
        NodeType = nodeType;
        ClrName = clrName;
        Signed = signed;
        Order = order;
        Create = create;
        Aliases = aliases ?? [];
    }

    /// <summary>The canonical ProtoDef spelling, used when writing a schema back out.</summary>
    public string Name { get; }

    public ProtodefForm Form { get; }

    /// <summary>The node type this construct creates, when it creates one directly.</summary>
    public Type? NodeType { get; }

    /// <summary>CLR type name of a fixed-width number (<c>u8</c> → <c>byte</c>).</summary>
    public string? ClrName { get; }

    public bool Signed { get; }

    public ByteOrder Order { get; }

    /// <summary>Factory for leaf nodes read from a bare string; null for parameterized forms.</summary>
    public Func<ProtodefType>? Create { get; }

    /// <summary>Extra spellings the reader accepts for this construct.</summary>
    public IReadOnlyList<string> Aliases { get; }

    public ProtodefNumericType CreateNumber()
    {
        if (Form != ProtodefForm.Number || ClrName is null)
            throw new InvalidOperationException($"'{Name}' is not a fixed-width number.");

        return new ProtodefNumericType(ClrName, Name, Signed, Order);
    }
}

/// <summary>
/// The one registry of ProtoDef type names. Reader dispatch, writer spelling and the kind names
/// <see cref="ProtodefTypeAnalyzer"/> reports all come from the entries below.
/// </summary>
internal static class ProtodefTypeNames
{
    public static readonly ProtodefTypeName VarInt =
        Primitive("varint", typeof(ProtodefVarInt), static () => new ProtodefVarInt());

    public static readonly ProtodefTypeName VarLong =
        Primitive("varlong", typeof(ProtodefVarLong), static () => new ProtodefVarLong());

    public static readonly ProtodefTypeName Void =
        Primitive("void", typeof(ProtodefVoid), static () => new ProtodefVoid());

    public static readonly ProtodefTypeName String =
        Primitive("string", typeof(ProtodefString), static () => new ProtodefString());

    public static readonly ProtodefTypeName Bool =
        Primitive("bool", typeof(ProtodefBool), static () => new ProtodefBool());

    public static readonly ProtodefTypeName Container =
        new("container", ProtodefForm.Container, typeof(ProtodefContainer));

    public static readonly ProtodefTypeName BitField =
        new("bitfield", ProtodefForm.BitField, typeof(ProtodefBitField));

    public static readonly ProtodefTypeName BitFlags =
        new("bitflags", ProtodefForm.BitFlags, typeof(ProtodefBitFlags));

    public static readonly ProtodefTypeName Buffer =
        new("buffer", ProtodefForm.Buffer, typeof(ProtodefBuffer));

    public static readonly ProtodefTypeName Mapper =
        new("mapper", ProtodefForm.Mapper, typeof(ProtodefMapper));

    public static readonly ProtodefTypeName Array =
        new("array", ProtodefForm.Array, typeof(ProtodefArray));

    public static readonly ProtodefTypeName Option =
        new("option", ProtodefForm.Option, typeof(ProtodefOption));

    public static readonly ProtodefTypeName PrefixedString =
        new("pstring", ProtodefForm.PrefixedString, typeof(ProtodefPrefixedString));

    public static readonly ProtodefTypeName Switch =
        new("switch", ProtodefForm.Switch, typeof(ProtodefSwitch));

    /// <summary>
    /// The parameterized switch. <c>particleData</c> and <c>entityMetadataItem</c> are the names
    /// the minecraft-data files use for the same <c>["name", {"compareTo": …}]</c> form.
    /// </summary>
    public static readonly ProtodefTypeName CustomSwitch = new(
        "cus_switch",
        ProtodefForm.CustomSwitch,
        typeof(ProtodefCustomSwitch),
        aliases: ["particleData", "entityMetadataItem"]);

    public static readonly ProtodefTypeName TopBitSetTerminatedArray =
        new("topBitSetTerminatedArray", ProtodefForm.TopBitSetTerminatedArray,
            typeof(ProtodefTopBitSetTerminatedArray));

    public static readonly ProtodefTypeName RegistryEntryHolder =
        new("registryEntryHolder", ProtodefForm.RegistryEntryHolder,
            typeof(ProtodefRegistryEntryHolder));

    public static readonly ProtodefTypeName RegistryEntryHolderSet =
        new("registryEntryHolderSet", ProtodefForm.RegistryEntryHolderSet,
            typeof(ProtodefRegistryEntryHolderSet));

    /// <summary>
    /// The loop form. <c>entityMetadataLoop</c> is how the minecraft-data files name the same
    /// <c>{"endVal": …, "type": …}</c> construct.
    /// </summary>
    public static readonly ProtodefTypeName Loop =
        new("loop", ProtodefForm.Loop, typeof(ProtodefLoop), aliases: ["entityMetadataLoop"]);

    #region Fixed-width numbers

    public static readonly ProtodefTypeName I8 = Number("i8", "sbyte", signed: true);
    public static readonly ProtodefTypeName U8 = Number("u8", "byte");
    public static readonly ProtodefTypeName I16 = Number("i16", "short", signed: true);
    public static readonly ProtodefTypeName U16 = Number("u16", "ushort");
    public static readonly ProtodefTypeName Li16 = Number("li16", "short", signed: true, ByteOrder.LittleEndian);
    public static readonly ProtodefTypeName Lu16 = Number("lu16", "ushort", order: ByteOrder.LittleEndian);
    public static readonly ProtodefTypeName I32 = Number("i32", "int", signed: true);
    public static readonly ProtodefTypeName U32 = Number("u32", "uint");
    public static readonly ProtodefTypeName Li32 = Number("li32", "int", signed: true, ByteOrder.LittleEndian);
    public static readonly ProtodefTypeName Lu32 = Number("lu32", "uint", order: ByteOrder.LittleEndian);
    public static readonly ProtodefTypeName I64 = Number("i64", "long", signed: true);
    public static readonly ProtodefTypeName U64 = Number("u64", "ulong");
    public static readonly ProtodefTypeName Li64 = Number("li64", "long", signed: true, ByteOrder.LittleEndian);
    public static readonly ProtodefTypeName Lu64 = Number("lu64", "ulong", order: ByteOrder.LittleEndian);
    public static readonly ProtodefTypeName F32 = Number("f32", "float");
    public static readonly ProtodefTypeName Lf32 = Number("lf32", "float", order: ByteOrder.LittleEndian);
    public static readonly ProtodefTypeName F64 = Number("f64", "double");
    public static readonly ProtodefTypeName Lf64 = Number("lf64", "double", order: ByteOrder.LittleEndian);

    /// <summary>Every fixed-width number, in declaration order.</summary>
    public static readonly IReadOnlyList<ProtodefTypeName> Numbers =
    [
        I8, U8, I16, U16, Li16, Lu16, I32, U32, Li32, Lu32,
        I64, U64, Li64, Lu64, F32, Lf32, F64, Lf64
    ];

    #endregion

    private static readonly ProtodefTypeName[] All =
    [
        VarInt, VarLong, Void, String, Bool,
        Container, BitField, BitFlags, Buffer, Mapper, Array, Option, PrefixedString,
        Switch, CustomSwitch, TopBitSetTerminatedArray, RegistryEntryHolder,
        RegistryEntryHolderSet, Loop,
        .. Numbers
    ];

    /// <summary>Name (canonical or alias) → entry. The reader looks every array form up here.</summary>
    private static readonly FrozenDictionary<string, ProtodefTypeName> Lookup = BuildLookup();

    /// <summary>Node type → canonical name, used by <see cref="ProtodefTypeAnalyzer"/>.</summary>
    private static readonly FrozenDictionary<Type, string> KindNames = All
        .Where(entry => entry.NodeType is not null && entry.Form != ProtodefForm.Number)
        .ToFrozenDictionary(entry => entry.NodeType!, entry => entry.Name);

    public static bool TryGet(string name, out ProtodefTypeName entry) =>
        Lookup.TryGetValue(name, out entry!);

    public static string KindNameOf(ProtodefType type) =>
        KindNames.TryGetValue(type.GetType(), out var name)
            ? name
            : throw new InvalidOperationException($"Type {type.GetType()} is not supported.");

    private static FrozenDictionary<string, ProtodefTypeName> BuildLookup()
    {
        var lookup = new Dictionary<string, ProtodefTypeName>(StringComparer.Ordinal);
        foreach (var entry in All)
        {
            lookup.Add(entry.Name, entry);
            foreach (var alias in entry.Aliases)
                lookup.Add(alias, entry);
        }

        return lookup.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static ProtodefTypeName Primitive(string name, Type nodeType, Func<ProtodefType> create) =>
        new(name, ProtodefForm.Primitive, nodeType, create: create);

    private static ProtodefTypeName Number(
        string name,
        string clrName,
        bool signed = false,
        ByteOrder order = ByteOrder.BigEndian) =>
        new(name, ProtodefForm.Number, typeof(ProtodefNumericType), clrName, signed, order);
}
