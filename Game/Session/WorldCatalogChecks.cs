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
            catch (Exception ex) when (ex is InvalidDataException or RetiredWorldException) { return true; }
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
            // Continents from before the land changed. The files themselves are sound.
            var plain=new System.Text.Json.JsonSerializerOptions{DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull};
            var kept=new Dictionary<string,(byte[] Bytes,DateTime Written)>();
            void Leave(string path,string text)
            {
                File.WriteAllText(path,text);
                File.SetLastWriteTimeUtc(path,time);
                kept[path]=(File.ReadAllBytes(path),File.GetLastWriteTimeUtc(path));
            }
            bool Untouched()=>kept.All(f=>File.ReadAllBytes(f.Key).SequenceEqual(f.Value.Bytes) && File.GetLastWriteTimeUtc(f.Key)==f.Value.Written);
            var retired=new List<DiskWorld>();
            foreach(int version in new[]{10,11,12})
            {
                var past=first with {SavedUtc=time.AddYears(1),State=first.State with {World=RecordFormat.Id(),Version=version,WorldName="Old "+version}};
                retired.Add(past);
                // Up to format 11 every animal was written out in full.
                Leave(FileFor(past.State.World),version<12?System.Text.Json.JsonSerializer.Serialize(past,plain):RecordFormat.Encode(past));
                Leave(FileFor(past.State.World)+".bak","backup "+version);
            }
            var listed=reopened.ListWorlds();
            Check(listed.Count==5 && reopened.UnreadableCount==2 && listed.Take(2).All(w=>!w.Retired) && listed[0].Id==b &&
                listed.Skip(2).All(w=>w.Retired && w.Continental) &&
                retired.All(w=>listed.Exists(e=>e.Id==w.State.World && e.Name==w.State.WorldName)),
                "Earlier continents stay in the list, marked as retired and below every world that opens");
            bool Reported(Action open)
            {
                try { open();return false; }
                catch (RetiredWorldException ex) { return ex.Message==RetiredWorldException.Reason; }
            }
            Check(retired.All(w=>Reported(()=>reopened.ReadNamed(w.State.World)) &&
                Reported(()=>reopened.Read(listed.Find(e=>e.Id==w.State.World)))),
                "Continents from formats 10, 11 and 12 refuse to open and say why");
            Check(retired.All(w=>Refused(()=>reopened.Write(w)) &&
                Refused(()=>reopened.Write(w with {State=w.State with {Version=RecordFormat.Version,Revision=w.State.Revision+1}}))) && Untouched(),
                "Nothing can be saved over a retired continent, and its file and backup are left alone");

            Check(Refused(()=>reopened.Read(latest)) && Refused(()=>reopened.Write(later)) &&
                File.ReadAllText(FileFor(a))=="{broken" && File.Exists(FileFor(a)+".bak"),
                "Damaged primary files and backups survive failed reads and writes");
            // The classic coast never changed, so it still opens from formats 11
            // and 12 and takes the current form with its next save.
            string Animals(DiskWorld w)=>System.Text.Json.JsonSerializer.Serialize(w.State.Frame,plain);
            var herd=first with {State=first.State with {WorldName=null,Regions=null,Terrain=new(),
                Frame=first.State.Frame with {Danger=new(),
                Herd=first.State.Frame.Herd.Take(4).Select((h,i)=>{
                    // The same animals, brought onto the smaller map.
                    var copy=RecordFormat.Decode<HerdPose>(RecordFormat.Encode(h));
                    copy.Region=null;copy.Call??=i;copy.Pos=copy.Home=copy.Destination=new Point(20+6*i,5,-12);
                    return copy;}).ToArray()}}};
            foreach(int version in new[]{11,12})
            {
                int seed=700+version;
                var classic=herd with {State=herd.State with {World=RecordFormat.Id(),Seed=seed,Version=version}};
                string file=Path.Combine(root,$"survival-{seed}.json");
                string text=version<12?System.Text.Json.JsonSerializer.Serialize(classic,plain):RecordFormat.Encode(classic);
                File.WriteAllText(file,text);
                var row=reopened.ListWorlds().Find(w=>w.Id==classic.State.World);
                var opened=reopened.Read(row);
                Check(!row.Retired && !row.Continental && opened.State.Version==RecordFormat.Version &&
                    opened.State.Frame.Herd.Length==classic.State.Frame.Herd.Length && opened.State.Frame.Herd.Length>0 &&
                    Animals(opened)==Animals(classic) && File.ReadAllText(file)==text,
                    $"A format {version} classic coast opens with the same animals");
                reopened.Write(opened);
                Check(Animals(reopened.Read(seed,true))==Animals(classic) && File.ReadAllText(file+".bak")==text,
                    $"Saving it again keeps every animal, and the format {version} file as a backup");
            }
            var ancient=herd with {State=herd.State with {World=RecordFormat.Id(),Seed=710,Version=RecordFormat.Oldest-1}};
            string relic=Path.Combine(root,"survival-710.json");
            File.WriteAllText(relic,RecordFormat.Encode(ancient));
            Check(!reopened.ListWorlds().Exists(w=>w.Id==ancient.State.World) && reopened.UnreadableCount==3 &&
                Refused(()=>reopened.Read(710,true)) && File.ReadAllText(relic)==RecordFormat.Encode(ancient),
                "A classic coast from before format 11 is counted as unreadable and left alone");
            return n;
        }
        finally { dir.Delete(true); }
    }
}
