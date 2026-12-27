using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

// One writer owns this directory. Only the chosen coast or survival JSON travels between hosts.
// The local profile remains here even when a different host's world is loaded.
public sealed partial class WorldStore : IDisposable
{
    const int MaxBytes = 512 * 1024 * 1024;
    static readonly UTF8Encoding Utf8 = new(false, true);
    readonly string root;
    readonly FileStream lease;
    // What this process last wrote. Autosaves need not read it all back while
    // nobody else has touched the file.
    readonly Dictionary<string,(CoastState State,long Length,DateTime Written)> written = new();
    bool disposed;

    public string Profile { get; }
    public int LastSeed { get; private set; } = 417;

    public int LastSurvivalSeed { get; private set; } = 417;

    public WorldStore(string root)
    {
        this.root = Path.GetFullPath(root);
        Directory.CreateDirectory(this.root);
        try
        {
            lease = File.Open(Path.Combine(this.root, "world.lock"), FileMode.OpenOrCreate,
                              FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex) { throw new IOException("Cannot lock saves. Is another game running?", ex); }

        try
        {
            string file = Path.Combine(this.root, "profile.txt");
            Profile = ReadText(file, 128)?.Trim().ToLowerInvariant();
            if (Profile == null)
            {
                Profile = RecordFormat.Id();
                Commit(file, Profile, false);
            }
            if (!RecordFormat.IsId(Profile)) throw new InvalidDataException("Invalid local profile.");
            if (int.TryParse(ReadText(SeedPath, 64), NumberStyles.Integer,
                             CultureInfo.InvariantCulture, out int seed)) LastSeed = seed;
            if (int.TryParse(ReadText(SurvivalSeedPath, 64), NumberStyles.Integer,
                             CultureInfo.InvariantCulture, out int fresh)) LastSurvivalSeed = fresh;
        }
        catch { Dispose(); throw; }
    }

    string SeedPath => Path.Combine(root, "last-seed.txt");
    string SurvivalSeedPath => Path.Combine(root, "last-survival-seed.txt");
    string CoastPath(int seed,bool survival) => Path.Combine(root, (survival ? "survival-" : "coast-") + seed.ToString(CultureInfo.InvariantCulture) + ".json");

    static string ReadText(string path, int limit)
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > limit) throw new InvalidDataException("Save file too large.");
            var bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
            return Utf8.GetString(bytes);
        }
        catch (FileNotFoundException) { return null; }
        catch (DecoderFallbackException ex) { throw new InvalidDataException("Invalid save text.", ex); }
    }

    static void Validate(DiskWorld save)
    {
        if (save?.State == null || save.SavedUtc == default || save.History == null)
            throw new InvalidDataException("Incomplete coast save.");
        if (save.State.Version != RecordFormat.Version) throw new InvalidDataException("Unsupported save version.");
        if (!RecordFormat.Valid(save.State)) throw new InvalidDataException("Invalid coast save.");
        var keys = new HashSet<(string, long)>();
        foreach (var r in save.History)
        {
            if (r == null || !RecordFormat.IsId(r.Player) || r.Seq < 1 || !keys.Add((r.Player, r.Seq))
                || string.IsNullOrWhiteSpace(r.Op) || r.Op.Length > 64 || r.Note?.Length > 1024)
                throw new InvalidDataException("Invalid action history.");
        }
    }

    // Raising a version number must never slide new ground under an old camp.
    static DiskWorld ReadFile(string path)
    {
        string text = ReadText(path, MaxBytes);
        if (text == null) return null;
        DiskWorld save;
        try { save = RecordFormat.Decode<DiskWorld>(text); }
        catch (JsonException ex) { throw new InvalidDataException("Unreadable coast save.", ex); }
        if (save?.State is { WorldName: not null, Version: < RecordFormat.OldestContinent })
            throw new RetiredWorldException(save);
        if (save?.State?.Version is >= RecordFormat.Oldest and < RecordFormat.Version)
            save = save with { State = save.State with { Version = RecordFormat.Version } };
        Validate(save);
        return save;
    }

    public DiskWorld Read(int seed,bool survival=false)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var save=ReadFile(CoastPath(seed,survival));
        if (save==null) return null;
        if (save.State.WorldName!=null) throw new InvalidDataException("Expected a coast save.");
        if (save.State.Camp.Survival != survival) throw new InvalidDataException("Coast mode mismatch.");
        if (save.State.Seed != seed) throw new InvalidDataException("Coast seed mismatch.");
        return save;
    }

    public void Write(DiskWorld saved) => Save(saved, false);
    public void Reset(DiskWorld fresh) => Save(fresh, true);

    void Save(DiskWorld saved, bool reset)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Validate(saved);
        int seed = saved.State.Seed;
        bool survival = saved.State.Camp.Survival;
        bool named = saved.State.WorldName!=null;
        if (named && reset) throw new InvalidDataException("Create a new world to start over.");
        string path = named ? NamedPath(saved.State.World) : CoastPath(seed,survival);
        if (named) Directory.CreateDirectory(WorldsPath);
        var previous = Unchanged(path) ?? (named ? ReadNamed(saved.State.World) : Read(seed,survival))?.State;
        if (!reset && previous != null &&
            (previous.World != saved.State.World || previous.Revision > saved.State.Revision ||
             previous.Seed!=seed || previous.WorldName!=saved.State.WorldName ||
             !Biomes.Same(previous.Biomes,saved.State.Biomes)))
            throw new InvalidDataException("The saved coast has changed.");
        Commit(path, RecordFormat.Bytes(saved), previous != null, keepBackup:true);
        // Only the header is compared later. Do not hold on to the animals.
        var info = new FileInfo(path);
        written[path] = (saved.State with { Frame = null, Terrain = null, Camp = null, Field = null, Regions = null },
            info.Length, info.LastWriteTimeUtc);
        if (named) return; // Keep the classic seed selectors independent.
        string selection = survival ? SurvivalSeedPath : SeedPath;
        if ((survival ? LastSurvivalSeed : LastSeed) != seed || !File.Exists(selection))
            Commit(selection, seed.ToString(CultureInfo.InvariantCulture), File.Exists(selection));
        if (survival) LastSurvivalSeed = seed;
        else LastSeed = seed;
    }

    CoastState Unchanged(string path)
    {
        var info = new FileInfo(path);
        return info.Exists && written.TryGetValue(path, out var last) &&
            info.Length == last.Length && info.LastWriteTimeUtc == last.Written ? last.State : null;
    }

    // Flush the complete replacement on the same volume before switching names.
    static void Commit(string path, string text, bool replace) => Commit(path, Utf8.GetBytes(text), replace);
    static void Commit(string path, byte[] bytes, bool replace, bool keepBackup=false)
    {
        if (bytes.Length > MaxBytes) throw new InvalidDataException("Save file too large.");
        string temp = path + "." + RecordFormat.Id() + ".tmp";
        try
        {
            using (var writer = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                writer.Write(bytes);
                writer.Flush(true);
            }
            if (replace) File.Replace(temp, path, keepBackup ? path + ".bak" : null);
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        lease.Dispose();
    }
}
