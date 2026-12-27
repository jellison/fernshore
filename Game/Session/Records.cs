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
        return Vec().IsFinite() && Math.Abs(X)<limit && Math.Abs(Z)<limit && Y>-10 && Y<Coast.Ceiling(continental)+Coast.Headroom;
    }
}
public record UserPose(string Id, Point Pos, float Angle, float Pitch, float Energy, bool Tired, float Speed, Dictionary<string,int> Bag=null, float Health=100,double LastHurt=-30,double NextDodge=0,double NextCall=0,int Deaths=0, string[] Belt=null, int Selected=-1,double LastShot=-30,bool Focus=false);
public record AnimalPose(string Id, Point Pos, float Angle, float Speed, string Rider, string Leader, PackData Pack=null);
public record SceneFrame(AnimalPose Dino, UserPose[] Users, bool Finished, bool Blocked, double Seconds, HerdPose[] Herd=null,DangerState Danger=null,Dictionary<string,string> Trouble=null);
public record CoastState(int Version,string World,int Seed,long Revision,CampData Camp,Dictionary<long,float> Terrain,SceneFrame Frame, FieldData Field=null,string WorldName=null,RegionState[] Regions=null,Dictionary<Coast.Biome,int> Biomes=null);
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
    public const int Version=14;
    // Format 11 wrote every animal out in full. It still reads as it is.
    public const int Oldest=11;
    // Continents gained mountains in format 14 and store their biome weights.
    // Earlier ones would find different ground under every camp and animal, so
    // they are retired. The classic coast never changed and opens from any
    // format since Oldest.
    public const int OldestContinent=14;
    // Far more than anybody can discover, even by air. A save that is refused
    // would lose all progress, so keep these out of reach.
    public const int MaxAnimals=2_000_000,MaxRegions=1<<20;
    public static bool ValidName(string name)=>name is {Length:>0 and <=28}
        && name.Trim()==name && !name.Any(c=>char.IsControl(c) || c is '\u2028' or '\u2029');
    public static readonly JsonSerializerOptions Json = new() {
        DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull, MaxDepth=18,
        Converters={new GrazerRow(),new HunterRow()}
    };
    public static string Encode<T>(T msg)=>JsonSerializer.Serialize(msg,Json);
    public static byte[] Bytes<T>(T msg)=>JsonSerializer.SerializeToUtf8Bytes(msg,Json);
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
            t.Value is not ("Open the gate" or "Widen the gate" or "Clear a path" or "No way round nearby") ||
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
        return (continental ? s.Camp.Survival && ValidName(s.WorldName) && Biomes.Valid(s.Biomes) : s.Biomes==null) &&
            Camp.Valid(s.Camp,continental) && Valid(s.Frame,continental,s.Camp.Survival) && CoastKit.ValidField(s.Field,continental) &&
            s.Field.Spots.Count(p=>p.Kind=="timber"&&!p.Shore)>=4 &&
            s.Field.Spots.Count(p=>p.Shore)==(s.Camp.Survival?4:0) && Coast.ValidEdits(s.Terrain,continental) &&
            (s.Regions==null || continental && s.Regions.Length<=MaxRegions && s.Regions.All(r=>r?.Valid()==true) &&
                s.Regions.DistinctBy(r=>r.At).Count()==s.Regions.Length);
    }
}

// A continent holds thousands of animals that nobody has touched. Each one is
// a short row of values in a save and on the wire. An animal with anything
// else to remember keeps the full form, so nothing is ever lost.
abstract class WildRow<T>:JsonConverter<T> where T:class {
    static readonly JsonSerializerOptions Full=new(){DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull,MaxDepth=18};
    protected abstract bool Plain(T a);
    protected abstract void Write(Utf8JsonWriter o,T a);
    protected abstract T Read(ref Row row);
    public override void Write(Utf8JsonWriter o,T a,JsonSerializerOptions options){
        if(!Plain(a)){JsonSerializer.Serialize(o,a,Full);return;}
        o.WriteStartArray();Write(o,a);o.WriteEndArray();
    }
    public override T Read(ref Utf8JsonReader from,Type type,JsonSerializerOptions options){
        if(from.TokenType!=JsonTokenType.StartArray)return JsonSerializer.Deserialize<T>(ref from,Full);
        var row=new Row();
        while(from.Read() && from.TokenType!=JsonTokenType.EndArray){
            if(from.TokenType==JsonTokenType.String && row.Id==null)row.Id=from.GetString();
            else if(from.TokenType==JsonTokenType.Number && row.Id!=null)row.Values.Add(from.GetDouble());
            else throw new JsonException("Unreadable animal");
        }
        return Read(ref row);
    }
    protected static void Put(Utf8JsonWriter o,Point p){o.WriteNumberValue(p.X);o.WriteNumberValue(p.Y);o.WriteNumberValue(p.Z);}
    protected static void Put(Utf8JsonWriter o,Cell c){o.WriteNumberValue(c.X);o.WriteNumberValue(c.Z);}
    protected struct Row {
        public string Id;
        public readonly List<double> Values=new(24);
        int at=0;
        public Row(){}
        public readonly bool More=>at<Values.Count;
        public float Float()=>at<Values.Count?(float)Values[at++]:throw new JsonException("Unreadable animal");
        public int Int(){
            double n=at<Values.Count?Values[at++]:double.NaN;
            return n==Math.Floor(n) && Math.Abs(n)<=int.MaxValue?(int)n:throw new JsonException("Unreadable animal");
        }
        public Point Point()=>new(Float(),Float(),Float());
        public Cell Cell()=>new(Int(),Int());
    }
}
sealed class GrazerRow:WildRow<HerdPose> {
    static readonly string[] Moods={"graze","roam","alert","flee"};
    protected override bool Plain(HerdPose a)=>a.Region!=null && a.Trait==null && a.Trust==0 && a.Quality==100 && a.Guard==0 &&
        a.Leader==null && a.Rider==null && a.Visitor==null && !a.BackOff && a.Energy==1 && a.Winded==0 &&
        a.Health is {Hp:100,LastHit:-30} && a.Pack is {Gear:null,Items.Count:0} && a.Wild?.Length==3 &&
        a.Bonus?.Length==3 && Array.TrueForAll(a.Bonus,n=>n==0) && Array.IndexOf(Moods,a.Mood)>=0;
    protected override void Write(Utf8JsonWriter o,HerdPose a){
        o.WriteStringValue(a.Id);o.WriteNumberValue(a.Pattern);o.WriteNumberValue(a.Call??-1);o.WriteNumberValue(a.Salt);
        foreach(int n in a.Wild)o.WriteNumberValue(n);
        Put(o,a.Region.Value);Put(o,a.Pos);o.WriteNumberValue(a.Angle);o.WriteNumberValue(a.Timer);
        // The rest is only known once it has taken a walk.
        if(a.Turn==0 && a.Speed==0 && a.Mood==Moods[0] && a.Home==a.Pos && a.Destination==a.Pos)return;
        o.WriteNumberValue(a.Turn);o.WriteNumberValue(a.Speed);o.WriteNumberValue(Array.IndexOf(Moods,a.Mood));
        Put(o,a.Home);Put(o,a.Destination);
    }
    protected override HerdPose Read(ref Row row){
        var a=new HerdPose{Id=row.Id,Pack=new(),Pattern=row.Int()};
        int call=row.Int();
        if(call>=0)a.Call=call;
        a.Salt=row.Int();
        a.Wild=new[]{row.Int(),row.Int(),row.Int()};
        a.Region=row.Cell();
        a.Home=a.Destination=a.Pos=row.Point();
        a.Angle=row.Float();a.Timer=row.Float();
        if(!row.More)return a;
        a.Turn=row.Int();a.Speed=row.Float();
        int mood=row.Int();
        a.Mood=mood>=0 && mood<Moods.Length?Moods[mood]:null;
        a.Home=row.Point();a.Destination=row.Point();
        return a;
    }
}
sealed class HunterRow:WildRow<HunterState> {
    protected override bool Plain(HunterState h)=>h.Region!=null && h.Mode=="patrol" && h.Target==null && h.Lost==0 &&
        h.Pursuit==0 && h.Blocked==0 && h.Misses==0 && !h.Struck && h.Health is {Hp:100,LastHit:-30};
    protected override void Write(Utf8JsonWriter o,HunterState h){
        o.WriteStringValue(h.Id);o.WriteNumberValue(h.Salt);Put(o,h.Region.Value);Put(o,h.Pos);o.WriteNumberValue(h.Angle);
        if(h.RoamStep==0 && h.RoamGoal==null && h.Time==0 && h.Speed==0 && h.PreyRest==0)return;
        o.WriteNumberValue(h.RoamStep);o.WriteNumberValue(h.Time);o.WriteNumberValue(h.Speed);o.WriteNumberValue(h.PreyRest);
        if(h.RoamGoal is {} goal)Put(o,goal);
    }
    protected override HunterState Read(ref Row row){
        var h=new HunterState{Id=row.Id,Salt=row.Int(),Region=row.Cell(),Pos=row.Point(),Angle=row.Float()};
        if(!row.More)return h;
        h.RoamStep=row.Int();h.Time=row.Float();h.Speed=row.Float();h.PreyRest=row.Float();
        if(row.More)h.RoamGoal=row.Point();
        return h;
    }
}
