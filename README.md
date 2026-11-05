# Geurts Game Forge Scene Loading and Bootstrap

See [release capabilities and supported AI usage](Documentation~/AIUsability.md) for operation inputs and [this release validation](Documentation~/AIUsabilityValidation.json) for tested scope. Older fixture counts below are historical evidence and do not certify this release.

This release requires **God 0.38.3**. Optional peer integrations retain their existing boundaries.

**Package:** com.geurts.gameforge.sceneloading

**Version:** 0.7.5

Unpublished source candidate. Current source-matched validation passed: three owner assemblies compiled unfiltered at level 4 with no suppressions, and 141 owner/native recipe cases passed; see [the release evidence record](Documentation~/AIUsabilityValidation.json); [0.7.4 evidence](Documentation~/History/AIUsabilityValidation-0.7.4.json) retains its original source and scope. Keep consumers on the published catalogue pin until validation and publication complete.

This compilation correction selects Enumerable explicitly at existing LINQ sites and explicitly initializes four serialized optional references to their existing null defaults. It avoids unrelated Immutable overload binding without changing scene lifetime, references, API compatibility profile or warning policy. Require fresh unfiltered level-4/warnings-as-errors compilation and affected owner/native recipe tests.

**Target:** Unity 6000.6.3f1

This reusable brick retains the bootstrap scene while replacing or adding gameplay scenes. It coordinates destination groups, local transitions and loading screens, scene readiness, gameplay input ownership, timeout/draining/recovery, and framework-independent shared-scene orchestration.

God owns discovery, lifecycle, settings and optional cooperation contracts. This package requires **God 0.38.3 or later** for cached authoring findings and nested collapsible sections alongside ordinary bootstrap-owned hosts, shared Editor sizing, scene cooperation and input ownership. Odin Inspector and Quantum Console must be installed separately through their licensed distributions. Input System 1.20.0 is declared in the package manifest. Diagnostics is optional: logging uses God's optional capture facade without Unity mirroring or fallback.

The runtime host remains in the ordinary loaded bootstrap scene. Start from the configured retained bootstrap with an enabled Forge Bootstrap; the active content scene never becomes the owner of application-wide work. Stop still drains already-started native operations before releasing its root. Existing scene/catalogue identities are preserved. Earlier isolated native Editor and Windows Mono/IL2CPP checks are historical; see [their scoped validation report](Documentation~/BootstrapOwnershipValidation.md). They do not validate this candidate.

## Standalone source repository

The package source is maintained in [Geurtsy/com.geurts.gameforge.sceneloading](https://github.com/Geurtsy/com.geurts.gameforge.sceneloading). The Unity package is at the repository root, with its original package identity, assembly names and asset GUIDs preserved. No `?path=` suffix is needed.

Install or update God first, then install Scene Loading and Bootstrap through Game Forge God's refreshed catalogue. For manual Unity Package Manager installation, use the Git sources documented in [Getting Started](Documentation~/GettingStarted.md#dependencies-and-installation-boundary). These private repositories require GitHub access. Publishing a release or refreshing the catalogue does not itself change the packages installed in a Unity project.

The first two commits preserve the package history extracted from `Packages/com.geurts.gameforge.sceneloading` in the GeurtsGameForge implementation at `91015c9820e540b09ad2d3e52229e0631c40803b`. Package tests, documentation and samples are included. The integration project's validation tools and detailed evidence remain with that implementation; the verified results are summarized below.

## Begin here

For a **later scene change from a menu button**, create a **Scene Load Action** asset and an optional **Loading Presentation** asset from **Create > Geurts Game Forge > Scene Loading**. The action selects its scene/group and operation; the presentation selects fade/custom effects, loading screen and input policy. In UI Foundations, add the Scene Load Action asset to a `UiAction`'s **Game callbacks**, select `SceneLoadAction.Invoke`, and assign that UiAction to the button's **Invoke Action** binding. No scene listener or code is needed. See the [step-by-step asset workflow](Documentation~/GettingStarted.md#load-another-scene-from-ui-foundations).

Read [Getting Started](Documentation~/GettingStarted.md) for installation boundaries, authoring, exact runtime APIs, recovery, extensions and multiplayer adapter obligations. The [Custom Presentation sample](Samples~/Custom%20Presentation/README.md) contains a working UI particle-burst transition, a custom screen using the same real progress data, and a cancellable readiness demonstration.

Open **Tools > Geurts Game Forge > Scene Loading and Bootstrap** to author retained settings and validate the bootstrap and selected Build Profile. The window does not automatically rewrite scenes or profiles. A destination contains one or more scene paths and exactly one designated main scene; that main scene selects the active scene and presentation override.

Settings, actions and presentations use boxed collapsible sections. Their closed headers show the highest applicable finding with severity text and an icon; expanding shows the selected object's field and correction. Checks run against actual selected values, scenes, resources, saved project defaults and the active Build Profile, and refresh after edits, Undo, selection and relevant context changes. Save, Reload, Validate and operation results stay outside collapsed settings. Ordinary invalid drafts explain the issue inline without adding Console entries. Custom extension behavior remains explicitly **Not checked** until the game supplies its own validation.

New action and presentation assets suggest `DATA_SceneLoading_SceneLoadAction` and `DATA_SceneLoading_LoadingPresentation`. Existing filenames, GUIDs, serialized fields and destination identifiers remain supported. See [the authoring validation record](Documentation~/AuthoringValidation.md) for scoped evidence and remaining acceptance.

New windows prefer 1000 Ã— 760, reduced to fit the main Unity Editor where space permits, subject to a 560 Ã— 440 minimum. Already-open windows keep their size, docking and authoring drafts; windows remain resizable.

Settings reserve a wider label column so full field names remain readable, including nested presentation overrides.

Use the browse button beside a scene field to select a `.unity` file. The picker filters to scenes and fills in the project-relative path, including the extension. This is available for bootstrap, each destination scene, the main scene and presentation overrides. Existing saved paths and manual editing remain supported.

Replacement unloads outgoing gameplay scenes before loading new scenes, reducing peak memory. Scenes retained by the destination remain loaded. Bootstrap is excluded from gameplay targets. Additive loads and individual unloads are silent by default.

With the brick enabled, Editor Play enters bootstrap first, waits for its readiness, then loads the previously loaded gameplay scenes and restores their relative order and active scene. Only dirty or untitled loaded scenes receive temporary Play copies; clean saved scenes keep their normal paths. Unloaded Editor entries remain metadata and are excluded from gameplay loading and runtime hierarchy placeholders. Unity restores the exact original loaded/unloaded Edit Mode arrangement on exit. Opening only bootstrap stays bootstrap-only and does not use the built-player starting destination. With the brick disabled, the Editor handler leaves normal Play and God's existing startup behavior in place.

The [Editor Play guide](Documentation~/GettingStarted.md#editor-play-and-unsaved-work) explains temporary scene identity, path mapping, cross-scene reference rejection and preservation of modified generated copies.

## Validation and remaining limits

The [0.4.0 action/presentation validation record](Documentation~/SceneLoadActionsValidation.md) records 129 passing EditMode tests (one existing Windows symlink skip), 21/21 native Editor Play checks, 21/21 Windows IL2CPP High-stripping player checks and rendered normal/narrow/docked inspector review. Light skin, high display scaling and physical file-dialog/input interactions remain unverified. The live consumer has not been updated.

Version 0.1.1 published the standalone package with God 0.10.0 support. Version 0.1.2 adds scene-filtered Odin file pickers to the existing path fields without changing their saved format or scene-loading behavior. The following runtime and preservation validation was performed on the 0.1.0 implementation before extraction; it is historical evidence, not a new runtime test run for 0.1.2.

The [0.1.2 authoring validation record](Documentation~/ScenePickerValidation.md) describes the focused Unity checks and their limits.

The [0.1.4 label layout validation](Documentation~/LabelLayoutValidation.md) records the focused authoring checks and rendered review at normal and minimum window widths.

**Editor preservation validated:** the production handler passed all 39 cases: repeated sessions across all four Enter Play Mode reload combinations, absent/open/dirty/active bootstrap states, bootstrap-only Play, disabled behavior, canceled entry and stopping during bootstrap readiness. Checks covered strict bootstrap-first callbacks, original file hashes and timestamps, unsaved values and references, active-scene intent, exact Edit Mode loaded/unloaded arrangement and owned-copy cleanup. Each mixed fixture contained one untitled scene; multiple simultaneous untitled scenes were not tested because the selected native authoring APIs rejected constructing that setup.

**Other validation:** the Editor suite completed 139 cases: 138 passed and one symbolic-link case was skipped because Windows denied creation (error 1314). The updated handler passed 24 runtime checks in Editor. A non-development Windows IL2CPP build with High stripping completed with zero errors or warnings, and its player passed 24 checks. The sample's 24 creation/Undo/Redo checks were rechecked successfully; earlier validation included off-screen presentation inspection and 21 Windows Mono player checks. These are scoped development results, not end-to-end multiplayer validation.

**Multiplayer boundary:** the package supplies testable orchestration and God-owned cooperation contracts. It supplies no transport, authentication, concrete networking adapter or end-to-end multiplayer validation. The game must select its networking framework before those remaining parts can be implemented and tested.

See [CHANGELOG](CHANGELOG.md) for release history.

## Optional pool preparation and unload

Required active IForgePoolScenePreparation declarations are awaited before readiness completes, including a visible failure when the pooling provider is unavailable. UnitySceneBackend closes pool admission before native unload; a settled failed unload can reopen a fresh scope. The cooperation uses God contracts only and adds no Object Pooling assembly or package dependency. See Documentation~/ObjectPoolingCooperation.md. All package installations use immutable Git sources.

## Help: lifecycle failure inspection

God 0.35.0 supplies optional capture without a Unity logging fallback. Inspect SceneReadinessBehaviour.CancellationFailure and SceneLoadingPresentation.CleanupFailure when callbacks or presentation cleanup fail. For example, correct a throwing readiness cancellation callback, re-enable its owner and retry through the normal recovery controls. Remaining cleanup still runs; recovery shows a presentation cleanup failure inline. No automatic retry or scene mutation is introduced.

See [integrated setup and current validation](Documentation~/IntegratedSetup.md) for the compatible cohort and manual update route.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.sceneloading",
  "packageVersion": "0.7.5",
  "dependencies": {
    "com.geurts.gameforge.god": "0.38.3",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

Use [practical game integration](Documentation~/GameIntegration.md) for setup, use, failure handling and cleanup.
