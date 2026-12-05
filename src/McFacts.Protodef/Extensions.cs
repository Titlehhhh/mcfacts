using Protodef.Enumerable;
using Protodef.Primitive;

namespace Protodef;

public static class Extensions
{
    private static ProtodefType? ResolveUpwards(ProtodefType start, string name)
    {
        ProtodefType? node = start;

        while (node is not null)
        {
            if (node is ProtodefProtocol p)
            {
                if (p.TryFindType(name, out var found))
                    return found;
            }

            if (node is ProtodefNamespace ns)
            {
                if (ns.Types.TryGetValue(name, out var found))
                    return found;
            }

            node = node.Parent;
        }

        return null;
    }

    private static ProtodefType? ResolveAlias(ProtodefType start, string name)
    {
        var resolved = ResolveUpwards(start, name);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { name };

        while (resolved is ProtodefCustomType alias && !seen.Contains(alias.Name))
        {
            seen.Add(alias.Name);
            var next = ResolveUpwards(resolved, alias.Name);
            if (next is null) break;
            resolved = next;
        }

        return resolved;
    }

    private static bool IsDirectPrimitive(ProtodefType t) =>
        t is ProtodefVarInt or ProtodefVarLong or ProtodefBool
            or ProtodefString or ProtodefVoid or ProtodefNumericType
            or ProtodefPrefixedString;

    private static void ResolvePrimitiveAliasesInPlace(ProtodefType root)
    {
        var stack = new Stack<ProtodefType>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var current = stack.Pop();

            foreach (var (key, child) in current.Children.ToList())
            {
                if (child is ProtodefCustomType custom)
                {
                    var resolved = ResolveAlias(current, custom.Name);
                    if (resolved is not null && IsDirectPrimitive(resolved))
                    {
                        var primitiveClone = (ProtodefType)resolved.Clone();
                        if (!current.TryReplaceChild(key, child, primitiveClone))
                            throw new InvalidOperationException(
                                $"Failed to replace alias '{custom.Name}' with a primitive at '{current.Path}'.");
                    }
                }
                else
                {
                    stack.Push(child);
                }
            }
        }
    }

    extension(ProtodefType type)
    {
        public ProtodefType CreatePrimitiveResolvedCopy()
        {
            if (type.Clone() is not ProtodefType clone)
                throw new InvalidOperationException("Clone returned incorrect type");

            clone.Parent = type.Parent;
            ResolvePrimitiveAliasesInPlace(clone);
            clone.Parent = null;
            clone.FixParentsRecursive();

            return clone;
        }

        public void FixParentsRecursive()
        {
            type.ReparentChildren();
        }

        public bool IsVoid()
        {
            return type is ProtodefVoid;
        }

        public bool IsCustom(string name)
        {
            return IsCustom(type, [name]);
        }

        public bool IsCustom(IEnumerable<string> names)
        {
            return type is ProtodefCustomType custom && names.Contains(custom.Name);
        }
    }
}
