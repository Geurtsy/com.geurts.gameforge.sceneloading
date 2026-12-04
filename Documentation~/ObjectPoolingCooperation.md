# Optional Object Pooling cooperation — Scene Loading 0.7.18
Requires God 0.38.3 and uses its neutral pool cooperation contract. Object Pooling remains optional. Existing destinations, logical scene-path mapping, readiness hooks, bootstrap preservation and input ownership remain intact.

## Help with blocking pool preparation

Enable blocking preparation on the scene-owned pool declaration when the destination must wait before reveal. For example, a gameplay scene can prepare its required enemy pool before entry. Verify the pool provider is active and the definition is valid if readiness fails. Retry the destination after the failure is corrected.

`SceneReadinessRegistry.PrepareAsync` discovers active God `IForgePoolScenePreparation` declarations in the loaded scene. It awaits those requesting blocking preparation in scene traversal order after the registered hooks finish. Traversal buffers are returned before asynchronously preparing the snapshot of declarations. Missing/disabled pooling, cancellation or a failed result cannot become successful readiness. This inspection occurs even when no pooling capability exists, so required declarations do not silently disappear.

`UnitySceneBackend.UnloadAsync` resolves the optional God capability and calls `PrepareForSceneUnload` before starting native unload. A failed pre-unload rejects the operation. When unload fails/cancels, `ReopenSceneScope` is permitted only after the native operation has settled and the scene remains valid/loaded. Running native work keeps admission closed. A reopened scope uses fresh pool identity; prior leases remain invalid.

Without a pooling provider and without required declarations, existing scene behavior is unchanged. Raw calls to `SceneManager.UnloadSceneAsync` bypass this cooperative path; native destruction fallback cannot promise reuse of already-destroyed objects.

The historical isolated Object Pooling fixture exercised real required readiness and the native backend unload, all four Enter Play Mode reload configurations, and this package's existing Editor regression suite. No live project scene/profile/settings or package pins are changed. Follow the Object Pooling `Documentation~/Validation.md` reproduction steps; the packages resolve the published God 0.20.0 Git source and matching Git candidate commits.

## Historical release verification

Git-installed Scene Loading 0.2.1 at 51f69d26f3b3682546a5dd22f28e95e0e6d568c1 was included in the fresh God 0.38.3 + Pooling 0.2.1 fixture: 179 Editor tests passed, none failed, one existing symbolic-link case was skipped for missing Windows privilege. All four reload configurations passed real readiness/unload behavior. Windows x64 Mono development/Low passed 61 probe checks; IL2CPP nondevelopment/High passed 60 functional checks with no allocation claim. Both builds had zero errors/warnings and both players exited 0. This record does not certify new native Editor visuals; this cooperation changes no Editor layout.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.sceneloading",
  "packageVersion": "0.7.18",
  "dependencies": {
    "com.geurts.gameforge.god": "0.38.3",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
