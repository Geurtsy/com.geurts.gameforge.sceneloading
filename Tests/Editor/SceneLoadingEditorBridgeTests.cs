// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.SceneLoading.Tests
{
    /// <summary>Exercises Scene Loading Editor Bridge behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class SceneLoadingEditorBridgeTests
    {
        private const string Bootstrap = "Assets/_Project/Scenes/Boot/SCN_BigBang.unity";
        private const string PlayCopy = "Assets/_Generated/SceneLoading/Session/Bootstrap.unity";
        private Func<string, string> _previousRuntime;
        private Func<string, string> _previousLogical;

        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp]
        public void SetUp()
        {
            _previousRuntime = SceneLoadingEditorBridge.ToRuntimePath;
            _previousLogical = SceneLoadingEditorBridge.ToLogicalPath;
            SceneLoadingEditorBridge.ToRuntimePath = path => path == Bootstrap ? PlayCopy : path;
            SceneLoadingEditorBridge.ToLogicalPath = path => path == PlayCopy ? Bootstrap : path;
        }

        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown]
        public void TearDown()
        {
            SceneLoadingEditorBridge.ToRuntimePath = _previousRuntime;
            SceneLoadingEditorBridge.ToLogicalPath = _previousLogical;
        }

        /// <summary>Asserts original And Play Copy Paths Resolve To One Scene Identity using isolated fixture state.</summary>
        [Test]
        public void OriginalAndPlayCopyPathsResolveToOneSceneIdentity()
        {
            Assert.That(UnitySceneBackend.RuntimePath(Bootstrap), Is.EqualTo(PlayCopy));
            Assert.That(UnitySceneBackend.RuntimePath(PlayCopy), Is.EqualTo(PlayCopy));
            Assert.That(UnitySceneBackend.Logical(PlayCopy), Is.EqualTo(Bootstrap));
            Assert.That(UnitySceneBackend.Logical(Bootstrap), Is.EqualTo(Bootstrap));
            const string other = "Assets/_Project/Scenes/Gameplay/Other.unity";
            Assert.That(UnitySceneBackend.RuntimePath(other), Is.EqualTo(other));
            Assert.That(UnitySceneBackend.Logical(other), Is.EqualTo(other));
        }

        /// <summary>Asserts no Editor Plan Leaves Paths Unchanged using isolated fixture state.</summary>
        [Test]
        public void NoEditorPlanLeavesPathsUnchanged()
        {
            SceneLoadingEditorBridge.ToRuntimePath = null;
            SceneLoadingEditorBridge.ToLogicalPath = null;
            Assert.That(UnitySceneBackend.RuntimePath(Bootstrap), Is.EqualTo(Bootstrap));
            Assert.That(UnitySceneBackend.Logical(PlayCopy), Is.EqualTo(PlayCopy));
        }

        /// <summary>Asserts bootstrap Retention Cannot Be Bypassed With A Mapped Path using isolated fixture state.</summary>
        /// <param name="configured">Caller-supplied string input selecting the configured for this operation.</param>
        /// <param name="requested">Caller-supplied string input selecting the requested for this operation.</param>
        [TestCase(Bootstrap, Bootstrap)]
        [TestCase(Bootstrap, PlayCopy)]
        [TestCase(PlayCopy, Bootstrap)]
        [TestCase(PlayCopy, PlayCopy)]
        public void BootstrapRetentionCannotBeBypassedWithAMappedPath(string configured, string requested)
        {
            var backend = new UnitySceneBackend(configured);
            var error = Assert.Throws<InvalidOperationException>(() => backend.UnloadAsync(requested, CancellationToken.None));
            Assert.That(error.Message, Does.Contain("bootstrap scene must remain loaded"));
        }

        /// <summary>Asserts scene Mutations Are Rejected Before Path Resolution Outside Play using isolated fixture state.</summary>
        /// <param name="operation">Caller-supplied string input selecting the operation for this operation.</param>
        [TestCase("load")]
        [TestCase("unload")]
        [TestCase("activate")]
        public void SceneMutationsAreRejectedBeforePathResolutionOutsidePlay(string operation)
        {
            Assert.That(Application.isPlaying, Is.False, "This regression exercises the restored Edit Mode setup.");
            int sceneCount = SceneManager.sceneCount;
            Scene active = SceneManager.GetActiveScene();
            bool resolvedRuntimePath = false;
            SceneLoadingEditorBridge.ToRuntimePath = path => { resolvedRuntimePath = true; return path; };
            SceneLoadingEditorBridge.ToLogicalPath = null;
            var backend = new UnitySceneBackend(Bootstrap);
            const string gameplay = "Assets/_Project/Scenes/Gameplay/RestoredOriginal.unity";

            var error = Assert.Throws<OperationCanceledException>(() =>
            {
                if (operation == "load") backend.LoadAsync(gameplay, null, CancellationToken.None);
                else if (operation == "unload") backend.UnloadAsync(gameplay, CancellationToken.None);
                else backend.SetActiveScene(gameplay);
            });

            Assert.That(error.Message, Does.Contain("outside Play Mode"));
            Assert.That(resolvedRuntimePath, Is.False, "Old cleanup must not resolve a restored original scene for mutation.");
            Assert.That(SceneManager.sceneCount, Is.EqualTo(sceneCount));
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(active));
        }
    }
}
