# Scene Loading and Bootstrap: Getting Started

**Version 0.1.0 — Unreleased**

This guide describes package-specific implementation. It does not replace the authoritative Geurts documentation or define game-specific destinations, menus, saves or networking choices.

## Dependencies and installation boundary

Use Unity 6.3 LTS. Development checks for this change use Unity 6000.3.24f1. Install licensed Odin Inspector and Quantum Console separately; their assets are not redistributed with this package.

The manifest requires com.geurts.gameforge.god 0.10.0 and com.unity.inputsystem 1.20.0. God 0.10.0 is the coordinated unpublished source change containing scene cooperation and shared input-suspension contracts. A currently installed earlier God package does not satisfy these APIs. In an explicitly selected development project, use Unity Package Manager's supported local-package workflow for the coordinated God source and this package. There is no published Scene Loading source URL to install yet.

Diagnostics is not a package dependency. The same ForgeLog calls route through an available Diagnostics provider and fall back to Unity when it is absent, disabled or stopped. Quantum Console commands use God's audience classification; Diagnostics' execution policy still applies.

## Configure bootstrap and destinations

1. Use the existing Build Forge setup to establish the project bootstrap scene, or retain an existing correctly configured bootstrap. The default path is Assets/_Project/Scenes/Boot/SCN_BigBang.unity. It must contain God's ForgeBootstrap component.
2. Open **Tools > Geurts Game Forge > Scene Loading and Bootstrap**.
3. Set the bootstrap path, an optional built-player starting destination, an optional safe recovery destination, and the whole-operation timeout. Default timeout is 45 seconds.
4. Add destinations. Each needs a unique ID, nonempty scene-path list, and one main scene that occurs in that list. Use full Assets/ or Packages/ paths ending in .unity, with forward slashes. Exclude bootstrap and duplicates.
5. Set project presentation defaults. If needed, add one complete override for a destination's main scene. An override replaces the complete presentation object; it is not a field-by-field merge. Other scenes in the group do not compete for separate transitions.
6. Save settings and run **Validate setup**. Enable bootstrap first and all required destination scenes in the selected Build Profile yourself when validation identifies missing entries. Validation does not modify profiles or scenes.

God's per-brick JSON store owns settings at ProjectSettings/GeurtsGameForge/com.geurts.gameforge.sceneloading.json. God exports project defaults for players; player overrides use God's normal persistent settings location. Editor authoring changes apply on the next Play session. Disabling retains the package settings and stops its functionality.

God's ForgeBootstrap first offers startup to the optional IForgeSceneStartup capability. A running Scene Loading provider claims its configured bootstrap and performs setup/startup exactly once. With the brick absent, disabled or stopped, God retains its existing configured initial-scene behavior. This package does not start another God registry, console or diagnostics service.

The built-player starting destination may be any authored single scene or group. An empty selection retains bootstrap without forcing a game-specific main menu.

## Pending: production Editor Play integration

The approved Editor workflow requires bootstrap to load first, then the previously open scenes, with the original active scene restored both during Play and after stopping. Dirty and untitled work must remain unchanged.

The isolated experiment uses SaveScene with saveAsCopy enabled to create temporary Play assets, then playModeStartScene to enter bootstrap and load those copies only after readiness. On Unity 6000.3.24f1, two sessions each passed with Enter Play Mode options 1, 0, 3 and 2. It verified dirty saved values, untitled values, same-scene references, inactive roots, an unloaded scene entry, active intent and original scene-file hashes. No native save prompt appeared in that batch-mode experiment.

This evidence is for the experiment, not a completed production Editor handler. Copies have different runtime scene paths and asset identities; the service has logical/runtime mapping hooks, but arbitrary project code and third-party systems reading Unity Scene.path or scene GUIDs directly require consideration. Production handling, cleanup, visible explanation and final integrated validation remain pending. The implementation must not silently change Enter Play Mode settings or promise that static assembly initialization is ordered by scene loading.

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

Replacement keeps destination scenes already present, unloads other gameplay scenes first, then loads missing destinations additively. Bootstrap is never removed by the service. This intentionally trades continuity of outgoing gameplay for lower peak memory; there is no rollback copy of the outgoing world.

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

The package and God companion change remain unreleased until their final integrated checks and version/source metadata are complete. Static compilation, isolated orchestration tests and the separate Editor ordering experiment must not be described as full player, visual or multiplayer validation.
