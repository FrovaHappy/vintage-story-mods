using ProtoBuf;

namespace Modules.Setting;

[ProtoContract]
public sealed class SettingsSnapshotPacket
{
    [ProtoMember(1)] public string ModId { get; set; } = string.Empty;
    [ProtoMember(2)] public string Json { get; set; } = string.Empty;
    [ProtoMember(3)] public long Version { get; set; }
    [ProtoMember(4)] public bool IsAdmin { get; set; }
    [ProtoMember(5)] public string Session { get; set; } = "";
    [ProtoMember(6)] public int Schema { get; set; }
    [ProtoMember(7)] public int Protocol { get; set; }
    [ProtoMember(8)] public string Client { get; set; } = "";
    [ProtoMember(9)] public long Sequence { get; set; }
    [ProtoMember(10)] public bool CanApply { get; set; }
}

[ProtoContract]
public sealed class SettingsCommitRequestPacket
{
    [ProtoMember(1)] public string ModId { get; set; } = string.Empty;
    [ProtoMember(2)] public string Json { get; set; } = string.Empty;
    [ProtoMember(3)] public string Session { get; set; } = "";
    [ProtoMember(4)] public int Schema { get; set; }
    [ProtoMember(5)] public string Id { get; set; } = "";
    [ProtoMember(6)] public long Revision { get; set; }
    [ProtoMember(7)] public string Promote { get; set; } = "";
    [ProtoMember(8)] public int Protocol { get; set; }
    [ProtoMember(9)] public string Client { get; set; } = "";
}

[ProtoContract]
public sealed class SettingsCommitResultPacket
{
    [ProtoMember(1)] public string ModId { get; set; } = string.Empty;
    [ProtoMember(2)] public bool Success { get; set; }
    [ProtoMember(3)] public string Error { get; set; } = string.Empty;
    [ProtoMember(4)] public string Id { get; set; } = "";
    [ProtoMember(5)] public SettingsSnapshotPacket? State { get; set; }
}

[ProtoContract]
public sealed class SettingsSyncRequestPacket
{
    [ProtoMember(1)] public string ModId { get; set; } = string.Empty;
    [ProtoMember(2)] public string Client { get; set; } = "";
    [ProtoMember(3)] public string Id { get; set; } = "";
    [ProtoMember(4)] public int Protocol { get; set; }
}

