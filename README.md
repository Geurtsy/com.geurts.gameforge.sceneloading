# Geurts Game Forge Scene Loading and Bootstrap

**Package:** com.geurts.gameforge.sceneloading

**Version:** 0.1.0 — **UNRELEASED**

**Target:** Unity 6.3 LTS (6000.3)

This reusable brick retains the bootstrap scene while replacing or adding gameplay scenes. It coordinates destination groups, local transitions and loading screens, scene readiness, gameplay input ownership, timeout/draining/recovery, and framework-independent shared-scene orchestration.

God owns discovery, lifecycle, settings and optional cooperation contracts. This package requires the coordinated **God 0.10.0 source change**, which is also unpublished; no release source or registry availability is claimed. Odin Inspector and Quantum Console must be installed separately through their licensed distributions. Input System 1.20.0 is declared in the package manifest. Diagnostics is optional: logging uses God's ForgeLog facade and its Unity fallback.

## Begin here

Read [Getting Started](Documentation~/GettingStarted.md) for installation boundaries, authoring, exact runtime APIs, recovery, extensions and multiplayer adapter obligations. The [Custom Presentation sample](Samples~/Custom%20Presentation/README.md) contains a working UI particle-burst transition, a custom screen using the same real progress data, and a cancellable readiness demonstration.

Open **Tools > Geurts Game Forge > Scene Loading and Bootstrap** to author retained settings and validate the bootstrap and selected Build Profile. The window does not automatically rewrite scenes or profiles. A destination contains one or more scene paths and exactly one designated main scene; that main scene selects the active scene and presentation override.

Replacement unloads outgoing gameplay scenes before loading new scenes, reducing peak memory. Scenes retained by the destination remain loaded. Bootstrap is excluded from gameplay targets. Additive loads and individual unloads are silent by default.

## Current implementation and release gates

Runtime orchestration, authoring, custom presentation contracts, sample source and focused tests are present. The package and required God update have not been published, merged or installed into a user's live project by this change.

**Pending integration:** production bootstrap-first Editor Play handling still requires completion and review of temporary-copy scene identity behavior. The validation experiment proves native restoration of dirty saved scenes, an untitled active scene and an unloaded scene entry across all four tested Enter Play Mode option combinations; it is not the production handler. Do not assume the toolbar Play workflow has been integrated merely because that experiment passes.

**Validated development checkpoint:** 100 distinct Unity Editor cases passed, plus 24 real runtime checks in Editor and a Windows IL2CPP player with High stripping. The imported sample passed 24 creation/Undo/Redo checks; its rendered transition, loading screen and recovery UI were inspected off-screen. An earlier Windows Mono player passed 21 checks. These results cover the implemented runtime and authoring surfaces; final integrated validation must follow production Editor Play handling.

**Multiplayer boundary:** the package supplies testable orchestration and God-owned cooperation contracts. It supplies no transport, authentication, concrete networking adapter or end-to-end multiplayer validation. The game must select its networking framework before those remaining parts can be implemented and tested.

See [CHANGELOG](CHANGELOG.md) for the unreleased change scope.
