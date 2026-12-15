using ProtoBuf;

namespace Modules.Setting;

[ProtoContract]
public sealed class SettingsSnapshotPacket
{
    [ProtoMember(1)] public string ModId { get; set; } = string.Empty;
    [ProtoMember(2)] public string Json { get; set; } = string.Empty;
    [ProtoMember(3)] public long Version { get; set; }
    [ProtoMember(4)] public bool IsAdmin { get; set; }
}

[ProtoContract]
public sealed class SettingsCommitRequestPacket
{
    [ProtoMember(1)] public string ModId { get; set; } = string.Empty;
    [ProtoMember(2)] public string Json { get; set; } = string.Empty;
}

[ProtoContract]
public sealed class SettingsCommitResultPacket
{
    [ProtoMember(1)] public string ModId { get; set; } = string.Empty;
    [ProtoMember(2)] public bool Success { get; set; }
    [ProtoMember(3)] public string Error { get; set; } = string.Empty;
}

[ProtoContract]
public sealed class SettingsSyncRequestPacket
{
    [ProtoMember(1)] public string ModId { get; set; } = string.Empty;
}

