using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

// Everything beyond the detailed tiles, on foot and in flight. The land is drawn in
// squares that double in size and spacing with distance. A finer square bends into the
// shape of the coarser one before the two swap, so no edge opens and nothing jumps.
// Nobody can touch any of it: it has no colliders, and no rule of the game asks it.
//
// FarGround.cs works out the shape and color of a square, FarWoods.cs the trees on it,
// and FarEdge.cs joins it to the detailed tiles.
public partial class Coast
{
    /// <summary>The distance, once someone looks at it. Classic coasts have CoastHorizon.</summary>
    internal FarLand Far { get; private set; }
    internal void StartFar(Flora trees)=>Far=new FarLand(this,trees);

    internal sealed partial class FarLand
    {
        // Few enough that a coarser neighbor has hardly begun to bend where they meet. The
        // finest squares have nobody finer beside them. They cover as much as the next ones
        // and take that many fewer draws.
        const int Cells=32,Most=2*Cells,Finest=4,Coarsest=4;
        // How far each spacing is used. The last one is how far one can see.
        static readonly float[] Range={420,1000,2100,3900,6200};
        // Trees stand on these squares and on none beyond.
        const int Wooded=2;
        // The last of them has shrunk to nothing here. See FarTrees.gdshader.
        const float WoodReach=2040;
        // Finer squares take over this much later than they have to, so that turning back
        // changes nothing, and work on them starts this much earlier.
        const float Slack=64,Ahead=160;

        internal readonly record struct Key(int Level,int X,int Z)
        {
            public int Step=>Finest<<Level;
            public int Cells=>Level==0?Most:FarLand.Cells;
            public int Size=>Cells*Step;
            public Vector2I Corner=>new(X*Size,Z*Size);
            public Vector2 Middle=>new((X+.5f)*Size,(Z+.5f)*Size);
            public Key Parent=>Level==0?new(1,X,Z):new(Level+1,X>>1,Z>>1);
            // The usual text would name the parent, and its parent, without end.
            public override string ToString()=>$"{Level}:{X},{Z}";
            public int Children=>Level==1?1:4;
            public Key Child(int n)=>Level==1?new(0,X,Z):new(Level-1,X*2+(n&1),Z*2+(n>>1));
            /// <summary>The square of a level that a place lies in.</summary>
            public static Key At(int level,Vector2I p)
            {
                int size=new Key(level,0,0).Size;
                return new(level,Mathf.FloorToInt(p.X/(float)size),Mathf.FloorToInt(p.Y/(float)size));
            }
            public float Away(Vector2 p)
            {
                var corner=(Vector2)Corner;
                return p.DistanceTo(p.Clamp(corner,corner+Vector2.One*Size));
            }
        }
        sealed class Node
        {
            public Key Key;
            public Node Parent;
            // The finer squares, while they are wanted.
            public Node[] Below;
            // What it was last drawn from.
            public Ground Ground;
            public Wood Wood;
            public Drawn Drawn;
            // What is being worked out for it right now.
            public bool Digging,Planting;
            // Whether its lands have been planned. They stay so.
            public bool LandReady;
            // Counts the changes to the ground here and to the trees that stand on it. See
            // Ground.Version and Wood.Cuts.
            public int Version,Cuts;
            // When it was last wanted and last shown, and whether tiles lie inside.
            public int Wanted,Seen=-1;
            public bool Edge;
        }
        // What the engine knows of a square. Another one takes it over later.
        sealed class Drawn
        {
            public MeshInstance3D Land;
            public MultiMeshInstance3D Trees;
        }

        readonly Coast _land;
        readonly Flora _trees;
        readonly Node3D _root=new(){Name="FarLand"};
        readonly Dictionary<Key,Node> _nodes=new();
        readonly List<Node> _roots=new();
        readonly CancellationToken _left;
        Vector2 _eye,_plannedAt=new(float.NaN,0);
        bool _stale=true,_settled,_reshow;

        // Work on the main thread per tick, in milliseconds. One piece of work is
        // always finished, or a slow machine would never see the distance.
        const double Budget=.5;
        // While tiles are loaded, the distance waits for a tick without one, but no longer
        // than this.
        const int Patience=12;
        int _waited;
        // Enough to keep the crew busy until the next tick that has time for them.
        static readonly int Queued=Math.Clamp(2*System.Environment.ProcessorCount,4,12);

        public FarLand(Coast land,Flora trees)
        {
            _land=land;_trees=trees;_left=land._left.Token;
            land.AddChild(_root);
            StartEdge();
            // The threads that plant them may not make these.
            for(int level=0;level<=Wooded;level++)_models[level]=TreeOf(level);
            for(int level=0;level<=Coarsest;level++)_seas[level]=Water(level);
            StartSea();
            trees.Felled+=TreeChanged;
            foreach(var id in trees.Down)TreeChanged(id,true);
        }

        /// <summary>Nothing is missing, waiting or out of date.</summary>
        internal bool Settled=>_settled;
        /// <summary>How long the last update has kept the main thread, in milliseconds.</summary>
        internal double LastWork { get; private set; }

        /// <summary>
        /// Bring the distance in line with the eye. Call it every tick, and say whether a tile
        /// was loaded in this one. When a world opens or a player is moved far away, wait
        /// until there is ground all round. See Enough.
        /// </summary>
        internal void Update(Vector2 eye,bool wait=false,bool busy=false)
        {
            long begun=Stopwatch.GetTimestamp();
            var paused=GC.GetTotalPauseDuration();
            _eye=eye;
            if(wait)Open();
            else if(!busy || ++_waited>=Patience || _torn)
            {
                _waited=0;
                Follow(begun);
            }
            // The garbage collector stops every thread, whoever made the garbage.
            LastWork=(Stopwatch.GetElapsedTime(begun)-(GC.GetTotalPauseDuration()-paused)).TotalMilliseconds;
        }
        void Follow(long begun)
        {
            if(_stale || !(_eye.DistanceSquaredTo(_plannedAt)<64) || !_settled && Engine.GetPhysicsFrames()%8==0)Plan();
            Dispatch(Queued);
            if(Gather(Budget,begun) || _reshow)Show();
            Join();
            DrawSea();
            LetGo(2);
        }
        void Open()
        {
            using var rush=Crew.Rush();
            for(Plan();!Enough();Plan())
                do Dispatch(Queued);
                while(!Gather(double.PositiveInfinity,0) && Pause());
            Show();Join();DrawSea();
        }
        static bool Pause(){Thread.Sleep(1);return true;}
        // Whether a player may look around. Everything has its outline, and close by nothing is
        // missing. In between it only gets a little sharper within the next second.
        const float FirstRing=300;
        bool Enough()
        {
            foreach(var (key,node) in _nodes)
            {
                if(key.Level<Wooded && key.Away(_eye)>FirstRing)continue;
                if(node.Ground==null || key.Level<Wooded && node.Wood==null && NeedsTrees(node,out _) && LandReady(node.Parent))return false;
            }
            return true;
        }

        // Which squares are wanted around the eye. The rest is let go.
        int _plan;
        void Plan()
        {
            _plannedAt=_eye;_stale=_settled=false;_reshow=true;
            _plan++;_roots.Clear();
            int size=new Key(Coarsest,0,0).Size;
            var low=(Vector2I)((_eye-Vector2.One*Range[^1])/size).Floor();
            var high=(Vector2I)((_eye+Vector2.One*Range[^1])/size).Floor();
            for(int z=low.Y;z<=high.Y;z++)
            for(int x=low.X;x<=high.X;x++)
            {
                var key=new Key(Coarsest,x,z);
                if(key.Away(_eye)>=Range[^1])continue;
                var node=_nodes.GetValueOrDefault(key)??Add(key,null);
                _roots.Add(node);
                Want(node);
            }
            foreach(var (key,node) in _nodes)
                if(node.Wanted!=_plan)
                {
                    _nodes.Remove(key);
                    if(node.Drawn==null)continue;
                    node.Drawn.Land.Visible=false;
                    _dropped.Enqueue(node);
                }
            // All of the squares where trees may be wanted, and what they look at past their
            // edges.
            _land.Prepare(_eye,WoodReach+Ahead+2*Room(Wooded));
        }
        Node Add(Key key,Node parent)
        {
            var node=new Node{Key=key,Parent=parent};
            _nodes.Add(key,node);
            return node;
        }
        void Want(Node node)
        {
            node.Wanted=_plan;
            var key=node.Key;
            float away=key.Away(_eye);
            // Deep water looks the same however close it is. Only where tiles may cut into it
            // does a square have to be small enough for their marks.
            bool alike=node.Ground is {Sea:true} && (key.Level<=Wooded || away>=Range[0]+Ahead);
            if(key.Level==0 || alike || away>=Range[key.Level-1]+Ahead){node.Below=null;return;}
            if(node.Below==null)
            {
                node.Below=new Node[key.Children];
                for(int n=0;n<node.Below.Length;n++)node.Below[n]=Add(key.Child(n),node);
            }
            foreach(var child in node.Below)Want(child);
        }

        // The engine takes its time to forget a mesh, so this is spread as well.
        readonly Queue<Node> _dropped=new();
        readonly Stack<Drawn> _spare=new();
        void LetGo(int most)
        {
            while(most-->0 && _dropped.TryDequeue(out var node))
            {
                var (land,trees)=(node.Drawn.Land,node.Drawn.Trees);
                land.Mesh=null;land.MaterialOverride=null;
                trees.Multimesh=null;
                node.Ground.Mesh?.Dispose();
                node.Wood?.Mesh?.Dispose();
                _spare.Push(node.Drawn);
            }
        }

        // Hand out work, coarse squares first and then by distance.
        readonly List<(Node Node,Task<Ground> Dug,Task<Wood> Grown)> _running=new();
        // Compiled once and for all when a world opens. Otherwise .NET would improve it in the
        // middle of the game, and that takes eight milliseconds.
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        void Dispatch(int workers)
        {
            // A land may have been planned by now.
            if(_settled && Engine.GetPhysicsFrames()%8!=0)return;
            while(_running.Count<workers)
            {
                bool waiting=_running.Count>0;
                Node best=null;
                float first=float.PositiveInfinity;
                bool trees=false;
                foreach(var node in _nodes.Values)
                {
                    if(!node.Digging && Outdated(node,out bool later))
                    {
                        waiting=true;
                        float order=node.Key.Away(_eye)-(node.Ground==null?1e5f*(node.Key.Level+1):0);
                        if(!later && order<first){best=node;first=order;trees=false;}
                    }
                    if(!node.Planting && NeedsTrees(node,out later))
                    {
                        waiting=true;
                        float order=node.Key.Away(_eye)-(node.Key.Level==Wooded?0:1e4f);
                        if(!later && order<first){best=node;first=order;trees=true;}
                    }
                }
                _settled=!waiting;
                if(best==null)return;
                _running.Add(trees?(best,null,StartPlanting(best)):(best,StartDigging(best),null));
            }
        }

        bool Outdated(Node node,out bool later)
        {
            later=false;
            var above=node.Parent?.Ground;
            if(node.Ground is not {} now)
            {
                later=node.Parent!=null && above==null;
                return true;
            }
            return now.Version!=node.Version || !now.Sea && (now.Above!=above?.Heights || !now.Exact && Detailed(node.Key) && LandReady(node));
        }
        // Whether anybody would notice trees and ramps this far away.
        bool Detailed(Key key)=>key.Level<=Wooded && key.Away(_eye)<WoodReach+Ahead;
        // A circle around a square, with a margin for whatever looks past its edge.
        static float Room(int level)=>new Key(level,0,0).Size*.71f+16;
        bool LandReady(Node node)=>node.LandReady || (node.LandReady=_land.Ready(node.Key.Middle,Room(node.Key.Level)));
        Task<Ground> StartDigging(Node node)
        {
            node.Digging=true;
            var (key,above,old,version)=(node.Key,node.Parent?.Ground,node.Ground,node.Version);
            bool exact=old?.Exact==true || Detailed(key) && LandReady(node);
            return Crew.Far.Run(()=>Dig(key,above,old,exact,version),_left);
        }

        // Take in what the workers have finished. Returns whether anything changed.
        bool Gather(double budget,long begun)
        {
            bool any=false;
            for(int n=0;n<_running.Count;)
            {
                var (node,dug,grown)=_running[n];
                if(!(dug?.IsCompleted??grown.IsCompleted)){n++;continue;}
                if(any && Stopwatch.GetElapsedTime(begun).TotalMilliseconds>budget)break;
                _running.RemoveAt(n);any=true;
                var ground=dug?.GetAwaiter().GetResult();
                var wood=grown?.GetAwaiter().GetResult();
                if(ground!=null)node.Digging=false;else node.Planting=false;
                // Nobody asks for some of these any more.
                if(node.Wanted!=_plan)
                {
                    if(ground?.Mesh!=node.Ground?.Mesh)ground?.Mesh?.Dispose();
                    wood?.Mesh?.Dispose();
                }
                else if(ground!=null)DrawGround(node,ground);
                else DrawWood(node,wood);
            }
            return any;
        }

        // Finer squares are shown only when all of them are there, trees included.
        List<Node> _shown=new(),_before=new();
        int _look;
        void Show()
        {
            _reshow=false;
            (_shown,_before)=(_before,_shown);
            _shown.Clear();
            _look++;
            foreach(var root in _roots)Show(root);
            foreach(var node in _before)
            {
                if(node.Seen==_look)continue;
                node.Edge=false;
                _seaChanged|=node.Ground.Sea;
                if(node.Wanted==_plan)node.Drawn.Land.Visible=false;
                if(Meets(node.Key))_joined=false;
            }
            foreach(var node in _shown)
            {
                if(node.Drawn.Land.Visible)continue;
                Dress(node);
                if(Meets(node.Key))_joined=false;
            }
        }
        void Show(Node node)
        {
            if(node.Below is {} below && node.Key.Away(_eye)<Range[node.Key.Level-1]+Slack)
            {
                bool all=true;
                foreach(var child in below)all&=child.Drawn!=null && (child.Wood!=null || node.Wood==null || child.Ground.Sea);
                if(all)
                {
                    foreach(var child in below)Show(child);
                    return;
                }
            }
            if(node.Drawn==null)return;
            node.Seen=_look;_shown.Add(node);
        }
    }
}
