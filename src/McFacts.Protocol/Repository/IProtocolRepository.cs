using System.Collections.Generic;

namespace McFacts.Protocol.Repository;

public interface IProtocolRepository
{
    ProtocolRange GetSupportedProtocols();

    IEnumerable<string> GetTypes();
    IEnumerable<string> GetNativeTypes();
    Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets();

    PacketDefinition GetPacket(string id);
    PacketDefinition GetPacket(string nameSpace, string name);

    TypeHistory GetTypeHistory(string id);
    bool ContainsPacket(string id);
}
