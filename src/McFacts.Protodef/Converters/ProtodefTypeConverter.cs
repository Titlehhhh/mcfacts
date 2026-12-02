using System.Text.Json;
using System.Text.Json.Serialization;

namespace Protodef.Converters;

public static class ProtodefNames
{
    public const string Container = "container";
    public const string BitField = "bitfield";
    public const string Buffer = "buffer";
    public const string Mapper = "mapper";
    public const string Array = "array";
    public const string Option = "option";
    public const string PString = "pstring";
    public const string Switch = "switch";
    public const string TopBitSetTerminatedArray = "topBitSetTerminatedArray";
    public const string VarInt = "varint";
    public const string VarLong = "varlong";
    public const string Void = "void";
    public const string String = "string";
    public const string Bool = "bool";
    public const string Native = "native";

    #region Numbers

    public const string UInt8 = "uint8";
    public const string Int8 = "int8";
    public const string UInt16 = "uint16";
    public const string Int16 = "int16";
    public const string UInt32 = "uint32";
    public const string Int32 = "int32";
    public const string UInt64 = "uint64";
    public const string Int64 = "int64";
    public const string Float32 = "float32";
    public const string Float64 = "float64";

    #endregion
}

/// <summary>
/// Bridges <see cref="ProtodefType"/> and System.Text.Json without reflection: reading delegates
/// to <see cref="ProtodefJsonReader"/> and writing to <see cref="ProtodefJsonWriter"/>, so neither
/// direction builds serializer metadata at run time.
/// </summary>
public sealed class ProtodefTypeConverter : JsonConverter<ProtodefType>
{
    public override ProtodefType? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return ProtodefJsonReader.ReadType(document.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, ProtodefType value, JsonSerializerOptions options)
    {
        ProtodefJsonWriter.Write(writer, value);
    }
}
