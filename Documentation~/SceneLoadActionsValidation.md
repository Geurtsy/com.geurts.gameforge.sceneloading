# Scene Load Action and Loading Presentation validation — 0.4.0

Validated on Windows with Unity **6000.6.3f1**, using an isolated project. The user's open Unity project, scenes, installed packages and settings were preserved.

## Git-installed sources

- Scene Loading 0.4.0 runtime candidate: `384cb8f6328bddb8d89f905935e1ec228c44bff1`. Final inspector compilation/render review: `d097ae769e80508f36c718e5308fd0d9c6b13291`.
- God 0.23.0: `7bef99108878edf60699698c5d86e5249af0ef93`.
- UI Foundations 0.9.0: `f8c8c19878eef8a7bb6afcc7be5c29985b082884`.
- Input System 1.20.0 and Unity Test Framework 1.8.0. Separately licensed Odin Inspector and Quantum Console were copied into the disposable fixture; they are not included in this repository.

The action/profile implementation and native MonoImporter metadata in these Git candidates were actually imported and compiled by Unity. No local package source override was used. The only product-code differences after the runtime run are two Odin label-width annotations, reduced from 250 to 230 to retain controls in small docked inspectors; that final source compiled and rendered successfully. Later validation-tool/documentation edits do not change product code.

## Automated results

- **EditMode: 130 total, 129 passed, zero failed, one skipped.** Windows denied creation of the existing symbolic-link fixture with error 1314. The new action/profile tests all passed: destination and presentation copying, active-scene intent, silent actions, outside-Play rejection, unchanged JSON shape, explicit presentation precedence, accepted-request/retry snapshots and pre-unload validation.
- **Native Editor Play: 21/21 checks passed** through the production bootstrap/startup handler and real Unity scenes. The fixture saves a persistent `UiAction` callback targeting `SceneLoadAction.Invoke`, reloads the UI asset and invokes that callback. Invalid newly authored IDs are rejected before scene changes.
- **Windows x64 player: 21/21 checks passed** in the resulting non-development IL2CPP player with High managed stripping. Unity's saved build report records success, zero errors and three informational warnings about splitting large TextMeshPro methods into separate C++ files. The saved UI callback, asset fields and direct extension references survived the build and stripping.

Both native runs verify bootstrap retention, replacement/additive/unload modes, active-scene intent, rejection of overlapping requests, direct custom transition/loading-screen/input assets outside Resources, real progress reporting, lease disposal, extension release, fresh operation-owned instances and unchanged source templates/configuration. Deliberately invalid Resources keys prove direct-reference precedence.

Results: [Editor Play](Validation/SceneActionsEditor.json), [Windows player](Validation/SceneActionsPlayer.json).

Existing third-party Quantum Console deprecation/analyzer warnings and Unity fixture diagnostics are not reported as first-party compile failures. The disposable default-camera scenes also produce multiple-AudioListener warnings while loaded additively; no game audio behavior is claimed.

The initial native fixture selected the additive scene as active, then incorrectly expected unloading it to preserve the previous active scene. The final fixture explicitly leaves the additive load inactive. This corrects the fixture's stated intent; no production scene behavior was changed to satisfy it.

## Authoring surface and rendered review

The two asset inspectors reuse God's `ForgeThemedEditor` and preserve Odin's native serialized fields, scene-file pickers and conditional controls. Runtime assemblies have no Editor/theme dependency. Native asset creation, serialization, reload and persistent UnityEvent references were exercised.

Following explicit user authorization, the production `Editor.CreateEditor` inspectors were drawn in an isolated native Editor review host and captured with Unity's public `InternalEditorUtility.CaptureEditorWindow` API. Ten captures were visually inspected: normal **680 × 900**, narrow **360 × 900**, shorter **320-pixel-high** scrollable hosts, an actual **docked** host, expanded list controls and the actionable invalid-ID error. Complete labels remain readable, file/reference selectors stay reachable, and vertical/horizontal scroll access retains the content in small hosts. The review caught cramped docked inputs; the final 230-pixel label column corrects that issue while retaining the long labels.

Representative evidence: [action normal](Validation/Action-Normal-Top.png), [action narrow](Validation/Action-Narrow-Top.png), [presentation narrow](Validation/Presentation-Narrow-Top.png), [presentation scrolled](Validation/Presentation-Narrow-Bottom.png), [docked presentation](Validation/Presentation-Docked.png), [invalid-ID explanation](Validation/Action-InvalidId.png), [capture metadata](Validation/Review.json).

The review used Unity's **dark host skin at pixelsPerPoint 1**. Light skin, high display scaling and physical Windows file-dialog/pointer/keyboard interactions were unavailable and are not claimed as passed. Existing native Odin controls remain in use; the fixture exercised focus/foldout/scroll state through Editor APIs. The earlier unsupported Game-view capture attempt produced no screenshot and is not visual evidence.

Source validation and native inspector review are complete. Remote main/tag publication and catalogue verification remain separate delivery records. The user manages consumer installation through God/Unity Package Manager; this validation did not upgrade their live project.

## Repeating the native functional checks

Create a disposable Unity 6000.6.3f1 project with the Git sources above, required Unity modules, and separately licensed Odin/Quantum Console. Add `SCENE_ACTION_VALIDATION_ONLY.txt` at its project root. Copy `Tools~/Validation` into `Assets/_Project/Testing/SceneActions` retaining its `Editor` subfolder. Never run these fixture methods in a live project: they author their own generated scenes/assets and validation settings.

- Editor: run `-batchmode -projectPath <fixture> -executeMethod SceneActionSetup.RunEditor -actionReport <result.json> -logFile <log>`.
- Build: run `-batchmode -projectPath <fixture> -executeMethod SceneActionSetup.Build -actionBuild <SceneAction.exe> -logFile <log>`. The method selects Standalone Windows x64, IL2CPP, High stripping and the fixture's exact scene list.
- Player: run the built executable with `-batchmode -actionReport <result.json> -logFile <log>`.
- Authorized visual review: run `-batchmode -projectPath <fixture> -executeMethod SceneActionSetup.ReviewInspectors -actionInspectorEvidence <folder> -logFile <log>`. This deliberately opens/focuses the isolated review host, requires explicit interactive-test authorization and closes the owning Editor after capture.

The setup requires the isolated marker, authors assets through Unity's supported serialization APIs and supplies intentionally missing Resources keys with real direct template references. Evidence and licensed fixture dependencies remain outside the published package.
