// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.SceneLoading.Tests
{
    /// <summary>Uses real unsaved Unity scenes to guard the public backend's path-based ownership boundary.</summary>
    public sealed class UnitySceneBackendOwnershipTests
    {
        private Scene _originalActiveScene;
        private Scene _pathlessScene;
        private bool _ownsPathlessScene;

        /// <summary>Borrows a loaded pathless scene without mutation, or creates one only when no unsaved scene exists.</summary>
        [SetUp]
        public void CreatePathlessScene()
        {
            _originalActiveScene = SceneManager.GetActiveScene();
            _pathlessScene = default;
            _ownsPathlessScene = false;
            // Unity's runner may already own an untitled scene, which blocks additive NewScene.
            // Read it without saving, closing or changing any of its contents.
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                var scene = SceneManager.GetSceneAt(index);
                if (!scene.isLoaded || !string.IsNullOrEmpty(scene.path)) continue;
                _pathlessScene = scene;
                break;
            }
            if (!_pathlessScene.IsValid())
            {
                _pathlessScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                _ownsPathlessScene = true;
            }
            Assert.That(_pathlessScene.isLoaded, Is.True);
            Assert.That(_pathlessScene.path, Is.Empty);
        }

        /// <summary>Closes only a scene this test created; borrowed runner or user scenes remain untouched.</summary>
        [TearDown]
        public void ClosePathlessScene()
        {
            if (!_ownsPathlessScene) return;
            if (_originalActiveScene.IsValid() && _originalActiveScene.isLoaded)
                SceneManager.SetActiveScene(_originalActiveScene);
            if (_pathlessScene.IsValid()) EditorSceneManager.CloseScene(_pathlessScene, true);
            _ownsPathlessScene = false;
        }

        /// <summary>Prevents replacement from discovering an unsaved scene as an outgoing authored path.</summary>
        [Test]
        public void LoadedScenePathsExcludeActualPathlessScene()
        {
            var backend = new UnitySceneBackend(_originalActiveScene.path);
            foreach (string path in backend.LoadedScenePaths)
                Assert.That(string.IsNullOrWhiteSpace(path), Is.False, "Caller-owned pathless scenes must not enter the managed inventory.");
            Assert.That(_pathlessScene.isLoaded, Is.True);
        }

        /// <summary>Prevents blank identities from addressing real unsaved scenes through Unity's scene lookup.</summary>
        /// <param name="path">A null, empty or whitespace-only scene identity.</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \t")]
        public void BlankPathCannotAddressActualPathlessScene(string path)
        {
            var backend = new UnitySceneBackend(_originalActiveScene.path);
            Assert.That(backend.IsLoaded(path), Is.False);
            Assert.That(_pathlessScene.isLoaded, Is.True);
        }
    }
}
