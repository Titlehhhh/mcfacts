using System;
using System.Collections.Generic;
using Protodef.Primitive;

namespace Protodef.Converters;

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

    public string Name { get; }

    public ProtodefForm Form { get; }

    public Type? NodeType { get; }

    public string? ClrName { get; }

    public bool Signed { get; }

    public ByteOrder Order { get; }

    public Func<ProtodefType>? Create { get; }

    public IReadOnlyList<string> Aliases { get; }

    public ProtodefNumericType CreateNumber()
    {
        if (Form != ProtodefForm.Number || ClrName is null)
            throw new InvalidOperationException($"'{Name}' is not a fixed-width number.");

        return new ProtodefNumericType(ClrName, Name, Signed, Order);
    }
}
