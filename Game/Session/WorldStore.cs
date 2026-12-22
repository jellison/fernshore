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
    const int MaxBytes = 16 * 1024 * 1024;
    static readonly UTF8Encoding Utf8 = new(false, true);
    readonly string root;
    readonly FileStream lease;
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

    static void Validate(DiskWorld save, bool reading=false)
    {
        if (save?.State == null || save.SavedUtc == default || save.History == null)
            throw new InvalidDataException("Incomplete coast save.");
        bool legacy=reading && save.State.Version is 1 or 2;
        bool wilderness = RecordFormat.IsNamed(save.State.Version);
        if (!wilderness && !legacy && !(reading && save.State.Version is 3 or 4 or 5 or 6) && save.State.Version != RecordFormat.Version)
            throw new InvalidDataException("Unsupported coast save version.");
        if (wilderness ? save.State.Camp?.Survival!=true || !RecordFormat.ValidName(save.State.WorldName)
                       : save.State.WorldName!=null)
            throw new InvalidDataException("World type mismatch.");
        if (save.State.Version<7 && save.State.Camp?.Survival==true) throw new InvalidDataException("Invalid legacy world mode.");
        if (!(legacy ? CoastKit.LegacyValid(save.State) : RecordFormat.Valid(save.State))) throw new InvalidDataException("Invalid coast save.");
        var keys = new HashSet<(string, long)>();
        foreach (var r in save.History)
        {
            if (r == null || !RecordFormat.IsId(r.Player) || r.Seq < 1 || !keys.Add((r.Player, r.Seq))
                || string.IsNullOrWhiteSpace(r.Op) || r.Op.Length > 64 || r.Note?.Length > 1024)
                throw new InvalidDataException("Invalid action history.");
        }
    }

    // Versions 7 and 8 predate the spear. Translate the retired tool on
    // disk reads only, before checking inventory and belt consistency.
    static void UpgradeTools(CoastState state)
    {
        static void Replace(Dictionary<string,int> items)
        {
            if(items==null || !items.Remove("knife",out int count))return;
            if(!items.TryAdd("spear",count))throw new InvalidDataException("Conflicting tool versions.");
        }
        if(state?.Camp?.Parts is {} parts)
            foreach(var part in parts)Replace(part?.Items);
        var frame=state?.Frame;
        if(frame?.Users is {} users)foreach(var user in users)
        {
            Replace(user?.Bag);
            if(user?.Belt is {} slots)
                for(int i=0;i<slots.Length;i++)if(slots[i]=="knife")slots[i]="spear";
        }
        Replace(frame?.Dino?.Pack?.Items);
        if(frame?.Herd is {} herd)foreach(var animal in herd)Replace(animal?.Pack?.Items);
        if(frame?.Danger?.Caches is {} caches)foreach(var cache in caches)Replace(cache?.Items);
    }

    static DiskWorld ReadFile(string path)
    {
        string text = ReadText(path, MaxBytes);
        if (text == null) return null;
        DiskWorld save;
        try { save = RecordFormat.Decode<DiskWorld>(text); }
        catch (JsonException ex) { throw new InvalidDataException("Unreadable coast save.", ex); }
        UpgradeTools(save?.State);
        Validate(save,true);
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
        var previous = (named ? ReadNamed(saved.State.World) : Read(seed,survival))?.State;
        if (!reset && previous != null &&
            (previous.World != saved.State.World || previous.Revision > saved.State.Revision ||
             previous.Seed!=seed || named && previous.Version!=saved.State.Version || previous.WorldName!=saved.State.WorldName))
            throw new InvalidDataException("The saved coast has changed.");
        // Pin the original once, separate from the rotating backup.
        if (previous?.Version is 1 or 2 or 3 or 4 or 5 or 6) {
            string original=path+".p"+previous.Version;
            if(!File.Exists(original))File.Copy(path,original);
        }
        Commit(path, RecordFormat.Encode(saved), previous != null, keepBackup:true);
        if (named) return; // Keep the classic seed selectors independent.
        string selection = survival ? SurvivalSeedPath : SeedPath;
        if ((survival ? LastSurvivalSeed : LastSeed) != seed || !File.Exists(selection))
            Commit(selection, seed.ToString(CultureInfo.InvariantCulture), File.Exists(selection));
        if (survival) LastSurvivalSeed = seed;
        else LastSeed = seed;
    }

    // Flush the complete replacement on the same volume before switching names.
    static void Commit(string path, string text, bool replace, bool keepBackup=false)
    {
        var bytes = Utf8.GetBytes(text);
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
