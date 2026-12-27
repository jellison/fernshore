using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

// The threads that work out the land while the game goes on. The pool of .NET would fill
// every processor, and then the game itself would have to wait for its turn again and again.
// These leave it one, and one more for whoever plans a land and for the graphics driver.
// Tiles close by always come before the distance.
internal sealed class Crew : TaskScheduler
{
    internal static readonly Crew Near=new(),Far=new();
    static readonly int Processors=Environment.ProcessorCount,Usual=Math.Max(1,Processors-2);
    static readonly SemaphoreSlim Work=new(0);
    static readonly ManualResetEventSlim All=new();
    static int _rushes;
    readonly ConcurrentQueue<Task> _queue=new();

    static Crew()
    {
        for(int n=0;n<Processors;n++)
        {
            int number=n;
            new Thread(()=>Serve(number)){IsBackground=true,Priority=ThreadPriority.BelowNormal,Name=$"Land {n}"}.Start();
        }
    }
    static void Serve(int number)
    {
        while(true)
        {
            if(number>=Usual)All.Wait();
            Work.Wait();
            if(Near._queue.TryDequeue(out var task))Near.TryExecuteTask(task);
            else if(Far._queue.TryDequeue(out task))Far.TryExecuteTask(task);
        }
    }

    /// <summary>Every processor works while nobody is playing yet, until this is disposed.</summary>
    internal static IDisposable Rush()=>new Hurry();
    sealed class Hurry : IDisposable
    {
        public Hurry(){if(Interlocked.Increment(ref _rushes)==1)All.Set();}
        public void Dispose(){if(Interlocked.Decrement(ref _rushes)==0)All.Reset();}
    }

    internal Task<T> Run<T>(Func<T> work,CancellationToken left=default)=>
        Task.Factory.StartNew(work,left,TaskCreationOptions.DenyChildAttach,this);
    protected override void QueueTask(Task task){_queue.Enqueue(task);Work.Release();}
    // Whoever waits for a task that nobody has begun does it instead. The queue then
    // hands it out for nothing.
    protected override bool TryExecuteTaskInline(Task task,bool queued)=>TryExecuteTask(task);
    protected override IEnumerable<Task> GetScheduledTasks()=>_queue.ToArray();
}
