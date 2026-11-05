// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using System.IO;
using Geurts.GameForge.SceneLoading;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace Geurts.GameForge.Examples.Tests
{
    /// <summary>Exercises real additive Unity loading and replacement through the production Scene Loading service.</summary>
    public sealed class SceneIntegrationRecipeTests
    {
        /// <summary>Verifies replacement retains bootstrap and caller-owned local-physics scenes while invalid destinations preserve content.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator DestinationReplacementRetainsBootstrap()
        {
            Assert.That(File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), "integration_recipes_fixture.txt")).Trim(), Is.EqualTo("Geurts disposable integration recipes v1"));
            const string boot = "Assets/_Project/Scenes/Boot/SCN_BigBang.unity";
            const string first = "Assets/_Project/Scenes/Test/SCN_Recipe_First.unity";
            const string second = "Assets/_Project/Scenes/Test/SCN_Recipe_Second.unity";
            EditorSceneManager.OpenScene(boot); yield return new EnterPlayMode();
            yield return ExerciseLoadedScenes(boot, first, second);
            yield return new ExitPlayMode();
        }
        /// <summary>Replaces saved content through the real backend while checking caller-owned local-physics lifetime and cleanup.</summary>
        /// <param name="boot">The retained bootstrap asset path.</param>
        /// <param name="first">The outgoing authored scene path.</param>
        /// <param name="second">The incoming authored scene path.</param>
        /// <returns>The native loading and caller cleanup operations to drain in the isolated Play session.</returns>
        private static IEnumerator ExerciseLoadedScenes(string boot, string first, string second)
        {
            // Allocate captured observations after EnterPlayMode's domain reload.
            var settings = new SceneLoadingSettings { bootstrapScenePath = boot };
            settings.destinations.Add(new SceneDestination { id = "first_level", mainScenePath = first, scenePaths = new System.Collections.Generic.List<string> { first } });
            settings.destinations.Add(new SceneDestination { id = "second_level", mainScenePath = second, scenePaths = new System.Collections.Generic.List<string> { second } });
            settings.presentationDefaults.transition = SCENE_TRANSITION.NONE; settings.presentationDefaults.loadingScreenEnabled = false;
            settings.presentationDefaults.inputBlocking = SCENE_INPUT_BLOCKING.NONE;
            var host = new GameObject("CTRL_Recipe_SceneLoading");
            using var presentation = new SceneLoadingPresentation(host.transform);
            var service = new SceneLoadingService(settings, new UnitySceneBackend(boot), presentation, null);
            int observations = 0;
            try
            {
                var load = GameDestinationFlow.EnterAsync(service, "first_level", _ => observations++); while (!load.IsCompleted) yield return null;
                Assert.That(load.Result.Succeeded, Is.True, load.Result.Error); Assert.That(SceneManager.GetSceneByPath(first).isLoaded, Is.True);
                var callerScene = SceneManager.CreateScene("SCN_Recipe_CallerPhysics", new CreateSceneParameters(LocalPhysicsMode.Physics2D));
                var callerRoot = new GameObject("ENV_Recipe_CallerWorld");
                SceneManager.MoveGameObjectToScene(callerRoot, callerScene);
                callerRoot.AddComponent<Rigidbody2D>();
                callerRoot.AddComponent<BoxCollider2D>();
                Assert.That(callerScene.path, Is.Empty);
                Assert.That(callerScene.GetPhysicsScene2D().IsValid(), Is.True);
                int after = observations;
                var next = GameDestinationFlow.EnterAsync(service, "second_level", _ => { }); while (!next.IsCompleted) yield return null;
                Assert.That(next.Result.Succeeded, Is.True, next.Result.Error); Assert.That(SceneManager.GetSceneByPath(first).isLoaded, Is.False);
                Assert.That(SceneManager.GetSceneByPath(second).isLoaded, Is.True); Assert.That(SceneManager.GetSceneByPath(boot).isLoaded, Is.True);
                Assert.That(callerScene.IsValid() && callerScene.isLoaded, Is.True, "Replacement must preserve the caller-owned runtime scene.");
                Assert.That(callerRoot != null, Is.True, "Replacement must preserve the independent caller-owned world root.");
                Assert.That(callerRoot.transform.gameObject.scene, Is.EqualTo(callerScene));
                Assert.That(callerScene.GetPhysicsScene2D().IsValid(), Is.True);
                Assert.That(observations, Is.EqualTo(after), "First request's observer must have been released.");
                var missing = GameDestinationFlow.EnterAsync(service, "missing_level", _ => { }); while (!missing.IsCompleted) yield return null;
                Assert.That(missing.Result.Succeeded, Is.False); Assert.That(SceneManager.GetSceneByPath(second).isLoaded, Is.True);
                // The caller, not the path-based loader, releases its local-physics world.
                var cleanup = SceneManager.UnloadSceneAsync(callerScene);
                Assert.That(cleanup, Is.Not.Null);
                yield return cleanup;
                Assert.That(callerRoot == null, Is.True);
            }
            finally { service.StopAsync(); UnityEngine.Object.DestroyImmediate(host); }
        }
        /// <summary>Always releases the isolated Play session.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTearDown] public IEnumerator Cleanup() { if (EditorApplication.isPlaying) yield return new ExitPlayMode(); }
    }
}
