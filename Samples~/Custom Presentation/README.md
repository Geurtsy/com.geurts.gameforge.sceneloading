# Custom Presentation sample

This sample extends Scene Loading and Bootstrap through its public asset contracts. It includes an actual animated **UI particle burst**, a custom loading screen that consumes actual stage/progress snapshots, and a cancellable readiness demonstration. It does not require changes to the brick, a world camera, textures, another console, or another EventSystem.

## Import and configure

1. Import **Custom Presentation** from this package's Samples section in Unity Package Manager. Keep its Runtime and Editor assembly folders together. God, Scene Loading and Bootstrap, licensed Odin Inspector, and Quantum Console must already be installed.
2. Choose **Tools > Geurts Game Forge > Scene Loading Samples > Create Presentation Assets**. The explicit action creates two assets under Assets/_Project/Settings/Resources/GeurtsSceneLoadingSamples/. Existing assets are preserved; repeated runs create unique names. Created objects support native Undo. Unity may retain empty .asset containers and folders on disk after undoing object creation.
3. Select an asset to inspect its grouped Odin configuration. The brick's shared themed inspectors apply automatically to these derived asset types.
4. Open **Tools > Geurts Game Forge > Scene Loading and Bootstrap**. In project presentation defaults, or the destination main scene's override, set **Transition** to CUSTOM and **Custom Transition Resource** to the exact key reported by the setup action. On first creation this is GeurtsSceneLoadingSamples/ParticleBurst.
5. Enable the loading screen and set **Custom Loading Screen Resource** to its reported key; initially GeurtsSceneLoadingSamples/StageCard. The key is relative to a Resources folder, without .asset. If assets already existed, use the newly reported names rather than these first-run examples.
6. Save settings. The setup action does not edit settings, open scenes, Build Profiles, or existing user assets.

Use a normal replacement request with presentation enabled to exercise the transition. Background additive and unload requests remain silent by default. The destination group's main scene selects its presentation override.

## Particle burst transition

ParticleBurstTransition derives from SceneTransitionAsset. Cover gathers UI particles while an opaque background covers outgoing scenes; reveal expands them after scene setup and shared-player readiness complete. The sample owns one child inside the supplied operation layer and removes only that child in Release.

These particles are animated UI Toolkit elements, not a Unity ParticleSystem, VFX Graph, or world-space simulation. The bounded particle count avoids creating a camera or renderer per operation. Duration uses unscaled time, accepts zero for immediate completion, and observes cancellation every frame. The cover color always uses full alpha so an outgoing scene can unload safely.

The service instantiates the asset per operation, keeping simultaneous uses of the source asset from sharing mutable visual state. Never place operation state in a static field or modify the original source asset at runtime.

## Custom screen and truthful progress

StageCardLoadingScreen derives from SceneLoadingScreenAsset. It receives the same SceneLoadProgress as the built-in screen, including the current stage, scene path/index/count, message and nullable measured fraction. Its bar is explicitly labelled **Current scene operation**; it is not a percentage for the entire scene group or total waiting time.

When no measured fraction exists, the bar is hidden and the real stage message remains visible. Setup and player-readiness waits do not receive invented percentages. Screen delay and the separate enabled switch remain controlled by the brick: zero delay means immediate display; a quick operation with a positive delay should finish without showing a screen.

The custom card uses destination loading-bar color and placement. Its outer backdrop comes from the destination's presentation settings. Its own card and text colors can be customized on the asset. The view does not capture gameplay input; input blocking remains the configured loader hook.

## Readiness integration

Manually add **Readiness Delay Example** to an active object in a destination scene when you want to observe the waiting stage. This is a clearly labelled demonstration timer, not a save loader, player spawner or networking adapter. Its live Odin state shows registration, waiting, completion or cancellation.

The base SceneReadinessBehaviour registers the component with the loader when enabled. PrepareAsync is awaited before reveal. The example links the operation token with the component lifetime, so unloading or disabling its owner ends the work. A zero-second setting completes immediately; a scene without readiness components needs no special marker and proceeds automatically.

For real integration, derive your own component from SceneReadinessBehaviour and replace the timer with your actual asynchronous setup. Honor cancellation, release subscriptions, and propagate failures. Do not start the same setup independently from both Start and PrepareAsync. Readiness delays reveal; it does not prevent destination components' ordinary Awake from running when Unity activates that destination.

## Validation and boundaries

Exercise repeated replacement, zero-duration transition, positive/zero/disabled screen delay, timeout, stop and retry in the consuming project. Check that particle elements disappear after cancellation, no screen flashes during quick loads, and console/recovery controls remain usable. Inspect appearance at the project's supported aspect ratios and UI scaling.

No prefab, scene or Resources asset is imported automatically beyond this sample's source. Setup creates assets only when explicitly selected. The source examples require normal Unity compilation; compiling them alone does not prove their rendered appearance, player/backend compatibility, or network integration.
