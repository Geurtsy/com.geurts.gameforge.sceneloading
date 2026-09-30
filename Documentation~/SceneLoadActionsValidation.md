# Scene Load Action and Loading Presentation validation — 0.4.0 candidate

Validated on Windows with Unity **6000.6.3f1**, using an isolated project. The user's open Unity project, scenes, installed packages and settings were preserved.

## Git-installed sources

- Scene Loading 0.4.0 candidate: `fdcd293b9f4308b07e0e4a86bfb2e3865f7bf212`.
- God 0.23.0: `7bef99108878edf60699698c5d86e5249af0ef93`.
- UI Foundations 0.9.0: `f8c8c19878eef8a7bb6afcc7be5c29985b082884`.
- Input System 1.20.0 and Unity Test Framework 1.8.0. Separately licensed Odin Inspector and Quantum Console were copied into the disposable fixture; they are not included in this repository.

The action/profile implementation and native MonoImporter metadata in this Git candidate were actually imported and compiled by Unity. No local package source override was used. Later validation-tool/documentation edits do not change the tested runtime or Editor package sources.

## Automated results

- **EditMode: 130 total, 129 passed, zero failed, one skipped.** Windows denied creation of the existing symbolic-link fixture with error 1314. The new action/profile tests all passed: destination and presentation copying, active-scene intent, silent actions, outside-Play rejection, unchanged JSON shape, explicit presentation precedence, accepted-request/retry snapshots and pre-unload validation.
- **Native Editor Play: 20/20 checks passed** through the production bootstrap/startup handler and real Unity scenes. The fixture saves a persistent `UiAction` callback targeting `SceneLoadAction.Invoke`, reloads the UI asset and invokes that callback.
- **Windows x64 player: 20/20 checks passed** in the resulting non-development IL2CPP player with High managed stripping. The native build log reports `Build Finished, Result: Success`. The saved UI callback, asset fields and direct extension references survived the build and stripping.

Both native runs verify bootstrap retention, replacement/additive/unload modes, active-scene intent, rejection of overlapping requests, direct custom transition/loading-screen/input assets outside Resources, real progress reporting, lease disposal, extension release, fresh operation-owned instances and unchanged source templates/configuration. Deliberately invalid Resources keys prove direct-reference precedence.

Results: [Editor Play](Validation/SceneActionsEditor.json), [Windows player](Validation/SceneActionsPlayer.json).

Existing third-party Quantum Console deprecation/analyzer warnings and Unity fixture diagnostics are not reported as first-party compile failures. The disposable default-camera scenes also produce multiple-AudioListener warnings while loaded additively; no game audio behavior is claimed.

The initial native fixture selected the additive scene as active, then incorrectly expected unloading it to preserve the previous active scene. The final fixture explicitly leaves the additive load inactive. This corrects the fixture's stated intent; no production scene behavior was changed to satisfy it.

## Authoring surface and remaining publication gate

The two asset inspectors reuse God's `ForgeThemedEditor` and preserve Odin's native serialized fields, scene-file pickers and conditional controls. Runtime assemblies have no Editor/theme dependency. Native asset creation, serialization, reload and persistent UnityEvent references were exercised.

**Rendered inspector review remains unverified.** Batch Game-view capture cannot provide these Editor inspector images in this environment. A background capture experiment produced no screenshot; it is not visual evidence. Normal/narrow layout, scrolling, floating/docked behavior, pointer/keyboard focus, light skin and high display scaling are not claimed to have passed. Publication must retain this acceptance gate until the actual inspectors are reviewed through an authorized native check.

This candidate is not a published or installed 0.4.0 release. Complete inspector acceptance, merge current remote main, publish an immutable higher-version Git release, update the authoritative catalogue and report those states separately. The user manages consumer installation through God/Unity Package Manager.

## Repeating the native functional checks

Create a disposable Unity 6000.6.3f1 project with the Git sources above, required Unity modules, and separately licensed Odin/Quantum Console. Add `SCENE_ACTION_VALIDATION_ONLY.txt` at its project root. Copy `Tools~/Validation` into `Assets/_Project/Testing/SceneActions` retaining its `Editor` subfolder. Never run these fixture methods in a live project: they author their own generated scenes/assets and validation settings.

- Editor: run `-batchmode -projectPath <fixture> -executeMethod SceneActionSetup.RunEditor -actionReport <result.json> -logFile <log>`.
- Build: run `-batchmode -projectPath <fixture> -executeMethod SceneActionSetup.Build -actionBuild <SceneAction.exe> -logFile <log>`. The method selects Standalone Windows x64, IL2CPP, High stripping and the fixture's exact scene list.
- Player: run the built executable with `-batchmode -actionReport <result.json> -logFile <log>`.

The setup requires the isolated marker, authors assets through Unity's supported serialization APIs and supplies intentionally missing Resources keys with real direct template references. Evidence and licensed fixture dependencies remain outside the published package.
