# Practical game integration

Select the latest compatible released package and its exact immutable Git source from the [current Commandments catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsBrickCatalogue.json). Install through God or Unity Package Manager, then verify resolved package versions and compilation. Catalogue refresh alone does not install packages. Dependency versions below are minimum requirements, not current installation recommendations.

## Configure a destination and enter it

1. Follow [Getting Started](GettingStarted.md): retain one ordinary bootstrap, configure lower_snake_case destination IDs, choose saved scene assets and a main scene within each group, then explicitly enable bootstrap and content scenes in the selected Build Profile. Validate setup before Play. Opening or validation does not edit scenes/profiles.
2. Configure normal no-code Scene Action assets and callbacks when their behavior covers the game. For game-specific destination policy resolve SceneLoadingRuntime.Service only after bootstrap startup readiness. Let Scene Loading own the transition; do not use another loader or DontDestroyOnLoad.
3. Await GameDestinationFlow.EnterAsync(service, destinationId, progress, cancellation) from the gameplay caller. The status callback must remain readable without Diagnostics and must not throw or start another transition. Handle result.Succeeded and result.Error explicitly; do not report an accepted request as a loaded level.
4. Cancellation still waits for Unity's accepted native work to drain. This recipe awaits WhenIdle and removes its progress observer before returning. Retry or a safe destination requires a separate deliberate recovery decision; never immediately loop on failure. If the owner disables, cancel and await its pending attempt before releasing game references.

Expected result: configured gameplay is replaced and bootstrap stays loaded. Missing destinations and overlapping work reject without pretending to undo previous engine work. The Play test loads real saved Unity scenes, replaces content, verifies bootstrap retention, missing-destination preservation and callback cleanup. Presentation/device and physical-input acceptance remain separate.

## Checked source and fixture

This standalone example is outside normal package import. For a deliberate custom extension, adapt the source into the game's existing Scripts location, with the owning package assembly reference. For Editor-only workflows use its Editor subfolder. Create only missing folder-template paths; reuse existing ones and keep foreseeable absolute/generated paths below 260 characters. No example installs optional peers, rewrites scenes or invents game policy. Test source belongs only in a disposable test assembly, never in shipped game code.

<!-- GEURTS-EXAMPLE: Tools~/Examples/GameIntegrationRecipe.cs -->
```csharp
// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.SceneLoading;
namespace Geurts.GameForge.Examples
{
    /// <summary>Loads a configured gameplay destination through the existing service while retaining bootstrap ownership.</summary>
    public static class GameDestinationFlow
    {
        /// <summary>Observes this attempt, waits for engine cleanup and returns the actual success or failure.</summary>
        /// <param name="service">Ready SceneLoadingRuntime.Service, supplied after bootstrap startup.</param>
        /// <param name="destinationId">Authored lower_snake_case destination ID.</param>
        /// <param name="progress">Caller-owned loading status; it must not throw or start another scene request.</param>
        /// <param name="cancellation">Cancels through Scene Loading; native operations still have to drain.</param>
        /// <returns>The structured operation result; a failure must remain visible even without Diagnostics.</returns>
        public static async Task<SceneLoadResult> EnterAsync(SceneLoadingService service, string destinationId,
            Action<SceneLoadProgress> progress, CancellationToken cancellation = default)
        {
            if (service == null) throw new InvalidOperationException("Enable Scene Loading and complete bootstrap startup first.");
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            service.ProgressChanged += progress;
            try
            {
                var result = await service.LoadDestinationAsync(destinationId, cancellation);
                await service.WhenIdle;
                return result;
            }
            finally { service.ProgressChanged -= progress; }
        }
    }
}
```

The paired [recipe test](../Tools~/Examples/GameIntegrationRecipeTests.cs) is imported with the same owner test assembly in a disposable Unity 6000.6.3f1 project. Its exact executable case is `Geurts.GameForge.Examples.Tests.SceneIntegrationRecipeTests.DestinationReplacementRetainsBootstrap`. Release validation records candidate Git pins, compiled source fingerprint, test results and acceptance limits in [AIUsabilityValidation.json](AIUsabilityValidation.json). Read that evidence when validating a release, not as mandatory onboarding.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.sceneloading",
  "packageVersion": "0.7.2",
  "dependencies": {
    "com.geurts.gameforge.god": "0.38.3",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
