# Optional Object Pooling cooperation — Scene Loading 0.2.0

Requires God 0.16.0; no Object Pooling assembly or package reference is introduced. Existing destinations, logical scene-path mapping, readiness hooks, bootstrap preservation and input ownership remain intact.

`SceneReadinessRegistry.PrepareAsync` discovers active God `IForgePoolScenePreparation` declarations in the loaded scene. It awaits those requesting blocking preparation before readiness completes. Missing/disabled pooling, cancellation or a failed result cannot become successful readiness. This inspection occurs even when no pooling capability exists, so required declarations do not silently disappear.

`UnitySceneBackend.UnloadAsync` resolves the optional God capability and calls `PrepareForSceneUnload` before starting native unload. A failed pre-unload rejects the operation. When unload fails/cancels, `ReopenSceneScope` is permitted only after the native operation has settled and the scene remains valid/loaded. Running native work keeps admission closed. A reopened scope uses fresh pool identity; prior leases remain invalid.

Without a pooling provider and without required declarations, existing scene behavior is unchanged. Raw calls to `SceneManager.UnloadSceneAsync` bypass this cooperative path; native destruction fallback cannot promise reuse of already-destroyed objects.

The isolated Object Pooling fixture exercises real required readiness and the native backend unload, all four Enter Play Mode reload configurations, and this package's existing Editor regression suite. No live project scene/profile/settings or package pins are changed. Follow the Object Pooling `Documentation~/Validation.md` reproduction steps; the two packages use matching local God source until an authorized publication workflow completes.
