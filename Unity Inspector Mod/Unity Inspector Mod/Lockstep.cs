using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace Unity_Inspector_Mod
{
    public static class Lockstep
    {
        public const int FrameRate = 30;
        public const int MaxAdvanceFrames = 3600;
        public const int IdleLimitMs = 120000;
        private const string OwnerClosed = "the connection that began it closed";
        private const uint SdlQuit = 0x100;
        private const uint WmClose = 0x10, WmNcLButtonDown = 0xA1, WmNcLButtonUp = 0xA2, WmNcLButtonDblClk = 0xA3, WmSysKeyDown = 0x104, WmSysCommand = 0x112;
        private const long HtCaption = 2, HtSysMenu = 3, HtMinButton = 8, HtClose = 20, ScMinimize = 0xF020, ScClose = 0xF060;
        private const int VkMenu = 0x12, VkF4 = 0x73, GwlpWndProc = -4;

        private const string OnMainThreadNote = ", and this call was made on the main thread, where no frame passes until it returns";

        private static readonly Stopwatch clock = Stopwatch.StartNew();
        private static readonly object holdSignal = new object();

        private static volatile bool active;
        private static volatile bool freeRun;
        private static volatile bool held;
        private static volatile object owner;
        private static volatile int holdSeq;
        internal static volatile int heldFrame;
        private static volatile int generation;
        private static volatile bool untilMet;
        private static volatile string endedBecause;
        private static long frameEndMs;

        private static long lastOwnerMs;
        private static long heldSinceMs;

        private static int savedCaptureFramerate;
        private static int remaining;
        private static Func<bool> until;
        private static int untilFramesLeft;
        private static long untilDeadlineMs;
        private static bool resume;
        private static bool loopRunning;
        private static bool closeSent;
        private static IntPtr gameProcedure;

        private static readonly WindowProcedure holdProcedure = ( window, message, wParam, lParam ) =>
        {
            if ( message == WmClose )
            {
                putBack.Add( new WindowMessage { window = window, message = message, wParam = wParam, lParam = lParam } );
                closeSent = true;
                return IntPtr.Zero;
            }
            return CallWindowProcW( gameProcedure, window, message, wParam, lParam );
        };

        private static readonly List<WindowMessage> putBack = new List<WindowMessage>();

        [StructLayout( LayoutKind.Sequential )]
        private struct WindowMessage
        {
            public IntPtr window;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int x;
            public int y;
        }

        private delegate IntPtr WindowProcedure( IntPtr window, uint message, IntPtr wParam, IntPtr lParam );

        [DllImport( "user32" )]
        private static extern bool PeekMessageW( out WindowMessage message, IntPtr window, uint first, uint last, uint flags );

        [DllImport( "user32" )]
        private static extern IntPtr DispatchMessageW( ref WindowMessage message );

        [DllImport( "user32" )]
        private static extern bool PostMessageW( IntPtr window, uint message, IntPtr wParam, IntPtr lParam );

        [DllImport( "user32" )]
        private static extern void DisableProcessWindowsGhosting();

        [DllImport( "user32" )]
        private static extern short GetAsyncKeyState( int key );

        [DllImport( "user32" )]
        private static extern IntPtr GetForegroundWindow();

        [DllImport( "user32", CharSet = CharSet.Unicode )]
        private static extern IntPtr FindWindowExW( IntPtr parent, IntPtr previous, string className, string title );

        [DllImport( "user32" )]
        private static extern uint GetWindowThreadProcessId( IntPtr window, IntPtr process );

        [DllImport( "kernel32" )]
        private static extern uint GetCurrentThreadId();

        [DllImport( "user32" )]
        private static extern IntPtr SetWindowLongPtrW( IntPtr window, int index, IntPtr value );

        [DllImport( "user32" )]
        private static extern IntPtr CallWindowProcW( IntPtr procedure, IntPtr window, uint message, IntPtr wParam, IntPtr lParam );

        [DllImport( "__Internal" )]
        private static extern void SDL_PumpEvents_REAL();

        [DllImport( "__Internal" )]
        private static extern int SDL_HasEvent_REAL( uint type );

        public static bool Stepping => active && !freeRun;

        public static bool Held => held;

        public static Func<bool> HoldWhen;

        private static long Now()
        {
            return clock.ElapsedMilliseconds;
        }

        public static string FramesRefusal( object client )
        {
            object current = owner;
            if ( Stepping && current != null && current != client )
            {
                return
                    $"lockstep holds the game for another connection ({Describe( current )}): only its commands run frames while it holds the game, until it sends run or end or closes";
            }
            return null;
        }

        public static void Touch( object client )
        {
            if ( client != null && client == owner )
            {
                Interlocked.Exchange( ref lastOwnerMs, Now() );
            }
        }

        public static void Release( string reason )
        {
            if ( MainThreadDispatcher.OnMainThread )
            {
                Finish( reason );
            }
            else
            {
                MainThreadDispatcher.Enqueue( () => Finish( reason ) );
            }
        }

        public static object Begin( object client )
        {
            object refused = null;
            int seq = -1;
            int gen = 0;
            int frame = -1;
            int previous = 0;
            bool onMainThread = MainThreadDispatcher.OnMainThread;

            MainThreadDispatcher.EnqueueAndWait( () =>
            {
                if ( active && owner != client && IsLive( owner ) )
                {
                    refused = Refusal( $"lockstep is already begun by another connection ({Describe( owner )}); it ends when that connection sends end or closes" );
                    return;
                }
                if ( !held && onMainThread )
                {
                    refused = Refusal( "lockstep begin needs a frame to end before it holds the game" + OnMainThreadNote );
                    return;
                }

                if ( !active )
                {
                    // Windows covers a window that leaves a click unread for seconds with its own, which takes the next clicks
                    if ( Application.platform == RuntimePlatform.WindowsPlayer )
                    {
                        DisableProcessWindowsGhosting();
                    }
                    savedCaptureFramerate = Time.captureFramerate;
                    Time.captureFramerate = FrameRate;
                    active = true;
                    generation++;
                }
                owner = client;
                previous = savedCaptureFramerate;
                Interlocked.Exchange( ref lastOwnerMs, Now() );

                freeRun = false;
                until = null;
                HoldWhen = null;
                remaining = 0;
                resume = false;
                if ( held )
                {
                    frame = heldFrame;
                    return;
                }

                seq = holdSeq;
                gen = generation;
                if ( !loopRunning )
                {
                    loopRunning = true;
                    MainThreadDispatcher.Instance.StartCoroutine( Loop() );
                }
            } );

            if ( refused != null )
            {
                return refused;
            }
            if ( frame < 0 )
            {
                frame = WaitForHold( seq, gen );
                if ( frame < 0 )
                {
                    return Ended();
                }
            }
            return new { success = true, frame, captureFramerate = FrameRate, previousCaptureFramerate = previous };
        }

        public static object Advance( object client, int frames )
        {
            if ( MainThreadDispatcher.OnMainThread )
            {
                return Refusal( "lockstep advance needs frames to pass" + OnMainThreadNote );
            }

            object refused = null;
            int seq = 0;
            int gen = 0;

            MainThreadDispatcher.EnqueueAndWait( () =>
            {
                refused = NotOwner( client );
                if ( refused != null )
                {
                    return;
                }
                Request( frames, HoldWhen, frames, 0 );
                seq = holdSeq;
                gen = generation;
            } );

            if ( refused != null )
            {
                return refused;
            }
            int frame = WaitForHold( seq, gen );
            if ( frame < 0 )
            {
                return Ended();
            }
            return new { success = true, frame };
        }

        public static object RunFreely( object client )
        {
            object result = null;
            MainThreadDispatcher.EnqueueAndWait( () =>
            {
                result = NotOwner( client );
                if ( result != null )
                {
                    return;
                }
                freeRun = true;
                until = null;
                HoldWhen = null;
                resume = true;
                result = new { success = true, frame = Time.frameCount, captureFramerate = Time.captureFramerate };
            } );
            return result;
        }

        public static object End( object client )
        {
            object result = null;
            MainThreadDispatcher.EnqueueAndWait( () =>
            {
                if ( !active )
                {
                    result = new { success = true, ended = false, frame = Time.frameCount, captureFramerate = Time.captureFramerate };
                    return;
                }
                if ( owner != client && IsLive( owner ) )
                {
                    result = NotOwner( client );
                    return;
                }
                Finish( null );
                result = new { success = true, ended = true, frame = Time.frameCount, captureFramerate = Time.captureFramerate };
            } );
            return result;
        }

        public static bool RunFrames( int frames )
        {
            bool met;
            return Run( frames, null, 0, 0, out met );
        }

        public static bool RunUntil( Func<bool> done, int guardFrames, int guardMs, out bool met )
        {
            return Run( 0, done, guardFrames, guardMs, out met );
        }

        private static bool Run( int frames, Func<bool> done, int guardFrames, int guardMs, out bool met )
        {
            met = false;
            if ( !Stepping || MainThreadDispatcher.OnMainThread )
            {
                return false;
            }

            object client = ClientHandler.serving;
            bool started = false;
            int seq = 0;
            int gen = 0;
            MainThreadDispatcher.EnqueueAndWait( () =>
            {
                if ( !Stepping || owner != client )
                {
                    return;
                }
                Request( frames, done, guardFrames, guardMs );
                seq = holdSeq;
                gen = generation;
                started = true;
            } );

            if ( !started )
            {
                return false;
            }
            met = WaitForHold( seq, gen ) >= 0 && untilMet;
            return true;
        }

        private static void Request( int frames, Func<bool> done, int guardFrames, int guardMs )
        {
            remaining = frames;
            until = done;
            untilFramesLeft = guardFrames;
            untilDeadlineMs = Now() + guardMs;
            untilMet = false;
            freeRun = false;
            resume = true;
        }

        private static object NotOwner( object client )
        {
            if ( !active )
            {
                return Refusal( "lockstep is not begun: send begin first" );
            }
            if ( owner != client )
            {
                return Refusal( $"lockstep was begun by another connection ({Describe( owner )}), and only it may advance, run or end it" );
            }
            return null;
        }

        private static bool IsLive( object client )
        {
            ClientHandler handler = client as ClientHandler;
            return handler != null && handler.Connected;
        }

        private static string Describe( object client )
        {
            ClientHandler handler = client as ClientHandler;
            return handler != null ? handler.Remote : "unknown peer";
        }

        private static object Refusal( string error )
        {
            return new { success = false, error };
        }

        private static object Ended()
        {
            return Refusal( "lockstep ended before the game was held again: " + ( endedBecause ?? "its owner ended it" ) );
        }

        private static int WaitForHold( int seq, int gen )
        {
            long seenFrameEnd = Interlocked.Read( ref frameEndMs );
            long progressAt = Now();
            while ( true )
            {
                if ( holdSeq != seq )
                {
                    return heldFrame;
                }
                if ( !active || generation != gen )
                {
                    return -1;
                }

                long frameEnd = Interlocked.Read( ref frameEndMs );
                if ( frameEnd != seenFrameEnd )
                {
                    seenFrameEnd = frameEnd;
                    progressAt = Now();
                }
                else if ( Now() - progressAt > MainThreadDispatcher.NoFrameLimitMs )
                {
                    string stall = MainThreadDispatcher.Stall();
                    throw new TimeoutException( $"Lockstep ran no frame for {MainThreadDispatcher.NoFrameLimitMs / 1000}s" + ( stall != null ? ": " + stall : "" ) );
                }
                ClientHandler.ServingClosed();
                lock ( holdSignal )
                {
                    if ( holdSeq == seq )
                    {
                        Monitor.Wait( holdSignal, 2 );
                    }
                }
            }
        }

        private static IEnumerator Loop()
        {
            WaitForEndOfFrame end = new WaitForEndOfFrame();
            while ( true )
            {
                yield return end;
                if ( active && !IsLive( owner ) )
                {
                    Finish( OwnerClosed );
                }
                if ( active )
                {
                    try
                    {
                        Interlocked.Exchange( ref frameEndMs, Now() );
                        bool hold = !freeRun;
                        if ( hold && until != null )
                        {
                            bool met = false;
                            try
                            {
                                met = until();
                            }
                            catch ( Exception ex )
                            {
                                Main.Log( $"[Lockstep] A frame-count wait's check threw: {ex.Message}" );
                                if ( until == HoldWhen )
                                {
                                    HoldWhen = null;
                                    until = () => false;
                                }
                            }
                            if ( met && until == HoldWhen )
                            {
                                HoldWhen = null;
                            }
                            if ( !met && ( --untilFramesLeft > 0 || Now() < untilDeadlineMs ) )
                            {
                                hold = false;
                            }
                            else
                            {
                                untilMet = met;
                                until = null;
                            }
                        }
                        else if ( hold && remaining > 1 )
                        {
                            remaining--;
                            hold = false;
                        }

                        if ( hold )
                        {
                            remaining = 0;
                            heldFrame = Time.frameCount;
                            Interlocked.Exchange( ref heldSinceMs, Now() );
                            resume = false;
                            held = true;
                            lock ( holdSignal )
                            {
                                holdSeq++;
                                Monitor.PulseAll( holdSignal );
                            }
                            IntPtr window = IntPtr.Zero;
                            try
                            {
                                closeSent = false;
                                if ( Application.platform == RuntimePlatform.WindowsPlayer )
                                {
                                    do
                                    {
                                        window = FindWindowExW( IntPtr.Zero, window, "UnityWndClass", null );
                                    } while ( window != IntPtr.Zero && GetWindowThreadProcessId( window, IntPtr.Zero ) != GetCurrentThreadId() );
                                    if ( window != IntPtr.Zero )
                                    {
                                        // Windows delivers a sent close, as the taskbar's is, during a peek, and the game's quit would shut Mono down under this loop
                                        gameProcedure = SetWindowLongPtrW( window, GwlpWndProc, Marshal.GetFunctionPointerForDelegate( holdProcedure ) );
                                    }
                                }
                                while ( active && !freeRun && !resume )
                                {
                                    Main.FlushPendingLog();
                                    MainThreadDispatcher.RunQueued();
                                    if ( !active || freeRun || resume )
                                    {
                                        break;
                                    }
                                    if ( !IsLive( owner ) )
                                    {
                                        Finish( OwnerClosed );
                                        break;
                                    }

                                    // The game reads its window's events only between frames, so it can't see a close during a hold
                                    bool closing = false;
                                    if ( Application.platform == RuntimePlatform.LinuxPlayer )
                                    {
                                        SDL_PumpEvents_REAL();
                                        closing = SDL_HasEvent_REAL( SdlQuit ) != 0;
                                    }
                                    else if ( Application.platform == RuntimePlatform.WindowsPlayer )
                                    {
                                        WindowMessage message;
                                        while ( !closing && ( PeekMessageW( out message, IntPtr.Zero, WmSysCommand, WmSysCommand, 1 ) ||
                                                              PeekMessageW( out message, IntPtr.Zero, WmNcLButtonDown, WmNcLButtonDblClk, 1 ) ) )
                                        {
                                            long code = message.wParam.ToInt64();
                                            if ( message.message != WmSysCommand )
                                            {
                                                bool press = message.message == WmNcLButtonDown;
                                                if ( press && code == HtCaption )
                                                {
                                                    // Unity finishes activating a window clicked on its title bar only at the next title bar message
                                                    message.message = WmNcLButtonUp;
                                                    DispatchMessageW( ref message );
                                                }
                                                code = ( press && code == HtClose ) || ( message.message == WmNcLButtonDblClk && code == HtSysMenu ) ? ScClose :
                                                    press && code == HtMinButton ? ScMinimize : 0;
                                                message.message = WmSysCommand;
                                                message.wParam = new IntPtr( code );
                                            }
                                            if ( code != 0 )
                                            {
                                                putBack.Add( message );
                                            }
                                            closing = ( code & 0xFFF0 ) == ScClose;
                                        }
                                        closing = closing || PeekMessageW( out message, IntPtr.Zero, WmClose, WmClose, 0 ) || ( GetAsyncKeyState( VkF4 ) < 0 &&
                                            GetAsyncKeyState( VkMenu ) < 0 && PeekMessageW( out message, IntPtr.Zero, WmSysKeyDown, WmSysKeyDown, 0 ) &&
                                            GetForegroundWindow() == message.window );
                                    }
                                    if ( closing || closeSent )
                                    {
                                        Finish( "the game's window was closed" );
                                        break;
                                    }

                                    long idleSince = System.Math.Max( Interlocked.Read( ref lastOwnerMs ), Interlocked.Read( ref heldSinceMs ) );
                                    if ( Now() - idleSince > IdleLimitMs )
                                    {
                                        Finish( $"its owner sent no command for {IdleLimitMs / 1000}s while it held the game" );
                                        break;
                                    }
                                    MainThreadDispatcher.WaitForWork( 10 );
                                }
                            }
                            finally
                            {
                                held = false;
                                if ( window != IntPtr.Zero )
                                {
                                    SetWindowLongPtrW( window, GwlpWndProc, gameProcedure );
                                }
                                foreach ( WindowMessage message in putBack )
                                {
                                    PostMessageW( message.window, message.message, message.wParam, message.lParam );
                                }
                                putBack.Clear();
                            }
                        }
                    }
                    catch ( Exception ex )
                    {
                        Main.Log( $"[Lockstep] Error at the end of frame {Time.frameCount}: {ex}" );
                    }
                }
                if ( !active )
                {
                    loopRunning = false;
                    yield break;
                }
            }
        }

        private static void Finish( string reason )
        {
            if ( !active )
            {
                return;
            }
            active = false;
            freeRun = false;
            until = null;
            HoldWhen = null;
            remaining = 0;
            resume = true;
            owner = null;
            endedBecause = reason;
            Time.captureFramerate = savedCaptureFramerate;
            if ( reason != null )
            {
                Main.Log( $"[Lockstep] Released the game at frame {Time.frameCount}: {reason}" );
            }
        }
    }
}
