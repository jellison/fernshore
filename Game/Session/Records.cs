using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

// Wire and disk types contain only finite numbers and stable identities.
// There are no scene references in either format.
public readonly record struct Point(float X,float Y,float Z) {
    public Point(Vector3 v) : this(v.X,v.Y,v.Z) { }
    public Vector3 Vec()=>new(X,Y,Z);
    public bool Valid(bool continental=false){
        int limit=continental?Coast.CoordinateLimit+64:115;
        return Vec().IsFinite() && Math.Abs(X)<limit && Math.Abs(Z)<limit && Y>-10 && Y<100;
    }
}
public record UserPose(string Id, Point Pos, float Angle, float Pitch, float Energy, bool Tired, float Speed, Dictionary<string,int> Bag=null, float Health=100,double LastHurt=-30,double NextDodge=0,double NextCall=0,int Deaths=0, string[] Belt=null, int Selected=-1,double LastShot=-30,bool Focus=false);
public record AnimalPose(string Id, Point Pos, float Angle, float Speed, string Rider, string Leader, PackData Pack=null);
public record SceneFrame(AnimalPose Dino, UserPose[] Users, bool Finished, bool Blocked, double Seconds, HerdPose[] Herd=null,DangerState Danger=null,Dictionary<string,string> Trouble=null);
public record CoastState(int Version,string World,int Seed,long Revision,CampData Camp,Dictionary<long,float> Terrain,SceneFrame Frame, FieldData Field=null,string WorldName=null,RegionState[] Regions=null);
public record Receipt(string Player, long Seq, bool Ok,string Note,string Op);
public record DiskWorld(CoastState State, Receipt[] History, DateTime SavedUtc);
public record Stroke(float X,float Z,float Height);
public record Edit(long Revision, CampData Camp=null, Stroke Brush=null, FieldData Field=null);
public record InputState(float X=0,float Z=0,bool Run=false,bool Jump=false,float Angle=0,float Pitch=0,bool Focus=false);
public record Operation(string Op,string Id=null, float X=0,float Z=0,Piece Kind=Piece.Wall,
    bool Turned=false,bool Open=false,float? Height=null,long Seq=0,float? AimYaw=null,
    string Item=null,int Count=0,bool Incoming=false,string Expected=null,int Slot=-1,int Other=-1,float? AimPitch=null,bool Shoulder=false);
public record Packet(string Type, string Profile=null, string Player=null,long Seq=0, Operation Action=null,
    InputState Input=null, Receipt Result=null, CoastState State=null, SceneFrame Frame=null, Edit Change=null,string Note=null);
public static class RecordFormat {
    // Bump this whenever a save or a snapshot changes shape, or when the same
    // seed no longer produces the same ground. Older worlds are not converted.
    public const int Version=11;
    public static bool ValidName(string name)=>name is {Length:>0 and <=28}
        && name.Trim()==name && !name.Any(c=>char.IsControl(c) || c is '\u2028' or '\u2029');
    public static readonly JsonSerializerOptions Json = new() {
        DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull, MaxDepth=18
    };
    public static string Encode<T>(T msg)=>JsonSerializer.Serialize(msg,Json);
    public static T Decode<T>(string text)=>JsonSerializer.Deserialize<T>(text,Json);
    public static string Id()=>Guid.NewGuid().ToString("N");
    public static bool IsId(string s)=>Guid.TryParseExact(s,"N",out _);
    public static bool Valid(SceneFrame f,bool continental=false,bool survival=false){
        if(f?.Users==null || f.Users.Length>256 || !double.IsFinite(f.Seconds) || f.Seconds<0)return false;
        var a=f.Dino;
        if(survival){
            if(a!=null || f.Finished || f.Blocked)return false;
        }else if(a==null || !IsId(a.Id) || !a.Pos.Valid() || !float.IsFinite(a.Angle) ||
                 !(a.Speed is >=0 and <=100) || a.Leader!=null && a.Rider!=null)return false;
        var ids=new HashSet<string>();
        foreach(var u in f.Users) {
            if(u==null || !Expedition.ValidBindings(u) || !IsId(u.Id) || !ids.Add(u.Id) || !u.Pos.Valid(continental) || !float.IsFinite(u.Angle) ||
               !(u.Health is >0 and <=100)||!double.IsFinite(u.LastHurt)||!double.IsFinite(u.NextDodge)||!double.IsFinite(u.NextCall)||u.Deaths<0||!float.IsFinite(u.Pitch) || u.Energy is <0 or >1 || u.Speed is <0 or >100 || !CoastKit.ValidBag(u.Bag)) return false;
        }
        if(a?.Leader!=null && !ids.Contains(a.Leader) || a?.Rider!=null && !ids.Contains(a.Rider))return false;
        if(!CoastKit.ValidHerd(f.Herd,ids,continental)||f.Herd.Any(h=>h.Id==a?.Id))return false;
        if(f.Trouble!=null && (f.Trouble.Count>5 || f.Trouble.Any(t=>
            t.Value is not ("Open the gate" or "Widen the gate" or "Clear a path") ||
            !(t.Key==a?.Id && a.Leader!=null || f.Herd.Any(h=>h.Id==t.Key && h.Leader!=null)))))return false;
        var seats=new HashSet<string>();
        bool ValidSeat(PackData pack,string rider,HerdPose animal=null){
            if(!Cargo.Valid(pack,animal))return false;
            if(rider==null)return true;
            if(!ids.Contains(rider)||!seats.Add(rider)||pack.Gear!="saddle"||animal?.Leader!=null)return false;
            var user=f.Users.First(u=>u.Id==rider);
            return Cargo.Weight(user.Bag)+Cargo.Weight(pack.Items)<=Cargo.Capacity("saddle",animal);
        }
        return f.Danger?.Valid(f,continental)==true && (survival||ValidSeat(a.Pack,a.Rider)) && f.Herd.All(h=>ValidSeat(h.Pack,h.Rider,h));
    }
    // A named world is always a continent. The rest are the fixed coast used
    // by practice and by the regression scenarios.
    public static bool Valid(CoastState s){
        if(s==null || s.Version!=Version || !IsId(s.World) || s.Revision<0 || s.Camp==null)return false;
        bool continental=s.WorldName!=null;
        return (!continental || s.Camp.Survival && ValidName(s.WorldName)) &&
            Camp.Valid(s.Camp,continental) && Valid(s.Frame,continental,s.Camp.Survival) && CoastKit.ValidField(s.Field,continental) &&
            s.Field.Spots.Count(p=>p.Kind=="timber"&&!p.Shore)>=4 &&
            s.Field.Spots.Count(p=>p.Shore)==(s.Camp.Survival?4:0) && Coast.ValidEdits(s.Terrain,continental) &&
            (s.Regions==null || continental && s.Regions.Length<=65536 && s.Regions.All(r=>r?.Valid()==true) &&
                s.Regions.DistinctBy(r=>r.At).Count()==s.Regions.Length);
    }
}
