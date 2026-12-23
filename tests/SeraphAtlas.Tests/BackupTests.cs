using Xunit;

namespace SeraphAtlas.Tests;

public class BackupTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("atlas-backup-").FullName;
    private readonly AtlasIdentity id = new("local", "world", "profile");

    [Fact]
    public void VerifiedBackupIsFixedAndRestoresOnlyToNewDestination()
    {
        string source = Path.Combine(root, "original");
        string target = Path.Combine(root, "restored");
        byte[] data = new byte[65536];
        File.WriteAllBytes(source, data);
        string backup = AtlasBackup.Create(source, root, id);
        Assert.True(new FileInfo(backup).Length < data.Length);
        AtlasBackup.Restore(backup, target, id);
        Assert.Equal(data, File.ReadAllBytes(target));
        Assert.Throws<IOException>(() => AtlasBackup.Restore(backup, target, id));
        File.WriteAllText(source, "changed");
        Assert.Throws<IOException>(() => AtlasBackup.Create(source, root, id));
        Assert.Equal("changed", File.ReadAllText(source));
    }

    [Fact]
    public void TruncationAndMismatchedOwnerLeaveNoOutput()
    {
        string source = Path.Combine(root, "original");
        string target = Path.Combine(root, "restored");
        File.WriteAllBytes(source, [1,2,3]);
        string backup = AtlasBackup.Create(source, root, id);
        Assert.Throws<InvalidDataException>(() => AtlasBackup.Restore(backup, target, new("local","world","other")));
        using (var file = File.OpenWrite(backup)) file.SetLength(file.Length - 1);
        Assert.Throws<InvalidDataException>(() => AtlasBackup.Restore(backup, target, id));
        Assert.False(File.Exists(target));
        Assert.Equal(2, Directory.GetFiles(root).Length);
    }

    public void Dispose() => Directory.Delete(root, true);
}
