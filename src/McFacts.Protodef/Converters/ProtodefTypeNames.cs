using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace Protodef.Converters;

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

    private static readonly FrozenDictionary<string, ProtodefTypeName> Lookup = BuildLookup();

    private static readonly FrozenDictionary<Type, string> KindNames = BuildKindNames();

    public static bool TryGet(string name, out ProtodefTypeName entry) =>
        Lookup.TryGetValue(name, out entry!);

    public static string KindNameOf(ProtodefType type) =>
        KindNames.TryGetValue(type.GetType(), out var name)
            ? name
            : throw new InvalidOperationException($"Type {type.GetType()} is not supported.");

    private static FrozenDictionary<Type, string> BuildKindNames()
    {
        var names = All
            .Where(entry => entry.NodeType is not null && entry.Form != ProtodefForm.Number)
            .ToDictionary(entry => entry.NodeType!, entry => entry.Name);
        names[typeof(ProtodefNamespace)] = "namespace";
        names[typeof(ProtodefProtocol)] = "protocol";
        return names.ToFrozenDictionary();
    }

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
