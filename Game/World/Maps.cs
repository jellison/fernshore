using System;
using System.Collections.Generic;

public partial class Coast
{
    /// <summary>
    /// The large maps that planning a land takes, metre by metre. They come to about three
    /// hundred megabytes, and the garbage collector would stop the game to clear them away.
    /// So the next plan gets those of the last one. They are let go when no land has been
    /// planned for a while.
    /// </summary>
    private sealed class Maps : IDisposable
    {
        const long Kept=15000; // milliseconds
        static readonly object Door=new();
        static List<Array> _kept;
        static long _since;
        readonly List<Array> _free,_taken=new();

        public Maps()
        {
            lock(Door){_free=_kept??new();_kept=null;}
        }
        /// <summary>An empty map of at least this size. Go by the size and not by its length.</summary>
        // They hold no references. The collector would follow all of those each time it stops
        // the game.
        public T[] Take<T>(int size) where T:unmanaged
        {
            // Whoever needs a small one must not take a large one away from the next stage.
            const int spare=16;
            T[] map=null;
            lock(_taken)
            {
                for(int n=_free.Count-1;n>=0;n--)
                    if(_free[n] is T[] free && free.Length>=size && free.Length/spare<=size && (map==null || free.Length<map.Length))map=free;
                if(map!=null)_free.Remove(map);
                else
                {
                    // A little more, or the next land would hardly ever fit. One that is too
                    // small makes way for it.
                    int small=_free.FindIndex(a=>a is T[] && a.Length<size);
                    if(small>=0)_free.RemoveAt(small);
                }
            }
            if(map!=null)Array.Clear(map,0,size);
            else map=new T[size+size/8];
            lock(_taken)_taken.Add(map);
            return map;
        }
        /// <summary>Nobody reads this one any more, so a later stage may have it.</summary>
        public void Give(Array map){lock(_taken){_taken.Remove(map);_free.Add(map);}}
        public void Dispose()
        {
            _taken.AddRange(_free);
            lock(Door){_kept=_taken;_since=System.Environment.TickCount64;}
        }
        public static void Tidy()
        {
            if(_kept==null)return;
            lock(Door)
            {
                if(System.Environment.TickCount64-_since<=Kept)return;
                _kept=null;
            }
            // Nothing would ask for this memory for a long time. The game goes on meanwhile.
            GC.Collect(2,GCCollectionMode.Forced,false);
        }
    }

    /// <summary>A list that grows inside the maps and so leaves nothing behind.</summary>
    private sealed class Pile<T> where T:unmanaged
    {
        readonly Maps _maps;
        T[] _all;
        public int Count { get; private set; }
        public Pile(Maps maps,int size){_maps=maps;_all=maps.Take<T>(size);}
        public ref readonly T this[int n]=>ref _all[n];
        public ReadOnlySpan<T> this[int from,int count]=>_all.AsSpan(from,count);
        /// <summary>Room for this many more behind the last. They count once they are kept.</summary>
        public Span<T> Next(int count)
        {
            if(Count+count>_all.Length)
            {
                var more=_maps.Take<T>(2*(Count+count));
                _all.AsSpan(0,Count).CopyTo(more);
                _maps.Give(_all);
                _all=more;
            }
            return _all.AsSpan(Count,count);
        }
        public void Keep(int count)=>Count+=count;
        public void Add(in T item){Next(1)[0]=item;Count++;}
    }
}
