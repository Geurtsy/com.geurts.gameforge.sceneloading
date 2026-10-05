// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.SceneLoading.Tests
{
    public sealed class SceneReadinessBehaviourTests
    {
        private GameObject _owner;
        private ReadinessLifetimeProbe _probe;
        private TaskCompletionSource<bool> _pending;

        [SetUp]
        public void SetUp()
        {
            _owner = new GameObject("Scene readiness lifetime test");
            _probe = _owner.AddComponent<ReadinessLifetimeProbe>();
        }

        [TearDown]
        public void TearDown()
        {
            _pending?.TrySetResult(true);
            if (_owner) UnityEngine.Object.DestroyImmediate(_owner);
            _pending = null;
        }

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

        private Task BeginPreparation(CancellationToken operationToken = default)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var lifetime = (CancellationTokenSource)typeof(SceneReadinessBehaviour).GetField("_enabledLifetime", flags).GetValue(_probe);
            Assert.That(lifetime, Is.Not.Null, "Unity OnEnable must create the owner lifetime.");
            return (Task)typeof(SceneReadinessBehaviour).GetMethod("PrepareOwnedAsync", flags).Invoke(_probe, new object[] { operationToken, lifetime.Token });
        }

        private static async Task AssertCanceled(Task task)
        {
            Task completed = await Task.WhenAny(task, Task.Delay(2000));
            Assert.That(completed, Is.SameAs(task), "The cooperative readiness hook did not settle after cancellation.");
            try { await task; Assert.Fail("The canceled owner must not complete readiness successfully."); }
            catch (OperationCanceledException) { }
        }
    }

    /// <summary>Runs real Unity enable/disable/destroy callbacks in Edit Mode for lifetime ownership tests.</summary>
    [ExecuteAlways]
    public sealed class ReadinessLifetimeProbe : SceneReadinessBehaviour
    {
        internal Func<CancellationToken, Task> Preparation;
        internal CancellationToken SuppliedToken;

        /// <summary>Records the token supplied to game setup and returns the controlled work.</summary>
        public override Task PrepareAsync(CancellationToken cancellationToken)
        {
            SuppliedToken = cancellationToken;
            return Preparation?.Invoke(cancellationToken) ?? Task.CompletedTask;
        }
    }
}
