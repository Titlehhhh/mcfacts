using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using McFacts.Protocol.Repository;
using Protodef;
using Protodef.Enumerable;
using Protodef.Primitive;
using ProtoCore;

namespace McFacts.Protocol.Caching;

/// <summary>
/// Wire tags of the model cache. One byte per node; the value is part of the on-disk format,
/// so tags are never renumbered, only appended.
/// </summary>
internal static class ModelTags
{
    public const byte Void = 1;
    public const byte Bool = 2;
    public const byte VarInt = 3;
    public const byte VarLong = 4;
    public const byte String = 5;
    public const byte PrefixedString = 6;
    public const byte Numeric = 7;
    public const byte Custom = 8;
    public const byte Container = 9;
    public const byte Array = 10;
    public const byte Buffer = 11;
    public const byte Switch = 12;
    public const byte CustomSwitch = 13;
    public const byte Mapper = 14;
    public const byte BitField = 15;
    public const byte BitFlags = 16;
    public const byte Option = 17;
    public const byte Loop = 18;
    public const byte TopBitSetTerminatedArray = 19;
    public const byte RegistryEntryHolder = 20;
    public const byte RegistryEntryHolderSet = 21;
    public const byte Namespace = 22;
    public const byte Protocol = 23;
}

/// <summary>Growable little-endian byte sink used to assemble the cache body.</summary>
internal sealed class ByteSink
{
    private byte[] _buffer = new byte[4096];
    private int _length;

    public int Length => _length;

    public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _length);

    private Span<byte> Reserve(int size)
    {
        if (_length + size > _buffer.Length)
        {
            var capacity = _buffer.Length;
            while (capacity < _length + size)
                capacity *= 2;
            Array.Resize(ref _buffer, capacity);
        }

        var span = _buffer.AsSpan(_length, size);
        _length += size;
        return span;
    }

    public void WriteByte(byte value) => Reserve(1)[0] = value;

    public void WriteInt32(int value) => BinaryPrimitives.WriteInt32LittleEndian(Reserve(4), value);

    public void WriteUInt32(uint value) => BinaryPrimitives.WriteUInt32LittleEndian(Reserve(4), value);

    public void WriteBytes(ReadOnlySpan<byte> value) => value.CopyTo(Reserve(value.Length));

    public void WriteUtf8(string value)
    {
        var byteCount = Encoding.UTF8.GetByteCount(value);
        WriteInt32(byteCount);
        Encoding.UTF8.GetBytes(value, Reserve(byteCount));
    }

    public byte[] ToArray() => _buffer.AsSpan(0, _length).ToArray();
}

/// <summary>Little-endian reader over the cache bytes; throws <see cref="InvalidDataException"/> on truncation.</summary>
internal sealed class ByteReader(byte[] data)
{
    private int _position;

    public int Remaining => data.Length - _position;

    public byte ReadByte()
    {
        if (_position >= data.Length) throw new InvalidDataException("Unexpected end of the model cache.");
        return data[_position++];
    }

    public ReadOnlySpan<byte> ReadBytes(int count)
    {
        if (count < 0 || count > Remaining) throw new InvalidDataException("Unexpected end of the model cache.");
        var span = data.AsSpan(_position, count);
        _position += count;
        return span;
    }

    public int ReadInt32()
    {
        if (Remaining < 4) throw new InvalidDataException("Unexpected end of the model cache.");
        var value = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(_position, 4));
        _position += 4;
        return value;
    }

    public uint ReadUInt32()
    {
        if (Remaining < 4) throw new InvalidDataException("Unexpected end of the model cache.");
        var value = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(_position, 4));
        _position += 4;
        return value;
    }

    public string ReadUtf8()
    {
        var count = ReadInt32();
        if (count < 0 || count > Remaining) throw new InvalidDataException("Invalid string length in the model cache.");
        var span = ReadBytes(count);
        return Encoding.UTF8.GetString(span);
    }

    public int ReadCount(int max)
    {
        var count = ReadInt32();
        if (count < 0 || count > max) throw new InvalidDataException("Invalid item count in the model cache.");
        return count;
    }

    /// <summary>
    /// Reads a collection size, bounded by what the remaining bytes could describe. Every item
    /// takes at least four bytes, so a larger count can only come from a corrupt file.
    /// </summary>
    public int ReadCount() => ReadCount(Remaining / 4);
}

/// <summary>
/// Writes one protocol data model: every unique in-range <c>protocol.json</c> tree, the
/// versioned type histories as references into those trees, and the native type names.
/// </summary>
/// <remarks>
/// Node identity is preserved on the wire through a node id space: ids are handed out in the
/// order the reader will construct the nodes (children before parents), so a history range can
/// point at a node inside any tree without duplicating it. Parents are not written; the reader
/// restores them with <see cref="ProtodefType.OnDeserialized"/> exactly as JSON parsing does.
/// </remarks>
internal sealed class ModelGraphWriter
{
    private const byte AnonNull = 0;
    private const byte AnonFalse = 1;
    private const byte AnonTrue = 2;

    private readonly ByteSink _body = new();
    private readonly Dictionary<string, int> _stringIds = new(StringComparer.Ordinal);
    private readonly List<string> _strings = new();
    private readonly Dictionary<ProtodefType, int> _nodeIds =
        new(ReferenceEqualityComparer.Instance);

    // 0 is reserved for "no node", so the first real node is 1.
    private int _nextNodeId = 1;

    public byte[] Write(
        IReadOnlyList<ProtocolFileGroup> groups,
        IReadOnlyDictionary<string, TypeHistory> histories,
        string[] nativeTypes,
        byte[] fingerprint)
    {
        _body.WriteInt32(groups.Count);
        foreach (var group in groups)
        {
            WriteString(group.RelativePath);
            WriteNode(group.ParsedProtocol);
        }

        _body.WriteInt32(nativeTypes.Length);
        foreach (var name in nativeTypes)
            WriteString(name);

        _body.WriteInt32(histories.Count);
        foreach (var (key, history) in histories)
        {
            WriteString(key);
            WriteString(history.Id);
            WriteString(history.Name);

            _body.WriteInt32(history.History.Count);
            foreach (var (range, node) in history.History)
            {
                _body.WriteInt32(range.From);
                _body.WriteInt32(range.To);
                _body.WriteInt32(NodeId(history.Id, node));
            }
        }

        var table = new ByteSink();
        table.WriteInt32(_strings.Count);
        foreach (var value in _strings)
            table.WriteUtf8(value);

        var file = new ByteSink();
        file.WriteBytes(ModelBinaryFormat.Magic);
        file.WriteInt32(ModelBinaryFormat.FormatVersion);
        file.WriteBytes(fingerprint);
        file.WriteBytes(table.WrittenSpan);
        file.WriteBytes(_body.WrittenSpan);
        return file.ToArray();
    }

    private int NodeId(string historyId, ProtodefType? node)
    {
        if (node is null) return 0;
        if (_nodeIds.TryGetValue(node, out var id)) return id;

        // Every history entry is a node of one of the parsed protocol trees, so a miss means
        // the writer and the loader disagree about the model and the cache would be wrong.
        throw new InvalidOperationException(
            $"Type history '{historyId}' references a node outside the parsed protocol trees.");
    }

    private void WriteString(string value) => _body.WriteInt32(StringId(value));

    private void WriteNullableString(string? value) =>
        _body.WriteInt32(value is null ? -1 : StringId(value));

    private int StringId(string value)
    {
        if (_stringIds.TryGetValue(value, out var id)) return id;
        id = _strings.Count;
        _strings.Add(value);
        _stringIds.Add(value, id);
        return id;
    }

    private void WriteNode(ProtodefType node)
    {
        switch (node)
        {
            case ProtodefVoid:
                _body.WriteByte(ModelTags.Void);
                break;
            case ProtodefBool:
                _body.WriteByte(ModelTags.Bool);
                break;
            case ProtodefVarInt:
                _body.WriteByte(ModelTags.VarInt);
                break;
            case ProtodefVarLong:
                _body.WriteByte(ModelTags.VarLong);
                break;
            case ProtodefString:
                _body.WriteByte(ModelTags.String);
                break;
            case ProtodefNumericType numeric:
                _body.WriteByte(ModelTags.Numeric);
                WriteString(numeric.NetName);
                WriteString(numeric.ProtodefName);
                _body.WriteByte(numeric.Signed ? (byte)1 : (byte)0);
                _body.WriteByte((byte)numeric.Order);
                break;
            case ProtodefCustomType custom:
                _body.WriteByte(ModelTags.Custom);
                WriteString(custom.Name);
                break;
            case ProtodefPrefixedString prefixed:
                _body.WriteByte(ModelTags.PrefixedString);
                WriteNode(prefixed.CountType);
                break;
            case ProtodefContainer container:
                _body.WriteByte(ModelTags.Container);
                _body.WriteInt32(container.Fields.Count);
                foreach (var field in container.Fields)
                {
                    _body.WriteByte(AnonKind(field.Anon));
                    WriteNullableString(field.Name);
                    WriteNode(field.Type);
                }

                break;
            case ProtodefArray array:
                _body.WriteByte(ModelTags.Array);
                WriteNode(array.Type);
                _body.WriteByte(array.CountType is null ? (byte)0 : (byte)1);
                if (array.CountType is not null) WriteNode(array.CountType);
                WriteCount(array.Count);
                break;
            case ProtodefBuffer buffer:
                _body.WriteByte(ModelTags.Buffer);
                _body.WriteByte(buffer.CountType is null ? (byte)0 : (byte)1);
                if (buffer.CountType is not null) WriteNode(buffer.CountType);
                WriteCount(buffer.Count);
                _body.WriteByte(buffer.Rest is null ? (byte)0 : buffer.Rest.Value ? (byte)2 : (byte)1);
                break;
            case ProtodefCustomSwitch customSwitch:
                _body.WriteByte(ModelTags.CustomSwitch);
                WriteString(customSwitch.Owner ?? string.Empty);
                WriteSwitch(customSwitch);
                break;
            case ProtodefSwitch sw:
                _body.WriteByte(ModelTags.Switch);
                WriteSwitch(sw);
                break;
            case ProtodefMapper mapper:
                _body.WriteByte(ModelTags.Mapper);
                WriteNode(mapper.Type);
                _body.WriteInt32(mapper.Mappings.Count);
                foreach (var mapping in mapper.Mappings)
                {
                    WriteString(mapping.Key);
                    WriteNullableString(mapping.Value);
                }

                break;
            case ProtodefBitField bitField:
                _body.WriteByte(ModelTags.BitField);
                var nodes = new List<ProtodefBitFieldNode>(bitField);
                _body.WriteInt32(nodes.Count);
                foreach (var fieldNode in nodes)
                {
                    WriteString(fieldNode.Name);
                    _body.WriteInt32(fieldNode.Size);
                    _body.WriteByte(fieldNode.Signed ? (byte)1 : (byte)0);
                }

                break;
            case ProtodefBitFlags bitFlags:
                _body.WriteByte(ModelTags.BitFlags);
                WriteString(bitFlags.Type);
                _body.WriteInt32(bitFlags.Flags.Length);
                foreach (var flag in bitFlags.Flags)
                {
                    if (flag is string text)
                    {
                        _body.WriteByte(1);
                        WriteString(text);
                    }
                    else if (flag is null)
                    {
                        _body.WriteByte(0);
                    }
                    else
                    {
                        throw new NotSupportedException(
                            $"Bit flag value of type {flag.GetType().Name} cannot be cached.");
                    }
                }

                _body.WriteByte(bitFlags.Big ? (byte)1 : (byte)0);
                _body.WriteInt32(bitFlags.Shift);
                break;
            case ProtodefOption option:
                _body.WriteByte(ModelTags.Option);
                WriteNode(option.Type);
                break;
            case ProtodefLoop loop:
                _body.WriteByte(ModelTags.Loop);
                WriteString(loop.LoopName);
                _body.WriteUInt32(loop.EndValue);
                WriteNode(loop.Type);
                break;
            case ProtodefTopBitSetTerminatedArray topBitSet:
                _body.WriteByte(ModelTags.TopBitSetTerminatedArray);
                WriteNode(topBitSet.Type);
                break;
            case ProtodefRegistryEntryHolder holder:
                _body.WriteByte(ModelTags.RegistryEntryHolder);
                WriteString(holder.BaseName);
                WriteField(holder.Otherwise);
                break;
            case ProtodefRegistryEntryHolderSet holderSet:
                _body.WriteByte(ModelTags.RegistryEntryHolderSet);
                WriteField(holderSet.Base);
                WriteField(holderSet.Otherwise);
                break;
            case ProtodefNamespace ns:
                _body.WriteByte(ModelTags.Namespace);
                _body.WriteInt32(ns.Types.Count);
                foreach (var (key, child) in ns.Types)
                {
                    WriteString(key);
                    WriteNode(child);
                }

                break;
            case ProtodefProtocol protocol:
                _body.WriteByte(ModelTags.Protocol);
                _body.WriteInt32(protocol.Types.Count);
                foreach (var (key, child) in protocol.Types)
                {
                    WriteString(key);
                    WriteNode(child);
                }

                _body.WriteInt32(protocol.Namespaces.Count);
                foreach (var (key, child) in protocol.Namespaces)
                {
                    WriteString(key);
                    WriteNode(child);
                }

                break;
            default:
                throw new NotSupportedException(
                    $"Type {node.GetType().Name} cannot be cached.");
        }

        // Ids follow the order in which the reader will construct the nodes (children first),
        // which is why they are assigned after the children have been written.
        _nodeIds[node] = _nextNodeId++;
    }

    private void WriteSwitch(ProtodefSwitch sw)
    {
        WriteString(sw.CompareTo);
        WriteNullableString(sw.CompareToValue);

        _body.WriteByte(sw.Fields is null ? (byte)0 : (byte)1);
        if (sw.Fields is not null)
        {
            _body.WriteInt32(sw.Fields.Count);
            foreach (var (key, child) in sw.Fields)
            {
                WriteString(key);
                WriteNode(child);
            }
        }

        _body.WriteByte(sw.Default is null ? (byte)0 : (byte)1);
        if (sw.Default is not null) WriteNode(sw.Default);
    }

    private void WriteField(ProtodefContainerField field)
    {
        _body.WriteByte(AnonKind(field.Anon));
        WriteNullableString(field.Name);
        WriteNode(field.Type);
    }

    private void WriteCount(object? count)
    {
        switch (count)
        {
            case null:
                _body.WriteByte(0);
                break;
            case int value:
                _body.WriteByte(1);
                _body.WriteInt32(value);
                break;
            case string text:
                _body.WriteByte(2);
                WriteString(text);
                break;
            default:
                throw new NotSupportedException(
                    $"Count value of type {count.GetType().Name} cannot be cached.");
        }
    }

    private static byte AnonKind(bool? anon) =>
        anon is null ? AnonNull : anon.Value ? AnonTrue : AnonFalse;
}

/// <summary>
/// Reads a model written by <see cref="ModelGraphWriter"/>. Every node is constructed before
/// its parent, so node ids line up with the writer's ids and history ranges can be resolved
/// without a second pass.
/// </summary>
internal sealed class ModelGraphReader
{
    private readonly ByteReader _reader;
    private readonly string[] _strings;
    private readonly List<ProtodefType> _nodes = [];

    private ModelGraphReader(ByteReader reader, string[] strings)
    {
        _reader = reader;
        _strings = strings;
        // Id 0 means "no node"; keep a hole so ids index straight into the list.
        _nodes.Add(null!);
    }

    public static CachedProtocolModel Read(byte[] file, byte[] fingerprint, ProtocolMap map)
    {
        var reader = new ByteReader(file);

        if (!reader.ReadBytes(ModelBinaryFormat.Magic.Length).SequenceEqual(ModelBinaryFormat.Magic))
            throw new InvalidDataException("Not a mcfacts model cache.");

        var version = reader.ReadInt32();
        if (version != ModelBinaryFormat.FormatVersion)
            throw new InvalidDataException($"Unsupported model cache format {version}.");

        if (!reader.ReadBytes(fingerprint.Length).SequenceEqual(fingerprint))
            throw new InvalidDataException("Model cache fingerprint does not match the data.");

        var stringCount = reader.ReadCount();
        var strings = new string[stringCount];
        for (var i = 0; i < stringCount; i++)
            strings[i] = reader.ReadUtf8();

        var self = new ModelGraphReader(reader, strings);
        var groups = ProtocolFileGroups.Enumerate(map);

        var groupCount = reader.ReadCount(groups.Count);
        if (groupCount != groups.Count)
            throw new InvalidDataException("Model cache lists a different set of protocol files.");

        for (var i = 0; i < groupCount; i++)
        {
            var relativePath = self.ReadString();
            if (!string.Equals(relativePath, groups[i].RelativePath, StringComparison.Ordinal))
                throw new InvalidDataException("Model cache protocol file order does not match the data.");

            if (self.ReadNode() is not ProtodefProtocol protocol)
                throw new InvalidDataException("Model cache protocol entry is not a protocol node.");

            foreach (var entry in groups[i].Entries)
                entry.Protocol = protocol;
        }

        var nativeCount = reader.ReadCount();
        var nativeTypes = new string[nativeCount];
        for (var i = 0; i < nativeCount; i++)
            nativeTypes[i] = self.ReadString();

        var historyCount = reader.ReadCount();
        var histories = new Dictionary<string, TypeHistory>(historyCount, StringComparer.Ordinal);
        for (var i = 0; i < historyCount; i++)
        {
            var key = self.ReadString();
            var id = self.ReadString();
            var name = self.ReadString();

            var rangeCount = reader.ReadCount();
            var ranges = new Dictionary<ProtocolRange, ProtodefType?>(rangeCount);
            for (var r = 0; r < rangeCount; r++)
            {
                var from = reader.ReadInt32();
                var to = reader.ReadInt32();
                var nodeId = reader.ReadInt32();
                if (nodeId < 0 || nodeId >= self._nodes.Count)
                    throw new InvalidDataException("Model cache refers to an unknown node.");

                ranges.Add(new ProtocolRange(from, to), nodeId == 0 ? null : self._nodes[nodeId]);
            }

            histories.Add(key, new TypeHistory { Id = id, Name = name, History = ranges });
        }

        if (reader.Remaining != 0)
            throw new InvalidDataException("Model cache has trailing bytes.");

        return new CachedProtocolModel(histories, nativeTypes);
    }

    private ProtodefType ReadNode()
    {
        var tag = _reader.ReadByte();
        ProtodefType node;

        switch (tag)
        {
            case ModelTags.Void:
                node = new ProtodefVoid();
                break;
            case ModelTags.Bool:
                node = new ProtodefBool();
                break;
            case ModelTags.VarInt:
                node = new ProtodefVarInt();
                break;
            case ModelTags.VarLong:
                node = new ProtodefVarLong();
                break;
            case ModelTags.String:
                node = new ProtodefString();
                break;
            case ModelTags.Numeric:
                node = new ProtodefNumericType(
                    ReadString(),
                    ReadString(),
                    _reader.ReadByte() != 0,
                    (ByteOrder)_reader.ReadByte());
                break;
            case ModelTags.Custom:
                node = new ProtodefCustomType(ReadString());
                break;
            case ModelTags.PrefixedString:
                node = new ProtodefPrefixedString(ReadNode());
                break;
            case ModelTags.Container:
            {
                var count = _reader.ReadCount();
                var fields = new List<ProtodefContainerField>(count);
                for (var i = 0; i < count; i++)
                {
                    var anon = ReadAnon();
                    var name = ReadNullableString();
                    fields.Add(new ProtodefContainerField(anon, name, ReadNode()));
                }

                node = new ProtodefContainer(fields);
                break;
            }

            case ModelTags.Array:
            {
                var type = ReadNode();
                var countType = _reader.ReadByte() != 0 ? ReadNode() : null;
                node = new ProtodefArray { Type = type, CountType = countType, Count = ReadCountValue() };
                break;
            }

            case ModelTags.Buffer:
            {
                var countType = _reader.ReadByte() != 0 ? ReadNode() : null;
                var count = ReadCountValue();
                var restKind = _reader.ReadByte();
                node = new ProtodefBuffer
                {
                    CountType = countType,
                    Count = count,
                    Rest = restKind == 0 ? null : restKind == 2
                };
                break;
            }

            case ModelTags.Switch:
            {
                var sw = new ProtodefSwitch();
                ReadSwitch(sw);
                node = sw;
                break;
            }

            case ModelTags.CustomSwitch:
            {
                var sw = new ProtodefCustomSwitch { Owner = ReadString() };
                ReadSwitch(sw);
                node = sw;
                break;
            }

            case ModelTags.Mapper:
            {
                var type = ReadNode();
                var count = _reader.ReadCount();
                var mappings = new Dictionary<string, string>(count);
                for (var i = 0; i < count; i++)
                {
                    var key = ReadString();
                    var value = ReadNullableString();
                    mappings.Add(key, value!);
                }

                node = new ProtodefMapper(type, mappings);
                break;
            }

            case ModelTags.BitField:
            {
                var count = _reader.ReadCount();
                var fieldNodes = new List<ProtodefBitFieldNode>(count);
                for (var i = 0; i < count; i++)
                {
                    fieldNodes.Add(new ProtodefBitFieldNode
                    {
                        Name = ReadString(),
                        Size = _reader.ReadInt32(),
                        Signed = _reader.ReadByte() != 0
                    });
                }

                node = new ProtodefBitField(fieldNodes);
                break;
            }

            case ModelTags.BitFlags:
            {
                var type = ReadString();
                var count = _reader.ReadCount();
                var flags = new object[count];
                for (var i = 0; i < count; i++)
                {
                    flags[i] = _reader.ReadByte() switch
                    {
                        0 => null!,
                        1 => ReadString(),
                        _ => throw new InvalidDataException("Invalid bit flag kind in the model cache.")
                    };
                }

                var big = _reader.ReadByte() != 0;
                node = new ProtodefBitFlags(type, flags, big, _reader.ReadInt32());
                break;
            }

            case ModelTags.Option:
                node = new ProtodefOption(ReadNode());
                break;
            case ModelTags.Loop:
                node = new ProtodefLoop
                {
                    LoopName = ReadString(),
                    EndValue = _reader.ReadUInt32(),
                    Type = ReadNode()
                };
                break;
            case ModelTags.TopBitSetTerminatedArray:
                node = new ProtodefTopBitSetTerminatedArray { Type = ReadNode() };
                break;
            case ModelTags.RegistryEntryHolder:
            {
                var baseName = ReadString();
                node = new ProtodefRegistryEntryHolder
                {
                    BaseName = baseName,
                    Otherwise = ReadField()
                };
                break;
            }

            case ModelTags.RegistryEntryHolderSet:
            {
                var baseField = ReadField();
                node = new ProtodefRegistryEntryHolderSet
                {
                    Base = baseField,
                    Otherwise = ReadField()
                };
                break;
            }

            case ModelTags.Namespace:
            {
                var count = _reader.ReadCount();
                var types = new Dictionary<string, ProtodefType>(count);
                for (var i = 0; i < count; i++)
                    types.Add(ReadString(), ReadNode());

                node = new ProtodefNamespace { Types = types };
                break;
            }

            case ModelTags.Protocol:
            {
                var typeCount = _reader.ReadCount();
                var types = new Dictionary<string, ProtodefType>(typeCount);
                for (var i = 0; i < typeCount; i++)
                    types.Add(ReadString(), ReadNode());

                var namespaceCount = _reader.ReadCount();
                var namespaces = new Dictionary<string, ProtodefNamespace>(namespaceCount);
                for (var i = 0; i < namespaceCount; i++)
                {
                    var key = ReadString();
                    if (ReadNode() is not ProtodefNamespace ns)
                        throw new InvalidDataException("Model cache namespace entry is not a namespace node.");
                    namespaces.Add(key, ns);
                }

                node = new ProtodefProtocol(types, namespaces);
                break;
            }

            default:
                throw new InvalidDataException($"Unknown model cache node tag {tag}.");
        }

        // Restores Parent/ParentName for this node's direct children; every node does the same,
        // so the whole tree ends up wired like the JSON loader wires it.
        node.OnDeserialized();
        _nodes.Add(node);
        return node;
    }

    private void ReadSwitch(ProtodefSwitch sw)
    {
        sw.CompareTo = ReadString();
        sw.CompareToValue = ReadNullableString();

        if (_reader.ReadByte() != 0)
        {
            var count = _reader.ReadCount();
            var fields = new Dictionary<string, ProtodefType>(count);
            for (var i = 0; i < count; i++)
                fields.Add(ReadString(), ReadNode());
            sw.Fields = fields;
        }

        if (_reader.ReadByte() != 0)
            sw.Default = ReadNode();
    }

    private ProtodefContainerField ReadField()
    {
        var anon = ReadAnon();
        var name = ReadNullableString();
        return new ProtodefContainerField(anon, name, ReadNode());
    }

    private object? ReadCountValue() =>
        _reader.ReadByte() switch
        {
            0 => null,
            1 => _reader.ReadInt32(),
            2 => ReadString(),
            _ => throw new InvalidDataException("Invalid count kind in the model cache.")
        };

    private bool? ReadAnon() =>
        _reader.ReadByte() switch
        {
            0 => null,
            1 => false,
            2 => true,
            _ => throw new InvalidDataException("Invalid anonymous flag in the model cache.")
        };

    private string ReadString() => ReadStringRef(_reader.ReadInt32());

    private string? ReadNullableString()
    {
        var id = _reader.ReadInt32();
        return id < 0 ? null : ReadStringRef(id);
    }

    private string ReadStringRef(int id)
    {
        if (id < 0 || id >= _strings.Length)
            throw new InvalidDataException("Model cache refers to an unknown string.");
        return _strings[id];
    }
}

