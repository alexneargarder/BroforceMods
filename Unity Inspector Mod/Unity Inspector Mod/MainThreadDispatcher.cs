using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace Unity_Inspector_Mod
{
    public class MainThreadDispatcher : MonoBehaviour
    {
        private static MainThreadDispatcher instance;
        private static readonly Queue<Action> executionQueue = new Queue<Action>();
        private static volatile int mainThreadId;

        private static readonly Stopwatch clock = Stopwatch.StartNew();
        private static long lastFrameMs = -1;
        private static long lastDrainMs = -1;
        private static long actionStartedMs = -1;
        private static volatile string actionLabel;
        private static readonly object frameSignal = new object();
        private static int updatedFrame = -1;
        internal static volatile int finishedFrame = -1;
        internal static volatile string finishedScene;

        private const int StatePending = 0;
        private const int StateRunning = 1;
        private const int StateAbandoned = 2;

        private const int StopIdle = 0;
        private const int StopArmed = 1;
        private const int StopRequested = 2;

        public const int StopGraceMs = 2000;
        private const int CleanupGraceMs = 500;
        public const int NoFrameLimitMs = 60000;

        // Windows gives the main thread 1MB of stack.
        public const int StackLimitBytes = 512 * 1024;
        private const int UnwindAllowanceBytes = 64 * 1024;

        private static volatile int stopState;
        internal static volatile bool stoppedOnClose;
        private static long armedAtRunMs;
        private static long abortFirstRaisedMs;
        private static long abortRaisedMs;
        private static long abortRaisedStack;
        private static int armSequence;
        internal static int stoppableDepth;
        private static long stackTop;
        private static long runawayStack;
        private static long runawayRaisedMs;

        private const uint ThreadQueryInformation = 0x0040;
        private static IntPtr cpuThread;
        private static string cpuStatPath;
        internal static volatile bool cpuClock;
        private static long lastCpuMs;

        private sealed class PendingAction
        {
            public int State;
            public volatile bool Completed;
            public Exception Error;
            public long StartedMs = -1;
            public long StartedRunMs = -1;
        }

        public static MainThreadDispatcher Instance
        {
            get
            {
                if ( instance == null )
                {
                    Initialize();
                }
                return instance;
            }
        }

        public static void Initialize()
        {
            if ( instance == null )
            {
                var go = new GameObject( "MainThreadDispatcher" );
                // PauseController.PauseGameObjects deactivates every active object not tagged Unpausable.
                go.tag = "Unpausable";
                instance = go.AddComponent<MainThreadDispatcher>();
                DontDestroyOnLoad( go );
            }
        }

        private void Awake()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
            StartCoroutine( TrackFrameEnds() );
            try
            {
                if ( Environment.OSVersion.Platform == PlatformID.Win32NT )
                {
                    cpuThread = OpenThread( ThreadQueryInformation, false, GetCurrentThreadId() );
                }
                else
                {
                    string self = File.ReadAllText( "/proc/thread-self/stat" );
                    cpuStatPath = "/proc/self/task/" + self.Substring( 0, self.IndexOf( ' ' ) ) + "/stat";
                }
                lastCpuMs = ReadCpuMs();
                cpuClock = lastCpuMs > 0;
            }
            catch ( Exception )
            {
                cpuClock = false;
            }
        }

        private static System.Collections.IEnumerator TrackFrameEnds()
        {
            WaitForEndOfFrame end = new WaitForEndOfFrame();
            while ( true )
            {
                yield return end;
                finishedFrame = Time.frameCount;
                finishedScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            }
        }

        internal static long Now()
        {
            return clock.ElapsedMilliseconds;
        }

        [DllImport( "kernel32.dll" )]
        private static extern uint GetCurrentThreadId();

        [DllImport( "kernel32.dll" )]
        private static extern IntPtr OpenThread( uint access, bool inherit, uint threadId );

        [DllImport( "kernel32.dll" )]
        private static extern bool GetThreadTimes( IntPtr thread, out long creation, out long exit, out long kernel, out long user );

        private static long ReadCpuMs()
        {
            if ( cpuThread != IntPtr.Zero )
            {
                long creation, exit, kernel, user;
                if ( !GetThreadTimes( cpuThread, out creation, out exit, out kernel, out user ) )
                {
                    throw new IOException( "GetThreadTimes failed" );
                }
                return ( kernel + user ) / 10000;
            }

            string stat = File.ReadAllText( cpuStatPath );
            string[] fields = stat.Substring( stat.LastIndexOf( ')' ) + 2 ).Split( ' ' );
            // utime and stime, fields 14 and 15, count USER_HZ ticks, which Linux fixes at 100 per second.
            return ( long.Parse( fields[11] ) + long.Parse( fields[12] ) ) * 10;
        }

        internal static long RunClockMs()
        {
            if ( !cpuClock )
            {
                return Now();
            }
            try
            {
                long ms = ReadCpuMs();
                Interlocked.Exchange( ref lastCpuMs, ms );
                return ms;
            }
            catch ( Exception )
            {
                return Interlocked.Read( ref lastCpuMs );
            }
        }

        public unsafe void Update()
        {
            byte marker;
            stackTop = (long)&marker;

            if ( mainThreadId == 0 )
            {
                mainThreadId = Thread.CurrentThread.ManagedThreadId;
            }

            Main.FlushPendingLog();

            Interlocked.Exchange( ref lastFrameMs, Now() );
            lock ( frameSignal )
            {
                updatedFrame = Time.frameCount;
                Monitor.PulseAll( frameSignal );
            }

            if ( Lockstep.Stepping )
            {
                return;
            }
            RunQueued();
        }

        internal static bool OnMainThread => Thread.CurrentThread.ManagedThreadId == mainThreadId;

        internal static unsafe void RunQueued()
        {
            byte marker;
            stackTop = (long)&marker;

            Interlocked.Exchange( ref lastDrainMs, Now() );
            Action[] batch;
            lock ( executionQueue )
            {
                if ( executionQueue.Count == 0 )
                {
                    return;
                }
                batch = executionQueue.ToArray();
                executionQueue.Clear();
            }

            foreach ( var action in batch )
            {
                Interlocked.Exchange( ref lastDrainMs, Now() );
                Interlocked.Exchange( ref actionStartedMs, Now() );
                try
                {
                    action.Invoke();
                }
                catch ( Exception ex )
                {
                    Main.Log( $"[MainThreadDispatcher] Error executing action: {ex.Message}" );
                }
                finally
                {
                    Interlocked.Exchange( ref actionStartedMs, -1 );
                    actionLabel = null;
                }
            }
        }

        public static void Enqueue( Action action )
        {
            if ( action == null )
            {
                return;
            }

            lock ( executionQueue )
            {
                executionQueue.Enqueue( action );
                Monitor.Pulse( executionQueue );
            }
        }

        internal static void WaitForWork( int timeoutMs )
        {
            lock ( executionQueue )
            {
                if ( executionQueue.Count == 0 )
                {
                    Monitor.Wait( executionQueue, timeoutMs );
                }
            }
        }

        internal static int LatestFrame
        {
            get
            {
                lock ( frameSignal )
                {
                    return updatedFrame;
                }
            }
        }

        internal static bool NoFrameSince( long startMs )
        {
            return Now() - System.Math.Max( startMs, Interlocked.Read( ref lastFrameMs ) ) > NoFrameLimitMs;
        }

        internal static void WaitForFrameAfter( int frame, int timeoutMs )
        {
            lock ( frameSignal )
            {
                if ( updatedFrame <= frame )
                {
                    Monitor.Wait( frameSignal, timeoutMs );
                }
            }
        }

        public static string Stall()
        {
            long now = Now();
            long started = Interlocked.Read( ref actionStartedMs );
            if ( started >= 0 && now - started > 1000 )
            {
                var label = actionLabel;
                return "the main thread has been running " + ( label ?? "one main-thread action" ) + " for " +
                       Seconds( now - started );
            }

            if ( Lockstep.Held )
            {
                return
                    $"the game is held by lockstep at frame {Lockstep.heldFrame}: frames run only for commands from the connection that began lockstep, and another connection's commands that run frames are refused";
            }

            long frame = Interlocked.Read( ref lastFrameMs );
            if ( frame >= 0 && now - frame > 1000 )
            {
                return "the main thread has not finished a frame for " + Seconds( now - frame ) +
                       " (a level load, or code that does not return)";
            }

            return Lockstep.Stepping
                ? "lockstep is running frames for a command from the connection that began it, and runs other connections' commands only once it holds the game again"
                : null;
        }

        private static string Seconds( long ms )
        {
            return ( ms / 1000.0 ).ToString( "0.#", System.Globalization.CultureInfo.InvariantCulture ) + "s";
        }

        public static void EnqueueAndWait( Action action )
        {
            Wait( action, -1, -1, -1, null, true );
        }

        public static void EnqueueAndWaitProbe( Action action, int timeoutMs )
        {
            Wait( action, timeoutMs, -1, -1, null, true );
        }

        public static void EnqueueAndWaitStoppable( Action action, int runBudgetMs, int ceilingMs, string label, bool stopOnClose )
        {
            Wait( action, -1, runBudgetMs, ceilingMs, label, stopOnClose );
        }

        private static void Wait( Action action, int probeMs, int runBudgetMs, int ceilingMs, string label, bool stopOnClose )
        {
            if ( action == null )
            {
                return;
            }

            // Already on the main thread: the queue cannot drain while this call waits, so waiting
            // on it would only spend the whole budget and time out.
            if ( Thread.CurrentThread.ManagedThreadId == mainThreadId )
            {
                action();
                return;
            }

            bool stoppable = runBudgetMs >= 0;
            var pending = new PendingAction();
            long enqueuedMs = Now();

            Action wrapper = () =>
            {
                if ( Interlocked.CompareExchange( ref pending.State, StateRunning, StatePending ) != StatePending )
                {
                    return;
                }

                if ( stoppable )
                {
                    Interlocked.Exchange( ref pending.StartedRunMs, RunClockMs() );
                }
                Interlocked.Exchange( ref pending.StartedMs, Now() );
                if ( label != null )
                {
                    actionLabel = label;
                }
                try
                {
                    action();
                }
                catch ( Exception ex )
                {
                    pending.Error = ex;
                }
                finally
                {
                    lock ( pending )
                    {
                        pending.Completed = true;
                        Monitor.Pulse( pending );
                    }
                }
            };

            Enqueue( wrapper );

            bool started = false;
            int requestedSequence = -1;
            long requestedAtRunMs = 0;

            while ( !pending.Completed )
            {
                long now = Now();
                long startedAt = Interlocked.Read( ref pending.StartedMs );
                started |= startedAt >= 0;
                bool closed = false;
                // A lockstep hold finishes no frame but still drains the queue.
                long progressMs = System.Math.Max( enqueuedMs, System.Math.Max( Interlocked.Read( ref lastFrameMs ), Interlocked.Read( ref lastDrainMs ) ) );
                if ( !started && ( probeMs >= 0
                        ? now - enqueuedMs > probeMs
                        : now - progressMs > NoFrameLimitMs || ( stopOnClose && ( closed = ClientHandler.ServingClosed() ) ) ) )
                {
                    if ( Interlocked.CompareExchange( ref pending.State, StateAbandoned, StatePending ) == StatePending )
                    {
                        string stall = closed ? "the connection that sent it closed" : Stall();
                        throw new TimeoutException( ( probeMs >= 0 ? $"Main thread action timed out after {probeMs}ms" : "Main thread action did not start" ) +
                                                    ( stall != null ? ": " + stall : "" ) );
                    }

                    started = true;
                }

                if ( !stoppable )
                {
                    if ( startedAt >= 0 && ClientHandler.ServingClosed() )
                    {
                        throw new MainThreadActionRunningException(
                            $"Main thread action was still running after {Seconds( now - startedAt )} when the connection that sent it closed" );
                    }
                }
                else if ( startedAt >= 0 )
                {
                    started = true;

                    long ran = RunClockMs();
                    int sequence = Thread.VolatileRead( ref armSequence );
                    bool overBudget = ran - Interlocked.Read( ref armedAtRunMs ) >= runBudgetMs;
                    if ( stopState == StopArmed && sequence != requestedSequence && ( overBudget || ( stopOnClose && ClientHandler.ServingClosed() ) ) )
                    {
                        stoppedOnClose = !overBudget;
                        if ( Interlocked.CompareExchange( ref stopState, StopRequested, StopArmed ) == StopArmed )
                        {
                            requestedSequence = sequence;
                            requestedAtRunMs = ran;
                        }
                    }

                    bool stopMissed = requestedSequence >= 0 && stopState == StopRequested && ran - requestedAtRunMs >= StopGraceMs;
                    if ( stopMissed || ran - Interlocked.Read( ref pending.StartedRunMs ) >= ceilingMs )
                    {
                        throw new MainThreadActionRunningException( "still running after " + Seconds( now - startedAt ) +
                                                                    ( stopMissed
                                                                        ? ", and the stop requested once it had run " + Seconds( runBudgetMs ) +
                                                                          ( cpuClock ? " of CPU time" : "" ) +
                                                                          " did not reach it: it is inside a game, engine or library call, or " +
                                                                          "a loop not compiled by the script system"
                                                                        : "" ) + "; the game's main thread is held until it returns" );
                    }
                }

                lock ( pending )
                {
                    if ( !pending.Completed )
                    {
                        Monitor.Wait( pending, 10 );
                    }
                }
            }

            if ( pending.Error != null )
            {
                throw pending.Error;
            }
        }

        public static bool RunStoppable( Action userCode )
        {
            if ( stoppableDepth > 0 || Thread.CurrentThread.ManagedThreadId != mainThreadId )
            {
                userCode();
                return true;
            }

            bool finished = true;
            stoppableDepth++;
            Interlocked.Exchange( ref armedAtRunMs, RunClockMs() );
            Interlocked.Increment( ref armSequence );
            stoppedOnClose = false;
            stopState = StopArmed;
            try
            {
                try
                {
                    userCode();
                }
                catch ( ThreadAbortException )
                {
                    if ( stopState != StopRequested )
                    {
                        throw;
                    }
                    Thread.ResetAbort();
                    finished = false;
                }
                catch ( Exception )
                {
                    // User code that wrapped the stop's abort in another exception leaves the abort pending.
                    if ( stopState != StopRequested || !AbortPending() )
                    {
                        throw;
                    }
                    ResetAbortQuietly();
                    finished = false;
                }

                if ( finished && stopState == StopRequested && AbortPending() )
                {
                    ResetAbortQuietly();
                    finished = false;
                }
            }
            finally
            {
                stopState = StopIdle;
                stoppableDepth--;
            }

            return finished;
        }

        public static unsafe void StopPoint()
        {
            if ( stopState != StopRequested || Thread.CurrentThread.ManagedThreadId != mainThreadId )
            {
                return;
            }

            byte marker;
            long used = stackTop - (long)&marker;
            long now = Now();

            if ( AbortPending() )
            {
                // A finally runs on top of the throw's stack, where each abort would nest another dispatch; a catch runs below it and nests nothing.
                if ( now - abortFirstRaisedMs < CleanupGraceMs ||
                     ( used > abortRaisedStack && now - abortRaisedMs < CleanupGraceMs ) )
                {
                    return;
                }

                ResetAbortQuietly();
            }
            else
            {
                abortFirstRaisedMs = now;
            }

            abortRaisedMs = now;
            abortRaisedStack = used;
            Thread.CurrentThread.Abort();
        }

        // A stack overflow on this Mono kills the process rather than throwing.
        public static unsafe void MethodEntry()
        {
            if ( stopState == StopRequested )
            {
                StopPoint();
            }

            byte marker;
            long used = stackTop - (long)&marker;
            if ( used <= StackLimitBytes )
            {
                if ( runawayStack != 0 && Thread.CurrentThread.ManagedThreadId == mainThreadId )
                {
                    runawayStack = 0;
                }
                return;
            }

            if ( Thread.CurrentThread.ManagedThreadId != mainThreadId )
            {
                return;
            }

            long now = Now();
            bool onUnwind = runawayStack != 0 && used > runawayStack;
            if ( onUnwind && now - runawayRaisedMs < CleanupGraceMs && used <= StackLimitBytes + UnwindAllowanceBytes )
            {
                return;
            }

            if ( !onUnwind )
            {
                runawayStack = used;
                runawayRaisedMs = now;
            }
            throw new RunawayRecursionException( "Runaway recursion: this call chain used more than " +
                                                 StackLimitBytes / 1024 + "KB of the main thread's stack, so it was " +
                                                 "stopped before a stack overflow could kill the game" );
        }

        // Mono runs finally and filter blocks on top of the throw's stack, so one that throws or recurses there nests one more dispatch per frame until the stack overflows.
        public static unsafe bool SkipHandler()
        {
            byte marker;
            long used = stackTop - (long)&marker;
            if ( runawayStack == 0 )
            {
                // A handler that throws without calling compiled code never reaches MethodEntry to record the runaway.
                if ( used > StackLimitBytes && Thread.CurrentThread.ManagedThreadId == mainThreadId )
                {
                    runawayStack = used;
                    runawayRaisedMs = Now();
                }
                return false;
            }

            if ( Thread.CurrentThread.ManagedThreadId != mainThreadId )
            {
                return false;
            }

            return used > runawayStack &&
                   ( Now() - runawayRaisedMs >= CleanupGraceMs || used > StackLimitBytes + UnwindAllowanceBytes );
        }

        private static bool AbortPending()
        {
            return ( Thread.CurrentThread.ThreadState & System.Threading.ThreadState.AbortRequested ) != 0;
        }

        private static void ResetAbortQuietly()
        {
            try
            {
                Thread.ResetAbort();
            }
            catch ( ThreadStateException )
            {
            }
        }

        public static bool IsStall( Exception ex )
        {
            return ex is TimeoutException || ex is MainThreadActionRunningException;
        }

        public sealed class MainThreadActionRunningException : Exception
        {
            public MainThreadActionRunningException( string message ) : base( message ) { }
        }

        public sealed class RunawayRecursionException : Exception
        {
            public RunawayRecursionException( string message ) : base( message ) { }
        }

        private void OnDestroy()
        {
            instance = null;
        }
    }
}
