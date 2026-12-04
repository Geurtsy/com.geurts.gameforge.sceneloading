# Practical game integration

Select the latest compatible released package and its exact immutable Git source from the [current Commandments catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsBrickCatalogue.json). Install through God or Unity Package Manager, then verify resolved package versions and compilation. Catalogue refresh alone does not install packages. Dependency versions below are minimum requirements, not current installation recommendations.

## Configure a destination and enter it

1. Follow [Getting Started](GettingStarted.md): retain one ordinary bootstrap, configure lower_snake_case destination IDs, choose saved scene assets and a main scene within each group, then explicitly enable bootstrap and content scenes in the selected Build Profile. Validate setup before Play. Opening or validation does not edit scenes/profiles.
2. Configure normal no-code Scene Action assets and callbacks when their behavior covers the game. For game-specific destination policy resolve SceneLoadingRuntime.Service only after bootstrap startup readiness. Let Scene Loading own the transition; do not use another loader or DontDestroyOnLoad.
3. Await GameDestinationFlow.EnterAsync(service, destinationId, progress, cancellation) from the gameplay caller. The status callback must remain readable without Diagnostics and must not throw or start another transition. Handle result.Succeeded and result.Error explicitly; do not report an accepted request as a loaded level.
   The progress callback reports scene and stage changes and distinct measurements. Repeated samples of the same normalized fraction are coalesced within the current scene.
4. Cancellation still waits for Unity's accepted native work to drain. This recipe awaits WhenIdle and removes its progress observer before returning. Retry or a safe destination requires a separate deliberate recovery decision; never immediately loop on failure. If the owner disables, cancel and await its pending attempt before releasing game references.

Expected result: configured authored gameplay is replaced and bootstrap stays loaded. Caller-created pathless scenes remain caller-owned; the creator must explicitly release them. Missing destinations and overlapping work reject without pretending to undo previous engine work. The Play test loads real saved Unity scenes, replaces content, and checks bootstrap retention, an independent runtime-created local 2D physics scene/root, missing-destination preservation and callback cleanup. The current release qualifies this native replacement recipe; see [the release record](AIUsabilityValidation.json). Presentation/device and physical-input acceptance remain separate.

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

Use the [reproducible test setup](#reproduce-the-recipe-test) for the exact sources, assembly and executable case. Release-only evidence stays in [AIUsabilityValidation.json](AIUsabilityValidation.json).

## Reproduce the recipe test

Complete the [account-free Steamworks.NET prerequisite](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsSteamIntegrationTechnique.md#package-prerequisite-and-installation) as part of fixture project setup; native Steam remains off.

Use a new disposable Unity 6000.6.10f1 project at a short root, for example `F:/Projects/SceneRecipe`. Keep the live game closed to these commands. Install God and this package from their exact current catalogue Git pins, import licensed Odin Inspector and Quantum Console separately, and use Unity Test Framework 1.8.0. Include `com.geurts.gameforge.sceneloading` in the disposable manifest's `testables` array so its `Geurts.GameForge.SceneLoading.Editor.Tests` assembly participates. No optional peer brick is required for this recipe.

Close that disposable Editor, then run the published import helper from this package's `Tools~/Examples/` directory:

```powershell
& ./Prepare-RecipeFixture.ps1 -ProjectRoot 'F:/Projects/SceneRecipe' -ConfirmDisposableProject
```

The helper imports the exact example/test sources beneath `Assets/_Project/Scripts/Testing/EditMode/SceneLoadingRecipe/`, adds `Recipe.asmref` targeting `Geurts.GameForge.SceneLoading.Editor.Tests`, and creates the exact `integration_recipes_fixture.txt` marker. It creates missing parents only, refuses differing existing files and linked/overlong paths, and installs no packages. Use a fresh fixture if import conflicts; never overwrite game code. Marker text is `Geurts disposable integration recipes v1` followed by a newline.

Run `Geurts.GameForge.Examples.Tests.SceneRecipeFixtureSetup.Prepare` once through Unity `-executeMethod` with `-batchmode -nographics -disable-audio -quit`. Start with no saved/dirty scenes, no active Build Profile and an empty global scene list. It uses Unity APIs to create `Scenes/Boot/SCN_BigBang.unity`, `Scenes/Test/SCN_DevPlayground.unity`, `Scenes/Test/SCN_Recipe_First.unity` and `Scenes/Test/SCN_Recipe_Second.unity` under `Assets/_Project/`; sets that exact enabled global scene list; and writes only the Scene Loading module's disabled flag in `ProjectSettings/GeurtsGameForge/com.geurts.gameforge.sceneloading.json`. This prevents the ordinary loader competing with the test's controlled service. Existing scenes/settings are refused. A failed setup retains its created files for inspection; start with another disposable fixture rather than deleting user content.

Then invoke the installed Editor with these arguments (substitute its actual `Unity.exe` path):

```text
-batchmode -nographics -disable-audio -projectPath F:/Projects/SceneRecipe -runTests -testPlatform EditMode -testFilter Geurts.GameForge.Examples.Tests.SceneIntegrationRecipeTests.DestinationReplacementRetainsBootstrap -testResults F:/Projects/SceneRecipe/recipe-results.xml -logFile F:/Projects/SceneRecipe/recipe.log
```

Do not add `-quit` to the asynchronous test run. Require completed process exit code 0, an actual passed/non-skipped named case in the XML, and no first-party compiler errors or obsolete warnings. These are workflow checks, not rendered UI, physical-device or native-service acceptance. The imported sources remain test-only; never copy them into shipped game assemblies.

## Pathless-scene regression

The native backend reads each loaded scene path once per inventory snapshot. It maps authored paths to their logical identities in native scene order and excludes blank native or logical identities.

The owning Editor assembly includes [UnitySceneBackendOwnershipTests](../Tests/Editor/UnitySceneBackendOwnershipTests.cs). Run `Geurts.GameForge.SceneLoading.Tests.UnitySceneBackendOwnershipTests`: four cases borrow an existing loaded pathless scene for read-only assertions, or create an additive unsaved scene only when none exists. They assert that managed inventory has no blank paths and blank IsLoaded calls cannot address it. Cleanup closes only a scene created by this test and restores the original active scene; borrowed runner/user scenes and their contents stay untouched. This avoids Unity's prohibition on additive NewScene when an untitled scene is already open. Static inspection cannot establish Unity's native blank-path lookup behavior, so these engine regressions are necessary. Setup failures do not prove the contract failed.

For an old-pin red baseline, copy that exact public-only test source into a disposable Editor test assembly referencing the old package. Remove that auxiliary imported source before resolving the candidate package, which already contains the class. Never modify UPM caches. The existing recipe test above additionally checks real replacement retains its runtime-created `LocalPhysicsMode.Physics2D` scene and world root, unloads outgoing authored content and retains bootstrap. Successful cleanup explicitly unloads the caller scene; failed runs leave cleanup to the existing isolated Play-session teardown. Record red/green results against their actual Git pins; current parent-run source-matched results are in the release record, while historical red results retain their original pins.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.sceneloading",
  "packageVersion": "0.7.19",
  "dependencies": {
    "com.geurts.gameforge.god": "0.38.3",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
