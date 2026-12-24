using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

/// <summary>
/// The convex hull of a few points as triangles. It leaves out corners that
/// would stand out by less than the slack.
/// The engine's own convex shape keeps every sliver, and its two collision tests
/// then disagree about where the surface is. A body that touches two such
/// shapes at once can lock in place. Plain triangles behave like the ground.
/// </summary>
internal static class Hull
{
    readonly record struct Side(int A,int B,int C,Vector3 Out,float Far);

    // Three corners per side, in the engine's order for a front face.
    public static Vector3[] Triangles(Vector3[] points,float slack)
    {
        var sides=new List<Side>();
        var middle=Vector3.Zero;
        void Add(int a,int b,int c)
        {
            var normal=(points[c]-points[a]).Cross(points[b]-points[a]);
            float size=normal.Length();
            if(size<1e-9f)return;
            normal/=size;
            float far=normal.Dot(points[a]);
            if(normal.Dot(middle)>far)sides.Add(new(a,c,b,-normal,-far));
            else sides.Add(new(a,b,c,normal,far));
        }
        int Best(Func<Vector3,float> worth)
        {
            int best=0;
            for(int i=1;i<points.Length;i++)if(worth(points[i])>worth(points[best]))best=i;
            return best;
        }
        int p0=Best(p=>-p.X),p1=Best(p=>p.DistanceSquaredTo(points[p0]));
        var line=(points[p1]-points[p0]).Normalized();
        int p2=Best(p=>line.Cross(p-points[p0]).LengthSquared());
        var flat=line.Cross(points[p2]-points[p0]).Normalized();
        int p3=Best(p=>Abs(flat.Dot(p-points[p0])));
        middle=(points[p0]+points[p1]+points[p2]+points[p3])*.25f;
        Add(p0,p1,p2);Add(p0,p1,p3);Add(p0,p2,p3);Add(p1,p2,p3);

        // Take the corner that stands out farthest until none is left outside.
        var above=new float[points.Length];
        for(int i=0;i<points.Length;i++)above[i]=Above(points[i],0);
        float Above(Vector3 p,int first)
        {
            float most=float.NegativeInfinity;
            for(int i=first;i<sides.Count;i++)most=Max(most,sides[i].Out.Dot(p)-sides[i].Far);
            return most;
        }
        var rim=new HashSet<(int,int)>();
        while(true)
        {
            int next=0;
            for(int i=1;i<points.Length;i++)if(above[i]>above[next])next=i;
            if(above[next]<=slack)break;
            var p=points[next];
            rim.Clear();
            void Edge(int a,int b){if(!rim.Remove((b,a)))rim.Add((a,b));}
            for(int i=sides.Count-1;i>=0;i--)
            {
                var side=sides[i];
                if(side.Out.Dot(p)-side.Far<=1e-5f)continue;
                Edge(side.A,side.B);Edge(side.B,side.C);Edge(side.C,side.A);
                sides.RemoveAt(i);
            }
            foreach(var (a,b) in rim)Add(a,b,next);
            above[next]=float.NegativeInfinity;
            // Corners still outside may have lost the side they were above.
            for(int i=0;i<points.Length;i++)if(above[i]>slack)above[i]=Above(points[i],0);
        }
        var result=new Vector3[sides.Count*3];
        for(int i=0;i<sides.Count;i++)
            (result[3*i],result[3*i+1],result[3*i+2])=(points[sides[i].A],points[sides[i].B],points[sides[i].C]);
        return result;
    }
}
