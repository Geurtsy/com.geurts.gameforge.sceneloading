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

        /// <summary>Adds only a test-owned unsaved scene, preserving the existing Editor scene arrangement.</summary>
        [SetUp]
        public void CreatePathlessScene()
        {
            _originalActiveScene = SceneManager.GetActiveScene();
            _pathlessScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            Assert.That(_pathlessScene.isLoaded, Is.True);
            Assert.That(_pathlessScene.path, Is.Empty);
        }

        /// <summary>Removes only the test-owned scene and restores the previously active scene without saving user content.</summary>
        [TearDown]
        public void ClosePathlessScene()
        {
            if (_originalActiveScene.IsValid() && _originalActiveScene.isLoaded)
                SceneManager.SetActiveScene(_originalActiveScene);
            if (_pathlessScene.IsValid()) EditorSceneManager.CloseScene(_pathlessScene, true);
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
