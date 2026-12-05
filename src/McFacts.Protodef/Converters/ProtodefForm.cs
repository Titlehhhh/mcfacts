namespace Protodef.Converters;

internal enum ProtodefForm
{
    Primitive,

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
