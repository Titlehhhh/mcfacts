using System;
using System.Collections.Generic;
using System.Linq;
using MinecraftData;
using Protodef;
using Protodef.Enumerable;

namespace ProtoCore;

/// <summary>
/// Checks the internal consistency of one parsed <c>protocol.json</c>: every packet type of a
/// namespace must have a schema in the namespace's <c>packet</c> switch, and every id of the
/// namespace's packet mapper must name an existing schema.
/// <para>
/// This validates the integrity of the minecraft-data checkout, not a request, so it is not part
/// of the normal load path: it costs time on every run and answers a question no command asks.
/// The <c>mcfacts validate</c> command runs it on demand.
/// </para>
/// </summary>
public static class ProtocolValidator
{
    /// <summary>
    /// Returns one entry per problem found, each already formatted for stderr. An empty list
    /// means the protocol is consistent. Never writes to the console and never throws for a
    /// malformed protocol: an unexpected failure while reading one namespace is reported as a
    /// problem like any other.
    /// </summary>
    public static IReadOnlyList<string> FindProblems(
        ProtodefProtocol protocol,
        ProtocolInfo info,
        DataRoot dataRoot)
    {
        var problems = new List<string>();
        var relativePath = $"{info.Path.RelativeTo(dataRoot.DataPath)}";

        foreach (var ns in protocol.EnumerateNamespaces())
        {
            try
            {
                var packets = ns.Types.Keys.Where(x => x.StartsWith("packet_"));

                var container = ns.Types["packet"] as ProtodefContainer;


                var mapper = container["params"] as ProtodefSwitch;

                foreach (var packet in packets)
                {
                    if (!Contains(mapper, packet))
                    {
                        problems.Add(Problem(ns, relativePath,
                            $"Packet {packet} does not contain in protocol {relativePath}"));
                    }
                }

                var ids = container["name"] as ProtodefMapper;
                foreach (var (packetId, packetName) in ids.Mappings)
                {
                    if (!mapper.Fields.ContainsKey(packetName))
                    {
                        problems.Add(Problem(ns, relativePath,
                            $"Packet {packetName} for id {packetId} does not contain in protocol {relativePath}"));
                    }
                }
            }
            catch (Exception e)
            {
                problems.Add(Problem(ns, relativePath, e.Message));
            }
        }

        return problems;
    }

    /// <summary>
    /// The diagnostic the loader used to print, kept as two lines so existing reports read the
    /// same and so the namespace and the file are named next to every problem.
    /// </summary>
    private static string Problem(
        FullnameNamespace ns,
        string relativePath,
        string message) =>
        $"Exception in namespace {ns.Fullname} path {relativePath}{Environment.NewLine}{message}";

    private static bool Contains(ProtodefSwitch sw, string name)
    {
        return sw.Fields.Values
            .Select(x=>x.ToString())
            .Any(x => x == name);
    }
}
