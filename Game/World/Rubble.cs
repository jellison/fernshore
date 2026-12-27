using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// What gathers at a cliff. Loose stones lie along its foot, and grass and ferns hold on
// wherever they can. None of it stops anyone, so it may also dress the rock beside a
// ramp, where nothing solid is allowed.
public partial class Flora
{
    // Grass on the banks that Survey.Turf keeps green. It grows upward more than
    // it leans out, and thins toward the stone.
    const int Bank=5120,BankTufts=7;
    void BankPlants(Vector2I key,int seed,Coast.Survey land)
    {
        var roll=new Roll(seed,key,Bank);
        foreach(var cell in land.FaceCells())
        for(int i=0;i<BankTufts;i++)
        {
            var p=cell+new Vector2(roll.In(-.5f,.5f),roll.In(-.5f,.5f));
            float chance=roll.Unit(),kind=roll.Unit(),size=roll.In(.75f,1.35f),turn=roll.In(0,Tau);
            float hold=land.TurfAt(p.X,p.Y);
            if(hold<.5f+.12f*chance || Blocked(p.X,p.Y,-.15f))continue;
            var form=kind<.70f?Form.Grass:kind<.84f?Form.Straw:kind<.95f?Form.Fern:Form.Daisy;
            Stand(form,Rooted(land,p,size,turn));
        }
    }

    delegate void Dropped(ref Roll roll,int slot,RockKind kind,Vector2 at,float size);
    void Scatter(Vector2I key,int seed,Coast.Survey land,List<Vector2> face,Dropped drop)
    {
        int first=FirstFace+FaceSolids;
        for(int slot=first;slot<first+Math.Min(Scree,face.Count);slot++)
        {
            var roll=new Roll(seed,key,slot);
            var on=face[roll.Below(face.Count)];
            var down=-land.Rise(on);
            if(down.Length()<Coast.Climbable)continue;
            var at=Follow(land,on,down.Normalized())+down.Normalized()*roll.In(.1f,2.4f);
            bool cobble=roll.Unit()<.42f;
            drop(ref roll,slot,cobble?RockKind.Cobble:RockKind.Stone,at,cobble?roll.In(.36f,.95f):roll.In(.14f,.38f));
        }
    }

    // Below the tall cliffs rubble gathers in heaps, the largest pieces close to the wall.
    const int Talus=240;
    void Heaps(Vector2I key,int seed,Coast.Survey land,List<Vector2> face,Dropped drop)
    {
        int first=FirstFace+FaceSolids+Scree;
        for(int slot=first;slot<first+Math.Min(Talus,face.Count);slot++)
        {
            var roll=new Roll(seed,key,slot);
            var on=face[roll.Below(face.Count)];
            float far=roll.Unit(),kind=roll.Unit(),luck=roll.Unit();
            if(luck>=land.Mountainous(on.X,on.Y)*(.5f+1.1f*_outcrop.Density(on.X*1.7f-20,on.Y*1.7f+35)))continue;
            var down=-land.Rise(on);
            if(down.Length()<Coast.Climbable)continue;
            down=down.Normalized();
            var foot=Follow(land,on,down);
            float tall=land.Height(on.X,on.Y)-land.Height(foot.X,foot.Y);
            var at=foot+down*(.15f+(1+Min(4.5f,.4f*tall))*far*far)+down.Orthogonal()*roll.In(-.8f,.8f);
            bool cobble=kind<.42f;
            // Whoever comes up a ramp finds a few pebbles on it, and the rest along its side.
            if(!cobble && kind<.85f && land.NearPath(at.X,at.Y,.2f))continue;
            float size=(cobble?.36f+.75f*Steady.Pow(roll.Unit(),1.6f):roll.In(.13f,.42f))*(1.1f-.45f*far);
            drop(ref roll,slot,cobble?RockKind.Cobble:RockKind.Stone,at,size);
        }
    }

    // Ferns in the shade at the foot of a cliff, grass hanging over its rim, and here and
    // there a few tufts in the wall itself.
    const int Ledge=7168,MostCliffPlants=170;
    void CliffPlants(Vector2I key,int seed,Coast.Survey land)
    {
        if(land.Mountainous((key.X+.5f)*Coast.Tile,(key.Y+.5f)*Coast.Tile)<=0)return;
        var face=land.FaceCells();
        var roll=new Roll(seed,key,Ledge);
        for(int i=0;i<Math.Min(MostCliffPlants,face.Count);i++)
        {
            var on=face[roll.Below(face.Count)]+new Vector2(roll.In(-.5f,.5f),roll.In(-.5f,.5f));
            float luck=roll.Unit(),place=roll.Unit(),kind=roll.Unit(),away=roll.Unit(),size=roll.In(.7f,1.3f),turn=roll.In(0,Tau);
            float lush=_grove.Density(on.X*1.4f+17,on.Y*1.4f-29);
            var up=land.Rise(on);
            if(luck>=land.Mountainous(on.X,on.Y)*(.62f+.7f*lush) || up.Length()<Coast.Climbable)continue;
            var way=up.Normalized();
            if(place<.70f)
            {
                bool foot=place<.44f;
                var at=Follow(land,on,foot?-way:way)+way*(foot?-.15f-1.5f*away*away:.35f*away-.1f);
                if(Coast.TileAt(at)!=key || Blocked(at.X,at.Y,-.1f))continue;
                Place(foot?kind<.58f?Form.Fern:kind<.80f?Form.Grass:kind<.93f?Form.Straw:Form.Shrub:
                    kind<.62f?Form.Grass:kind<.90f?Form.Straw:Form.Fern,at.X,at.Y,size*(foot && kind>=.93f?.6f:1),angle:turn);
            }
            // Only where moss and soil would gather, and never as a carpet.
            else if(lush>.1f && Coast.TileAt(on)==key)
                Stand(kind<.55f?Form.Grass:kind<.75f?Form.Straw:Form.Fern,Rooted(land,on,size*.85f,turn));
        }
    }
    // On a steep place, growing upward more than it leans out.
    static Transform3D Rooted(Coast.Survey land,Vector2 p,float size,float turn)
    {
        var rise=land.Rise(p);
        var lean=new Vector3(-rise.X,1.6f*(1+rise.Length()),-rise.Y).Normalized();
        return new((new Basis(new Quaternion(Up,lean))*new Basis(Up,turn)).Scaled(Vector3.One*size),new(p.X,land.Height(p.X,p.Y)-.04f,p.Y));
    }
}
