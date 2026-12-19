using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

public partial class Expedition {
    // Choose sites on the unedited terrain. The seed fixes geography, while
    // persistent identities and all later movement belong to each saved world.
    FieldData OpenHabitat(List<HerdPose> animals){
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
                if(Abs(p.X)>105 || Abs(p.Y)>105 || Trees.Blocked(p.X,p.Y,radius))continue;
                var h=Land.Height(p.X,p.Y);
                if(h<.6f || !accept(p))continue;
                float limit=i<36?.3f:.75f;
                if(Abs(Land.Height(p.X+radius,p.Y)-h)>limit*radius ||
                   Abs(Land.Height(p.X,p.Y+radius)-h)>limit*radius)continue;
                return p;
            }
            throw new InvalidOperationException("No suitable clearing for seed "+Seed);
        }

        // Look for a long clear patrol that a raptor can actually walk. Vary
        // both the orientation and extent. A narrower circuit also works in
        // dense woodland. Neither the player nor a base is a patrol waypoint.
        var best=-1;
        var loop=new Vector2[4];
        for(int trial=0;trial<160 && best<4;trial++){
            var middle=Beyond(origin,50,79);
            var side=Offset(trial<100?9:5,trial<100?16:9);
            var cross=side.Orthogonal()*Roll(.56f,1.18f);
            loop[0]=middle+side;
            loop[1]=middle+cross;
            loop[2]=middle-side*Roll(.76f,1.08f);
            loop[3]=middle-cross*Roll(.82f,1.14f);
            if(Array.Exists(loop,p=>Abs(p.X)>102 || Abs(p.Y)>102 ||
                p.DistanceTo(origin)<35 || Trees.Blocked(p.X,p.Y,.9f)))continue;
            int clear=0;
            for(int i=0;i<4;i++)if(ClearStride(loop[i],loop[(i+1)%4],null,.82f))clear++;
            if(clear>best){best=clear;loop.CopyTo(circuit,0);}
        }
        if(best<0){
            var center=Beyond(origin,55,75);
            for(int i=0;i<4;i++)circuit[i]=Clearing(center+Vector2.FromAngle(i*PI/2)*8,.9f,
                p=>p.DistanceTo(origin)>35 && Array.FindIndex(circuit,0,i,q=>q.DistanceTo(p)<6)<0);
        }

        // One family grazes within a short walk. A second clearing can be
        // on any bearing and may bring the herd close enough to see a hunt.
        var first=Beyond(origin,20,30);
        var second=Beyond(origin,44,86);
        for(int i=0;i<18 && first.DistanceTo(second)<38;i++)second=Beyond(origin,44,86);
        int localCount=random.Next(1,4);
        for(int i=0;i<4;i++){
            var cluster=i<localCount?first:second;
            var desired=i==0||i==localCount?cluster:cluster+Offset(9,15);
            var site=Clearing(desired,2.4f,p=>p.DistanceTo(origin)>=14 && (i!=0||p.DistanceTo(origin)<=37)
                && !animals.Exists(a=>p.DistanceTo(Flat(a.Home.Vec()))<8.25f)
                && !Array.Exists(circuit,q=>p.DistanceTo(q)<(i<localCount?19:9)));
            var here=new Point(Surface(site,.035f));
            animals.Add(new HerdPose{Pack=new(),Id=RecordFormat.Id(),Pattern=i,Pos=here,Home=here,
                Destination=here,Angle=Roll(-PI,PI),Timer=Roll(7,20),
                Wild=new[]{random.Next(3,11),random.Next(3,11),random.Next(3,11)}});
        }

        void Add(string kind,Vector2 near,bool light=false){
            float radius=kind=="timber"?1.55f:.75f;
            var site=Clearing(near,radius,p=>p.DistanceTo(origin)>radius+1 &&
                !plants.Exists(q=>Xz(q).DistanceTo(p)<radius+(q.Kind=="timber"?1.55f:.75f)+.6f) &&
                !animals.Exists(a=>Flat(a.Home.Vec()).DistanceTo(p)<radius+2.2f)
                && p.DistanceTo(circuit[0])>radius+1);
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
        foreach(var a in animals)Add("bloom",Flat(a.Home.Vec())+Offset(4,8));

        // Widely dispersed groves give players several choices of base site.
        // One section of the forest overlaps the predator's territory. The
        // others span the map independently and include smaller mixed stands.
        var centers=new List<Vector2>{origin,first,second};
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
            var center=i switch {0=>circuit[1],1=>Beyond(origin,31,48),_=>FreshGrove()};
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
