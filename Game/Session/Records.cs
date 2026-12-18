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
    public bool Valid()=>Vec().IsFinite() && Math.Abs(X)<115 && Math.Abs(Z)<115 && Y>-10 && Y<100;
}
public record UserPose(string Id, Point Pos, float Angle, float Pitch, float Energy, bool Tired, float Speed, Dictionary<string,int> Bag=null);
public record AnimalPose(string Id, Point Pos, float Angle, float Speed, string Rider, string Leader);
public record SceneFrame(AnimalPose Dino, UserPose[] Users, bool Finished, bool Blocked, double Seconds, HerdPose[] Herd=null);
public record CoastState(int Version,string World,int Seed,long Revision,CampData Camp,Dictionary<int,float> Terrain,SceneFrame Frame, FieldData Field=null);
public record Receipt(string Player, long Seq, bool Ok,string Note,string Op);
public record DiskWorld(CoastState State, Receipt[] History, DateTime SavedUtc);
public record Stroke(float X,float Z,float Height);
public record Edit(long Revision, CampData Camp=null, Stroke Brush=null, FieldData Field=null);
public record InputState(float X=0,float Z=0,bool Run=false,bool Jump=false,float Angle=0,float Pitch=0);
public record Operation(string Op,string Id=null, float X=0,float Z=0,Piece Kind=Piece.Wall,
    bool Turned=false,bool Open=false,float? Height=null,long Seq=0,float? AimYaw=null);
public record Packet(string Type, string Profile=null, string Player=null,long Seq=0, Operation Action=null,
    InputState Input=null, Receipt Result=null, CoastState State=null, SceneFrame Frame=null, Edit Change=null,string Note=null);
public static class RecordFormat {
    public const int Version=2;
    public static readonly JsonSerializerOptions Json = new() {
        DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull, MaxDepth=18
    };
    public static string Encode<T>(T msg)=>JsonSerializer.Serialize(msg,Json);
    public static T Decode<T>(string text)=>JsonSerializer.Deserialize<T>(text,Json);
    public static string Id()=>Guid.NewGuid().ToString("N");
    public static bool IsId(string s)=>Guid.TryParseExact(s,"N",out _);
    public static bool Valid(SceneFrame f,bool legacy=false){
        if(f?.Dino is not {} a || f.Users==null || f.Users.Length>256 || !IsId(a.Id) ||
           !a.Pos.Valid() || !float.IsFinite(a.Angle) || a.Speed is <0 or >100 ||
           !double.IsFinite(f.Seconds) || f.Seconds<0 || a.Leader!=null && a.Rider!=null)return false;
        var ids=new HashSet<string>();
        foreach(var u in f.Users) {
            if(u==null || !IsId(u.Id) || !ids.Add(u.Id) || !u.Pos.Valid() || !float.IsFinite(u.Angle) ||
               !float.IsFinite(u.Pitch) || u.Energy is <0 or >1 || u.Speed is <0 or >100 || !(legacy ? u.Bag==null : CoastKit.ValidBag(u.Bag))) return false;
        }
        return (legacy ? f.Herd==null : CoastKit.ValidHerd(f.Herd,ids)) && (a.Leader==null || ids.Contains(a.Leader)) && (a.Rider==null || ids.Contains(a.Rider));
    }
    public static bool Valid(CoastState s)=>s!=null && s.Version==Version && IsId(s.World) && s.Revision>=0 &&
        Valid(s.Frame) && CoastKit.ValidField(s.Field) && Camp.Valid(s.Camp) && Coast.ValidEdits(s.Terrain);
}
