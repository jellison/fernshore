using System;
using System.Linq;
using Godot;

// Shorthands for practice, art studies and regression scenarios, which place
// one hunter and four grazers by hand. Play code loops over every animal.
public partial class Expedition {
    CharacterBody3D hunter=>hunters[0].Body;
    HunterState Hunt=>hunters[0].State;
    RaptorVisual raptor=>hunters[0].Skin;
    void State(string mode,float time=0)=>State(hunters[0],mode,time);

    // Swap the natural population of a named world for a fixed cast. Repeating
    // the seed puts it in the same clearings.
    void StageWildlife(){
        foreach(var b in herd.ToArray())RemoveBeast(b);
        foreach(var s in hunters.ToArray())RemoveHunter(s);
        ClearPopulation();
        // A region that holds nothing never spawns anything.
        for(int z=-12;z<=12;z++)
        for(int x=-12;x<=12;x++)regions[new(x,z)]=new RegionState{At=new(x,z)};
        var rng=new Random(Seed^0x371EE);
        Vector2 Clearing(float lo,float hi,float gap){
            for(int i=0;i<4000;i++){
                var p=Land.Landing+Vector2.FromAngle(rng.NextSingle()*Mathf.Tau)*(lo+(hi-lo)*rng.NextSingle());
                if(Math.Abs(p.X)>105 || Math.Abs(p.Y)>105 || Land.Height(p.X,p.Y)<.8f || Trees.Blocked(p.X,p.Y,2.4f) ||
                    WildNear(p,gap) || Math.Abs(Land.Height(p.X+2,p.Y)-Land.Height(p.X,p.Y))>1)continue;
                return p;
            }
            throw new InvalidOperationException("No staging ground on "+Seed);
        }
        for(int i=0;i<4;i++)AddBeast(NewGrazer(Clearing(i<2?20:45,i<2?36:80,8.3f),i,rng.NextSingle()*6-3,rng));
        AddHunter(new HunterState{Pos=new Point(Surface(Clearing(52,86,20),.04f)),Angle=rng.NextSingle()*6-3});
    }
}
