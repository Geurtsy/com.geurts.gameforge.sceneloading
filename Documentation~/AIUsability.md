# AI usability in Geurts Game Forge Scene Loading and Bootstrap

Release 0.7.0. `ForgeCapabilities.json` is this release's machine-readable declaration. Read installed package metadata and discovered owner providers separately; declaration alone never proves readiness. Planned features remain unavailable. Consumers update manually from Git.

Use `ForgeOperations.Discover(packageId)` for supported operations, `Inspect(request)` for read-only admission, and `Execute(request)` or awaited `ExecuteAsync(request)` for an explicitly requested action. Existing owner APIs remain supported. Mutations retain owner lifecycle/preflight and required confirmation; draft payloads are explicit owner types. Outcomes distinguish success, cancellation, failure, partial completion, blocked and unavailable. Verification is separate.

`ForgeProjectReport.Capture()` in God reads owned assets and loaded scenes. Pass an explicit target collection to restrict scope. It never opens other scenes, runs deep checks, repairs assets or reads game-design files. Object/property identity remains unknown when it cannot be resolved. Metadata/owner-running observations do not certify runtime behavior.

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
    public static ForgeOperationResult Inspect(Object selected)
    {
        var request = new ForgeOperationRequest("com.geurts.gameforge.sceneloading", "inspect_sources", new[] { selected });
        return ForgeOperations.Inspect(request);
    }
}
```

## Release validation

Run `Tools~/Validate-Release.ps1 -RequireUnityEvidence` before publication. The check rejects stale identity/version/dependencies, unsupported operation claims, unclassified documentation, broken local links and source fingerprints that do not match Unity evidence. `ReleaseDocumentation.json` identifies current guides and historical records. See `AIUsabilityValidation.json` for actual results and limits; a plan is not validation evidence.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.sceneloading",
  "packageVersion": "0.7.1",
  "dependencies": {
    "com.geurts.gameforge.god": "0.35.0",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

Continue to the [checked practical integration](GameIntegration.md) when implementing game behavior; source inspection alone is not a successful integration.
