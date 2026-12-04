# AI usability in Geurts Game Forge Scene Loading and Bootstrap

Release 0.7.17 is selected through the authoritative Commandments catalogue. `ForgeCapabilities.json` declares implemented source, not acceptance. Read installed package metadata and discovered owner providers separately; declaration alone never proves readiness. Planned features remain unavailable. Consumers update manually from Git only after publication.

Use `ForgeOperations.Discover(packageId)` for supported operations, `Inspect(request)` for read-only admission, and `Execute(request)` or awaited `ExecuteAsync(request)` for an explicitly requested action. Existing owner APIs remain supported. Mutations retain owner lifecycle/preflight and required confirmation; draft payloads are explicit owner types. Outcomes distinguish success, cancellation, failure, partial completion, blocked and unavailable. Verification is separate.

`ForgeProjectReport.Capture()` in God reads owned assets and loaded scenes. Pass an explicit target collection to restrict scope. It never opens other scenes, runs deep checks, repairs assets or reads game-design files. Object/property identity remains unknown when it cannot be resolved. Metadata/owner-running observations do not certify runtime behavior.

## Read only for the task

After the current Commandments entry and its selected techniques, select the row matching the task. Follow additional links only when that work needs them. Release evidence and history are optional during game integration.

| Task | Minimum package reading |
|---|---|
| Configure bootstrap and destinations | [Read this section](GettingStarted.md) |
| Connect destination flow | [Read this section](GameIntegration.md) |
| Coordinate optional pools | [Read this section](ObjectPoolingCooperation.md) |
| Validate this owner (maintainers) | [Release gate](../Tools~/Validate-Release.ps1) and [recorded evidence](AIUsabilityValidation.json) |

## Supported operations

- `inspect_sources`: Read-only supported owner source rules. No deep/runtime checks.
- `save_settings`: Validate and save an explicit Scene Loading settings draft through the same owner service as the window.

## Operation inputs

Omit `targets` for an owner-wide source inspection. An explicitly empty collection checks no objects. `Inspect` reports admission or source findings; only a separate execution request may change state. Every argument is a string in the request dictionary. Typed payloads remain caller-owned. An inspection result with findings is not a clean-health claim.

| Operation | Explicit input | Dispatch |
|---|---|---|
| `save_settings` | Payload: explicit `SceneLoadingSettings` draft. Runtime changes take effect at the existing next-Play boundary. | Execute |

The [owner adapter](../Editor/SceneLoadingAutomationProvider.cs) defines the supported payload types and delegates to the existing owner services. Check `Status`, `Verification`, `Findings` and actual `Targets`; unknown verification never implies rollback. Read-only project reports do not execute any of these actions.

## Compile-checked example

The source below is copied into the isolated Unity Editor fixture and compiled before release.

<!-- GEURTS-EXAMPLE: Tools~/Examples/AutomationExample.cs -->
```csharp
// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God.Editor;
using UnityEngine;

/// <summary>Supported read-only automation example. Call explicitly from Editor code.</summary>
public static class GeurtsGameForgeSceneLoadingandBootstrapAutomationExample
{
    /// <summary>Returns exact owner source findings for one explicit object, without executing mutations.</summary>
    /// <param name="selected">Caller-supplied Object input selecting the selected for this operation.</param>
    /// <returns>The ForgeOperationResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
    public static ForgeOperationResult Inspect(Object selected)
    {
        var request = new ForgeOperationRequest("com.geurts.gameforge.sceneloading", "inspect_sources", new[] { selected });
        return ForgeOperations.Inspect(request);
    }
}
```

Additive admission preserves no-cheats restrictions on both incoming scenes and retained gameplay. The loader checks the loaded scene inventory only when a configured restriction needs it. Replacement evaluates the incoming group.

## Release validation

Run `Tools~/Validate-Release.ps1 -RequireUnityEvidence` before publication. The check rejects stale identity/version/dependencies, unsupported operation claims, unclassified documentation, broken local links and Git source or compiler and functional results that do not match Unity evidence. `ReleaseDocumentation.json` identifies current guides and historical records. See `AIUsabilityValidation.json` for actual results and limits; a plan is not validation evidence.

This release's evidence includes the native replacement recipe and readiness benchmark, exact source and dependency pins, and strict compiler results. Earlier compiler and 141-case acceptance retain their [original scope](History/AIUsabilityValidation-0.7.6.json).

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.sceneloading",
  "packageVersion": "0.7.17",
  "dependencies": {
    "com.geurts.gameforge.god": "0.38.3",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

## Supported module settings

This release supports God's legacy `{id, enabled, json}` envelope and optional integer `formatVersion: 1` markers in the envelope or object payload. Malformed JSON, wrong identities, unsupported versions and incompatible known field types/values block configuration-dependent use or writes with the exact file and reason. No automatic migration/reset occurs. Supported unknown members are retained; edits to collections containing unknown element fields are blocked when safe identity retention cannot be established. Older packages may discard newer fields, so use the owning newer package for those files.

Supported payload: SceneLoadingSettings: ordinary bootstrap/content paths and authored destination IDs, finite operationTimeoutSeconds from 0.1â€“86400, nonnull destination/override collections and default presentation. Each destination/presentation uses the existing shared validation rules before its operation.

The Editor file is `ProjectSettings/GeurtsGameForge/com.geurts.gameforge.sceneloading.json`; distributed-player overrides stay in their separate persistent-data directory. For manual repair, stop the affected module and close Unity, inspect only this owner's file and the fields above, optionally preserve your own copy outside the managed directory, then repair supported values or deliberately remove that exact file to request defaults. Removing it loses only this module's configuration. Reopen Unity and verify the module before enabling/saving. Other module files and gameplay saves are unaffected.

Continue to the [checked practical integration](GameIntegration.md) when implementing game behavior; source inspection alone is not a successful integration.
