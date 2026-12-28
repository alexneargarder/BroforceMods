using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Security.Permissions;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using Mono.CSharp;

namespace Unity_Inspector_Mod
{
    public static class ScriptCompiler
    {
        private static readonly HashSet<string> StdLib = new HashSet<string>( StringComparer.OrdinalIgnoreCase )
            { "mscorlib", "System.Core", "System", "System.Xml", "Microsoft.CSharp" };

        internal static readonly string[] PreambleNamespaces =
        {
            "System",
            "System.Collections",
            "System.Collections.Generic",
            "System.IO",
            "System.Linq",
            "System.Reflection",
            "System.Text",
            "UnityEngine",
            "HarmonyLib",
            "Unity_Inspector_Mod"
        };

        internal static readonly string[] PreambleAliases =
        {
            "Object = UnityEngine.Object"
        };

        private static bool propertyDefinePatched;
        private static readonly object propertyDefinePatchLock = new object();

        private static bool tokenCheckPatched;
        private static bool assemblyImportPatched;
        private static readonly object assemblyImportPatchLock = new object();
        private static bool nestedTypeImportPatched;
        private static readonly object nestedTypeImportPatchLock = new object();

        private static readonly HashSet<string> reportedImportFailures = new HashSet<string>();

        public class CompileResult
        {
            public bool Success;
            public Assembly Assembly;
            public string Errors;
        }

        internal static void InstallPatches()
        {
            PatchTokenCheck();
            PatchAssemblyImport();
            PatchNestedTypeImport();
            PatchPropertyDefine();
            PatchModuleDefine();
            PatchModuleLoading();
            PatchEarlySizes();
            PatchLoopStopPoints();
            PatchMethodEntryChecks();
            PatchExceptionFilters();
            PatchMethodEndPad();
            PatchUnloadableMembers();
            PatchGuardedReflection();
            PatchMemberToString();
            TypeResolution.Install();
        }

        // Other mods use the same mcs.dll and Reflection.Emit: outside the mod's own compiles every patch on them leaves both as they are.
        [field: ThreadStatic] internal static bool Compiling { get; set; }

        private static IEnumerable<CodeInstruction> ReplaceWhileCompiling( IEnumerable<CodeInstruction> instructions, ILGenerator generator,
            Func<CodeInstruction, CodeInstruction[]> replace )
        {
            foreach ( CodeInstruction instruction in instructions )
            {
                CodeInstruction[] replacement = replace( instruction );
                if ( replacement == null )
                {
                    yield return instruction;
                    continue;
                }

                Label original = generator.DefineLabel(), end = generator.DefineLabel();
                yield return new CodeInstruction( OpCodes.Call, AccessTools.PropertyGetter( typeof( ScriptCompiler ), "Compiling" ) ).MoveLabelsFrom( instruction );
                yield return new CodeInstruction( OpCodes.Brfalse, original );
                foreach ( CodeInstruction own in replacement )
                {
                    yield return own;
                }
                yield return new CodeInstruction( OpCodes.Br, end );
                yield return instruction.WithLabels( original );
                yield return new CodeInstruction( OpCodes.Nop ).WithLabels( end );
            }
        }

        private static CodeInstruction[] Call( string method )
        {
            return new[] { CodeInstruction.Call( typeof( ScriptCompiler ), method ) };
        }

        /// <summary>Whether an assembly was made while the game runs: by a script, an execute_code call or Reflection.Emit.</summary>
        public static bool IsGenerated( Assembly assembly )
        {
            return assembly is AssemblyBuilder || IsEval( assembly ) || ( assembly.FullName.StartsWith( "script_" ) && assembly.Location.Length == 0 );
        }

        internal static bool IsEval( Assembly assembly )
        {
            return assembly.FullName.StartsWith( "eval-" ) && assembly.Location.Length == 0;
        }

        private static bool moduleLoadingPatched;

        private static void PatchModuleLoading()
        {
            if ( moduleLoadingPatched )
            {
                return;
            }
            moduleLoadingPatched = true;

            try
            {
                Harmony harmony = new Harmony( "scriptcompiler.internal" );
                harmony.Patch( typeof( AssemblyDefinitionDynamic ).GetMethod( "Create" ),
                    transpiler: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "DefineAssemblyTranspiler", BindingFlags.Static | BindingFlags.NonPublic ) ) );
                harmony.Patch( typeof( TypeBuilder ).GetMethod( "CreateType" ),
                    transpiler: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "CreateTypeTranspiler", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch Mono.CSharp.AssemblyDefinitionDynamic.Create or System.Reflection.Emit.TypeBuilder.CreateType (" + e.GetType().Name + ": " + e.Message +
                          ") — a script or an execute_code call that touches a private member fails, and one that declares a struct or a generic type can kill the game" );
            }
        }

        private static IEnumerable<CodeInstruction> DefineAssemblyTranspiler( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
        {
            return ReplaceWhileCompiling( instructions, generator, instruction =>
            {
                MethodInfo called = instruction.operand as MethodInfo;
                return called?.Name == "DefineDynamicAssembly" && called.GetParameters().Length == 3 ? Call( "DefineAssembly" ) : null;
            } );
        }

        private static readonly MethodInfo DefineInternalAssembly =
            typeof( AppDomain ).GetMethod( "DefineInternalDynamicAssembly", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly FieldInfo BuilderPermissions = typeof( AssemblyBuilder ).GetField( "permissions_minimum", BindingFlags.Instance | BindingFlags.NonPublic );

        // The attribute form of a permission request, laid over a string's UTF-16 bytes: the Windows build of Mono does not read the XML form.
        private static readonly string SkipVerification = Encoding.Unicode.GetString(
            Encoding.ASCII.GetBytes( ".\u0001\u0037System.Security.Permissions.SecurityPermissionAttribute\u0015\u0001T\u0002\u0010SkipVerification\u0001" ) );

        // GetAssemblies() leaves an internal assembly out, so only the loaded copy is found by name, and Mono checks no access in a copy that asks to skip verification.
        private static AssemblyBuilder DefineAssembly( AppDomain domain, AssemblyName name, AssemblyBuilderAccess access, string folder )
        {
            AssemblyBuilder builder = (AssemblyBuilder)DefineInternalAssembly.Invoke( domain, new object[] { name, AssemblyBuilderAccess.Save } );
            Type request = BuilderPermissions.FieldType.GetElementType();
            Array requests = Array.CreateInstance( request, 1 );
            requests.SetValue( Activator.CreateInstance( request, SecurityAction.RequestMinimum, SkipVerification ), 0 );
            BuilderPermissions.SetValue( builder, requests );
            return builder;
        }

        // Mono lays a script's types out wrongly in their builder, so a type that never runs from it gets no runtime class.
        private static IEnumerable<CodeInstruction> CreateTypeTranspiler( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
        {
            return ReplaceWhileCompiling( instructions, generator,
                instruction => ( instruction.operand as MethodInfo )?.Name == "create_runtime_class"
                    ? new[] { new CodeInstruction( OpCodes.Pop ), new CodeInstruction( OpCodes.Pop ), new CodeInstruction( OpCodes.Ldnull ) }
                    : null );
        }

        private static readonly FieldInfo BuilderModules = typeof( AssemblyBuilder ).GetField( "modules", BindingFlags.Instance | BindingFlags.NonPublic );
        private static readonly FieldInfo BuilderPeKind = typeof( AssemblyBuilder ).GetField( "peKind", BindingFlags.Instance | BindingFlags.NonPublic );
        private static readonly FieldInfo ModuleIsMain = typeof( ModuleBuilder ).GetField( "is_main", BindingFlags.Instance | BindingFlags.NonPublic );
        private static readonly MethodInfo BuildMetadata = typeof( ModuleBuilder ).GetMethod( "build_metadata", BindingFlags.Static | BindingFlags.NonPublic );
        private static readonly MethodInfo WriteToFile = typeof( ModuleBuilder ).GetMethod( "WriteToFile", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly MethodInfo DiskFreeSpace = typeof( DriveInfo ).GetMethod( "GetDiskFreeSpace", BindingFlags.Static | BindingFlags.NonPublic );

        private static readonly FieldInfo AssemblyLoadListeners = typeof( AppDomain ).GetField( "AssemblyLoad", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly FieldInfo AssemblyPointer = typeof( Assembly ).GetField( "_mono_assembly", BindingFlags.Instance | BindingFlags.NonPublic );
        private static readonly FieldInfo AssemblyFromBytes = typeof( Assembly ).GetField( "fromByteArray", BindingFlags.Instance | BindingFlags.NonPublic );

        private const ulong ModuleRoom = 2 << 20;

        private static FileStream moduleFile;
        private static string moduleFolder;
        private static string loadedLibrary;
        private static int copies;

        [DllImport( "libmono.so.0", EntryPoint = "mono_image_open_from_data_with_name" )]
        private static extern IntPtr LinuxOpenImage( byte[] data, int length, bool copy, out int status, bool reflectionOnly, string name );

        [DllImport( "libmono.so.0", EntryPoint = "mono_assembly_load_from" )]
        private static extern IntPtr LinuxLoadImage( IntPtr image, string path, out int status );

        [DllImport( "mono", EntryPoint = "mono_image_open_from_data_with_name" )]
        private static extern IntPtr WindowsOpenImage( byte[] data, int length, bool copy, out int status, bool reflectionOnly, string name );

        [DllImport( "mono", EntryPoint = "mono_assembly_load_from" )]
        private static extern IntPtr WindowsLoadImage( IntPtr image, string path, out int status );

        // Mono looks both functions up, on failure under many names, once a method calling them compiles, so each system has its own.
        private static IntPtr LoadOnLinux( byte[] bytes, string name )
        {
            int status;
            IntPtr image = LinuxOpenImage( bytes, bytes.Length, true, out status, false, name );
            return image == IntPtr.Zero ? image : LinuxLoadImage( image, "", out status );
        }

        private static IntPtr LoadOnWindows( byte[] bytes, string name )
        {
            int status;
            IntPtr image = WindowsOpenImage( bytes, bytes.Length, true, out status, false, name );
            return image == IntPtr.Zero ? image : WindowsLoadImage( image, "", out status );
        }

        [DllImport( "libc" )]
        private static extern int memfd_create( string name, uint flags );

        private static Assembly SaveAndLoad( AssemblyDefinition definition )
        {
            ModuleBuilder module = ( (ModuleBuilder[])BuilderModules.GetValue( definition.Builder ) )[0];
            BuilderPeKind.SetValue( definition.Builder, PortableExecutableKinds.ILOnly );
            ModuleIsMain.SetValue( module, true );
            BuildMetadata.Invoke( null, new object[] { module } );

            // Mono writes a module only to a file's handle: one in memory without a name, else a temp file that goes with its handle, however the game ends.
            try
            {
                int memory = moduleFile == null ? memfd_create( "inspector-module", 1 ) : -1;
                if ( memory >= 0 )
                {
                    moduleFile = new FileStream( "/proc/self/fd/" + memory, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite );
                }
            }
            catch ( Exception )
            {
            }
            if ( moduleFile == null )
            {
                moduleFolder = Path.GetTempPath();
                string path = Path.Combine( moduleFolder, "inspector-" + Guid.NewGuid().ToString( "N" ) + ".tmp" );
                moduleFile = new FileStream( path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.DeleteOnClose );
                if ( Path.DirectorySeparatorChar == '/' )
                {
                    File.Delete( path );
                }
            }

            moduleFile.SetLength( 0 );
            if ( moduleFolder != null )
            {
                // Mono ends the game when a write of its own fails.
                object[] space = { moduleFolder, null, null, null };
                DiskFreeSpace.Invoke( null, space );
                if ( (ulong)space[1] < ModuleRoom )
                {
                    throw new IOException( "Compiled code goes through a temp file, which takes " + ( ModuleRoom >> 20 ) + " MB free on the disk, and " + moduleFolder + " has " +
                                           ( (ulong)space[1] >> 20 ) + " MB" );
                }
            }
#pragma warning disable CS0618 // The Windows build's stream refuses its own handle once SafeFileHandle has been read.
            WriteToFile.Invoke( module, new object[] { moduleFile.Handle } );
#pragma warning restore CS0618
            moduleFile.Seek( 0, SeekOrigin.Begin );
            byte[] bytes = new byte[moduleFile.Length];
            for ( int read = 0; read < bytes.Length; )
            {
                read += moduleFile.Read( bytes, read, bytes.Length - read );
            }

            // Runtime Unity Editor's console imports every assembly this event names, and a copy's types would clash with the game's and the console's own.
            object listeners = AssemblyLoadListeners.GetValue( AppDomain.CurrentDomain );
            AssemblyLoadListeners.SetValue( AppDomain.CurrentDomain, null );
            Assembly loaded = null;
            try
            {
                // Mono looks for a library named as the image plus .so or .dll, and Unity logs each one missing: a copy's name leads to one that is there.
                try
                {
                    if ( copies >= 0 )
                    {
                        bool windows = Path.DirectorySeparatorChar == '\\';
                        if ( loadedLibrary == null )
                        {
                            loadedLibrary = windows
                                ? Path.Combine( Environment.SystemDirectory, "kernel32.dll" )
                                : File.ReadAllLines( "/proc/self/maps" ).First( line => line.EndsWith( "/libmono.so" ) );
                            loadedLibrary = loadedLibrary.Substring( windows ? 0 : loadedLibrary.IndexOf( '/' ) );
                        }
                        // Mono answers a name it knows with the image it has, so each copy spells the path with other separators and dots.
                        string slash = Path.DirectorySeparatorChar.ToString();
                        string name = Path.GetDirectoryName( loadedLibrary ) + Convert.ToString( ++copies, 2 ).Replace( "0", slash ).Replace( "1", slash + "." ) + slash +
                                      Path.GetFileNameWithoutExtension( loadedLibrary );
                        IntPtr copy = windows ? LoadOnWindows( bytes, name ) : LoadOnLinux( bytes, name );
                        loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault( assembly => (IntPtr)AssemblyPointer.GetValue( assembly ) == copy );
                        if ( loaded != null )
                        {
                            AssemblyFromBytes.SetValue( loaded, true );
                        }
                    }
                }
                catch ( Exception e )
                {
                    copies = -1;
                    Main.Log( "Failed to load a compiled module under a library's name (" + e.GetType().Name + ": " + e.Message +
                              ") — the player log gets a \"Fallback handler could not load library\" line for each compile" );
                }
                loaded = loaded ?? Assembly.Load( bytes );
            }
            finally
            {
                AssemblyLoadListeners.SetValue( AppDomain.CurrentDomain, listeners );
            }
            try
            {
                loaded.GetTypes();
            }
            catch ( ReflectionTypeLoadException e )
            {
                throw new TypeLoadException( string.Join( "\n", e.LoaderExceptions.Select( cause => cause.Message ).Distinct().ToArray() ) );
            }
            return loaded;
        }

        internal static IEnumerable<CodeInstruction> SaveEvalTranspiler( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
        {
            return ReplaceWhileCompiling( instructions, generator, instruction =>
            {
                MethodInfo called = instruction.operand as MethodInfo;
                // CompileBlock saves a call's assembly only with this variable set, and the variable's name left on the stack passes for a value.
                return called?.Name == "GetEnvironmentVariable" ? new[] { new CodeInstruction( OpCodes.Nop ) } :
                    called?.Name == "Save" ? Call( "LoadEval" ) :
                    called?.Name == "GetType" && called.GetParameters().Length == 1 ? Call( "EvalType" ) : null;
            } );
        }

        private static void LoadEval( AssemblyDefinition definition )
        {
            NewestEval = SaveAndLoad( definition );
            lock ( evalLock )
            {
                foreach ( Type type in NewestEval.GetTypes().Where( type => !type.IsNested && type.FullName.IndexOf( '<' ) < 0 ) )
                {
                    latestEval[type.FullName] = type;
                }
            }
        }

        private static Type EvalType( AssemblyBuilder builder, string name )
        {
            return NewestEval.GetType( name );
        }

        private static bool earlySizesPatched;

        private static void PatchEarlySizes()
        {
            if ( earlySizesPatched )
            {
                return;
            }
            earlySizesPatched = true;

            try
            {
                Harmony harmony = new Harmony( "scriptcompiler.internal" );
                harmony.Patch( typeof( TypeBuilder ).GetMethod( "SetParent" ),
                    postfix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "SizeEarly", BindingFlags.Static | BindingFlags.NonPublic ) ) );
                harmony.Patch( typeof( TypeBuilder ).GetMethod( "DefineField", new[] { typeof( string ), typeof( Type ), typeof( FieldAttributes ) } ),
                    prefix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "KeepEnumMemberType", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch System.Reflection.Emit.TypeBuilder (" + e.GetType().Name + ": " + e.Message +
                          ") — a script or an execute_code call that keeps an enum or a generic struct it declares in a Nullable, KeyValuePair or other generic type kills the game while it compiles, " +
                          "and a member of an enum an earlier call or another script declared reads as a number (CS0266)" );
            }
        }

        private static readonly MethodInfo CreateInternalClass = typeof( TypeBuilder ).GetMethod( "create_internal_class", BindingFlags.Instance | BindingFlags.NonPublic );

        // Mono sizes a loaded generic type as soon as it is named. It reads an enum's number type off its value field only once the parent is Enum, and mcs defines the field first.
        // An instance of a script's generic struct has no size there, which ends the game, so the struct passes for an enum of ints until it is loaded.
        private static void SizeEarly( TypeBuilder __instance, Type parent, ref Type ___parent, ref FieldBuilder[] ___fields, ref int ___num_fields,
            GenericTypeParameterBuilder[] ___generic_params )
        {
            if ( !Compiling )
            {
                return;
            }

            if ( parent == typeof( System.Enum ) && ___fields != null )
            {
                CreateInternalClass.Invoke( __instance, new object[] { __instance } );
            }
            else if ( parent == typeof( ValueType ) && ___generic_params != null && ___fields == null )
            {
                __instance.SetParent( typeof( System.Enum ) );
                __instance.DefineField( "value__", typeof( int ), FieldAttributes.Public );
                ___fields = null;
                ___num_fields = 0;
                ___parent = parent;
            }
        }

        // mcs wraps an enum member's type in a delegator Mono writes out as the underlying type, so another compile reads the member as a number.
        private static void KeepEnumMemberType( TypeBuilder __instance, ref Type type )
        {
            if ( Compiling && type != null && type.GetType().Name == "MemberTypeDelegator" )
            {
                type = __instance;
            }
        }

        private static bool loopStopPointsPatched;

        private static void PatchLoopStopPoints()
        {
            if ( loopStopPointsPatched )
            {
                return;
            }
            loopStopPointsPatched = true;

            try
            {
                MethodInfo branchEmit = typeof( ILGenerator ).GetMethod( "Emit", new[] { typeof( OpCode ), typeof( Label ) } );
                if ( branchEmit == null || ILGeneratorLabels == null || LabelIndex == null || LabelAddress == null )
                {
                    Main.Log( "System.Reflection.Emit.ILGenerator label members not found — " + LoopStopWarning );
                    return;
                }

                Harmony harmony = new Harmony( "scriptcompiler.internal" );
                harmony.Patch( branchEmit, prefix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "EmitLoopStopPoint", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch System.Reflection.Emit.ILGenerator.Emit(OpCode, Label) (" + e.GetType().Name + ": " + e.Message + ") — " + LoopStopWarning );
            }
        }

        private const string LoopStopWarning = "an execute_code call, Main() or Unload() caught in a loop cannot be stopped at its budget";

        private static readonly FieldInfo ILGeneratorLabels = typeof( ILGenerator ).GetField( "labels", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly FieldInfo ILGeneratorLabelCount = typeof( ILGenerator ).GetField( "num_labels", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly FieldInfo ILGeneratorCurStack = typeof( ILGenerator ).GetField( "cur_stack", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly FieldInfo ILGeneratorCodeLength = typeof( ILGenerator ).GetField( "code_len", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly FieldInfo ILGeneratorCode = typeof( ILGenerator ).GetField( "code", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly FieldInfo LabelAddress = typeof( ILGenerator ).GetNestedType( "LabelData", BindingFlags.NonPublic )?.GetField( "addr" );

        private static readonly FieldInfo LabelIndex = typeof( Label ).GetField( "label", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly MethodInfo StopPointMethod = typeof( MainThreadDispatcher ).GetMethod( "StopPoint", BindingFlags.Static | BindingFlags.Public );

        // A branch to a label already marked jumps backward, which every loop does once per iteration.
        private static void EmitLoopStopPoint( ILGenerator __instance, OpCode opcode, Label label )
        {
            if ( !Compiling )
            {
                return;
            }
            if ( opcode.FlowControl != FlowControl.Branch && opcode.FlowControl != FlowControl.Cond_Branch )
            {
                return;
            }
            if ( opcode.OperandType != OperandType.InlineBrTarget )
            {
                return;
            }

            Array labels = ILGeneratorLabels.GetValue( __instance ) as Array;
            int index = (int)LabelIndex.GetValue( label );
            if ( labels == null || index < 0 || index >= labels.Length )
            {
                return;
            }

            if ( (int)LabelAddress.GetValue( labels.GetValue( index ) ) < 0 )
            {
                return;
            }

            __instance.Emit( OpCodes.Call, StopPointMethod );
        }

        private static bool methodEntryChecksPatched;

        private static void PatchMethodEntryChecks()
        {
            if ( methodEntryChecksPatched )
            {
                return;
            }
            methodEntryChecksPatched = true;

            Harmony harmony = new Harmony( "scriptcompiler.internal" );
            try
            {
                harmony.Patch( typeof( ILGenerator ).GetConstructors( BindingFlags.Instance | BindingFlags.NonPublic ).Single(),
                    postfix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "EmitMethodEntryCheck", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch the System.Reflection.Emit.ILGenerator constructor (" + e.GetType().Name + ": " + e.Message +
                          ") — code compiled by execute_code or execute_script that recurses without end kills the game" );
            }

            try
            {
                harmony.Patch( typeof( ILGenerator ).GetMethod( "BeginFinallyBlock", Type.EmptyTypes ),
                    postfix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "EmitFinallySkip", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch System.Reflection.Emit.ILGenerator.BeginFinallyBlock (" + e.GetType().Name + ": " + e.Message +
                          ") — code compiled by execute_code or execute_script that recurses or throws without end inside a finally block kills the game" );
            }

            try
            {
                if ( ILGeneratorCurStack == null )
                {
                    throw new MissingFieldException( "System.Reflection.Emit.ILGenerator", "cur_stack" );
                }
                // The prefix goes first: a filter skip whose end label nothing marks fails every compile with a catch filter.
                harmony.Patch( typeof( ILGenerator ).GetMethod( "BeginCatchBlock", new[] { typeof( Type ) } ),
                    prefix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "MarkFilterEnd", BindingFlags.Static | BindingFlags.NonPublic ) ) );
                harmony.Patch( typeof( ILGenerator ).GetMethod( "BeginExceptFilterBlock", Type.EmptyTypes ),
                    postfix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "EmitFilterSkip", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch System.Reflection.Emit.ILGenerator.BeginExceptFilterBlock or BeginCatchBlock (" + e.GetType().Name + ": " + e.Message +
                          ") — code compiled by execute_code or execute_script that recurses or throws without end inside a catch's when filter kills the game" );
            }
        }

        private static readonly MethodInfo MethodEntryMethod = typeof( MainThreadDispatcher ).GetMethod( "MethodEntry", BindingFlags.Static | BindingFlags.Public );

        private static readonly MethodInfo SkipHandlerMethod = typeof( MainThreadDispatcher ).GetMethod( "SkipHandler", BindingFlags.Static | BindingFlags.Public );

        private static readonly Dictionary<ILGenerator, Label> pendingFilterEnds = new Dictionary<ILGenerator, Label>();

        private static void EmitMethodEntryCheck( ILGenerator __instance )
        {
            if ( Compiling )
            {
                __instance.Emit( OpCodes.Call, MethodEntryMethod );
            }
        }

        private static void EmitFinallySkip( ILGenerator __instance )
        {
            if ( !Compiling )
            {
                return;
            }

            Label run = __instance.DefineLabel();
            __instance.Emit( OpCodes.Call, SkipHandlerMethod );
            __instance.Emit( OpCodes.Brfalse_S, run );
            __instance.Emit( OpCodes.Endfinally );
            __instance.MarkLabel( run );
        }

        // A filter starts with the exception on the stack and ends at the endfilter BeginCatchBlock(null) writes; a skipped one answers 0, not this catch.
        private static void EmitFilterSkip( ILGenerator __instance )
        {
            if ( !Compiling )
            {
                return;
            }

            // Mono's ILGenerator does not count the exception a filter starts with, and the check's result sits on top of it.
            ILGeneratorCurStack.SetValue( __instance, (int)ILGeneratorCurStack.GetValue( __instance ) + 1 );

            Label run = __instance.DefineLabel();
            Label end = __instance.DefineLabel();
            lock ( pendingFilterEnds )
            {
                pendingFilterEnds[__instance] = end;
            }

            __instance.Emit( OpCodes.Call, SkipHandlerMethod );
            __instance.Emit( OpCodes.Brfalse_S, run );
            __instance.Emit( OpCodes.Pop );
            __instance.Emit( OpCodes.Ldc_I4_0 );
            __instance.Emit( OpCodes.Br, end );
            __instance.MarkLabel( run );
        }

        private static void MarkFilterEnd( ILGenerator __instance, Type exceptionType )
        {
            if ( exceptionType != null || !Compiling )
            {
                return;
            }

            Label end;
            lock ( pendingFilterEnds )
            {
                if ( !pendingFilterEnds.TryGetValue( __instance, out end ) )
                {
                    return;
                }
                pendingFilterEnds.Remove( __instance );
            }

            __instance.MarkLabel( end );
        }

        private static bool exceptionFiltersPatched;

        private static void PatchExceptionFilters()
        {
            if ( exceptionFiltersPatched )
            {
                return;
            }
            exceptionFiltersPatched = true;

            try
            {
                MethodInfo doEmit = typeof( Catch ).GetNestedType( "FilterStatement", BindingFlags.NonPublic )?.GetMethod( "DoEmit",
                    BindingFlags.Instance | BindingFlags.NonPublic );
                int writes = doEmit == null ? 0 : PatchProcessor.GetOriginalInstructions( doEmit ).Count( WritesEndfilter );
                if ( writes != 1 )
                {
                    Main.Log( "Mono.CSharp.Catch.FilterStatement.DoEmit writes endfilter " + writes + " times, expected once — " + ExceptionFilterWarning );
                    return;
                }

                Harmony harmony = new Harmony( "scriptcompiler.internal" );
                harmony.Patch( doEmit, transpiler: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "DropEndfilterWrite", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch Mono.CSharp.Catch.FilterStatement.DoEmit (" + e.GetType().Name + ": " + e.Message + ") — " + ExceptionFilterWarning );
            }
        }

        private const string ExceptionFilterWarning = "a catch with a when filter fails with InvalidProgramException when its method runs; catch, test and rethrow instead";

        private static bool WritesEndfilter( CodeInstruction instruction )
        {
            return instruction.opcode == OpCodes.Ldsfld && ( instruction.operand as FieldInfo )?.Name == "Endfilter";
        }

        // ILGenerator.BeginCatchBlock(null) writes the filter's endfilter itself, so the one mcs writes first leaves the second on an empty stack, which Mono's JIT refuses.
        private static IEnumerable<CodeInstruction> DropEndfilterWrite( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
        {
            return ReplaceWhileCompiling( instructions, generator,
                instruction => WritesEndfilter( instruction ) ? new[] { CodeInstruction.LoadField( typeof( OpCodes ), "Nop" ) } : null );
        }

        private static bool methodEndPadPatched;

        private static void PatchMethodEndPad()
        {
            if ( methodEndPadPatched )
            {
                return;
            }
            methodEndPadPatched = true;

            try
            {
                MethodInfo labelFixup = typeof( ILGenerator ).GetMethod( "label_fixup", BindingFlags.Instance | BindingFlags.NonPublic );
                if ( labelFixup == null || ILGeneratorLabels == null || ILGeneratorLabelCount == null || ILGeneratorCodeLength == null || LabelAddress == null )
                {
                    Main.Log( "System.Reflection.Emit.ILGenerator label members not found — " + MethodEndPadWarning );
                    return;
                }

                Harmony harmony = new Harmony( "scriptcompiler.internal" );
                harmony.Patch( labelFixup, prefix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "PadMethodEnd", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch System.Reflection.Emit.ILGenerator.label_fixup (" + e.GetType().Name + ": " + e.Message + ") — " + MethodEndPadWarning );
            }
        }

        private const string MethodEndPadWarning =
            "a method ending in a try statement whose end is unreachable, such as a try around a loop that never exits, fails with InvalidProgramException when it runs";

        // Reflection.Emit leaves a try to a label just past its handlers and mcs writes no ret after an unreachable end, so the leave targets one past the last byte, which Mono's JIT refuses.
        private static void PadMethodEnd( ILGenerator __instance )
        {
            if ( !Compiling )
            {
                return;
            }

            int end = (int)ILGeneratorCodeLength.GetValue( __instance );
            int count = (int)ILGeneratorLabelCount.GetValue( __instance );
            Array labels = ILGeneratorLabels.GetValue( __instance ) as Array;
            for ( int i = 0; i < count; i++ )
            {
                if ( (int)LabelAddress.GetValue( labels.GetValue( i ) ) != end )
                {
                    continue;
                }

                __instance.Emit( OpCodes.Ldnull );
                __instance.Emit( OpCodes.Throw );
                return;
            }
        }

        private static bool unloadableMembersPatched;

        private static void PatchUnloadableMembers()
        {
            if ( unloadableMembersPatched )
            {
                return;
            }
            unloadableMembersPatched = true;

            try
            {
                MethodInfo loadMembers = typeof( CSharpParser ).Assembly.GetType( "Mono.CSharp.ImportedTypeDefinition" )?.GetMethod( "LoadMembers",
                    BindingFlags.Instance | BindingFlags.Public );
                int reads = loadMembers == null ? 0 : PatchProcessor.GetOriginalInstructions( loadMembers ).Count( ReadsMembers );
                if ( reads != 1 )
                {
                    Main.Log( "Mono.CSharp.ImportedTypeDefinition.LoadMembers reads Type.GetMembers " + reads + " times, expected once — " + UnloadableMembersWarning );
                    return;
                }

                Harmony harmony = new Harmony( "scriptcompiler.internal" );
                harmony.Patch( loadMembers,
                    transpiler: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "LoadableMembersTranspiler", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch Mono.CSharp.ImportedTypeDefinition.LoadMembers (" + e.GetType().Name + ": " + e.Message + ") — " + UnloadableMembersWarning );
            }
        }

        private const string UnloadableMembersWarning =
            "the first naming of a type with a method whose signature names an absent assembly, such as Newtonsoft.Json.JsonConvert, fails with CS0584, " +
            "and importing a type with a function-pointer signature, such as 0Harmony's MonoMod.Utils.Helpers, ends the game";

        private static bool ReadsMembers( CodeInstruction instruction )
        {
            MethodInfo method = instruction.operand as MethodInfo;
            return method != null && method.Name == "GetMembers" && method.DeclaringType == typeof( Type );
        }

        private static IEnumerable<CodeInstruction> LoadableMembersTranspiler( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
        {
            return ReplaceWhileCompiling( instructions, generator,
                instruction => ReadsMembers( instruction ) ? Call( "LoadableMembers" ) :
                    ( instruction.operand as MethodInfo )?.Name == "GetCustomAttributes" ? Call( "SkippingAttributes" ) : null );
        }

        // mcs leaves out each private method marked compiler-generated, an auto-property's private accessor included.
        private static IList<CustomAttributeData> SkippingAttributes( MemberInfo method )
        {
            return method.Name.StartsWith( "get_" ) || method.Name.StartsWith( "set_" ) ? new CustomAttributeData[0] : CustomAttributeData.GetCustomAttributes( method );
        }

        // Newtonsoft.Json's XNode overloads name System.Xml.Linq, absent from the game; mcs gives up on the whole type at the first such method, and every member of a MethodBase but its name throws.
        private static MemberInfo[] LoadableMembers( Type type, BindingFlags flags )
        {
            return type.GetMembers( flags ).Where( member =>
            {
                string functionPointer = FunctionPointerSignatures.Describe( member );
                if ( functionPointer != null )
                {
                    ReportImportFailure( SafeAssemblyName( type.Assembly ), ( member is PropertyInfo ? "the property " : "the method " ) + type + "." + member.Name,
                        new NotSupportedException( functionPointer + ", and " + FunctionPointerSignatures.Hazard ) );
                    return false;
                }

                try
                {
                    _ = ( member as MethodBase )?.Attributes;
                    return true;
                }
                catch ( Exception e )
                {
                    ReportImportFailure( SafeAssemblyName( type.Assembly ), "the method " + type + "." + member.Name, e );
                    return false;
                }
            } ).ToArray();
        }

        private static bool guardedReflectionPatched;

        private static Dictionary<IntPtr, MethodInfo> guardedReflection;

        private static void PatchGuardedReflection()
        {
            if ( guardedReflectionPatched )
            {
                return;
            }
            guardedReflectionPatched = true;

            try
            {
                MethodInfo methodEmit = typeof( ILGenerator ).GetMethod( "Emit", new[] { typeof( OpCode ), typeof( MethodInfo ) } );
                if ( methodEmit == null || ILGeneratorCode == null || ILGeneratorCodeLength == null )
                {
                    Main.Log( "System.Reflection.Emit.ILGenerator members not found — " + GuardedReflectionWarning );
                    return;
                }

                guardedReflection = GuardedReflectionTargets();
                Harmony harmony = new Harmony( "scriptcompiler.internal" );
                harmony.Patch( methodEmit, prefix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "GuardReflectionCall", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch System.Reflection.Emit.ILGenerator.Emit(OpCode, MethodInfo) (" +
                          e.GetType().Name + ": " + e.Message + ") — " + GuardedReflectionWarning );
            }
        }

        private const string GuardedReflectionWarning =
            "script code asking a method or property whose signature names an absent assembly, such as Newtonsoft.Json.JsonConvert's XNode overloads, for its parameters or generic shape, or invoking it, kills the game, " +
            "as does reflecting over a member whose signature holds a function-pointer type, such as 0Harmony's MonoMod internals";

        private static readonly Type[] GuardedDeclaringTypes =
            { typeof( object ), typeof( MemberInfo ), typeof( MethodBase ), typeof( MethodInfo ), typeof( ConstructorInfo ), typeof( PropertyInfo ), typeof( System.Attribute ) };

        private static Dictionary<IntPtr, MethodInfo> GuardedReflectionTargets()
        {
            Type culture = typeof( System.Globalization.CultureInfo );
            var targets = new[]
            {
                new { Name = "GetParameters", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsGenericMethod", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_ContainsGenericParameters", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "GetGenericArguments", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "GetIndexParameters", Parameters = Type.EmptyTypes, Guard = "GuardedGetIndexParameters" },
                new { Name = "get_DeclaringType", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_Module", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_Attributes", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_CallingConvention", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "GetMethodImplementationFlags", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsPublic", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsPrivate", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsFamily", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsAssembly", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsFamilyAndAssembly", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsFamilyOrAssembly", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsStatic", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsFinal", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsVirtual", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsHideBySig", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsAbstract", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsSpecialName", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_IsConstructor", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_ReturnType", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_ReturnParameter", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_ReturnTypeCustomAttributes", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "get_PropertyType", Parameters = Type.EmptyTypes, Guard = "ProbeMember" },
                new { Name = "GetMethodBody", Parameters = Type.EmptyTypes, Guard = "ProbeMethodBody" },
                new { Name = "ToString", Parameters = Type.EmptyTypes, Guard = "ProbeToString" },
                new { Name = "Invoke", Parameters = new[] { typeof( object ), typeof( object[] ) }, Guard = "GuardedInvoke" },
                new
                {
                    Name = "Invoke",
                    Parameters = new[] { typeof( object ), typeof( BindingFlags ), typeof( Binder ), typeof( object[] ), culture },
                    Guard = "GuardedInvokeWithBinder"
                },
                new { Name = "Invoke", Parameters = new[] { typeof( object[] ) }, Guard = "GuardedConstructorInvoke" },
                new
                {
                    Name = "Invoke",
                    Parameters = new[] { typeof( BindingFlags ), typeof( Binder ), typeof( object[] ), culture },
                    Guard = "GuardedConstructorInvokeWithBinder"
                },
                new { Name = "MakeGenericMethod", Parameters = new[] { typeof( Type[] ) }, Guard = "GuardedMakeGenericMethod" },
                new { Name = "GetCustomAttributes", Parameters = new[] { typeof( bool ) }, Guard = "GuardedGetCustomAttributes" },
                new { Name = "GetCustomAttributes", Parameters = new[] { typeof( Type ), typeof( bool ) }, Guard = "GuardedGetCustomAttributesOfType" },
                new { Name = "IsDefined", Parameters = new[] { typeof( Type ), typeof( bool ) }, Guard = "GuardedIsDefined" },
                new { Name = "GetCustomAttribute", Parameters = new[] { typeof( MemberInfo ), typeof( Type ) }, Guard = "GuardedAttributeGetCustomAttribute" },
                new
                {
                    Name = "GetCustomAttribute", Parameters = new[] { typeof( MemberInfo ), typeof( Type ), typeof( bool ) },
                    Guard = "GuardedAttributeGetCustomAttributeInherit"
                },
                new { Name = "GetCustomAttributes", Parameters = new[] { typeof( MemberInfo ) }, Guard = "GuardedAttributeGetCustomAttributes" },
                new
                {
                    Name = "GetCustomAttributes", Parameters = new[] { typeof( MemberInfo ), typeof( bool ) },
                    Guard = "GuardedAttributeGetCustomAttributesInherit"
                },
                new
                {
                    Name = "GetCustomAttributes", Parameters = new[] { typeof( MemberInfo ), typeof( Type ) },
                    Guard = "GuardedAttributeGetCustomAttributesOfType"
                },
                new
                {
                    Name = "GetCustomAttributes", Parameters = new[] { typeof( MemberInfo ), typeof( Type ), typeof( bool ) },
                    Guard = "GuardedAttributeGetCustomAttributesOfTypeInherit"
                },
                new { Name = "IsDefined", Parameters = new[] { typeof( MemberInfo ), typeof( Type ) }, Guard = "GuardedAttributeIsDefined" },
                new { Name = "IsDefined", Parameters = new[] { typeof( MemberInfo ), typeof( Type ), typeof( bool ) }, Guard = "GuardedAttributeIsDefinedInherit" }
            };

            Dictionary<IntPtr, MethodInfo> guarded = new Dictionary<IntPtr, MethodInfo>();
            foreach ( var target in targets )
            {
                MethodInfo guard = typeof( ScriptCompiler ).GetMethod( target.Guard, BindingFlags.Static | BindingFlags.Public );
                List<MethodInfo> originals = GuardedDeclaringTypes
                    .Select( type => type.GetMethod( target.Name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly, null,
                        target.Parameters, null ) ).Where( original => original != null ).ToList();
                if ( originals.Count == 0 )
                {
                    Main.Log( "System.Reflection has no " + target.Name + "(" + string.Join( ", ", target.Parameters.Select( p => p.Name ).ToArray() ) + ") on " +
                              string.Join( ", ", GuardedDeclaringTypes.Select( type => type.Name ).ToArray() ) + " — script code calling it is not guarded" );
                }

                foreach ( MethodInfo original in originals )
                {
                    guarded[original.MethodHandle.Value] = guard;
                }
            }

            return guarded;
        }

        private static void GuardReflectionCall( ILGenerator __instance, ref OpCode opcode, ref MethodInfo meth )
        {
            if ( !Compiling || meth == null || ( opcode != OpCodes.Call && opcode != OpCodes.Callvirt ) )
            {
                return;
            }

            // MethodHandle throws on the script's own MethodBuilders, so the declaring type is checked first.
            if ( Array.IndexOf( GuardedDeclaringTypes, meth.DeclaringType ) < 0 )
            {
                return;
            }

            MethodInfo guard;
            if ( !guardedReflection.TryGetValue( meth.MethodHandle.Value, out guard ) )
            {
                return;
            }

            // A constrained. prefix must be followed by the callvirt it qualifies, so a call through a generic parameter stays unguarded.
            int length = (int)ILGeneratorCodeLength.GetValue( __instance );
            byte[] code = (byte[])ILGeneratorCode.GetValue( __instance );
            if ( length >= 6 && code[length - 6] == 0xFE && code[length - 5] == 0x16 )
            {
                return;
            }

            if ( guard.ReturnType == typeof( void ) )
            {
                __instance.Emit( OpCodes.Dup );
                __instance.Emit( OpCodes.Call, guard );
                return;
            }

            opcode = OpCodes.Call;
            meth = guard;
        }

        // On a method whose signature names an absent assembly, Attributes throws FileNotFoundException, while the guarded members dereference a null signature natively and end the process.
        internal static void ProbeSignature( MethodBase method, bool locals = false )
        {
            RefuseFunctionPointer( FunctionPointerSignatures.Describe( method ) ?? ( locals ? FunctionPointerSignatures.DescribeLocals( method ) : null ) );
            _ = method.Attributes;
        }

        private static void RefuseFunctionPointer( string functionPointer )
        {
            if ( functionPointer != null )
            {
                throw new NotSupportedException( functionPointer + ", and " + FunctionPointerSignatures.Hazard +
                                                 ", so this read is refused. The member's Name and MetadataToken are safe to filter on." );
            }
        }

        public static void ProbeMember( MemberInfo member )
        {
            MethodBase method = member as MethodBase;
            if ( method != null )
            {
                ProbeSignature( method );
                return;
            }

            PropertyInfo property = member as PropertyInfo;
            if ( property == null )
            {
                return;
            }

            RefuseFunctionPointer( FunctionPointerSignatures.Describe( property ) );
            foreach ( MethodInfo accessor in property.GetAccessors( true ) )
            {
                ProbeSignature( accessor );
            }
        }

        public static void ProbeToString( object value )
        {
            ProbeMember( value as MemberInfo );
        }

        private static bool memberToStringPatched;

        private static void PatchMemberToString()
        {
            if ( memberToStringPatched )
            {
                return;
            }
            memberToStringPatched = true;

            Harmony harmony = new Harmony( "scriptcompiler.internal" );
            var targets = new[]
            {
                new { TypeName = "System.Reflection.MonoMethod", Prefix = "GuardMethodToString" },
                new { TypeName = "System.Reflection.MonoCMethod", Prefix = "GuardMethodToString" },
                new { TypeName = "System.Reflection.MonoProperty", Prefix = "GuardPropertyToString" }
            };
            foreach ( var target in targets )
            {
                try
                {
                    MethodInfo toString = typeof( MethodBase ).Assembly.GetType( target.TypeName )?.GetMethod( "ToString",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null );
                    if ( toString == null )
                    {
                        throw new MissingMethodException( target.TypeName, "ToString" );
                    }
                    harmony.Patch( toString, prefix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( target.Prefix, BindingFlags.Static | BindingFlags.NonPublic ) ) );
                }
                catch ( Exception e )
                {
                    Main.Log( "Failed to patch " + target.TypeName + ".ToString (" + e.GetType().Name + ": " + e.Message + ") — " + MemberToStringWarning );
                }
            }
        }

        private const string MemberToStringWarning =
            "script code formatting a member as a string through library code, such as string.Join, String.Format or string concatenation, kills the game " +
            "for a constructor whose parameters name an absent assembly, a property with no getter whose type or index parameters name one, " +
            "and a member holding a function-pointer type, such as 0Harmony's MonoMod internals, as a method's return type or parameter, a constructor's parameter, " +
            "a property's type, or the index parameter of a property with no getter";

        private sealed class ToStringVerdict
        {
            public readonly IntPtr Handle;
            public readonly Type Refusal;
            public readonly string Reason;

            public ToStringVerdict( IntPtr handle, Type refusal, string reason )
            {
                Handle = handle;
                Refusal = refusal;
                Reason = reason;
            }
        }

        private static volatile ToStringVerdict[] toStringVerdicts = new ToStringVerdict[64];
        private static int toStringVerdictCount;
        private static readonly object toStringVerdictLock = new object();

        [ThreadStatic] private static bool judgingToString;

        // String.Concat, String.Format and string.Join call ToString from mscorlib, which GuardReflectionCall never rewrites.
        // The native method or property pointer keys the verdict, since a member's DeclaringType and Module read its signature.
        private static void GuardMethodToString( MemberInfo __instance, IntPtr ___mhandle )
        {
            GuardToString( __instance, ___mhandle );
        }

        private static void GuardPropertyToString( MemberInfo __instance, IntPtr ___prop )
        {
            GuardToString( __instance, ___prop );
        }

        private static void GuardToString( MemberInfo member, IntPtr handle )
        {
            ToStringVerdict verdict = FindToStringVerdict( toStringVerdicts, handle ) ?? JudgeToString( member, handle );
            if ( verdict.Refusal == null )
            {
                return;
            }

            string message = "Formatting " + ( member.ReflectedType == null ? "" : member.ReflectedType + "." ) + member.Name + " as a string was refused: " + verdict.Reason;
            Exception refusal;
            try
            {
                refusal = (Exception)Activator.CreateInstance( verdict.Refusal, message );
            }
            catch ( MissingMethodException )
            {
                refusal = new NotSupportedException( message );
            }
            throw refusal;
        }

        private static ToStringVerdict JudgeToString( MemberInfo member, IntPtr handle )
        {
            // A script patch on a method the probe calls could format a member again on this thread.
            if ( judgingToString )
            {
                return new ToStringVerdict( handle, null, null );
            }

            ToStringVerdict verdict;
            judgingToString = true;
            try
            {
                ProbeMember( member );
                verdict = new ToStringVerdict( handle, null, null );
            }
            catch ( Exception e )
            {
                FileNotFoundException missing = e as FileNotFoundException;
                verdict = new ToStringVerdict( handle, e.GetType(),
                    missing?.FileName != null ? "its signature names the assembly '" + missing.FileName + "', which this game lacks" : e.Message );
            }
            finally
            {
                judgingToString = false;
            }

            RecordToStringVerdict( verdict );
            return verdict;
        }

        private static ToStringVerdict FindToStringVerdict( ToStringVerdict[] table, IntPtr handle )
        {
            int mask = table.Length - 1;
            for ( int slot = ToStringSlot( handle ) & mask;; slot = ( slot + 1 ) & mask )
            {
                ToStringVerdict verdict = table[slot];
                if ( verdict == null || verdict.Handle == handle )
                {
                    return verdict;
                }
            }
        }

        private static int ToStringSlot( IntPtr handle )
        {
            long value = handle.ToInt64();
            return (int)( value >> 4 ) ^ (int)( value >> 20 );
        }

        private static int FreeToStringSlot( ToStringVerdict[] table, IntPtr handle )
        {
            int mask = table.Length - 1;
            int slot = ToStringSlot( handle ) & mask;
            while ( table[slot] != null )
            {
                slot = ( slot + 1 ) & mask;
            }
            return slot;
        }

        private static void RecordToStringVerdict( ToStringVerdict verdict )
        {
            lock ( toStringVerdictLock )
            {
                ToStringVerdict[] table = toStringVerdicts;
                if ( FindToStringVerdict( table, verdict.Handle ) != null )
                {
                    return;
                }

                if ( ( toStringVerdictCount + 1 ) * 2 > table.Length )
                {
                    ToStringVerdict[] grown = new ToStringVerdict[table.Length * 2];
                    foreach ( ToStringVerdict entry in table )
                    {
                        if ( entry != null )
                        {
                            grown[FreeToStringSlot( grown, entry.Handle )] = entry;
                        }
                    }
                    table = grown;
                }

                int slot = FreeToStringSlot( table, verdict.Handle );
                // Readers take no lock, so the verdict and a grown table's entries must be visible before the slot that publishes them.
                System.Threading.Thread.MemoryBarrier();
                table[slot] = verdict;
                toStringVerdicts = table;
                toStringVerdictCount++;
            }
        }

        public static void ProbeMethodBody( MethodBase method )
        {
            if ( method != null )
            {
                ProbeSignature( method, true );
            }
        }

        public static object GuardedInvoke( MethodBase method, object obj, object[] parameters )
        {
            ProbeMember( method );
            return method.Invoke( obj, parameters );
        }

        public static object GuardedInvokeWithBinder( MethodBase method, object obj, BindingFlags invokeAttr, Binder binder, object[] parameters,
            System.Globalization.CultureInfo culture )
        {
            ProbeMember( method );
            return method.Invoke( obj, invokeAttr, binder, parameters, culture );
        }

        public static object GuardedConstructorInvoke( ConstructorInfo constructor, object[] parameters )
        {
            ProbeMember( constructor );
            return constructor.Invoke( parameters );
        }

        public static object GuardedConstructorInvokeWithBinder( ConstructorInfo constructor, BindingFlags invokeAttr, Binder binder, object[] parameters,
            System.Globalization.CultureInfo culture )
        {
            ProbeMember( constructor );
            return constructor.Invoke( invokeAttr, binder, parameters, culture );
        }

        public static MethodInfo GuardedMakeGenericMethod( MethodInfo method, Type[] typeArguments )
        {
            ProbeMember( method );
            return method.MakeGenericMethod( typeArguments );
        }

        public static ParameterInfo[] GuardedGetIndexParameters( PropertyInfo property )
        {
            ProbeMember( property );
            return property.GetIndexParameters();
        }

        public static object[] GuardedGetCustomAttributes( MemberInfo member, bool inherit )
        {
            ProbeMember( member );
            return member.GetCustomAttributes( inherit );
        }

        public static object[] GuardedGetCustomAttributesOfType( MemberInfo member, Type attributeType, bool inherit )
        {
            ProbeMember( member );
            return member.GetCustomAttributes( attributeType, inherit );
        }

        public static bool GuardedIsDefined( MemberInfo member, Type attributeType, bool inherit )
        {
            ProbeMember( member );
            bool defined = member.IsDefined( attributeType, inherit );
            RaisePendingLoaderError();
            return defined;
        }

        public static System.Attribute GuardedAttributeGetCustomAttribute( MemberInfo element, Type attributeType )
        {
            ProbeMember( element );
            return System.Attribute.GetCustomAttribute( element, attributeType );
        }

        public static System.Attribute GuardedAttributeGetCustomAttributeInherit( MemberInfo element, Type attributeType, bool inherit )
        {
            ProbeMember( element );
            return System.Attribute.GetCustomAttribute( element, attributeType, inherit );
        }

        public static System.Attribute[] GuardedAttributeGetCustomAttributes( MemberInfo element )
        {
            ProbeMember( element );
            return System.Attribute.GetCustomAttributes( element );
        }

        public static System.Attribute[] GuardedAttributeGetCustomAttributesInherit( MemberInfo element, bool inherit )
        {
            ProbeMember( element );
            return System.Attribute.GetCustomAttributes( element, inherit );
        }

        public static System.Attribute[] GuardedAttributeGetCustomAttributesOfType( MemberInfo element, Type attributeType )
        {
            ProbeMember( element );
            return System.Attribute.GetCustomAttributes( element, attributeType );
        }

        public static System.Attribute[] GuardedAttributeGetCustomAttributesOfTypeInherit( MemberInfo element, Type attributeType, bool inherit )
        {
            ProbeMember( element );
            return System.Attribute.GetCustomAttributes( element, attributeType, inherit );
        }

        public static bool GuardedAttributeIsDefined( MemberInfo element, Type attributeType )
        {
            ProbeMember( element );
            bool defined = System.Attribute.IsDefined( element, attributeType );
            RaisePendingLoaderError();
            return defined;
        }

        public static bool GuardedAttributeIsDefinedInherit( MemberInfo element, Type attributeType, bool inherit )
        {
            ProbeMember( element );
            bool defined = System.Attribute.IsDefined( element, attributeType, inherit );
            RaisePendingLoaderError();
            return defined;
        }

        public static void PatchTokenCheck()
        {
            if ( tokenCheckPatched )
            {
                return;
            }
            Assembly mcsAssembly = typeof( CSharpParser ).Assembly;
            Type assemblyDefType = mcsAssembly.GetType( "Mono.CSharp.AssemblyDefinition" );
            MethodInfo checkMethod = assemblyDefType.GetMethod( "CheckReferencesPublicToken", BindingFlags.Instance | BindingFlags.NonPublic );
            if ( checkMethod != null )
            {
                Harmony harmony = new Harmony( "scriptcompiler.internal" );
                // mcs's own AssemblyBuilderExtension.GetReferencedAssemblies() returns null on the Reflection.Emit path, and CheckReferencesPublicToken iterates it unguarded.
                harmony.Patch( checkMethod, prefix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "SkipTokenCheck", BindingFlags.Static | BindingFlags.NonPublic ) ) );
                tokenCheckPatched = true;
            }
        }

        private static bool SkipTokenCheck()
        {
            return !Compiling;
        }

        public static void PatchAssemblyImport()
        {
            lock ( assemblyImportPatchLock )
            {
                if ( assemblyImportPatched )
                {
                    return;
                }

                assemblyImportPatched = true;

                try
                {
                    MethodInfo importMethod = typeof( ReflectionImporter ).GetMethod( "ImportAssembly", BindingFlags.Instance | BindingFlags.Public, null,
                        new[] { typeof( Assembly ), typeof( RootNamespace ) }, null );

                    if ( importMethod == null )
                    {
                        Main.Log( "Mono.CSharp.ReflectionImporter.ImportAssembly not found — " + ImportDegradedWarning );
                        return;
                    }

                    Harmony harmony = new Harmony( "scriptcompiler.internal" );
                    harmony.Patch( importMethod,
                        prefix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "ImportAssemblyPerType", BindingFlags.Static | BindingFlags.NonPublic ) ) );
                }
                catch ( Exception e )
                {
                    Main.Log( "Failed to patch Mono.CSharp.ReflectionImporter.ImportAssembly (" + e.GetType().Name + ": " + e.Message + ") — " + ImportDegradedWarning );
                }
            }
        }

        private const string ImportDegradedWarning = "assembly import degraded to whole-assembly mode: any exception while importing one type " +
                                                     "now silently drops the remaining types of its assembly (only a ReflectionTypeLoadException " +
                                                     "from GetTypes() is handled), so scripts may fail with CS0246/CS0234 for types that exist";

        private static bool ImportAssemblyPerType( ReflectionImporter __instance, Assembly assembly, RootNamespace targetNamespace )
        {
            if ( !Compiling )
            {
                return true;
            }

            string assemblyName = SafeAssemblyName( assembly );

            try
            {
                __instance.GetAssemblyDefinition( assembly );
            }
            catch ( Exception e )
            {
                ReportImportFailure( assemblyName, "assembly metadata", e );
                return false;
            }

            Type[] types;
            try
            {
                types = ListTypes( assembly );
            }
            catch ( Exception e )
            {
                ReportImportFailure( assemblyName, "type list", e );
                return false;
            }

            if ( types == null )
            {
                ReportImportFailure( assemblyName, "type list", new TypeLoadException( "no types could be loaded" ) );
                return false;
            }

            // UnityModManager Harmony-patches Assembly.GetTypes() to return an empty array for its own assembly.
            if ( types.Length == 0 )
            {
                types = GetTypesPerModule( assembly );
            }

            Type[] single = new Type[1];
            foreach ( Type type in types )
            {
                if ( type == null )
                {
                    continue;
                }
                single[0] = type;
                try
                {
                    __instance.ImportTypes( single, targetNamespace, true );
                }
                catch ( Exception e )
                {
                    ReportImportFailure( assemblyName, SafeTypeName( type ), e );
                }

                try
                {
                    RaisePendingLoaderError();
                }
                catch ( Exception e )
                {
                    ReportImportFailure( assemblyName, "the attributes of " + SafeTypeName( type ), e );
                }
            }

            return false;
        }

        // An attribute whose constructor doesn't bind leaves Mono's loader error pending, for the next JIT or member lookup to throw on an unrelated type; this raises and clears it.
        private static void RaisePendingLoaderError()
        {
            typeof( object ).Module.ResolveType( typeof( object ).MetadataToken );
        }

        private static Type[] GetTypesPerModule( Assembly assembly )
        {
            Module[] modules;
            try
            {
                modules = assembly.GetModules( true );
            }
            catch ( Exception )
            {
                return new Type[0];
            }

            List<Type> collected = new List<Type>();
            foreach ( Module module in modules )
            {
                Type[] moduleTypes;
                try
                {
                    moduleTypes = ListTypes( module, IsGenerated( assembly ), module.GetTypes );
                }
                catch ( Exception )
                {
                    continue;
                }

                if ( moduleTypes == null )
                {
                    continue;
                }

                foreach ( Type type in moduleTypes )
                {
                    if ( type != null )
                    {
                        collected.Add( type );
                    }
                }
            }

            return collected.ToArray();
        }

        private static readonly Dictionary<object, Type[]> typeLists = new Dictionary<object, Type[]>();

        internal static Type[] ListTypes( Assembly assembly )
        {
            return ListTypes( assembly, IsGenerated( assembly ), assembly.GetTypes );
        }

        // Mono logs every unloadable class again on each listing.
        private static Type[] ListTypes( object owner, bool generated, Func<Type[]> list )
        {
            Type[] types;
            if ( typeLists.TryGetValue( owner, out types ) )
            {
                return types;
            }

            try
            {
                types = list();
            }
            catch ( ReflectionTypeLoadException e )
            {
                types = e.Types; // Partially populated: unloadable entries are null
            }

            if ( !generated )
            {
                typeLists[owner] = types;
            }
            return types;
        }

        private static bool moduleDefinePatched;

        private static void PatchModuleDefine()
        {
            if ( moduleDefinePatched )
            {
                return;
            }
            moduleDefinePatched = true;

            try
            {
                Harmony harmony = new Harmony( "scriptcompiler.internal" );
                harmony.Patch( typeof( ModuleContainer ).GetMethod( "Define" ),
                    prefix: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "ModuleNotFullyDefined", BindingFlags.Static | BindingFlags.NonPublic ) ) );
            }
            catch ( Exception e )
            {
                Main.Log( "Failed to patch Mono.CSharp.ModuleContainer.Define (" + e.GetType().Name + ": " + e.Message +
                          ") — a class cannot derive from a generic class declared in the same execute_code input" );
            }
        }

        // The Evaluator defines every call in one module, which stays marked defined after the first, so a base type naming a generic class declared in the same input has its constraints read before they exist.
        private static void ModuleNotFullyDefined( ModuleContainer __instance )
        {
            __instance.HasTypesFullyDefined &= !Compiling;
        }

        public static void PatchNestedTypeImport()
        {
            lock ( nestedTypeImportPatchLock )
            {
                if ( nestedTypeImportPatched )
                {
                    return;
                }

                nestedTypeImportPatched = true;

                try
                {
                    Type readerType = typeof( MetadataImporter ).GetNestedType( "AttributesTypeInfoReader", BindingFlags.Public | BindingFlags.NonPublic );
                    MethodInfo createType = readerType == null
                        ? null
                        : typeof( MetadataImporter ).GetMethod( "CreateType", BindingFlags.Instance | BindingFlags.NonPublic, null,
                            new[] { typeof( Type ), readerType, typeof( bool ) }, null );

                    if ( createType == null )
                    {
                        Main.Log( "Mono.CSharp.MetadataImporter.CreateType(Type, AttributesTypeInfoReader, bool) not found — " + NestedTypeImportWarning );
                        return;
                    }

                    int reads = PatchProcessor.GetOriginalInstructions( createType ).Count( ReadsDeclaringType );
                    if ( reads != 2 )
                    {
                        Main.Log( "Mono.CSharp.MetadataImporter.CreateType reads Type.DeclaringType " + reads + " times, expected twice — " + NestedTypeImportWarning );
                        return;
                    }

                    Harmony harmony = new Harmony( "scriptcompiler.internal" );
                    harmony.Patch( createType,
                        transpiler: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "OpenDeclaringTypeTranspiler", BindingFlags.Static | BindingFlags.NonPublic ) ) );
                }
                catch ( Exception e )
                {
                    Main.Log( "Failed to patch Mono.CSharp.MetadataImporter.CreateType (" + e.GetType().Name + ": " + e.Message + ") — " + NestedTypeImportWarning );
                }
            }
        }

        private const string NestedTypeImportWarning = "foreach over Dictionary.Keys, Dictionary.Values or a SortedDictionary will fail with CS0584 " +
                                                       "(internal compiler error); copy the collection first, e.g. foreach (var v in new List<V>(d.Values))";

        private static bool ReadsDeclaringType( CodeInstruction instruction )
        {
            MethodInfo method = instruction.operand as MethodInfo;
            return method != null && method.Name == "get_DeclaringType" && method.DeclaringType != null && method.DeclaringType.IsAssignableFrom( typeof( Type ) );
        }

        private static IEnumerable<CodeInstruction> OpenDeclaringTypeTranspiler( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
        {
            return ReplaceWhileCompiling( instructions, generator, instruction => ReadsDeclaringType( instruction ) ? Call( "OpenDeclaringType" ) : null );
        }

        private static Type OpenDeclaringType( Type type )
        {
            // Unity's Mono answers a nested generic instance's DeclaringType already inflated, and mcs inflates it again and throws.
            Type declaring = type.DeclaringType;
            if ( declaring == null || !declaring.IsGenericType || declaring.IsGenericTypeDefinition )
            {
                return declaring;
            }
            return declaring.GetGenericTypeDefinition();
        }

        public static void PatchPropertyDefine()
        {
            lock ( propertyDefinePatchLock )
            {
                if ( propertyDefinePatched )
                {
                    return;
                }

                propertyDefinePatched = true;

                try
                {
                    MethodInfo defineBuilders = typeof( PropertyBase ).GetMethod( "DefineBuilders", BindingFlags.Instance | BindingFlags.NonPublic, null,
                        new[] { typeof( MemberKind ), typeof( ParametersCompiled ) }, null );
                    if ( defineBuilders == null || PropertyBuilderField == null || CheckMissingAccessorMethod == null )
                    {
                        Main.Log( "Mono.CSharp.PropertyBase members not found — " + PropertyDefineWarning );
                        return;
                    }

                    Harmony harmony = new Harmony( "scriptcompiler.internal" );
                    // DefineBuilders calls a TypeBuilder.DefineProperty overload this mscorlib lacks, and Harmony cannot read a body that cannot JIT.
                    foreach ( Type caller in new[] { typeof( Property ), typeof( Indexer ) } )
                    {
                        MethodInfo define = caller.GetMethod( "Define", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null );
                        int calls = define == null ? 0 : PatchProcessor.GetOriginalInstructions( define ).Count( i => i.Calls( defineBuilders ) );
                        if ( calls != 1 )
                        {
                            Main.Log( "Mono.CSharp." + caller.Name + ".Define calls DefineBuilders " + calls + " times, expected once — " + PropertyDefineWarning );
                            continue;
                        }

                        harmony.Patch( define,
                            transpiler: new HarmonyMethod( typeof( ScriptCompiler ).GetMethod( "RedirectDefineBuilders", BindingFlags.Static | BindingFlags.NonPublic ) ) );
                    }
                }
                catch ( Exception e )
                {
                    Main.Log( "Failed to patch Mono.CSharp property definition (" + e.GetType().Name + ": " + e.Message + ") — " + PropertyDefineWarning );
                }
            }
        }

        private const string PropertyDefineWarning = "properties, anonymous types and iterators will fail with MissingMethodException: TypeBuilder.DefineProperty";

        private static readonly FieldInfo PropertyBuilderField = typeof( PropertyBase ).GetField( "PropertyBuilder", BindingFlags.Instance | BindingFlags.NonPublic );

        private static readonly MethodInfo CheckMissingAccessorMethod = typeof( PropertyBase ).GetMethod( "CheckMissingAccessor", BindingFlags.Instance | BindingFlags.NonPublic );

        private static IEnumerable<CodeInstruction> RedirectDefineBuilders( IEnumerable<CodeInstruction> instructions, ILGenerator generator )
        {
            return ReplaceWhileCompiling( instructions, generator,
                instruction => ( instruction.operand as MethodInfo )?.Name == "DefineBuilders" ? Call( "DefinePropertyBuilders" ) : null );
        }

        private static void DefinePropertyBuilders( PropertyBase property, MemberKind kind, ParametersCompiled parameters )
        {
            TypeDefinition parent = property.Parent;
            // Mono encodes no calling convention in a property signature, so this overload loses nothing.
            PropertyBuilder builder = parent.TypeBuilder.DefineProperty( property.GetFullName( property.MemberName ), PropertyAttributes.None, property.MemberType.GetMetaInfo(),
                null, null, parameters.GetMetaInfo(), null, null );
            PropertyBuilderField.SetValue( property, builder );

            PropertySpec spec = kind == MemberKind.Indexer
                ? new IndexerSpec( parent.Definition, property, property.MemberType, parameters, builder, property.ModFlags )
                : new PropertySpec( kind, parent.Definition, property, property.MemberType, builder, property.ModFlags );

            if ( property.Get != null )
            {
                spec.Get = property.Get.Spec;
                parent.MemberCache.AddMember( property, property.Get.Spec.Name, property.Get.Spec );
            }
            else
            {
                CheckMissingAccessorMethod.Invoke( property, new object[] { kind, parameters, true } );
            }

            if ( property.Set != null )
            {
                spec.Set = property.Set.Spec;
                parent.MemberCache.AddMember( property, property.Set.Spec.Name, property.Set.Spec );
            }
            else
            {
                CheckMissingAccessorMethod.Invoke( property, new object[] { kind, parameters, false } );
            }

            parent.MemberCache.AddMember( property, builder.Name, spec );
        }

        internal static string SafeAssemblyName( Assembly assembly )
        {
            try
            {
                return assembly.GetName().Name;
            }
            catch ( Exception )
            {
                return "<unknown assembly>";
            }
        }

        private static string SafeTypeName( Type type )
        {
            try
            {
                return "type '" + type.FullName + "'";
            }
            catch ( Exception )
            {
                return "type '<unknown>'";
            }
        }

        internal static void ReportImportFailure( string assemblyName, string what, Exception e )
        {
            if ( NamesAbsentAssembly( e ) )
            {
                return;
            }

            string key = assemblyName + "|" + e.GetType().Name;
            if ( !reportedImportFailures.Add( key ) )
            {
                return;
            }

            Main.Log( "Script compiler could not import " + what + " from assembly '" + assemblyName + "': " + e.GetType().Name + ": " + e.Message + " (further " +
                      e.GetType().Name + "s from this assembly will not be logged)" );
        }

        private static bool NamesAbsentAssembly( Exception e )
        {
            for ( ; e != null; e = e.InnerException )
            {
                FileNotFoundException missing = e as FileNotFoundException;
                if ( missing == null )
                {
                    continue;
                }

                AssemblyName name = string.IsNullOrEmpty( missing.FileName ) ? null : ParseName( missing.FileName );
                if ( name == null )
                {
                    return false;
                }

                return AppDomain.CurrentDomain.GetAssemblies().All( a => !a.FullName.StartsWith( name.Name + ",", StringComparison.OrdinalIgnoreCase ) );
            }

            return false;
        }

        private static string StripCommentsAndStrings( string source )
        {
            StringBuilder text = new StringBuilder( source );
            BlankCommentsAndStrings( text, source, 0, source.Length );
            return text.ToString();
        }

        private static void BlankCommentsAndStrings( StringBuilder text, string source, int from, int to )
        {
            int index = from;
            while ( index < to )
            {
                int end;
                if ( source[index] == '/' && index + 1 < to && source[index + 1] == '/' )
                {
                    end = source.IndexOf( '\n', index );
                    if ( end < 0 )
                    {
                        end = source.Length;
                    }
                }
                else if ( source[index] == '/' && index + 1 < to && source[index + 1] == '*' )
                {
                    end = CodeExecutor.SkipBlockComment( source, index );
                }
                else if ( CodeExecutor.StartsLiteral( source, index ) )
                {
                    end = CodeExecutor.SkipLiteral( source, index );
                }
                else
                {
                    index++;
                    continue;
                }

                end = System.Math.Min( end, to );
                for ( int i = index; i < end; i++ )
                {
                    if ( text[i] != '\n' )
                    {
                        text[i] = ' ';
                    }
                }

                if ( source[index] == '$' )
                {
                    List<KeyValuePair<int, int>> holes = new List<KeyValuePair<int, int>>();
                    CodeExecutor.SkipInterpolated( source, index, holes );
                    foreach ( KeyValuePair<int, int> hole in holes )
                    {
                        text.Remove( hole.Key + 1, hole.Value - hole.Key - 2 );
                        text.Insert( hole.Key + 1, source.Substring( hole.Key + 1, hole.Value - hole.Key - 2 ) );
                        BlankCommentsAndStrings( text, source, hole.Key + 1, hole.Value - 1 );
                    }
                }

                index = end;
            }
        }

        internal static string PreambleSource( string source )
        {
            StringBuilder preamble = new StringBuilder();
            foreach ( string ns in PreambleNamespaces )
            {
                preamble.Append( "using " ).Append( ns ).Append( ";\n" );
            }
            string clean = StripCommentsAndStrings( source );
            foreach ( string alias in PreambleAliases )
            {
                string aliasName = alias.Substring( 0, alias.IndexOf( '=' ) ).Trim();
                if ( Regex.IsMatch( clean, @"\busing\s+" + Regex.Escape( aliasName ) + @"\s*=" ) )
                {
                    continue;
                }

                preamble.Append( "using " ).Append( alias ).Append( ";\n" );
            }
            preamble.Append( "#line 1\n" );
            return preamble.ToString();
        }

        public static CompileResult Compile( string name, string source )
        {
            InstallPatches();

            StringBuilder errorOutput = new StringBuilder();
            StreamReportPrinter reporter = new StreamReportPrinter( new StringWriter( errorOutput ) );

            Location.Reset();

            string dllName = "script_" + name + "_" + DateTime.Now.Ticks;

            CompilerSettings settings = new CompilerSettings
            {
                Version = LanguageVersion.Experimental,
                GenerateDebugInfo = false,
                StdLib = true,
                Target = Target.Library,
                WarningLevel = 0,
                EnhancedWarnings = false,
                // Otherwise an internal error is reported as CS0584 with its cause dropped.
                BreakOnInternalError = true
            };

            CompilerContext ctx = new CompilerContext( settings, reporter );
            ctx.Settings.SourceFiles.Clear();

            source = PreambleSource( source ) + source;

            byte[] sourceBytes = Encoding.UTF8.GetBytes( source );
            string fileName = name + ".cs";

            SeekableStreamReader GetFile( SourceFile file )
            {
                return new SeekableStreamReader( new MemoryStream( sourceBytes ), Encoding.UTF8 );
            }

            ctx.Settings.SourceFiles.Add( new SourceFile( fileName, fileName, 0, GetFile ) );

            ModuleContainer savedToplevel = RootContext.ToplevelTypes;
            try
            {
                Compiling = true;
                ModuleContainer container = new ModuleContainer( ctx );
                RootContext.ToplevelTypes = container;
                Location.Initialize( ctx.Settings.SourceFiles );

                ParserSession session = new ParserSession { LocatedTokens = new LocatedToken[15000] };
                container.EnableRedefinition();

                foreach ( SourceFile sourceFile in ctx.Settings.SourceFiles )
                {
                    SeekableStreamReader stream = sourceFile.GetInputStream( sourceFile );
                    CompilationSourceFile compilationSource = new CompilationSourceFile( container, sourceFile );
                    compilationSource.EnableRedefinition();
                    container.AddTypeContainer( compilationSource );
                    CSharpParser parser = new CSharpParser( stream, compilationSource, session );
                    parser.parse();
                }

                AssemblyDefinitionDynamic ass = new AssemblyDefinitionDynamic( container, dllName, dllName + ".dll" );
                container.SetDeclaringAssembly( ass );

                ReflectionImporter importer = new ReflectionImporter( container, ctx.BuiltinTypes )
                {
                    IgnoreCompilerGeneratedField = true,
                    IgnorePrivateMembers = false
                };
                ass.Importer = importer;

                // DynamicLoader is internal in this mcs.dll, so use reflection
                Assembly mcsAssembly = typeof( CSharpParser ).Assembly;
                Type dynamicLoaderType = mcsAssembly.GetType( "Mono.CSharp.DynamicLoader" );
                object loader = Activator.CreateInstance( dynamicLoaderType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.CreateInstance,
                    null, new object[] { importer, ctx }, null );

                ImportAppDomainAssemblies( a => importer.ImportAssembly( a, container.GlobalRootNamespace ) );
                foreach ( Assembly script in ScriptManager.LoadedScriptAssemblies( name ) )
                {
                    try
                    {
                        importer.ImportAssembly( script, container.GlobalRootNamespace );
                    }
                    catch ( Exception e )
                    {
                        ReportImportFailure( SafeAssemblyName( script ), "any type", e );
                    }
                }
                try
                {
                    importer.ImportTypes( LatestEvalTypes(), container.GlobalRootNamespace, true );
                }
                catch ( Exception e )
                {
                    ReportImportFailure( "eval", "execute_code types", e );
                }

                dynamicLoaderType.GetMethod( "LoadReferences", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic ).Invoke( loader, new object[] { container } );
                ass.Create( AppDomain.CurrentDomain, AssemblyBuilderAccess.RunAndSave );
                container.CreateContainer();
                dynamicLoaderType.GetMethod( "LoadModules", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic )
                    .Invoke( loader, new object[] { ass, container.GlobalRootNamespace } );
                container.InitializePredefinedTypes();
                container.Define();

                if ( ctx.Report.Errors > 0 )
                {
                    return new CompileResult
                    {
                        Success = false,
                        Errors = errorOutput.ToString()
                    };
                }

                ass.Resolve();
                ass.Emit();

                // Method bodies are resolved during Emit; closing the container after an error there fails on the bodyless method.
                if ( ctx.Report.Errors > 0 )
                {
                    return new CompileResult
                    {
                        Success = false,
                        Errors = errorOutput.ToString()
                    };
                }

                container.CloseContainer();
                ass.EmbedResources();

                return new CompileResult
                {
                    Success = true,
                    Assembly = SaveAndLoad( ass )
                };
            }
            catch ( Exception e )
            {
                Main.Log( "Script compiler failure in '" + name + "':\n" + DescribeExceptionChain( e ) );

                return new CompileResult
                {
                    Success = false,
                    Errors = ctx.Report.Errors > 0 ? errorOutput.ToString() : DescribeInternalError( e )
                };
            }
            finally
            {
                Compiling = false;
                RootContext.ToplevelTypes = savedToplevel;
                // mcs's static flow-analysis cache keys on this compile's types, which would keep its whole object graph alive.
                TypeInfo.Reset();
            }
        }

        private const int ExceptionChainLimit = 32;

        internal static List<Exception> ExceptionChain( Exception e )
        {
            List<Exception> chain = new List<Exception>();
            for ( Exception current = e; current != null && chain.Count < ExceptionChainLimit; current = current.InnerException )
            {
                chain.Add( current );
            }
            return chain;
        }

        private static readonly Regex InternalErrorLocation = new Regex( @"^\S*\(\d+(,\d+\+?)?\):" );

        internal static string DescribeInternalError( Exception e )
        {
            List<Exception> chain = ExceptionChain( e );
            Exception cause = chain[chain.Count - 1];

            StringBuilder sb = new StringBuilder();
            sb.Append( "Internal compiler error: " ).Append( cause.GetType().FullName ).Append( ": " ).Append( cause.Message );

            for ( int i = 0; i < chain.Count - 1; i++ )
            {
                if ( !( chain[i] is InternalErrorException ) )
                {
                    continue;
                }

                string where = chain[i].Message.Trim();
                if ( where.EndsWith( ":" ) )
                {
                    continue;
                }
                sb.Append( InternalErrorLocation.IsMatch( where ) ? "\n  while compiling " : "\n  " ).Append( where );
            }

            return sb.ToString();
        }

        private static string DescribeExceptionChain( Exception e )
        {
            if ( e == null )
            {
                return "no exception";
            }

            List<Exception> chain = ExceptionChain( e );
            Exception innermost = chain[chain.Count - 1];
            StringBuilder sb = new StringBuilder();
            sb.Append( "Cause: " ).Append( innermost.GetType().FullName ).Append( ": " ).Append( innermost.Message );
            if ( !string.IsNullOrEmpty( innermost.StackTrace ) )
            {
                sb.Append( "\n" ).Append( innermost.StackTrace );
            }

            if ( innermost.InnerException != null )
            {
                sb.Append( "\n... chain truncated at " ).Append( ExceptionChainLimit ).Append( " levels" );
            }

            for ( int i = chain.Count - 2; i >= 0; i-- )
            {
                sb.Append( "\nWrapped by: " ).Append( chain[i].GetType().FullName ).Append( ": " ).Append( chain[i].Message );
                if ( !string.IsNullOrEmpty( chain[i].StackTrace ) )
                {
                    sb.Append( "\n" ).Append( chain[i].StackTrace );
                }
            }

            return sb.ToString();
        }

        private static AssemblyName ParseName( string fullName )
        {
            try
            {
                return new AssemblyName( fullName );
            }
            catch ( Exception )
            {
                return null;
            }
        }

        private static void ImportAppDomainAssemblies( Action<Assembly> import )
        {
            var dedupedAssemblies = AppDomain.CurrentDomain.GetAssemblies().Where( a => !IsGenerated( a ) ).Select( a => new { ass = a, name = ParseName( a.FullName ) } )
                .Where( a => a.name != null ).GroupBy( a => a.name.Name ).Select( g => g.OrderByDescending( a => a.name.Version ).First() );

            foreach ( var ass in dedupedAssemblies )
            {
                if ( StdLib.Contains( ass.name.Name ) )
                {
                    continue;
                }
                try
                {
                    import( ass.ass );
                }
                catch ( Exception e )
                {
                    ReportImportFailure( ass.name.Name, "any type", e );
                }
            }
        }

        private static readonly object evalLock = new object();
        private static readonly Dictionary<string, Type> latestEval = new Dictionary<string, Type>();
        internal static Assembly NewestEval;

        internal static Type[] LatestEvalTypes()
        {
            lock ( evalLock )
            {
                return latestEval.Values.ToArray();
            }
        }
    }
}
