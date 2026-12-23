using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Only disposable copies of this sample reach the filesystem.
public static class WorldCatalogChecks
{
    public static int Run(DiskWorld sample)
    {
        if (sample.State.WorldName==null || !RecordFormat.Valid(sample.State))
            throw new ArgumentException("Expected a generated survival save.");
        int n=0;
        void Check(bool ok,string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            GD.Print("PASS  "+label);
            n++;
        }
        bool Refused(Action operation)
        {
            try { operation(); }
            catch (InvalidDataException) { return true; }
            return false;
        }
        var dir=Directory.CreateTempSubdirectory("fernshore-catalog-");
        try
        {
            string root=dir.FullName;
            string worlds=Path.Combine(root,"worlds");
            string FileFor(string id)=>Path.Combine(worlds,id+".json");
            var time=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
            var first=sample with {SavedUtc=time, State=sample.State with {WorldName="Juniper"}};
            var second=first with {SavedUtc=time.AddMinutes(1),State=first.State with {World=RecordFormat.Id()}};
            var coast=first with {SavedUtc=time.AddMinutes(-1),State=first.State with {
                World=RecordFormat.Id(),WorldName=null,Regions=null,
                Frame=first.State.Frame with {Herd=System.Array.Empty<HerdPose>(),Danger=new()}}};
            var later=first with {SavedUtc=time.AddMinutes(2),State=first.State with {
                Revision=first.State.Revision+1,Frame=first.State.Frame with { Seconds=first.State.Frame.Seconds+60 }}};
            var a=first.State.World;
            var b=second.State.World;
            using (var saves=new WorldStore(root))
            {
                Check(saves.ListWorlds().Count==0 && saves.ReadNamed(a)==null && !Directory.Exists(worlds),
                    "Opening an empty list creates no save slot");
                saves.Write(first);
                saves.Write(second);
                Check(!File.Exists(Path.Combine(root,"last-mode.txt")) &&
                    !File.Exists(Path.Combine(root,"last-survival-seed.txt")),
                    "Named worlds leave the legacy seed selectors untouched");
                saves.Write(coast);
                var rows=saves.ListWorlds();
                Check(rows.Count==3 && rows.All(w=>w.Seed==sample.State.Seed) &&
                    rows.Select(w=>w.Id).SequenceEqual(new[]{b,a,coast.State.World}),
                    "Two matching names and seeds coexist alongside the old Survival world");
                Check(!rows[2].Continental && rows[0].Continental && rows[1].Name=="Juniper" &&
                    rows[0].Pieces==sample.State.Camp.Parts.Length &&
                    rows.All(w=>saves.Read(w).State.World==w.Id),
                    "Each menu row reopens the exact selected identity");
                var before=File.ReadAllBytes(FileFor(a));
                saves.Write(later);
                Check(File.ReadAllBytes(FileFor(a)+".bak").SequenceEqual(before) &&
                    saves.ListWorlds().First().Seconds==later.State.Frame.Seconds,
                    "Saving promotes the current world and keeps its previous bytes in a rotating backup");
                Check(Refused(()=>saves.Write(first)) && Refused(()=>saves.Reset(first)),
                    "Stale saves and legacy resets cannot overwrite named slots");
                Check(Refused(()=>saves.Read(rows[0] with {Seed=unchecked(rows[0].Seed+1)})) &&
                    Refused(()=>saves.Read(rows[2] with {Id=b})) &&
                    Refused(()=>saves.Read(rows[0] with {Id=RecordFormat.Id()})),
                    "Missing files and changed selections fail without generating substitutes");
                Check(Refused(()=>saves.ReadNamed("../profile")) &&
                    Refused(()=>saves.Write(first with {State=first.State with {WorldName=" "}})),
                    "World paths require stable IDs and blank display names are rejected");
            }
            using var reopened=new WorldStore(root);
            var latest=reopened.ListWorlds().First();
            Check(latest.Id==a && reopened.Read(latest).State.Revision==later.State.Revision &&
                reopened.ReadNamed(b).State.Revision==second.State.Revision &&
                reopened.Read(sample.State.Seed,true).State.World==coast.State.World,
                "Relaunch restores the newest slot and preserves the other two worlds");
            File.WriteAllText(FileFor(a),"{broken");
            File.Copy(FileFor(b),FileFor(RecordFormat.Id()));
            File.WriteAllText(Path.Combine(root,"coast-1.json"),"{}");
            File.WriteAllText(Path.Combine(root,"notes.json"),"{}");
            var usable=reopened.ListWorlds();
            Check(reopened.UnreadableCount==2 && usable.Count==2 && usable.First().Id==b &&
                reopened.ListWorlds().Count==2 && reopened.UnreadableCount==2,
                "The catalog ignores retired coast files and counts only damaged playable slots");
            var retired=first with {State=first.State with {World=RecordFormat.Id(),Version=RecordFormat.Oldest-1}};
            string old=RecordFormat.Encode(retired);
            File.WriteAllText(FileFor(retired.State.World),old);
            Check(reopened.ListWorlds().Count==2 && reopened.UnreadableCount==3 &&
                Refused(()=>reopened.ReadNamed(retired.State.World)) && Refused(()=>reopened.Write(retired)) &&
                File.ReadAllText(FileFor(retired.State.World))==old,
                "A world from an earlier build is listed as unreadable and its file is left alone");
            Check(Refused(()=>reopened.Read(latest)) && Refused(()=>reopened.Write(later)) &&
                File.ReadAllText(FileFor(a))=="{broken" && File.Exists(FileFor(a)+".bak"),
                "Damaged primary files and backups survive failed reads and writes");
            // A world from the previous format spells out every animal. It opens as
            // it is and takes the current form with its next save.
            var plain=new System.Text.Json.JsonSerializerOptions{DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull};
            var eleven=first with {State=first.State with {World=RecordFormat.Id(),Version=11}};
            string written=System.Text.Json.JsonSerializer.Serialize(eleven,plain);
            File.WriteAllText(FileFor(eleven.State.World),written);
            var opened=reopened.ReadNamed(eleven.State.World);
            string Animals(DiskWorld w)=>System.Text.Json.JsonSerializer.Serialize(w.State.Frame,plain);
            Check(opened.State.Version==RecordFormat.Version && opened.State.Frame.Herd.Length>0 && Animals(opened)==Animals(eleven) &&
                opened.State.Regions.SequenceEqual(eleven.State.Regions,EqualityComparer<RegionState>.Create((x,y)=>
                    x.At==y.At && x.Capacity==y.Capacity && x.Turn==y.Turn)),"A format 11 world opens with the same animals and regions");
            reopened.Write(opened);
            Check(Animals(reopened.ReadNamed(eleven.State.World))==Animals(eleven) &&
                new FileInfo(FileFor(eleven.State.World)).Length<written.Length*.8,"Saving it again keeps every animal in a smaller file");
            return n;
        }
        finally { dir.Delete(true); }
    }
}
