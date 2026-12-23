using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

public partial class Expedition {
    // Choose starting supplies on the unedited terrain. Wildlife follows the same
    // regional rules here as anywhere else. See Population.cs.
    FieldData OpenHabitat(){
        var random=new System.Random(Seed^0x371EE);
        var origin=Land.Landing;
        var plants=new List<Patch>(120);
        float Roll(float lo,float hi)=>lo+(hi-lo)*random.NextSingle();
        Vector2 Offset(float lo,float hi)=>Vector2.FromAngle(Roll(0,Tau))*Roll(lo,hi);
        Vector2 Across()=>new(Roll(-99,99),Roll(-99,99));
        Vector2 Beyond(Vector2 start,float lo,float hi){
            for(int i=0;i<32;i++){
                var p=start+Offset(lo,hi);
                if(Abs(p.X)<98 && Abs(p.Y)<98)return p;
            }
            // This helper is only called from the central spawn region.
            return start+start.DirectionTo(Vector2.Zero)*lo;
        }

        // Find an open patch near the preferred site. The spiral spans the
        // whole playable square in the worst case. Relax slope preference
        // before extending the search to avoid bias toward flat regions.
        Vector2 Clearing(Vector2 near,float radius,Func<Vector2,bool> accept){
            for(int i=0;i<120000;i++){
                var p=near+Vector2.FromAngle(i*2.399963f)*(.95f*Sqrt(i));
                if(Abs(p.X)>105 || Abs(p.Y)>105 || Trees.Blocked(p.X,p.Y,radius) || Trees.Stony(p.X,p.Y,.35f))continue;
                var h=Land.Height(p.X,p.Y);
                if(h<.6f || !accept(p) || !Land.SupplyGround(p.X,p.Y,radius>1))continue;
                float limit=i<36?.3f:.75f;
                if(Abs(Land.Height(p.X+radius,p.Y)-h)>limit*radius ||
                   Abs(Land.Height(p.X,p.Y+radius)-h)>limit*radius)continue;
                return p;
            }
            throw new InvalidOperationException("No suitable clearing for seed "+Seed);
        }

        void Add(string kind,Vector2 near,bool light=false){
            float radius=kind=="timber"?1.55f:.75f;
            var site=Clearing(near,radius,p=>p.DistanceTo(origin)>radius+1 &&
                !plants.Exists(q=>Xz(q).DistanceTo(p)<radius+(q.Kind=="timber"?1.55f:.75f)+.6f));
            plants.Add(new Patch(RecordFormat.Id(),kind,site.X,site.Y,Shore:light));
        }
        // A little loose material in every starting glade. The serialized
        // Shore bit selects the light log model, yield and regrowth interval.
        var axis=Offset(2.5f,3.15f);
        Add("wood",origin+axis);
        Add("stone",origin-axis.Rotated(Roll(-.9f,.9f)));
        Add("timber",origin+Offset(7,9),true);
        for(int i=0;i<3;i++)Add("timber",origin+Offset(11,23),true);
        foreach(var kind in new[]{"bloom","reed","wood","stone","reed","poppy","wood","reed","bloom","reed","reed"})
            Add(kind,origin+Offset(4,16));
        // Enough spare flowers nearby to feed the first animal somebody finds.
        for(int i=0;i<4;i++)Add("bloom",origin+Offset(16,45));

        // Widely dispersed groves give players several choices of base site.
        // Two stay within a short walk. The others span the area independently
        // and include smaller mixed stands.
        var centers=new List<Vector2>{origin};
        Vector2 FreshGrove(){
            Vector2 chosen=default;
            float bestGap=-1;
            for(int i=0;i<14;i++){
                var p=Across();
                float gap=float.PositiveInfinity;
                foreach(var q in centers)gap=Min(gap,p.DistanceSquaredTo(q));
                if(gap>bestGap){chosen=p;bestGap=gap;}
            }
            centers.Add(chosen);
            return chosen;
        }
        for(int i=0;i<6;i++){
            var center=i switch {0=>Beyond(origin,50,79),1=>Beyond(origin,31,48),_=>FreshGrove()};
            for(int j=0;j<(i<2?4:2);j++)Add("timber",center+Offset(3,12));
        }
        string[] kinds={"wood","stone","reed","bloom","poppy"};
        for(int i=0;i<20;i++){
            var center=FreshGrove();
            int skip=random.Next(kinds.Length);
            for(int j=0;j<kinds.Length;j++)if(j!=skip){
                var p=center+Offset(1,10);
                // Reeds favour dips, exposed stone favours higher ground.
                if(kinds[j] is "reed" or "stone"){
                    var other=center+Offset(1,10);
                    bool lower=Land.Height(other.X,other.Y)<Land.Height(p.X,p.Y);
                    if(lower==(kinds[j]=="reed"))p=other;
                }
                Add(kinds[j],p);
            }
        }
        return new FieldData(plants.ToArray(),Array.Empty<string>());
    }
}
