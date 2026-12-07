using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using RocketLib.Utils;
using UnityEngine;

namespace Unity_Inspector_Mod
{
    public sealed class ScreenshotResult
    {
        public string Path;
        public object Highlighted;
        public string HighlightError;
    }

    public sealed class ScreenshotBusyException : Exception
    {
        public ScreenshotBusyException( string message ) : base( message ) { }
    }

    public static class ScreenshotCapture
    {
        private const int KeptScreenshots = 50;

        private const int CapturePending = 0;
        private const int CaptureRunning = 1;
        private const int CaptureAbandoned = 2;

        private static readonly string screenshotDirectory;
        private static readonly bool isLinux;
        private static readonly object captureLock = new object();

        private sealed class FrameCapture
        {
            public int State;
            public Exception Error;
            public readonly ManualResetEvent Finished = new ManualResetEvent( false );
        }

        static ScreenshotCapture()
        {
            isLinux = Application.platform == RuntimePlatform.LinuxPlayer;
            screenshotDirectory = Path.Combine( Main.mod.Path, "Screenshots" );
        }

        public static ScreenshotResult TakeScreenshot( JToken highlight )
        {
            bool onMainThread = MainThreadDispatcher.OnMainThread;
            if ( onMainThread && ( !Lockstep.Held || ( highlight != null && highlight.Type != JTokenType.Null ) ) )
            {
                throw new ScreenshotBusyException(
                    ( Lockstep.Held ? "A highlighted take_screenshot needs a frame to pass to draw its outline" : "take_screenshot needs a frame to end" ) +
                    ", and this call was made on the main thread, where no frame passes until it returns" );
            }

            long lockWaitMs = MainThreadDispatcher.Now();
            while ( !Monitor.TryEnter( captureLock, onMainThread ? 0 : 100 ) )
            {
                if ( onMainThread )
                {
                    throw new ScreenshotBusyException( "Another take_screenshot was still capturing, and this call was made on the main thread, which that capture waits for" );
                }
                if ( ClientHandler.ServingClosed() )
                {
                    throw new ScreenshotBusyException( "Another take_screenshot was still capturing when this connection closed" );
                }
                if ( MainThreadDispatcher.NoFrameSince( lockWaitMs ) )
                {
                    throw new ScreenshotBusyException( "Another take_screenshot was still capturing: " + MainThreadDispatcher.Stall() );
                }
            }

            try
            {
                return TakeScreenshotLocked( highlight );
            }
            finally
            {
                System.Threading.Monitor.Exit( captureLock );
            }
        }

        private static ScreenshotResult TakeScreenshotLocked( JToken highlight )
        {
            var result = new ScreenshotResult();

            bool wanted = highlight != null && highlight.Type != JTokenType.Null;
            // Minted before the draw is dispatched because the finally enqueues the removal whatever
            // the draw ended as, and it needs the id to do that. Both actions go through the one FIFO
            // queue, so the removal is always drained after the draw that still holds the line.
            string highlightId = wanted ? "UnityInspectorHighlight_" + Guid.NewGuid().ToString( "N" ) : null;
            bool outlinedFrame = false;

            try
            {
                if ( wanted )
                {
                    DrawHighlight( highlightId, highlight, result );
                    outlinedFrame = result.Highlighted != null && Lockstep.RunFrames( 1 );
                }

                result.Path = Capture();
                return result;
            }
            finally
            {
                if ( highlightId != null )
                {
                    RemoveHighlight( highlightId );
                }
                // The hold keeps the outlined frame on screen for the next capture until a frame without the line renders.
                if ( outlinedFrame )
                {
                    Lockstep.RunFrames( 1 );
                }
            }
        }

        // Resolving the target and building the LineRenderer are both Unity calls, so the whole of it
        // goes to the main thread; the capture that follows is what the caller's thread waits out.
        private static void DrawHighlight( string id, JToken highlight, ScreenshotResult result )
        {
            // A draw the wait gave up on is abandoned rather than run late, so the action writes the
            // result itself: nothing can land here after the capture and claim an outline the frame
            // never had.
            try
            {
                MainThreadDispatcher.EnqueueAndWait( () =>
                {
                    Bounds bounds;
                    string error = ResolveHighlightBounds( highlight, out bounds );
                    if ( error != null )
                    {
                        result.HighlightError = error;
                        return;
                    }

                    float lineWidth = Mathf.Clamp( Mathf.Min( bounds.size.x, bounds.size.y ) * 0.05f, 0.3f, 2f );
                    DrawDebug.DrawRectangle(
                        id,
                        new Vector3( bounds.min.x, bounds.min.y, bounds.center.z ),
                        new Vector3( bounds.max.x, bounds.max.y, bounds.center.z ),
                        Color.green,
                        lineWidth );

                    result.Highlighted = new
                    {
                        x = bounds.min.x,
                        y = bounds.min.y,
                        width = bounds.size.x,
                        height = bounds.size.y
                    };
                } );
            }
            catch ( Exception ex )
            {
                result.HighlightError = $"Could not draw the highlight: {ex.Message}";
            }
        }

        // DrawDebug has no removal call of its own; its ID dictionary is the only handle on the line.
        // Not waited on: the file is already written by now, and waiting would spend the caller's
        // remaining budget on a line that comes down on the next frame either way.
        private static void RemoveHighlight( string id )
        {
            MainThreadDispatcher.Enqueue( () =>
            {
                LineRenderer line;
                if ( !DrawDebug.lines.TryGetValue( id, out line ) )
                {
                    return;
                }

                DrawDebug.lines.Remove( id );
                if ( line != null )
                {
                    UnityEngine.Object.Destroy( line.gameObject );
                }
            } );
        }

        // Runs on the main thread, which is where the camera can be asked what it is showing.
        private static string ResolveHighlightBounds( JToken highlight, out Bounds bounds )
        {
            bounds = new Bounds();
            string subject;

            if ( highlight.Type == JTokenType.String )
            {
                string path = highlight.Value<string>();
                if ( string.IsNullOrEmpty( path ) )
                {
                    return "highlight is an empty GameObject path";
                }

                return HighlightObject( path, null, out bounds, out subject );
            }

            var rectangle = highlight as JObject;
            if ( rectangle == null )
            {
                return "highlight must be a GameObject path, an object with an instanceId, or a rectangle with x, y, width and height";
            }

            int? instanceId;
            try
            {
                instanceId = MessageHandler.ReadInt( rectangle, "instanceId", "highlight instanceId" );
            }
            catch ( CallerErrorException ex )
            {
                return ex.Message;
            }
            if ( instanceId.HasValue )
            {
                return HighlightObject( null, instanceId, out bounds, out subject );
            }

            foreach ( var key in new[] { "x", "y", "width", "height" } )
            {
                var part = rectangle[key];
                if ( part == null || part.Type == JTokenType.Null )
                {
                    return $"highlight rectangle has no '{key}' - it needs x, y, width and height in world units";
                }
                if ( ( part.Type != JTokenType.Integer && part.Type != JTokenType.Float )
                     || float.IsNaN( part.Value<float>() ) || float.IsInfinity( part.Value<float>() ) )
                {
                    return $"highlight rectangle '{key}' must be a finite number in world units, got {part.ToString( Newtonsoft.Json.Formatting.None )}";
                }
            }

            float rx = rectangle["x"].Value<float>();
            float ry = rectangle["y"].Value<float>();
            float rw = rectangle["width"].Value<float>();
            float rh = rectangle["height"].Value<float>();

            bounds = new Bounds(
                new Vector3( rx + rw / 2f, ry + rh / 2f, 0f ),
                new Vector3( Mathf.Abs( rw ), Mathf.Abs( rh ), 0f ) );
            return OnScreenError( bounds, "the highlight rectangle" );
        }

        private static string OnScreenError( Bounds bounds, string subject )
        {
            if ( !IsOnScreen( bounds ) )
            {
                return $"{subject} is off-screen, so no outline would be visible in the capture";
            }

            return null;
        }

        private static string HighlightObject( string path, int? instanceId, out Bounds bounds, out string subject )
        {
            bounds = new Bounds();
            subject = null;

            GameObject go;
            try
            {
                go = GameObjectInspector.Resolve( path, instanceId ).GameObject;
            }
            catch ( ArgumentException ex )
            {
                return ex.Message;
            }

            if ( GameObjectInspector.IsAsset( go ) )
            {
                return $"'{go.name}' is a prefab asset, not an object in a scene, so it is not in the captured frame";
            }

            if ( !go.activeInHierarchy )
            {
                return $"'{go.name}' is inactive, so it is not in the captured frame";
            }

            string error = BoundsOf( go, out bounds );
            if ( error != null )
            {
                return error;
            }

            subject = $"'{go.name}'";
            return OnScreenError( bounds, subject );
        }

        // The camera the game renders the level with; any overlap with its view counts, so an object
        // running off the edge of the screen is still outlined.
        private static bool IsOnScreen( Bounds bounds )
        {
            // Unity's null check is an operator overload, so ?? would take a destroyed camera for a live one.
            Camera camera = CameraController.MainCam;
            if ( camera == null )
            {
                camera = Camera.main;
            }

            if ( camera == null )
            {
                return true;
            }

            Vector3 min = camera.WorldToViewportPoint( bounds.min );
            Vector3 max = camera.WorldToViewportPoint( bounds.max );

            return Mathf.Max( min.x, max.x ) >= 0f
                   && Mathf.Min( min.x, max.x ) <= 1f
                   && Mathf.Max( min.y, max.y ) >= 0f
                   && Mathf.Min( min.y, max.y ) <= 1f;
        }

        private static string BoundsOf( GameObject go, out Bounds bounds )
        {
            bounds = new Bounds();

            // A disabled renderer draws nothing, so its bounds would outline empty space, and an
            // enabled one with nothing to render - a SpriteRenderer holding no sprite, an empty
            // LineRenderer - reports no extent at all; either way the next fallback stands in for it.
            Renderer renderer = go.GetComponent<Renderer>();
            if ( renderer != null && renderer.enabled && HasExtent( renderer.bounds ) )
            {
                bounds = renderer.bounds;
                return null;
            }

            Collider collider = go.GetComponent<Collider>();
            if ( collider != null && collider.enabled && HasExtent( collider.bounds ) )
            {
                bounds = collider.bounds;
                return null;
            }

            // An empty parent holding its sprites on children is the common shape here, so the
            // subtree's renderers are what stands in when the object itself draws nothing.
            Renderer[] childRenderers = go.GetComponentsInChildren<Renderer>();
            bool haveChildBounds = false;
            for ( int i = 0; i < childRenderers.Length; i++ )
            {
                if ( !childRenderers[i].enabled || !HasExtent( childRenderers[i].bounds ) )
                {
                    continue;
                }

                if ( haveChildBounds )
                {
                    bounds.Encapsulate( childRenderers[i].bounds );
                }
                else
                {
                    bounds = childRenderers[i].bounds;
                    haveChildBounds = true;
                }
            }

            if ( haveChildBounds )
            {
                return null;
            }

            return $"'{go.name}' has no enabled renderer with bounds, no enabled collider and no enabled child renderer with bounds to outline";
        }

        // Bounds with no width and no height would outline a point, so the candidate they came from
        // counts as nothing to draw and the next one is tried instead.
        private static bool HasExtent( Bounds candidate )
        {
            return candidate.extents.x > 0f || candidate.extents.y > 0f;
        }

        private static string Capture()
        {
            try
            {
                Directory.CreateDirectory( screenshotDirectory );

                var timestamp = DateTime.Now.ToString( "yyyyMMdd_HHmmss" );
                var randomId = Guid.NewGuid().ToString( "N" ).Substring( 0, 8 );
                var path = Path.Combine( screenshotDirectory, $"screenshot_{timestamp}_{randomId}.png" );

                FrameCapture frame = new FrameCapture();
                MainThreadDispatcher.EnqueueAndWait( () =>
                {
                    if ( Lockstep.Held )
                    {
                        CaptureNow( path, frame );
                    }
                    else
                    {
                        MainThreadDispatcher.Instance.StartCoroutine( CaptureAtFrameEnd( path, frame ) );
                    }
                } );

                using ( frame.Finished )
                {
                    bool ended = false;
                    long frameWaitMs = MainThreadDispatcher.Now();
                    while ( !ended && !MainThreadDispatcher.NoFrameSince( frameWaitMs ) && !ClientHandler.ServingClosed() )
                    {
                        ended = frame.Finished.WaitOne( 100 );
                    }
                    if ( !ended )
                    {
                        if ( Interlocked.CompareExchange( ref frame.State, CaptureAbandoned, CapturePending ) == CapturePending )
                        {
                            string stall = MainThreadDispatcher.Stall();
                            throw new TimeoutException( "The frame this screenshot was waiting for had not ended" + ( stall != null ? ": " + stall : "" ) + " - try again" );
                        }

                        frame.Finished.WaitOne();
                    }
                }

                if ( frame.Error != null )
                {
                    throw frame.Error;
                }

                PruneScreenshots( path );

                return isLinux ? path : path.Replace( '\\', '/' );
            }
            catch ( Exception ex )
            {
                Main.Log( $"Failed to take screenshot: {ex.Message}" );
                throw;
            }
        }

        private static IEnumerator CaptureAtFrameEnd( string path, FrameCapture frame )
        {
            yield return new WaitForEndOfFrame();
            CaptureNow( path, frame );
        }

        private static void CaptureNow( string path, FrameCapture frame )
        {
            if ( Interlocked.CompareExchange( ref frame.State, CaptureRunning, CapturePending ) != CapturePending )
            {
                return;
            }

            Texture2D texture = null;
            try
            {
                texture = new Texture2D( Screen.width, Screen.height, TextureFormat.RGB24, false );
                texture.ReadPixels( new Rect( 0, 0, Screen.width, Screen.height ), 0, 0 );
                File.WriteAllBytes( path, texture.EncodeToPNG() );
            }
            catch ( Exception ex )
            {
                frame.Error = ex;
            }
            finally
            {
                if ( texture != null )
                {
                    UnityEngine.Object.Destroy( texture );
                }

                frame.Finished.Set();
            }
        }

        private static void PruneScreenshots( string keep )
        {
            try
            {
                var old = new DirectoryInfo( screenshotDirectory ).GetFiles( "screenshot_*.png" )
                    .Where( file => !string.Equals( file.FullName, Path.GetFullPath( keep ), StringComparison.Ordinal ) )
                    .OrderByDescending( file => file.LastWriteTimeUtc )
                    .Skip( KeptScreenshots - 1 );

                foreach ( var file in old )
                {
                    file.Delete();
                }
            }
            catch ( Exception ex )
            {
                Main.Log( $"Could not prune old screenshots: {ex.Message}" );
            }
        }
    }
}
