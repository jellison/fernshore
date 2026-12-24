using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public sealed record WorldEntry(string Id, string Name, int Seed, bool Continental,
    DateTime SavedUtc, double Seconds, int Tames, int Pieces, bool Retired=false);

// A continent from before its land was reshaped. The file is sound and stays
// where it is, but this version cannot open it.
public sealed class RetiredWorldException(DiskWorld save) : IOException(Reason)
{
    public const string Reason="Made before the land changed. Can't be opened. File kept.";
    public DiskWorld World => save;
}

public sealed partial class WorldStore
{
    public int UnreadableCount { get; private set; }
    string WorldsPath => Path.Combine(root,"worlds");

    // Never use editable names for filenames. Two players can choose the same
    // label and seed and still have independent worlds and character records.
    string NamedPath(string id)
    {
        if (id?.Length!=32 || !RecordFormat.IsId(id)) throw new InvalidDataException("Invalid world ID.");
        return Path.Combine(WorldsPath,id.ToLowerInvariant()+".json");
    }

    public DiskWorld ReadNamed(string id)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        string path=NamedPath(id);
        if (!Directory.Exists(WorldsPath)) return null;
        var save=ReadFile(path);
        if (save!=null && (save.State.WorldName==null ||
            !string.Equals(save.State.World,id,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("World identity mismatch.");
        return save;
    }

    // Reopen the selected identity. A missing or replaced file must never
    // cause Load to silently generate a new world at the same seed.
    public DiskWorld Read(WorldEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var save=entry.Continental ? ReadNamed(entry.Id) : Read(entry.Seed,true);
        if (save==null || save.State.World!=entry.Id || save.State.Seed!=entry.Seed ||
            !save.State.Camp.Survival || (entry.Continental && save.State.WorldName!=entry.Name))
            throw new InvalidDataException("Saved world has changed. Refresh the list.");
        return save;
    }

    // Nobody has validated a retired world, so expect gaps anywhere in it.
    static WorldEntry Describe(DiskWorld save)
    {
        var s=save.State;
        bool alive(string id) => id==null || s.Frame.Danger?.Wounds?.GetValueOrDefault(id)?.Stage!="dead";
        int tames=s.Frame?.Herd?.Count(a=>a?.Trait!=null && alive(a.Id))??0;
        if (s.Frame?.Dino is {} starter && alive(starter.Id)) tames++;
        string name=s.WorldName==null ? $"Survival · {s.Seed}" :
            RecordFormat.ValidName(s.WorldName) ? s.WorldName : "Unnamed world";
        return new WorldEntry(s.World,name,s.Seed,
            s.WorldName!=null,save.SavedUtc,s.Frame?.Seconds??0,tames,s.Camp?.Parts?.Length??0,
            s.Version!=RecordFormat.Version);
    }

    // The row for one file, or null for one the list leaves out.
    WorldEntry EntryFor(string file,bool named)
    {
        DiskWorld save;
        try { save=ReadFile(file); }
        catch (RetiredWorldException ex) when (named) { save=ex.World; }
        if (save==null || save.State.Version==RecordFormat.Version && !save.State.Camp.Survival) return null;
        var s=save.State;
        string expected=named ? NamedPath(s.World) : CoastPath(s.Seed,true);
        if (named!=(s.WorldName!=null) || Path.GetFileName(expected)!=Path.GetFileName(file))
            throw new InvalidDataException("World filename mismatch.");
        return Describe(save);
    }

    // Read only primary save files. Opening a menu never converts a save,
    // writes a manifest, repairs files, or creates empty world directories.
    public List<WorldEntry> ListWorlds()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var entries=new List<WorldEntry>();
        UnreadableCount=0;
        void Scan(string folder,bool named)
        {
            foreach (var file in Directory.EnumerateFiles(folder,"*.json"))
            {
                string name=Path.GetFileName(file);
                if (!named && !name.StartsWith("survival-",StringComparison.Ordinal)) continue;
                try
                {
                    if (EntryFor(file,named) is {} entry)
                        entries.Add(entry);
                }
                // Whatever is wrong with one file, the others are still worth listing.
                catch (Exception) { UnreadableCount++; }
            }
        }
        Scan(root,false);
        if (Directory.Exists(WorldsPath)) Scan(WorldsPath,true);
        return entries.OrderBy(w=>w.Retired).ThenByDescending(w=>w.SavedUtc)
            .ThenBy(w=>w.Name,StringComparer.OrdinalIgnoreCase).ThenBy(w=>w.Id,StringComparer.Ordinal).ToList();
    }
}
