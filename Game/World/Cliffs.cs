using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

public partial class Coast
{
    // One spot half way up a face. N points up, Foot and Lip say how far along it the
    // face begins and ends, Below and Above how much level ground follows there, and
    // Low and High how high that ground is.
    internal readonly record struct Station(Vector2 P,Vector2 N,float Foot,float Lip,float Below,float Above,float Low,float High);

    /// <summary>
    /// The faces of one land, each followed from end to end in steps of three metres.
    /// A cliff that closes on itself runs on past its beginning, so that a ramp can
    /// lie anywhere on it.
    /// </summary>
    private sealed class Cliffs
    {
        internal const float Stride=3;
        // How far a closed one runs on. The longest ramp takes no more.
        const int Overlap=36;
        readonly Coast _coast;
        readonly Ledges _ground;
        readonly bool[] _seen;
        // The stations of all of them one after the other, and where each cliff begins.
        readonly Pile<Station> _stations;
        readonly List<Station> _ahead=new(),_back=new();
        internal readonly List<(int From,int Count)> All=new();
        internal ReadOnlySpan<Station> Along(int cliff)=>_stations[All[cliff].From,All[cliff].Count];
        internal int Stations=>_stations.Count;

        public Cliffs(Coast coast,Ledges ground,Maps maps)
        {
            _coast=coast;_ground=ground;
            _seen=maps.Take<bool>(ground.Wide*ground.Deep);
            _stations=new(maps,1<<16);
            // No cliff worth a ramp slips between rows this close.
            const int mesh=4;
            for(int j=2;j<ground.Deep-4;j+=mesh)for(int i=2;i<ground.Wide-4;i++)
            {
                int x=ground.Left+i,z=ground.Top+j;
                if(!ground.Steep(x,z) || _seen[ground.At(x,z)])continue;
                _seen[ground.At(x,z)]=true;
                if(Look(new(x+.5f,z+.5f),null) is not {} found)continue;
                // It may have been followed from elsewhere already.
                int n=ground.At((int)Floor(found.At.P.X),(int)Floor(found.At.P.Y));
                bool known=_seen[n] && n!=ground.At(x,z);
                Mark(found.At);
                if(!known)Follow(found.At,found.Face);
            }
        }

        void Follow(Station start,int face)
        {
            _ahead.Clear();_back.Clear();
            bool closed=Walk(start,face,1,_ahead);
            if(!closed)Walk(start,face,-1,_back);
            int from=_stations.Count;
            for(int n=_back.Count-1;n>=0;n--)_stations.Add(_back[n]);
            _stations.Add(start);
            foreach(var next in _ahead)_stations.Add(next);
            if(closed)for(int n=0,count=_stations.Count-from;n<Overlap;n++)_stations.Add(_stations[from+n%count]);
            All.Add((from,_stations.Count-from));
        }
        // True once it comes back to where it started.
        bool Walk(Station start,int face,int way,List<Station> line)
        {
            var last=start;
            for(int n=1;n<5000;n++)
            {
                if(Look(last.P+last.N.Orthogonal()*way*Stride,face) is not {} found)return false;
                var next=found.At;
                if(next.P.DistanceTo(last.P)>2.6f*Stride || next.N.Dot(last.N)<.3f)return false;
                if(n>5 && next.P.DistanceTo(start.P)<.6f*Stride)return true;
                line.Add(next);Mark(next);last=next;
            }
            return false;
        }
        void Mark(in Station s)
        {
            var along=s.N.Orthogonal();
            for(float t=s.Foot-1;t<=s.Lip+1;t+=.7f)for(float a=-2.1f;a<=2.1f;a+=.7f)
            {
                var p=s.P+s.N*t+along*a;
                int x=(int)Floor(p.X),z=(int)Floor(p.Y);
                if(_ground.Holds(x,z))_seen[_ground.At(x,z)]=true;
            }
        }

        // The face at a point, or null if there is none to speak of.
        (Station At,int Face)? Look(Vector2 p,int? face)
        {
            const float apart=3;
            if(_ground.SpotNear(p) is not {} here
                || _ground.SpotNear(p+new Vector2(apart,0)) is not {} east || _ground.SpotNear(p-new Vector2(apart,0)) is not {} west
                || _ground.SpotNear(p+new Vector2(0,apart)) is not {} south || _ground.SpotNear(p-new Vector2(0,apart)) is not {} north)return null;
            var up=new Vector2(east.Level-west.Level,south.Level-north.Level);
            if(up.Length()<.05f)return null;
            up=up.Normalized();
            int k=face??_coast.FaceAt(here.Level);
            float low=_coast.Tread(k-1),high=_coast.Tread(k),rise=here.Share*(high-low);
            float middle=here.Base+here.Share*.5f*(low+high);
            // Its middle, near where it was a moment ago.
            float at=1e9f,before=_ground.HeightAt(p-up*8.5f);
            for(float t=-7;t<=8;t+=1.5f)
            {
                float now=_ground.HeightAt(p+up*t);
                if(before<middle && now>=middle)
                {
                    float s=t-1.5f*(now-middle)/Max(now-before,.01f);
                    if(Abs(s)<Abs(at))at=s;
                }
                before=now;
            }
            if(at>1e8f)return null;
            p+=up*at;
            float foot=Edge(p,-up,out float below,out float under),lip=Edge(p,up,out float above,out float over);
            // Where faces fade out they are lower than the levels are apart, but still too steep.
            if(over-under<.2f*rise)return null;
            return (new(p,up,-foot,lip,below,above,under,over),k);
        }
        // Where the face ends this way, how high the ground is there and how far it stays level.
        float Edge(Vector2 p,Vector2 way,out float room,out float height)
        {
            float end=0,last=_ground.HeightAt(p);
            for(;end<18;end++)
            {
                float now=_ground.HeightAt(p+way*(end+1));
                if(Abs(now-last)<.5f)break;
                last=now;
            }
            height=last;
            for(room=0;room<16;room++)
            {
                float now=_ground.HeightAt(p+way*(end+room+1));
                if(Abs(now-last)>.66f)break;
                last=now;
            }
            return end;
        }
    }
}
