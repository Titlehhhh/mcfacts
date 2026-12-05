using System;
using System.Collections.Generic;
using System.Linq;
using MinecraftData;
using Protodef;
using Protodef.Enumerable;

namespace ProtoCore;

public static class ProtocolValidator
{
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
                CheckNamespace(ns, relativePath, problems);
            }
            catch (Exception exception)
            {
                problems.Add(Problem(
                    ns, relativePath, $"unexpected {exception.GetType().Name}: {exception.Message}"));
            }
        }

        return problems;
    }

    private static void CheckNamespace(
        FullnameNamespace ns,
        string relativePath,
        List<string> problems)
    {
        if (!ns.Types.TryGetValue("packet", out var packetType) || packetType is null)
        {
            problems.Add(Problem(ns, relativePath, "namespace declares no 'packet' type"));
            return;
        }

        if (packetType is not ProtodefContainer container)
        {
            problems.Add(Problem(
                ns, relativePath,
                $"unexpected shape: 'packet' is {NodeType(packetType)}, expected a container"));
            return;
        }

        if (Field(container, "params") is not ProtodefSwitch parameters || parameters.Fields is null)
        {
            problems.Add(Problem(
                ns, relativePath,
                $"unexpected shape: 'packet.params' is {NodeType(Field(container, "params"))}, " +
                "expected a switch with fields"));
            return;
        }

        if (Field(container, "name") is not ProtodefMapper ids)
        {
            problems.Add(Problem(
                ns, relativePath,
                $"unexpected shape: 'packet.name' is {NodeType(Field(container, "name"))}, " +
                "expected a mapper"));
            return;
        }

        var cases = parameters.Fields;

        AddDeclaredButMissing(parameters, ns, relativePath, problems);
        AddMappedButMissing(ids, cases, ns, relativePath, problems);
    }

    private static void AddDeclaredButMissing(
        ProtodefSwitch parameters,
        FullnameNamespace ns,
        string relativePath,
        List<string> problems)
    {
        foreach (var packet in ns.Types.Keys.Where(
                     key => key.StartsWith("packet_", StringComparison.Ordinal)))
        {
            if (Contains(parameters, packet))
                continue;

            problems.Add(Problem(
                ns, relativePath,
                $"packet '{packet}' is declared but missing from the 'params' switch"));
        }
    }

    private static void AddMappedButMissing(
        ProtodefMapper ids,
        Dictionary<string, ProtodefType> cases,
        FullnameNamespace ns,
        string relativePath,
        List<string> problems)
    {
        foreach (var (packetId, packetName) in ids.Mappings)
        {
            if (cases.ContainsKey(packetName))
                continue;

            problems.Add(Problem(
                ns, relativePath,
                $"packet id {packetId} maps to '{packetName}', " +
                "which is missing from the 'params' switch"));
        }
    }

    private static ProtodefType? Field(ProtodefContainer container, string name) =>
        container.Fields
            .FirstOrDefault(field => string.Equals(field.Name, name, StringComparison.Ordinal))
            ?.Type;

    private static string NodeType(ProtodefType? type) => type?.GetType().Name ?? "missing";

    private static string Problem(FullnameNamespace ns, string relativePath, string message) =>
        $"namespace {ns.Fullname} ({relativePath}): {message}";

    private static bool Contains(ProtodefSwitch sw, string name)
    {
        return sw.Fields!.Values
            .Select(value => value.ToString())
            .Any(value => value == name);
    }
}
