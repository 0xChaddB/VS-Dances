using ProtoBuf;

namespace DancesMod;

[ProtoContract]
public class DancePacket
{
    [ProtoMember(1)]
    public string Code { get; set; }

    [ProtoMember(2)]
    public bool ForceStop { get; set; }
}
