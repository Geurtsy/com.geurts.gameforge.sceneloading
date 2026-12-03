// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Geurts.GameForge.SceneLoading.Tests
{
    /// <summary>Exercises Scene Readiness Behaviour behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class SceneReadinessBehaviourTests
    {
        private GameObject _owner;
        private ReadinessLifetimeProbe _probe;
        private TaskCompletionSource<bool> _pending;

        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp]
        public void SetUp()
        {
            _owner = new GameObject("Scene readiness lifetime test");
            _probe = _owner.AddComponent<ReadinessLifetimeProbe>();
        }

        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown]
        public void TearDown()
        {
            _pending?.TrySetResult(true);
            if (_owner) UnityEngine.Object.DestroyImmediate(_owner);
            _pending = null;
        }

        /// <summary>Asserts disabling The Owner Cancels Its Running Preparation using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task DisablingTheOwnerCancelsItsRunningPreparation()
        {
            _probe.Preparation = token => Task.Delay(Timeout.Infinite, token);
            Task running = BeginPreparation();
            CancellationToken supplied = _probe.SuppliedToken;
            _probe.enabled = false;
            Assert.That(supplied.IsCancellationRequested, Is.True);
            await AssertCanceled(running);
        }

        /// <summary>Asserts destroying The Owner Cancels Its Running Preparation using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task DestroyingTheOwnerCancelsItsRunningPreparation()
        {
            _probe.Preparation = token => Task.Delay(Timeout.Infinite, token);
            Task running = BeginPreparation();
            CancellationToken supplied = _probe.SuppliedToken;
            UnityEngine.Object.DestroyImmediate(_owner);
            Assert.That(supplied.IsCancellationRequested, Is.True);
            await AssertCanceled(running);
        }

        /// <summary>Asserts reenabling Starts A Fresh Lifetime Without Reviving The Previous One using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task ReenablingStartsAFreshLifetimeWithoutRevivingThePreviousOne()
        {
            _probe.Preparation = token => Task.Delay(Timeout.Infinite, token);
            Task oldPreparation = BeginPreparation();
            CancellationToken oldToken = _probe.SuppliedToken;
            _probe.enabled = false;
            _probe.enabled = true;
            _probe.Preparation = token => Task.CompletedTask;
            await BeginPreparation();
            Assert.That(_probe.SuppliedToken.IsCancellationRequested, Is.False);
            Assert.That(oldToken.IsCancellationRequested, Is.True);
            await AssertCanceled(oldPreparation);
        }

        /// <summary>Asserts ignored Owner Cancellation Still Waits For The Original Work To Drain using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task IgnoredOwnerCancellationStillWaitsForTheOriginalWorkToDrain()
        {
            _pending = new TaskCompletionSource<bool>();
            _probe.Preparation = token => _pending.Task;
            Task running = BeginPreparation();
            _probe.enabled = false;
            Assert.That(_probe.SuppliedToken.IsCancellationRequested, Is.True);
            Assert.That(running.IsCompleted, Is.False, "Owner cancellation must not abandon work still using the scene.");
            _pending.SetResult(true);
            await AssertCanceled(running);
        }

        /// <summary>Asserts operation Cancellation Also Reaches The Owner Hook using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task OperationCancellationAlsoReachesTheOwnerHook()
        {
            using (var operation = new CancellationTokenSource())
            {
                _probe.Preparation = token => Task.Delay(Timeout.Infinite, token);
                Task running = BeginPreparation(operation.Token);
                operation.Cancel();
                Assert.That(_probe.SuppliedToken.IsCancellationRequested, Is.True);
                await AssertCanceled(running);
                Assert.That(_probe.isActiveAndEnabled, Is.True);
            }
        }

        /// <summary>Asserts throwing Cancellation Callbacks Cannot Prevent A Fresh Enable Lifetime using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task ThrowingCancellationCallbacksCannotPreventAFreshEnableLifetime()
        {
            _pending = new TaskCompletionSource<bool>();
            _probe.Preparation = token =>
            {
                token.Register(() => throw new InvalidOperationException("Readiness cancellation callback failed"));
                return _pending.Task;
            };
            Task running = BeginPreparation();
            _probe.enabled = false;
            Assert.That(_probe.CancellationFailure, Does.Contain("Readiness cancellation callback failed"));
            Assert.That(running.IsCompleted, Is.False);
            _probe.enabled = true;
            _probe.Preparation = token => Task.CompletedTask;
            await BeginPreparation();
            Assert.That(_probe.SuppliedToken.IsCancellationRequested, Is.False);
            _pending.SetResult(true);
            await AssertCanceled(running);
        }

        /// <summary>Discovers required active declarations in hierarchy order after running scene hooks.</summary>
        /// <returns>The asynchronous readiness assertion.</returns>
        [Test]
        public async Task SceneReadinessDiscoversActiveEnabledDeclarationsAfterHooks()
        {
            const string template = "Packages/com.geurts.gameforge.sceneloading/Tests/Editor/SCN_EmptyReadinessFixture.unity";
            string path = $"Assets/SCN_ReadinessFixture_{Guid.NewGuid():N}.unity";
            Scene scene = default;
            try
            {
                Assert.That(AssetDatabase.CopyAsset(template, path), Is.True);
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                var prepared = new List<string>();
                var root = AddDeclaration(scene, "Active root", prepared);
                AddDeclaration(scene, "Disabled declaration", prepared, root.transform).enabled = false;
                AddDeclaration(scene, "Optional declaration", prepared, root.transform).Required = false;
                var hiddenBranch = AddDeclaration(scene, "Inactive branch", prepared, root.transform);
                hiddenBranch.gameObject.SetActive(false);
                AddDeclaration(scene, "Child of inactive branch", prepared, hiddenBranch.transform);
                var activated = AddDeclaration(scene, "Enabled by hook", prepared, root.transform);
                activated.gameObject.SetActive(false);
                var hiddenRoot = AddDeclaration(scene, "Inactive root", prepared);
                hiddenRoot.gameObject.SetActive(false);
                AddDeclaration(scene, "Child of inactive root", prepared, hiddenRoot.transform);

                var registry = new SceneReadinessRegistry();
                using var registration = registry.Register(path, _ =>
                {
                    activated.gameObject.SetActive(true);
                    return Task.CompletedTask;
                });
                await registry.PrepareAsync(path, CancellationToken.None);

                Assert.That(prepared, Is.EqualTo(new[] { "Active root", "Enabled by hook" }));
            }
            finally
            {
                if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.DeleteAsset(path);
            }
        }

        /// <summary>Creates a traceable pool declaration in the isolated scene.</summary>
        /// <param name="scene">The fixture scene that owns the object.</param>
        /// <param name="name">The name recorded at preparation time.</param>
        /// <param name="prepared">The shared invocation trace.</param>
        /// <param name="parent">The optional parent in the same scene.</param>
        /// <returns>The declaration used to configure eligibility.</returns>
        private static ReadinessDeclarationProbe AddDeclaration(Scene scene, string name, List<string> prepared, Transform parent = null)
        {
            var owner = new GameObject(name);
            SceneManager.MoveGameObjectToScene(owner, scene);
            if (parent) owner.transform.SetParent(parent, false);
            var declaration = owner.AddComponent<ReadinessDeclarationProbe>();
            declaration.Prepared = prepared;
            return declaration;
        }

        /// <summary>Starts the fixture preparation with the supplied cancellable operation.</summary>
        private Task BeginPreparation(CancellationToken operationToken = default)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var lifetime = (CancellationTokenSource)typeof(SceneReadinessBehaviour).GetField("_enabledLifetime", flags).GetValue(_probe);
            Assert.That(lifetime, Is.Not.Null, "Unity OnEnable must create the owner lifetime.");
            return (Task)typeof(SceneReadinessBehaviour).GetMethod("PrepareOwnedAsync", flags).Invoke(_probe, new object[] { operationToken, lifetime.Token });
        }

        /// <summary>Verifies the supplied preparation task completes through cancellation.</summary>
        private static async Task AssertCanceled(Task task)
        {
            Task completed = await Task.WhenAny(task, Task.Delay(2000));
            Assert.That(completed, Is.SameAs(task), "The cooperative readiness hook did not settle after cancellation.");
            try { await task; Assert.Fail("The canceled owner must not complete readiness successfully."); }
            catch (OperationCanceledException) { }
        }
    }

    /// <summary>Records preparation calls without requiring a pool provider.</summary>
    public sealed class ReadinessDeclarationProbe : MonoBehaviour, IForgePoolScenePreparation
    {
        internal List<string> Prepared;
        internal bool Required = true;

        /// <summary>Determines whether the fixture declaration blocks scene reveal.</summary>
        public bool RequiresBlockingPreparation => Required;

        /// <summary>Records the declaration in the shared preparation order.</summary>
        /// <param name="cancellationToken">The current readiness operation token.</param>
        /// <returns>A successful result after recording the call.</returns>
        public Task<ForgePoolResult> PreparePoolsAsync(CancellationToken cancellationToken)
        {
            Prepared.Add(gameObject.name);
            return Task.FromResult(default(ForgePoolResult));
        }
    }

    /// <summary>Runs real Unity enable/disable/destroy callbacks in Edit Mode for lifetime ownership tests.</summary>
    [ExecuteAlways]
    public sealed class ReadinessLifetimeProbe : SceneReadinessBehaviour
    {
        internal Func<CancellationToken, Task> Preparation;
        internal CancellationToken SuppliedToken;

        /// <summary>Records the token supplied to game setup and returns the controlled work.</summary>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public override Task PrepareAsync(CancellationToken cancellationToken)
        {
            SuppliedToken = cancellationToken;
            return Preparation?.Invoke(cancellationToken) ?? Task.CompletedTask;
        }
    }
}
