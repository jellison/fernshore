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
    public const string Reason="This world is from before the land changed. It can't be opened. Its file is kept.";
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

    static WorldEntry Describe(DiskWorld save)
    {
        var s=save.State;
        bool alive(string id) => s.Frame.Danger?.Wounds?.GetValueOrDefault(id)?.Stage!="dead";
        int tames=s.Frame?.Herd?.Count(a=>a.Trait!=null && alive(a.Id))??0;
        if (s.Frame?.Dino is {} starter && alive(starter.Id)) tames++;
        return new WorldEntry(s.World,s.WorldName??$"Survival · {s.Seed}",s.Seed,
            s.WorldName!=null,save.SavedUtc,s.Frame?.Seconds??0,tames,s.Camp?.Parts?.Length??0,
            s.Version!=RecordFormat.Version);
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
                    var save=ReadFile(file);
                    if (save==null) continue;
                    var s=save.State;
                    if(!s.Camp.Survival)continue;
                    string expected=named ? NamedPath(s.World) : CoastPath(s.Seed,s.Camp.Survival);
                    if (named!=(s.WorldName!=null) || Path.GetFileName(expected)!=name)
                        throw new InvalidDataException("World filename mismatch.");
                    entries.Add(Describe(save));
                }
                catch (RetiredWorldException ex) when (named && RecordFormat.IsId(ex.World.State.World) &&
                    Path.GetFileName(NamedPath(ex.World.State.World))==name)
                {
                    entries.Add(Describe(ex.World));
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
                {
                    UnreadableCount++;
                }
            }
        }
        Scan(root,false);
        if (Directory.Exists(WorldsPath)) Scan(WorldsPath,true);
        return entries.OrderBy(w=>w.Retired).ThenByDescending(w=>w.SavedUtc)
            .ThenBy(w=>w.Name,StringComparer.OrdinalIgnoreCase).ThenBy(w=>w.Id,StringComparer.Ordinal).ToList();
    }
}
