using System.Security.Cryptography;

namespace SeraphAtlas;

internal sealed class AtlasMigration(string root, AtlasIdentity owner, string source)
{
    private string Pending => Path.Combine(root, owner.Key + ".pending");
    private string Active => Path.Combine(root, owner.Key + ".active");
    private string Returned => Path.Combine(root, owner.Key + ".returned");
    private string EmptyConsent => "empty:" + owner.Key;
    private string Backup(string folder) => Path.Combine(folder, owner.Key + ".backup");
    private static string Consent(string folder) => Path.Combine(folder, "consent");
    private static string Receipt(string folder) => Path.Combine(folder, "verified");
    public bool HasState => Directory.Exists(Pending) || Directory.Exists(Active);
    public bool HasReturned => Directory.Exists(Returned);
    private string Request => Path.Combine(Active, "return");
    public Exception? ReturnError { get; private set; }
    public bool ReturnPending => File.Exists(Request);
    public DateTime? BackupDate
    {
        get
        {
            if (IsNewWorld(Active)) return null;
            var backup = new FileInfo(Backup(Active));
            if (!backup.Exists) throw new InvalidDataException("Missing backup.");
            return backup.LastWriteTime;
        }
    }
    public long EstimateMiB => 16 + (checked(new FileInfo(source).Length * 6) >> 20);

    public void Confirm() => SaveConsent(false);
    public void ConfirmNewWorld() => SaveConsent(true);

    private void SaveConsent(bool empty)
    {
        if (File.Exists(source) == empty || Directory.Exists(Active) || HasReturned)
            throw new InvalidOperationException("Unexpected migration state.");
        if (empty) RequireAbsent();
        if (Directory.Exists(Pending))
        {
            if (Directory.EnumerateFileSystemEntries(Pending).Any())
                throw new InvalidOperationException("Migration already pending.");
            Directory.Delete(Pending);
        }
        string draft = Path.Combine(root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(draft);
        try
        {
            File.WriteAllText(Consent(draft), empty ? EmptyConsent : owner.Key);
            Directory.Move(draft, Pending);
        }
        finally
        {
            if (Directory.Exists(draft)) Directory.Delete(draft, true);
        }
    }

    private bool IsNewWorld(string folder)
    {
        if (HasReturned || (Directory.Exists(Active) && Directory.Exists(Pending)))
            throw new InvalidDataException("Conflicting migration states.");
        string value = File.ReadAllText(Consent(folder));
        if (value == owner.Key) return false;
        if (value != EmptyConsent || File.Exists(Backup(folder)) || File.Exists(Receipt(folder)))
            throw new InvalidDataException("Consent mismatch.");
        RequireAbsent();
        return true;
    }

    private void RequireAbsent()
    {
        if (File.Exists(source) || Directory.Exists(source) || HasJournal)
            throw new InvalidDataException("Unexpected vanilla map.");
    }

    private bool HasJournal => File.Exists(source + "-wal") || File.Exists(source + "-journal");

    private FileStream Lock() => File.Open(Path.Combine(root, owner.Key + ".lock"),
        FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

    public void RequestReturn()
    {
        using var guard = Lock();
        if (!IsNewWorld(Active) && !File.Exists(Backup(Active)))
            throw new InvalidDataException("Missing backup.");
        string draft = Request + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(draft, owner.Key);
            File.Move(draft, Request, true);
        }
        finally { File.Delete(draft); }
    }

    // Only remove names produced by Atlas inside this owner's locked migration directory.
    private void DiscardInterruptedFiles(string folder)
    {
        static bool Token(string s) => s.Length == 32 && Guid.TryParseExact(s, "N", out _);
        foreach (string file in Directory.EnumerateFiles(folder))
        {
            string[] parts = Path.GetFileName(file).Split('.');
            bool temporary = parts switch
            {
                ["return", var token] => Token(token),
                [var key, "backup", var token, ..] when key == owner.Key && Token(token) =>
                    parts.Length == 3 || parts is [_, _, _, "verify"] ||
                    (parts is [_, _, _, "verify", var check] && Token(check)),
                [var name, var suffix, ..] when name.StartsWith("atlas-", StringComparison.Ordinal)
                    && Token(name[6..]) => parts.Length == 2 && suffix is "db" or "db-wal" or "db-shm"
                        || parts is [_, "db", var temp] && Token(temp),
                _ => false
            };
            if (temporary) File.Delete(file);
        }
    }

    // Called before vanilla constructs its terrain layer, never from the dialog.
    public AtlasStore? Open()
    {
        ReturnError = null;
        if (!HasState) return null;
        using var guard = Lock();
        bool published = Directory.Exists(Active);
        var folder = published ? Active : Pending;
        if (!published && !Directory.EnumerateFileSystemEntries(folder).Any()) return null;
        bool empty = IsNewWorld(folder);
        DiscardInterruptedFiles(folder);
        if (published && ReturnPending)
        {
            if (File.ReadAllText(Request) != owner.Key)
                throw new InvalidDataException("Return request mismatch.");
            try
            {
                RestoreAndArchive(empty);
                return null;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                ReturnError = error;
                return OpenActive();
            }
        }
        if (empty)
        {
            if (!published)
            {
                using (new AtlasStore(TrialConversion.StorePath(folder, owner), Convert.FromHexString(owner.Key), null)) { }
                RequireAbsent();
                Directory.Move(Pending, Active);
            }
            return OpenActive();
        }
        if (!published)
        {
            if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))!).AvailableFreeSpace < EstimateMiB << 20)
                throw new IOException("Insufficient space for migration.");
            var conversion = new TrialConversion(Pending, owner);
            if (!conversion.Run(source, true, int.MaxValue) || conversion.VerifiedSource == null)
                throw new InvalidDataException("Incomplete migration.");
            File.WriteAllBytes(Receipt(Pending), [.. conversion.VerifiedSource, .. Hash(Backup(Pending))]);
        }

        using var input = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.None);
        VerifySource(input, VerifiedReceipt(folder));
        if (!published) Directory.Move(Pending, Active);
        return OpenActive();
    }

    private AtlasStore OpenActive()
    {
        var store = TrialConversion.StorePath(Active, owner);
        if (new FileInfo(store).Length == 0)
            throw new InvalidDataException("Missing converted terrain.");
        return new AtlasStore(store, Convert.FromHexString(owner.Key), null);
    }

    private byte[] VerifiedReceipt(string folder)
    {
        var receipt = File.ReadAllBytes(Receipt(folder));
        if (HasJournal || receipt.Length != 64 || !File.Exists(Backup(folder)) ||
            !receipt.AsSpan(32).SequenceEqual(Hash(Backup(folder))))
            throw new InvalidDataException("Vanilla map or backup changed.");
        return receipt;
    }

    private void VerifySource(Stream input, byte[] receipt)
    {
        if (!receipt.AsSpan(0, 32).SequenceEqual(SHA256.HashData(input)) || HasJournal)
            throw new InvalidDataException("Vanilla map changed.");
    }

    // Closed maps only. A restart between restoration and archival rechecks the existing file.
    public bool ReturnToVanilla(bool confirmed)
    {
        if (!confirmed || !Directory.Exists(Active)) return false;
        using var guard = Lock();
        RestoreAndArchive(IsNewWorld(Active));
        return true;
    }

    private void RestoreAndArchive(bool empty)
    {
        if (empty)
        {
            Directory.Move(Active, Returned);
            return;
        }

        var receipt = VerifiedReceipt(Active);
        string check = Path.Combine(Active, "atlas-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            AtlasBackup.Restore(Backup(Active), check, owner);
            using (var restored = File.OpenRead(check)) VerifySource(restored, receipt);
            if (!File.Exists(source)) File.Move(check, source);
        }
        finally
        {
            File.Delete(check);
        }
        using var input = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.None);
        VerifySource(input, receipt);
        Directory.Move(Active, Returned);
    }

    private static byte[] Hash(string path)
    {
        using var file = File.OpenRead(path);
        return SHA256.HashData(file);
    }
}
