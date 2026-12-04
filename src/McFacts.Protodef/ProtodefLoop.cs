namespace Protodef;

public sealed class ProtodefLoop : ProtodefType
{
    public ProtodefLoop()
    {
        
    }

    private ProtodefLoop(ProtodefLoop other)
    {
        LoopName = other.LoopName;
        EndValue = other.EndValue;
        Type = (ProtodefType)other.Type.Clone();
        Type.Parent = this;
    }

    public string LoopName { get; set; }
    
    private ProtodefType _type;
    public uint EndValue { get; set; }

    public ProtodefType Type
    {
        get => _type;
        set => _type = value ?? throw new ArgumentNullException("value");
    }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            yield return new KeyValuePair<string?, ProtodefType>("type", Type);
        }
    }
    
    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        base.TryReplaceChild(key, oldChild, newChild);
        if (ReferenceEquals(Type, oldChild) || key == "type")
        {
            Type = newChild;
            return true;
        }

        return false;
    }

    public override object Clone()
    {
        return new ProtodefLoop(this);
    }
}
