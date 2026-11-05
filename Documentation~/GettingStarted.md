# Scene Loading and Bootstrap: Getting Started

**Version 0.7.2**

This guide describes package-specific implementation. It does not replace the authoritative Geurts documentation or define game-specific destinations, menus, saves or networking choices.

## Dependencies and installation boundary

Use Unity 6000.6.3f1. Install licensed Odin Inspector and Quantum Console separately; their assets are not redistributed with this package.

The manifest requires com.geurts.gameforge.god 0.38.3 and com.unity.inputsystem 1.20.0. God supplies shared authoring validation and collapsible sections, Editor window sizing, scene cooperation and input-suspension contracts. Install or update God first, then refresh its catalogue and install Scene Loading and Bootstrap.

For manual installation, use Unity Package Manager's **Install package from Git URL** in this order:

1. Select the current compatible God release and immutable source from the [current Commandments catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsBrickCatalogue.json).
2. Select Scene Loading and Bootstrap from that same catalogue; verify resolved dependencies and compilation.

Both packages are at their repository roots and need no `?path=` suffix. The repositories are private; the machine running Unity needs authenticated GitHub access. Keep the existing God settings when updating: replace its package source through Package Manager without removing God first. Verify the resolved versions and compilation before configuring scenes. Updating the catalogue alone does not perform these installations.

Diagnostics is not a package dependency. ForgeLog forwards to an available Diagnostics capture provider. Ordinary optional logging is a no-op without capture; retained operation results and recovery UI must still expose failures. Quantum Console commands use God's audience classification; Diagnostics' execution policy still applies.

## Configure bootstrap and destinations

1. Use the existing Build Forge setup to establish the project bootstrap scene, or retain an existing correctly configured bootstrap. The default path is Assets/_Project/Scenes/Boot/SCN_BigBang.unity. It must contain God's ForgeBootstrap component.
2. Open **Tools > Geurts Game Forge > Scene Loading and Bootstrap**.
3. Use the browse button beside the bootstrap field to select its `.unity` scene. Set an optional built-player starting destination, an optional safe recovery destination, and the whole-operation timeout. Default timeout is 45 seconds.
4. Add destinations. Each needs a unique ID, a nonempty scene list, and one main scene that occurs in that list. Use the browse buttons to select `.unity` scenes; their project-relative paths are filled in automatically. Exclude bootstrap and duplicates. Existing full Assets/ or Packages/ paths remain supported.
5. Set project presentation defaults. If needed, add one complete override for a destination's main scene and use its browse button to choose the scene. An override replaces the complete presentation object; it is not a field-by-field merge. Other scenes in the group do not compete for separate transitions.
6. Save settings and run **Validate setup**. Enable bootstrap first and all required destination scenes in the selected Build Profile yourself when validation identifies missing entries. Validation does not modify profiles or scenes.

God's per-brick JSON store owns settings at ProjectSettings/GeurtsGameForge/com.geurts.gameforge.sceneloading.json. God exports project defaults for players; player overrides use God's normal persistent settings location. Editor authoring changes apply on the next Play session. Disabling retains the package settings and stops its functionality.

Read each closed section's severity text and icon before expanding its boxed controls. The window checks its retained draft, while action and presentation inspectors check every selected asset. Findings identify the owner and field, including missing scene assets, bootstrap destinations, invalid numeric values and required custom resources. Project defaults and the current Build Profile are context for these checks; a successful draft Save still requires explicit Build Profile preparation before a build. Routine invalid input stays inline. Unexpected failures use ForgeLog and show **Unavailable** or an operational error, rather than claiming clear validation.

Save, Reload, Validate and their results remain reachable when settings are collapsed. Closing a window or reloading scripts retains its unsaved draft for this Editor session; quitting Unity still requires Save. Saved settings changed elsewhere invalidate findings and show a warning while preserving the current draft. Reload explicitly replaces the draft after its existing consent prompt. Neither validation nor ordinary redraw creates assets, rewrites scenes, changes Build Profiles or saves settings.

God's ForgeBootstrap first offers startup to the optional IForgeSceneStartup capability. A running Scene Loading provider claims its configured bootstrap and performs setup/startup exactly once. With the brick absent, disabled or stopped, God retains its existing configured initial-scene behavior. This package does not start another God registry, console or diagnostics service.

The built-player starting destination may be any authored single scene or group. An empty selection retains bootstrap without forcing a game-specific main menu.

## Editor Play and unsaved work

When the brick is enabled, the Editor handler records the open scene setup and temporarily selects bootstrap as Unity's Play Mode start scene. Bootstrap loads first and completes its registered readiness work before the previously loaded gameplay scenes are loaded. The handler then restores their relative order and the previously active scene, including an originally active bootstrap. Unloaded Editor entries are retained as metadata, excluded from gameplay loading, and are not created as runtime hierarchy placeholders. Later player or shared-scene requests use their own designated main scene; they do not restore the original Editor arrangement again.

Clean saved scenes load from their original paths. Only dirty or untitled loaded scenes are serialized with Unity's `SaveScene(..., saveAsCopy: true)` into a uniquely owned folder below `Assets/_Generated/GeurtsSceneLoadingPlay/`. A dirty bootstrap also uses a copy. This preserves the open originals and their unsaved work without saving over scene files or asking the user to save an untitled scene. Before preparing any copies, the handler rejects detected cross-scene object references with an explanation; it does not silently break those references or rewrite the original scenes.

On stopping Play, Unity's native Edit Mode restoration returns the exact original loaded/unloaded scene arrangement, dirty/untitled contents and active scene. This is when the original unloaded entries reappear. The package does not reconstruct or save the originals from the Play copies. It restores its temporary Play Mode start-scene selection unless another tool or the user changed that selection. Cleanup removes only recorded generated files whose contents and metadata still match their creation fingerprints, and removes only owned empty folders. Changed or incomplete copies are retained with a warning and their exact path for manual inspection; do not assume every generated file is safe to delete.

An Editor setup containing only bootstrap stays bootstrap-only even when a built-player starting destination is configured. An empty built-player starting destination also retains bootstrap. Disabling this brick prevents its Editor Play interception and leaves God's existing configured initial-scene behavior in place. The handler does not change Enter Play Mode reload options or Build Profile scene lists. Scene order does not promise an ordering for static assembly initialization.

### Scene identity during Play

Copied scenes have a different `Scene.path` and asset identity while playing. The loader retains the original path as the logical identity of a copied saved scene. An untitled scene has no original asset path, so its logical identity is its unique, session-scoped copy path. Clean scenes keep their existing identity.

Use these public helpers when game code needs to cooperate with the loader:

| API | Purpose |
|---|---|
| `UnitySceneBackend.Logical(scene.path)` | Convert a saved scene's Play-copy path to the original logical path, for example when manually registering readiness. |
| `UnitySceneBackend.RuntimePath(logicalPath)` | Resolve the actual scene path for Unity APIs such as `SceneManager.GetSceneByPath`. |

Both helpers pass through unmapped paths and are unchanged outside an active Editor plan. They map paths, not arbitrary serialized GUIDs or third-party asset references. Code that compares `Scene.path` directly to an original dirty scene path must adopt the mapping where appropriate. Do not persist an untitled scene's temporary identity as game data.

The production handler passed all 39 preservation cases on Unity 6000.3.24f1: 32 repeated sessions covering all four Enter Play Mode reload combinations and absent/open/dirty/active bootstrap states, four bootstrap-only cases, disabled behavior, canceled entry and stopping during bootstrap readiness. Assertions verified strict bootstrap-first/readiness ordering, original file hashes and timestamps, unsaved roots/values/references, active-scene intent, exact Edit Mode loaded/unloaded layout, and cleanup of generated copies, the journal and session state. Each mixed fixture included one untitled scene, a dirty saved scene, a clean scene and an unloaded entry. Multiple simultaneous untitled scenes were not tested because the selected native authoring APIs rejected constructing that setup.

## Load another scene from UI Foundations

Bootstrap configuration controls startup. Later scene changes use the same loader, transitions, loading screens, readiness and recovery through an explicit action or API call.

1. In the Project window choose **Create > Geurts Game Forge > Scene Loading > Loading Presentation**. Configure **Transition** (None, Fade or Custom), fade duration, **Loading Screen** enabled/delay, colors, placement and gameplay input policy. For custom effects, drag the transition/screen/input ScriptableObjects into the asset-reference fields. Direct references need no Resources folder and take precedence over legacy Resources keys.
2. Choose **Create > Geurts Game Forge > Scene Loading > Scene Load Action**. Name it for the button's purpose, such as `DATA_SceneLoading_LoadGameplay`; the default suggestion is `DATA_SceneLoading_SceneLoadAction`. Presentation assets suggest `DATA_SceneLoading_LoadingPresentation`. Choose **Replace Gameplay** for a normal scene change. Enter a destination id such as `load_gameplay`, choose its `.unity` scene paths, and choose one main scene from that list. A single scene needs that same path as its main scene. Keep bootstrap out of the list. This action owns its destination; you do not also need to add it to project Destinations. Existing filenames, GUIDs and identifiers are preserved; legacy project destination identifiers receive naming advice without being rewritten or invalidated solely for naming.
3. Enable **Use Presentation**, and drag the Loading Presentation asset into **Presentation**. An empty Presentation field selects the main scene's existing project override, then project defaults. A selected asset replaces the complete presentation, without changing saved project settings. Reuse one presentation on any number of actions, or choose different ones per button.
4. Create or select a UI Foundations **Action** (`UiAction`) asset. In **Game callbacks**, add a persistent callback, drag the Scene Load Action asset into its target, and select **SceneLoadAction > Invoke()**. Assets cannot retain scene-object callbacks; this target is an asset and needs no `UiActionListener`.
5. In the UI Foundations Screen asset, set the button's operation to **Invoke Action** and assign that UiAction as **Game Action**. Include the target scenes in the selected Windows Build Profile, then enter Play through bootstrap. Pressing the button covers outgoing gameplay, unloads it, loads the destination, waits for its readiness, and reveals it. The loading screen follows the authored enabled/delay settings.

Use **Load Additive** to keep current gameplay and add the selected scenes. **Unload** removes the selected scenes. Turn **Use Presentation** off for a silent background operation. Active-scene changes apply only to load modes. Repeated clicks during a load are rejected with the existing actionable busy explanation; actions do not create a competing queue. Calls before bootstrap is ready, with the brick stopped, or outside Play report a rejection and perform no scene change.

Actions and profiles remain configuration. Each request copies scenes and presentation values; custom extension templates are instantiated for the operation and released on success, failure or stop. Retry retains the accepted configuration. UI Foundations is optional and has no new dependency on Scene Loading; the same `Invoke()` method works with other UnityEvents. Scripts can await `action.ExecuteAsync(cancellationToken)` and inspect its `SceneLoadResult`.

These are local scene operations. Multiplayer shared-scene authority still uses the selected networking adapter and the shared request API.

## Runtime calls

All scene APIs run on Unity's main thread. Wait for SceneLoadingRuntime.BootstrapReady before requesting gameplay changes. SceneLoadingRuntime.Describe() provides an actionable lifecycle/status explanation.

The main entry points are:

| API | Behavior |
|---|---|
| SceneLoadingRuntime.LoadDestinationAsync(destinationId) | Replace gameplay with an authored scene/group, retaining bootstrap and selecting its main scene. |
| SceneLoadingRuntime.LoadAdditiveAsync(scenePath, withPresentation: false, setActive: false) | Add an individual scene while others run; presentation and active-scene change are explicit. |
| SceneLoadingRuntime.UnloadAsync(scenePath, withPresentation: false) | Remove one gameplay scene; bootstrap cannot be a target. |
| SceneLoadingRuntime.Service.ExecuteAsync(request, cancellationToken) | Advanced immutable request snapshot and explicit cancellation. |
| SceneLoadingRuntime.Service.RetryAsync(cancellationToken) | Retry an eligible failed local request after draining and cleanup. |
| SceneLoadingRuntime.Service.ReturnToSafeDestinationAsync(cancellationToken) | Request the configured safe destination. |

Each task returns SceneLoadResult. Inspect Succeeded and Error; a rejected request may have no Failure object because it never began. Overlapping operations are rejected, not silently queued. The running request owns its presentation and input lease.

For a configured destination, `await SceneLoadingRuntime.LoadDestinationAsync("gameplay")` uses the destination main scene's presentation override or project defaults. To show effects on an additive call, use `await SceneLoadingRuntime.LoadAdditiveAsync("Assets/_Project/Scenes/Gameplay/Additional.unity", withPresentation: true)`. The default additive/unload call is silent. Asset actions use this same service; they do not bypass bootstrap, validation, readiness or entry policy. Advanced requests can pass a complete `presentation:` settings snapshot to `SceneLoadRequest`; omission retains existing project resolution.

Replacement keeps destination scenes already present, unloads other addressable authored gameplay scenes first, then loads missing destinations additively. Bootstrap is never removed by the service. Runtime-created and unsaved scenes with empty or whitespace-only paths are excluded from the Unity backend's managed inventory; blank paths return false from IsLoaded. Their creator retains lifetime and explicit unload responsibility, including for local-physics worlds. Saved scenes and mapped Editor Play copies keep their canonical path behavior. This intentionally trades continuity of outgoing gameplay for lower peak memory; there is no rollback copy of the outgoing world.

## Presentation and input

Choose no transition, built-in fade, or a custom transition. The default fade duration is 0.2 seconds per direction. Loading screens have an independent enabled switch and default 0.15-second delay. Zero delay means immediate display; a positive delay avoids flashing a screen for a completed quick operation.

Progress fractions describe the current measured scene operation. They are not total elapsed-time predictions or a percentage of save restoration/player setup. Readiness and other unmeasured stages display stage text. A group uses the main scene's presentation settings once.

The default input policy suspends the named Gameplay action maps on PlayerInput instances. Configure only game-owned maps. God's shared suspension ownership prevents a loading operation from re-enabling a map still held by the console. Reserved UI and console map names remain usable. Projects with another input architecture can select a custom SceneInputBlockerAsset; its ownership token must restore only input it suspended.

Background additive/unload operations skip presentation and input blocking unless explicitly requested. Custom screens and transitions must not create another EventSystem or console, pause unrelated gameplay globally, or reinterpret local presentation as network authority.

## Scene readiness

Derive a component from SceneReadinessBehaviour and implement PrepareAsync(CancellationToken). The base registers through the running service when enabled and disposes the registration when disabled. Alternatively, register a setup delegate through SceneLoadingRuntime.Readiness.Register(scenePath, prepare) and dispose its returned token with the scene owner.

Register before the loader captures readiness; Awake/OnEnable is appropriate. The Unity backend also allows a frame for Start registrations after activation. Await all work that must finish before reveal, honor cancellation, and propagate errors. SceneReadinessBehaviour links operation cancellation with component disable/destruction; lifecycle overrides must call their base implementations. Re-enabling creates a fresh lifetime. Manually registered delegates must link their own owner lifetime. Ignoring cancellation never releases an operation before its returned task finishes.

Readiness holds reveal and successful-entry commit. It does not stop destination Awake/OnEnable from running during scene activation. A scene without registered work proceeds automatically. God startup is reused; no scene should initialize a second God host.

The sample ReadinessDelayExample deliberately demonstrates a cancellable timer and visible live state. It is not a save, spawn or network implementation. Replace that timer with the game's real asynchronous setup without starting the same setup independently from Start.

## Failure, draining and recovery

The service validates scene availability and active gameplay-session entry policy before outgoing scenes unload. Installing optional Diagnostics does not itself start a gameplay session; when no session is active, normal scene loading proceeds without creating one. Games retain ownership of Begin/End and save provenance. Failures present an error state, local Retry when eligible, and the configured safe destination. An unavailable recovery action explains the cause and next step. A startup admission rejection is visible and retryable even when it happened before an operation began.

A timeout completes the request with a failure, requests cancellation, and keeps the operation lock while accepted work drains. Unity scene operations cannot be cancelled after starting. SceneLoadFailure.IsDraining and Service.Busy expose that distinction; WhenIdle completes after the runner and cleanup settle. Do not treat the first failed task result as permission to start a competing load.

Newly loaded, unprepared scenes are cleaned up after failure. Cleanup failure remains visible and is retried before subsequent work. Bootstrap stays usable. Custom transitions/screens release their owned visuals; input ownership is released during stop/cleanup.

Readiness hooks and custom extensions must settle after cancellation. A hook that ignores cancellation indefinitely can keep recovery waiting; the brick does not pretend to abort arbitrary project code. Disable withdraws service access and clears its owned UI/input while accepted native work drains. Enabling waits for prior owned work as needed.

Quantum Console exposes GeurtsGameForge.SceneLoading.State, GeurtsGameForge.SceneLoading.Retry and GeurtsGameForge.SceneLoading.SafeDestination. The recovery screen also handles bootstrap-startup failure. Shared failures require fresh authority/snapshot cooperation rather than replaying expired local approval.

## Custom extension assets

Create project-owned subclasses of:

- SceneTransitionAsset: implement CoverAsync and RevealAsync with the provided operation-scoped VisualElement layer and resolved settings; release owned resources in Release.
- SceneLoadingScreenAsset: create a view, consume SceneLoadProgress in Report, and release callbacks/resources in Release.
- SceneInputBlockerAsset: return an IDisposable lease from Acquire that restores only owned input.

Store configured assets below a Resources folder and select their Resources keys, without extensions. The presentation/input owner instantiates assets per operation, so source assets remain configuration. Do not put mutable operation state in statics, launch unobserved work, or leave scheduled callbacks after Release.

Import the [Custom Presentation sample](../Samples~/Custom%20Presentation/README.md) through Package Manager. Its explicit Create Presentation Assets menu creates unique Resources assets and reports their exact keys. Its particle effect is real UI Toolkit animation; it is not a ParticleSystem or a world-space VFX sample.

## Framework-independent multiplayer cooperation

God owns IForgeSceneNetworkCoordinator, ForgeSceneRequest, ForgeSceneTicket and ForgeSceneSessionSnapshot. A game-selected networking integration provides the coordinator through BrickContext. SceneLoadingRuntime.RequestSharedAsync requires explicit SHARED intent and current scene authority. SceneLoadingRuntime.JoinSessionAsync prepares a coherent committed/pending snapshot before admission.

SceneNetworkOrchestrator coordinates correlated requests, duplicate/stale/conflicting tickets, local loading/setup, reporting local readiness, waiting for the authority barrier, and joining an in-flight change. Local transition/screen/input choices stay on each player. Ordinary local/background scene operations do not automatically broadcast network changes.

The future adapter must authenticate messages, establish authority, validate session/revision/operation identity, own transport and membership, handle disconnects/failures, and implement bounded readiness barriers. All callbacks and completions must reach Unity's main thread. The adapter must not count a failed or disconnected player as ready silently. Constructing a ticket locally is not proof of authority.

No networking framework is selected or installed by this package. Tests using fake adapters prove only orchestration behavior. Concrete framework integration and end-to-end multiplayer validation remain pending.

## Validation before publication

Record the final Unity patch, dependency versions and actual checks used. Required surfaces include real Play ordering/restoration, repeated enable/disable, all intended Enter Play Mode settings, groups/overrides, overlap prevention, readiness, timeouts/draining/retry, zero/positive/disabled screen delay, custom sample cleanup, console/input cooperation, actual rendered UI at supported display sizes, and relevant player/backends.

The Editor suite completed 139 cases: 138 passed and one symbolic-link case was skipped for Windows error 1314. The updated handler passed 24 Editor runtime checks. A non-development Windows IL2CPP build with High stripping completed with zero errors or warnings, and the player passed 24 checks. The sample's 24 creation/Undo/Redo checks were also rechecked successfully. These results complement the preservation matrix above; they do not prove every display environment or concrete multiplayer integration.

This source candidate requires God 0.38.3 or later and is not yet published. Catalogue publication does not upgrade an existing Unity project automatically. Concrete networking adapters and end-to-end multiplayer validation remain game-owned. See [current candidate evidence](AIUsabilityValidation.json) for pending validation and [historical Authoring Validation](AuthoringValidation.md) for its original scope and remaining physical/rendered acceptance.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.sceneloading",
  "packageVersion": "0.7.4",
  "dependencies": {
    "com.geurts.gameforge.god": "0.38.3",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
