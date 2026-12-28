# Unity Inspector Mod

The game-side half of [unity-inspector-mcp](https://github.com/Broforce-Modding/unity-inspector-mcp): a TCP server (port setting `serverPort`) the Node.js MCP server connects to. The script-author contract is in [unity-inspector-mcp's `unity-inspector-csharp-scripts` skill](https://github.com/Broforce-Modding/unity-inspector-mcp/blob/master/.claude/skills/unity-inspector-csharp-scripts/SKILL.md), and the reply fields a mod change must keep are in [its `.claude/rules/tool-behavior.md`](https://github.com/Broforce-Modding/unity-inspector-mcp/blob/master/.claude/rules/tool-behavior.md).

Besides `PatchAll` the mod patches by hand (`FrozenClock`, the binding patch, `SpawnTrace`, the compiler patches), and `OnToggle` starts and stops the server instead of setting `enabled`.

## Server

- UMM activates a loaded mod through `OnToggle(true)`, which starts the server when `autoStartServer` is on; `Load` starts nothing.
- A connection is served one request per line, each read, run and answered in turn, after a token hello.
- Only `ClientHandler.ServingClosed()` notices a client's close during a request, so a wait that ends on that close polls it on every pass. A started stoppable action's wait polls it only while `RunStoppable` has user code armed: a close during the compile or install around it is acted on once user code next runs, or never.
- Whatever the mod starts, a thread or a socket, must end in `Main.Shutdown`, which also runs as the game quits: the Windows build's process stays open until every thread has left its native calls. `ReceiveTimeout` is no deadline on this Mono, and on the Windows build only closing the socket ends a blocked receive.
- Never use Mono's thread pool (`System.Threading.Timer`, `QueueUserWorkItem`, `Begin…` calls): its first use starts one worker per CPU core half a second apart, and the Windows build can't exit until it is done. The listener thread's 100ms pass runs timed work through `ClientHandler.Tick`, which must never block.
- Every write to a connection takes its `writeLock`. While a request with an id is unanswered, `Tick` writes `{"id":<id as the reply echoes it>,"progress":{"cpuMs":<RunClockMs>,"frame":<the held frame under lockstep, else finishedFrame>}}` 2s after the read and every 2s after; the MCP server's timeouts read these lines, so keep the format, and clear `unanswered` under the lock in the same hold as the reply write so no line follows it.
- Timed-out and canceled commands drop their socket before the reply, so a write to a gone client and a client-reset read end the connection with nothing logged; a receive, hello-read or reply failure logs only while `isConnected` is set.
- The token rotates on every `TcpServer.Start`. `Start` binds, writes `unity-inspector-<port>.token`, then listens, all under `StartLock` on a `.lock` file beside it, since Mono binds with `SO_REUSEADDR` and two games could both bind; a failed bind writes nothing, and `Stop` deletes only a file its server wrote.
- The token file is 0600 from creation: a 077 `umask` on Unix and macOS; under wine, `CreateFileW` with descriptor `O:OWD:P(A;;FRFW;;;OW)`, which wine maps to 0600.

## Main thread

- `MainThreadDispatcher`'s GameObject is tagged `Unpausable`: the game's pause deactivates every other object, and its `Update` and lockstep's hold alone drain the queue. Time every wall-time wait with `Stopwatch`.
- An `EnqueueAndWait` waits for its action to start until `NoFrameLimitMs` passes with no finished frame and no queue drain since it was queued, or until its connection closes, then abandons it, so it never runs; an `EnqueueAndWaitStoppable` call with `stopOnClose` false (`runToEnd`) is not abandoned on close. Only the probes, `ping` and `game_state`'s read, use `EnqueueAndWaitProbe`'s wall bound. A started action is waited out until it returns; an `EnqueueAndWait` one also until its connection closes, and a stoppable one until its CPU ceiling or stop grace runs out, each throwing `MainThreadActionRunningException`.
- A bound counts what it exists to catch: runaway user code and `query_gameobjects`' scan in the main thread's CPU time (`RunClockMs`); a game state that never comes, and an observation window, in frames. Wall time bounds only what neither CPU time nor frames can measure.
- On the main thread no frame passes until the call returns, so a frame wait there never waits: a confirmation reads once at once, and a command that needs frames to complete fails at once, saying so.
- A stop requested by `EnqueueAndWaitStoppable` lands at `StopPoint()`, which compiled user code calls before every backward branch and at every method entry. It aborts the main thread from the main thread itself and `RunStoppable` resets the abort; never abort the main thread from another thread.
- UMM's `Logger` is unsynchronized: log through `Main.Log`, which queues off-main-thread lines for `MainThreadDispatcher.Update` to drain in order.
- The MCP server's `lib/log-delta.js` parses the line `OnUnityLog` writes: change the two together.

## Adding a command

1. Write `private object HandleFoo(JObject parameters)` and register it in `MessageHandler`'s constructor (`["foo"] = HandleFoo`); one needing the connection goes in `clientHandlers` and takes `(JObject parameters, object client)`.
2. Read numbers and booleans with `ReadInt`, `ReadLong`, `ReadFloat` and `ReadBool`, never `Value<T>()` or `ToObject<T>()`. Refuse a bad request by throwing `CallerErrorException`, which `HandleMessage` answers with its message and doesn't log; any other exception is logged and answered `Internal error`. A handler's own catch-all rethrows `ParamException` ahead of it.
3. Return anonymous objects; a failure is `success = false` with `error`.
4. Touch Unity APIs only inside `MainThreadDispatcher.EnqueueAndWait()`, and write a catch-all as `catch ( Exception ex ) when ( !MainThreadDispatcher.IsStall( ex ) )` so `HandleMessage` answers stalls uniformly; `game_state` alone answers a stall itself as a non-error `{mainThreadAnswered: false, error}`, since it is the probe callers learn of a stall from.
5. Add the matching MCP tool on the server side.

## Lockstep

- While lockstep steps (`Lockstep.cs`), the game holds at the end of a frame and no queued action runs mid-frame; only the connection that began it may run frames.
- A command that waits on frames counts them through `Lockstep.RunFrames` or `Lockstep.RunUntil`, which return false with lockstep off or on the main thread, and is listed in `MessageHandler.frameCommands`.
- A coroutine started during the hold resumes only after the next advance: do end-of-frame work in the hold itself when `Lockstep.Held` reads true, as `take_screenshot` does.
- unity-inspector-mcp's scripts set `Lockstep.HoldWhen` by name: keep an `advance` asking it at every frame's end, its last included, and dropping it once it returns true.

## Inspection and state

- Inspection handlers run their whole body on the main thread (`MessageHandler.OnMainThread`), since the game creates and destroys objects there.
- The walk never runs a static property's getter (it can create objects or run a static constructor) or reads a property with a `shared*` twin (`material`, `mesh`), whose getter instantiates a copy, and it skips a property marked `[Obsolete(…, true)]`, whose getter can log an engine error on every read.
- `GameObjectInspector.Resolve` scans every `Transform` because a GameObject name may hold `/`.
- Don't read `HeroController.BrosReleased`: it stays false all level when a mod spawns bros without the transport.
- `FrozenClock` patches game methods that divide unguarded by `Time.timeScale`, `Time.deltaTime` or a unit's `t` to divide by infinity instead of 0; a method whose divisions no longer number as expected is left alone and logged.
- `SpawnTrace` uses its own `Harmony` instance and prefixes without `[HarmonyPatch]`, removing exactly what it installed. On disconnect it queues the unpatch to the main thread: Harmony never runs on a receive thread.

## Simulated input

- Plans are validated on the receive thread and run by the `Unpausable` `InputDriver` from `Update`, so key state changes only on the main thread. `cancel_input_plan` answers on the receive thread, so it works with the main thread hung.
- Holds and waits count real time, unaffected by game speed or slow motion. A hold ends on the first frame at or past its press's start plus its duration, and the waits up to the next press absorb that rounding to frames; what they can't absorb, a re-pressed key's release frame included, is counted in the plan's schedule and its estimate, and a frame longer than 1.5× the average re-anchors the schedule at that frame.
- A plan the driver drains while `Time.captureFramerate` is above 0 counts frames at that rate instead, from its own start and with no re-anchoring: each hold and wait is its duration rounded to the nearest frame, a hold at least one, and a re-pressed key's release frame is still counted in its schedule.
- Each `InputReader` postfix in `HarmonyPatches` returns early on its original's gate and resolves the player's controller from `HeroController.playerControllerIDs` on every read.
- The `GetMenuInputCombined` postfix counts a player's menu keys on the controller the `GetMenuInput` postfix answers them on, a keyboard player's on the stand-in gamepad, and skips any whose `ignoreFlags` bit is set. A keyboard-owned menu (`Menu.CheckInput` passes 240, every gamepad) therefore takes a keyboard player's keys only through the original's own `GetInput` reads of the keyboard controllers: directions, `fire` and `special`, never `jump` or `cancel`.
- The `binding` press postfixes `KeyBinding.IsDown` to match the pressed instance by reference, since `KeyBinding.Equals` compares keys and unbound bindings are equal. `GetAxis` never sees the press.
- `escape` is the keyboard's Escape key, answered in `Input.GetKeyDown`, `GetKey` and `GetKeyUp` for every player alike, so the game itself reports it as keyboard controller 0 and opens the pause; `cancel` is a controller's cancel press. `GetKeyUp` answers on the frame after the press ends, so a plan ending in `escape` finishes a frame later.
- A `tracks` call is one parent `Plan` holding a member plan per track, queued together so one `Tick` starts them all; only the parent is in `plans`.
- A gameplay or join press for a slot nobody plays comes from a stand-in gamepad controller, and while a local player plays only on a join screen, since in a level `HeroController.MonitorPlayerDropin` reads the same press and would drop a player in. A slot another machine plays gets no gameplay or join press.

## Script compiler

`ScriptCompiler` compiles `execute_script` scripts through mcs's `CSharpParser` → `ModuleContainer` → `AssemblyDefinitionDynamic` pipeline; `CodeExecutor` runs `execute_code` on `Mono.CSharp.Evaluator`. dnlib is UMM's copy in `UMM/Core` at run time. Every script command and `execute_code` call is one main-thread action, which serializes the compile, mcs statics and Harmony patching.

Compiled code runs only from a loaded copy: `SaveAndLoad` writes the finished module to a file that goes with its handle and loads it from its bytes, since this Mono lays out structs, generic classes and interface calls wrongly in code run from its builder.

- Give the next compile only loaded types (`NewestEval`, `LatestEvalTypes()`, `LoadedScriptAssemblies`): naming a type of an earlier compile's builder ends the game.
- Tell a script's or call's assembly from a mod's with `ScriptCompiler.IsGenerated`, never `is AssemblyBuilder`, which a loaded copy isn't. It is public for unity-inspector-mcp's scripts, which call it by name.
- Other mods run mcs and Reflection.Emit too: Runtime Unity Editor's C# console shares this mod's loaded `mcs.dll`, and must behave as it does without this mod, failures included, except that `InteractiveBase.Evaluator`, which some of its commands act on, is whichever Evaluator was built last. A patch on either acts only while `ScriptCompiler.Compiling` is true: a transpiler replaces code through `ReplaceWhileCompiling`, a prefix or postfix returns early. Set `Compiling` around every call into mcs, and never while a script's or call's code runs.
- Mono ends the game when its own write of a module fails, so anything that could make the write fail is refused before it.
- Mono never frees a builder or an assembly: a new table or cache keyed on either grows with every run.
- Check a change here on the Windows build's Mono too: it reads less of a module's security metadata than the Linux one.

List a file-loaded assembly's or module's types only through `ScriptCompiler.ListTypes`.

Each compiler patch below guards against a Mono or mcs failure; removing one brings it back:

- `PatchNestedTypeImport`: mcs double-inflates a nested generic's declaring type, so `foreach` over `Dictionary.Keys`/`.Values` or a `SortedDictionary` fails to compile.
- `PatchModuleLoading`: keeps the builder out of `GetAssemblies()`, gives its types no runtime class and has the module ask to skip verification, without which the copy can't reach private members.
- `PatchEarlySizes`: Mono sizes a loaded generic type as soon as a module names it, so an enum or a generic struct of the input kept in a `Nullable<>` or `KeyValuePair<,>` ends the game while it compiles.
- `PatchModuleDefine`: the Evaluator's module stays marked defined after its first compile, so a class can't derive from a generic class of the same input.
- `PatchMethodEndPad`: a method ending in a try with an unreachable end would branch past its last byte, which the JIT refuses with `InvalidProgramException`.
- `PatchLoopStopPoints` and `MethodEntry` (an `ILGenerator` constructor postfix) emit the stop points; `MethodEntry` also throws `RunawayRecursionException` past 512KB of stack, and `SkipHandler` skips deep finally and filter handlers after a grace period or unwind allowance, since Mono runs them on top of the throw's stack.
- `DropEndfilterWrite`: `BeginCatchBlock(null)` already writes `endfilter`.
- `FunctionPointerSignatures` and the reflection guard: this Mono's type cache aborts the second time a function-pointer `Type` is requested, so flagged members are read from their assembly file with dnlib and every reflection read that would request such a `Type` is refused, `ToString` included.
- `PatchPropertyDefine`: mcs calls a `DefineProperty` overload this mscorlib lacks, so every property, anonymous type and iterator fails without it.
- `PatchGuardedReflection`: a reflection read on a member whose signature names an absent assembly would crash the game; script calls get a probe that throws `FileNotFoundException` first.
- `PatchUnloadableMembers`: drops members whose signature names an absent assembly or holds a function pointer, and keeps an auto-property's private accessors, which mcs leaves out as compiler-generated.
- `TypeInfo.Reset()` after each script compile: mcs's static flow-analysis cache keys on each compile's types, so every script compile's compiler data would stay in memory.
- `TypeResolution`: mcs skips another assembly's top-level internal types, so naming one fails with CS0122. A name resolves to one only when it finds nothing public: a qualified name in its namespace, a simple name on a second lookup after the enclosing namespaces and the usings found nothing, so a public type keeps winning. On that second lookup two internal types the usings supply are a CS0104 ambiguity, and an alias or `using static` defined during a lookup sees internal types. Its lookup patches go in all together or not at all.
- `TypeResolution`'s `Is` patches: an `is` operand that resolves neither as a type nor as a pattern loses both errors and goes on with a null or error operand (CS0584 or CS0150); they report the type's own error, or the member's when the operand's left side is a type.
- `TypeResolution`'s pattern-helper patches: the Evaluator prepares the helper a number or enum constant pattern creates a second time, and its module keeps the helper past the compile that built it, so `x is 3` on an object fails as an internal error without them.
- `TypeResolution.RefuseInterfaceVariance`: this Mono has no variant interfaces, so an `ICo<string>` that mcs passes as an `ICo<object>` ends the game at its first call; variant delegates work.
- `TypeResolution.ResolveSharedName`: mcs calls a name two loaded types share defined multiple times. An `execute_code` input takes its own declaration, then the game's or a mod's type, then a script's; a script takes the game's or a mod's, then another script's, then a declaration, a public type before an internal one.

Script teardown unpatches per method by owner, never `UnpatchAll`, which reads the body of every method any mod patched. It uses `DestroyImmediate` in `Unload()`'s frame so nothing of the script runs after it.

## execute_code

- Each call compiles as a bare `{ ... }` block returning through `CodeExecutor.__Set`, not mcs's `$retval`: mcs 6.13 fails to emit a top-level lambda whose local a nested lambda captures.
- Readings are tried in order (expression, statements with value, statements, declarations), each its own `Evaluator.Compile`; only the first that compiles is invoked, so no side effect runs twice. `__At(k)` markers locate a failing statement, since this Mono reports no IL offsets.
- `as declarations` is offered only when the input starts with `using`, a type-declaration keyword or modifier, or `[`: an unwrapped fallback would hoist an ordinary statement's locals into the session.
- A compiler internal failure tears the Evaluator down; it is rebuilt then, after a declarations compile that was refused or that declared a type beside a `using` alias, and before any compile that could reach an unloaded script's types through input naming them or a recorded `using`. A rebuild re-imports `LatestEvalTypes()` and replays the session's `using`s, dropping an alias that no longer compiles for good and leaving out any other until a rebuild where it compiles again; a loading script that declares its names forces one.
- At the start of a `Single` scene load, `RebuildIfDue` rebuilds the Evaluator once a script unload or a replaced declaration has happened since its last build, dropping its import of each unloaded script assembly and each replaced declaration; the assemblies themselves stay loaded. A load started from `execute_code`'s code or a script's `Main` or `Unload` skips it, leaving it to the next load. Call `RebuildIfDue` nowhere else.
- The whole call is one `EnqueueAndWaitStoppable` action; the MCP server's `execute_code` timeouts mirror its run budget and ceiling, so change them together.
- `runToEnd: true` exempts a call from the stop on its connection's close, `Unload()`s it runs included.
