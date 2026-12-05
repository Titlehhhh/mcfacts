using Protodef.Enumerable;
using Protodef.Primitive;

namespace Protodef.Comparers;

public sealed class ProtodefTypeStructuralComparer : IEqualityComparer<ProtodefType>
{
    public static readonly ProtodefTypeStructuralComparer Instance = new();

    private ProtodefTypeStructuralComparer()
    {
    }

    public bool Equals(ProtodefType? x, ProtodefType? y)
    {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;
        if (x.GetType() != y.GetType()) return false;

        return x switch
        {
            ProtodefVarInt or ProtodefVarLong or ProtodefBool or ProtodefString or ProtodefVoid => true,
            ProtodefNumericType numeric => Equals(numeric, (ProtodefNumericType)y),
            ProtodefCustomType custom => custom.Name == ((ProtodefCustomType)y).Name,
            ProtodefContainer container => FieldsEqual(container, (ProtodefContainer)y),
            ProtodefArray array => ArrayEquals(array, (ProtodefArray)y),
            ProtodefBuffer buffer => BufferEquals(buffer, (ProtodefBuffer)y),
            ProtodefMapper mapper => MapperEquals(mapper, (ProtodefMapper)y),
            ProtodefCustomSwitch customSwitch => CustomSwitchEquals(customSwitch, (ProtodefCustomSwitch)y),
            ProtodefSwitch @switch => SwitchEquals(@switch, (ProtodefSwitch)y),
            ProtodefOption option => Equals(option.Type, ((ProtodefOption)y).Type),
            ProtodefLoop loop => LoopEquals(loop, (ProtodefLoop)y),
            ProtodefPrefixedString prefixed => Equals(prefixed.CountType, ((ProtodefPrefixedString)y).CountType),
            ProtodefTopBitSetTerminatedArray topBitSet => Equals(topBitSet.Type, ((ProtodefTopBitSetTerminatedArray)y).Type),
            ProtodefRegistryEntryHolder holder => HolderEquals(holder, (ProtodefRegistryEntryHolder)y),
            ProtodefRegistryEntryHolderSet holderSet => HolderSetEquals(holderSet, (ProtodefRegistryEntryHolderSet)y),
            ProtodefBitField bitField => BitFieldEquals(bitField, (ProtodefBitField)y),
            ProtodefBitFlags bitFlags => BitFlagsEquals(bitFlags, (ProtodefBitFlags)y),
            ProtodefNamespace ns => NamespaceEquals(ns, (ProtodefNamespace)y),
            ProtodefProtocol protocol => ProtocolEquals(protocol, (ProtodefProtocol)y),
            _ => throw new NotSupportedException(
                $"Structural comparison is not implemented for {x.GetType().FullName}.")
        };
    }

    public int GetHashCode(ProtodefType obj)
    {
        ArgumentNullException.ThrowIfNull(obj);

        return obj switch
        {
            ProtodefVarInt or ProtodefVarLong or ProtodefBool or ProtodefString or ProtodefVoid =>
                obj.GetType().GetHashCode(),
            ProtodefNumericType numeric => HashCode.Combine(
                obj.GetType(), numeric.NetName, numeric.ProtodefName, numeric.Signed, numeric.Order),
            ProtodefCustomType custom => HashCode.Combine(obj.GetType(), custom.Name),
            ProtodefContainer container => HashCode.Combine(
                obj.GetType(), FieldsHash(container)),
            ProtodefArray array => HashCode.Combine(
                obj.GetType(), NullableHash(array.Type), NullableHash(array.CountType), array.Count),
            ProtodefBuffer buffer => HashCode.Combine(
                obj.GetType(), NullableHash(buffer.CountType), buffer.Count, buffer.Rest),
            ProtodefMapper mapper => HashCode.Combine(
                obj.GetType(), NullableHash(mapper.Type), DictionaryHash(mapper.Mappings)),
            ProtodefCustomSwitch customSwitch => HashCode.Combine(
                obj.GetType(), customSwitch.Owner, SwitchHash(customSwitch)),
            ProtodefSwitch @switch => HashCode.Combine(obj.GetType(), SwitchHash(@switch)),
            ProtodefOption option => HashCode.Combine(obj.GetType(), NullableHash(option.Type)),
            ProtodefLoop loop => HashCode.Combine(
                obj.GetType(), loop.EndValue, loop.LoopName, NullableHash(loop.Type)),
            ProtodefPrefixedString prefixed => HashCode.Combine(obj.GetType(), NullableHash(prefixed.CountType)),
            ProtodefTopBitSetTerminatedArray topBitSet => HashCode.Combine(obj.GetType(), NullableHash(topBitSet.Type)),
            ProtodefRegistryEntryHolder holder => HashCode.Combine(
                obj.GetType(), holder.BaseName, FieldHash(holder.Otherwise)),
            ProtodefRegistryEntryHolderSet holderSet => HashCode.Combine(
                obj.GetType(), FieldHash(holderSet.Base), FieldHash(holderSet.Otherwise)),
            ProtodefBitField bitField => HashCode.Combine(obj.GetType(), BitFieldHash(bitField)),
            ProtodefBitFlags bitFlags => HashCode.Combine(
                obj.GetType(), bitFlags.Type, bitFlags.Big, bitFlags.Shift, FlagsHash(bitFlags.Flags)),
            ProtodefNamespace ns => HashCode.Combine(obj.GetType(), TypeMapHash(ns.Types)),
            ProtodefProtocol protocol => HashCode.Combine(
                obj.GetType(), TypeMapHash(protocol.Types), NamespacesHash(protocol.Namespaces)),
            _ => throw new NotSupportedException(
                $"Structural hashing is not implemented for {obj.GetType().FullName}.")
        };
    }

    private static bool Equals(ProtodefNumericType x, ProtodefNumericType y) =>
        x.NetName == y.NetName && x.ProtodefName == y.ProtodefName && x.Signed == y.Signed && x.Order == y.Order;

    private bool FieldsEqual(ProtodefContainer x, ProtodefContainer y)
    {
        if (x.Fields.Count != y.Fields.Count) return false;
        for (var index = 0; index < x.Fields.Count; index++)
        {
            var left = x.Fields[index];
            var right = y.Fields[index];
            if (left.Anon != right.Anon || left.Name != right.Name || left.WireIndex != right.WireIndex
                || !Equals(left.Type, right.Type))
                return false;
        }

        return true;
    }

    private bool ArrayEquals(ProtodefArray x, ProtodefArray y) =>
        Equals(x.Type, y.Type)
        && Equals(x.CountType, y.CountType)
        && Equals(x.Count, y.Count);

    private bool BufferEquals(ProtodefBuffer x, ProtodefBuffer y) =>
        Equals(x.CountType, y.CountType)
        && Equals(x.Count, y.Count)
        && x.Rest == y.Rest;

    private bool MapperEquals(ProtodefMapper x, ProtodefMapper y) =>
        Equals(x.Type, y.Type) && DictionariesEqual(x.Mappings, y.Mappings);

    private bool SwitchEquals(ProtodefSwitch x, ProtodefSwitch y) =>
        x.CompareTo == y.CompareTo
        && x.CompareToValue == y.CompareToValue
        && TypeMapsEqual(x.Fields, y.Fields)
        && Equals(x.Default, y.Default);

    private bool CustomSwitchEquals(ProtodefCustomSwitch x, ProtodefCustomSwitch y) =>
        x.Owner == y.Owner && SwitchEquals(x, y);

    private bool LoopEquals(ProtodefLoop x, ProtodefLoop y) =>
        x.EndValue == y.EndValue && x.LoopName == y.LoopName && Equals(x.Type, y.Type);

    private bool HolderEquals(ProtodefRegistryEntryHolder x, ProtodefRegistryEntryHolder y) =>
        x.BaseName == y.BaseName && FieldEquals(x.Otherwise, y.Otherwise);

    private bool HolderSetEquals(ProtodefRegistryEntryHolderSet x, ProtodefRegistryEntryHolderSet y) =>
        FieldEquals(x.Base, y.Base) && FieldEquals(x.Otherwise, y.Otherwise);

    private bool BitFieldEquals(ProtodefBitField x, ProtodefBitField y)
    {
        var left = x.ToList();
        var right = y.ToList();
        if (left.Count != right.Count) return false;
        for (var index = 0; index < left.Count; index++)
        {
            if (left[index].Name != right[index].Name
                || left[index].Size != right[index].Size
                || left[index].Signed != right[index].Signed)
                return false;
        }

        return true;
    }

    private bool BitFlagsEquals(ProtodefBitFlags x, ProtodefBitFlags y) =>
        x.Type == y.Type && x.Big == y.Big && x.Shift == y.Shift && x.Flags.SequenceEqual(y.Flags);

    private bool NamespaceEquals(ProtodefNamespace x, ProtodefNamespace y) => TypeMapsEqual(x.Types, y.Types);

    private bool ProtocolEquals(ProtodefProtocol x, ProtodefProtocol y)
    {
        if (!TypeMapsEqual(x.Types, y.Types)) return false;
        if (x.Namespaces.Count != y.Namespaces.Count) return false;

        var right = new Dictionary<string, ProtodefNamespace>(y.Namespaces, StringComparer.Ordinal);
        foreach (var kv in x.Namespaces)
        {
            if (!right.TryGetValue(kv.Key, out var other)) return false;
            if (kv.Value is null)
            {
                if (other is not null) return false;
                continue;
            }

            if (other is null || !NamespaceEquals(kv.Value, other)) return false;
        }

        return true;
    }

    private bool FieldEquals(ProtodefContainerField? x, ProtodefContainerField? y)
    {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;
        return x.Anon == y.Anon && x.Name == y.Name && x.WireIndex == y.WireIndex && Equals(x.Type, y.Type);
    }

    private static bool TypeMapsEqual(Dictionary<string, ProtodefType>? x, Dictionary<string, ProtodefType>? y)
    {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;
        if (x.Count != y.Count) return false;

        var right = new Dictionary<string, ProtodefType>(y, StringComparer.Ordinal);
        foreach (var kv in x)
        {
            if (!right.TryGetValue(kv.Key, out var other)) return false;
            if (!Instance.Equals(kv.Value, other)) return false;
        }

        return true;
    }

    private static bool DictionariesEqual(Dictionary<string, string>? x, Dictionary<string, string>? y)
    {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;
        if (x.Count != y.Count) return false;

        var right = new Dictionary<string, string>(y, StringComparer.Ordinal);
        foreach (var kv in x)
        {
            if (!right.TryGetValue(kv.Key, out var value)) return false;
            if (value != kv.Value) return false;
        }

        return true;
    }

    private static int NullableHash(ProtodefType? type) => type is null ? 0 : Instance.GetHashCode(type);

    private static int SwitchHash(ProtodefSwitch @switch) => HashCode.Combine(
        @switch.CompareTo,
        @switch.CompareToValue,
        TypeMapHash(@switch.Fields),
        NullableHash(@switch.Default));

    private static int FieldsHash(ProtodefContainer container)
    {
        var hash = new HashCode();
        foreach (var field in container.Fields)
            hash.Add(FieldHash(field));
        return hash.ToHashCode();
    }

    private static int FieldHash(ProtodefContainerField field) =>
        HashCode.Combine(field.Anon, field.Name, field.WireIndex, NullableHash(field.Type));

    private static int NamespacesHash(Dictionary<string, ProtodefNamespace>? namespaces)
    {
        if (namespaces is null) return 0;
        var hash = 0;
        foreach (var (key, value) in namespaces)
            hash ^= HashCode.Combine(key, value is null ? 0 : Instance.GetHashCode(value));
        return hash;
    }

    private static int TypeMapHash(Dictionary<string, ProtodefType>? types)
    {
        if (types is null) return 0;
        var hash = 0;
        foreach (var (key, value) in types)
            hash ^= HashCode.Combine(key, Instance.GetHashCode(value));
        return hash;
    }

    private static int DictionaryHash(Dictionary<string, string> dictionary)
    {
        var hash = 0;
        foreach (var (key, value) in dictionary)
            hash ^= HashCode.Combine(key, value);
        return hash;
    }

    private static int BitFieldHash(ProtodefBitField bitField)
    {
        var hash = new HashCode();
        foreach (var node in bitField)
            hash.Add(HashCode.Combine(node.Name, node.Size, node.Signed));
        return hash.ToHashCode();
    }

    private static int FlagsHash(object[] flags)
    {
        var hash = new HashCode();
        foreach (var flag in flags)
            hash.Add(flag);
        return hash.ToHashCode();
    }
}
