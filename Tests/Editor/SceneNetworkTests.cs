// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using NUnit.Framework;

namespace Geurts.GameForge.SceneLoading.Tests
{
    /// <summary>Exercises Scene Network behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class SceneNetworkTests
    {
        private const string Boot = "Assets/Boot.unity", Main = "Assets/Main.unity", Additional = "Assets/Additional.unity";
        private SceneLoadingSettings _settings;
        private FakeBackend _backend;
        private FakePresentation _presentation;
        private FakeAdapter _adapter;
        private SceneLoadingService _service;
        private SceneNetworkOrchestrator _network;
        private TaskCompletionSource<bool> _localSetup;

        /// <summary>Creates a real local orchestrator with deterministic engine/presentation/network boundaries.</summary>
        [SetUp]
        public void SetUp()
        {
            _settings = new SceneLoadingSettings { bootstrapScenePath = Boot, operationTimeoutSeconds = 3 };
            _settings.presentationDefaults.loadingScreenEnabled = false;
            _settings.presentationDefaults.inputBlocking = SCENE_INPUT_BLOCKING.NONE;
            _backend = new FakeBackend();
            _presentation = new FakePresentation();
            _adapter = new FakeAdapter();
            _service = new SceneLoadingService(_settings, _backend, _presentation, null);
            _network = new SceneNetworkOrchestrator(_service, _settings, _adapter);
        }

        /// <summary>Releases adapter subscriptions and accepted local operation work after every test.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TearDown]
        public async Task TearDown()
        {
            _network.Dispose();
            _localSetup?.TrySetResult(true);
            _adapter.Barrier?.TrySetResult(true);
            await _service.StopAsync();
        }

        /// <summary>Connected status alone never grants authority or promotes local intent into shared work.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task AuthorityIsRequiredBeforeAnyRequestOrMutation()
        {
            _adapter.HasSceneAuthority = false;
            var result = await _network.RequestSharedAsync(Request(FORGE_SCENE_OPERATION.REPLACE, Main));
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Error, Does.Contain("authority"));
            Assert.That(_adapter.Requests, Is.Zero);
            Assert.That(_backend.Loads, Is.Zero);
            _adapter.HasSceneAuthority = true;
            var local = new ForgeSceneRequest(FORGE_SCENE_OPERATION.ADD, FORGE_SCENE_INTENT.LOCAL, new[] { Main }, Main);
            Assert.That((await _network.RequestSharedAsync(local)).Succeeded, Is.False);
            Assert.That((await _service.LoadAdditiveAsync(Main)).Succeeded, Is.True, "Normal local operations need no networking approval.");
            Assert.That(_adapter.Requests, Is.Zero);
        }

        /// <summary>Local hooks complete before reporting readiness, and duplicate tickets cannot repeat a load or reveal.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task DuplicateTicketsShareOneLoadAndBarrierHoldsRevealUntilPlayersReady()
        {
            Assert.That((await _network.JoinSessionAsync()).Succeeded, Is.True);
            _presentation.Reveals = 0;
            var setup = _localSetup = new TaskCompletionSource<bool>();
            _adapter.Barrier = new TaskCompletionSource<bool>();
            using (_service.Readiness.Register(Main, token => setup.Task))
            {
                var ticket = Ticket(1, FORGE_SCENE_OPERATION.REPLACE, Main);
                Task<SceneLoadResult> first = _network.AcceptAuthorizedAsync(ticket);
                Task<SceneLoadResult> duplicate = _network.AcceptAuthorizedAsync(ticket);
                Assert.That(duplicate, Is.SameAs(first));
                Assert.That(_backend.Loads, Is.EqualTo(1));
                Assert.That(_adapter.ReadySuccess, Is.Zero, "Setup has not completed yet.");
                setup.SetResult(true);
                await Until(() => _adapter.ReadySuccess == 1);
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(_presentation.Reveals, Is.Zero);
                Assert.That(_backend.ActiveScenePath, Is.EqualTo(Boot));
                _adapter.Barrier.SetResult(true);
                Assert.That((await first).Succeeded, Is.True);
                Assert.That(_adapter.ReadySuccess, Is.EqualTo(1));
                Assert.That(_presentation.Reveals, Is.EqualTo(1));
                Assert.That(_network.CommittedRevision, Is.EqualTo(1));
            }
        }

        /// <summary>The initiating adapter event and request result use the same operation, even if both arrive synchronously.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task RequestAndBroadcastOfSameTicketDoNotCompete()
        {
            _adapter.BroadcastRequestTwice = true;
            var result = await _network.RequestSharedAsync(Request(FORGE_SCENE_OPERATION.REPLACE, Main));
            Assert.That(result.Succeeded, Is.True, result.Error);
            Assert.That(_backend.Loads, Is.EqualTo(1));
            Assert.That(_adapter.ReadySuccess, Is.EqualTo(1));
        }

        /// <summary>Session, revision and operation identity validation rejects unrelated or altered approvals.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task StaleConflictingAndOtherSessionTicketsCannotMutateScenes()
        {
            Assert.That((await _network.JoinSessionAsync()).Succeeded, Is.True);
            Assert.That((await _network.AcceptAuthorizedAsync(Ticket(2, FORGE_SCENE_OPERATION.ADD, Main))).Succeeded, Is.True);
            int loads = _backend.Loads;
            Assert.That((await _network.AcceptAuthorizedAsync(Ticket(1, FORGE_SCENE_OPERATION.ADD, Additional))).Succeeded, Is.False);
            var conflict = new ForgeSceneTicket("change-2", "session", 2, Request(FORGE_SCENE_OPERATION.ADD, Additional));
            Assert.That((await _network.AcceptAuthorizedAsync(conflict)).Succeeded, Is.False);
            var otherSession = new ForgeSceneTicket("change-3", "other-session", 3, Request(FORGE_SCENE_OPERATION.ADD, Additional));
            Assert.That((await _network.AcceptAuthorizedAsync(otherSession)).Succeeded, Is.False);
            Assert.That(_backend.Loads, Is.EqualTo(loads));
        }

        /// <summary>Shared additive/removal operations stay visually silent while still participating in readiness.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task SharedBackgroundOperationsSkipEffectsAndRemovalStillReportsReadiness()
        {
            Assert.That((await _network.JoinSessionAsync()).Succeeded, Is.True);
            _presentation.Covers = _presentation.Reveals = 0;
            Assert.That((await _network.AcceptAuthorizedAsync(Ticket(1, FORGE_SCENE_OPERATION.ADD, Main))).Succeeded, Is.True);
            Assert.That((await _network.AcceptAuthorizedAsync(Ticket(2, FORGE_SCENE_OPERATION.REMOVE, Main))).Succeeded, Is.True);
            Assert.That(_adapter.ReadySuccess, Is.EqualTo(2));
            Assert.That(_presentation.Covers, Is.Zero);
            Assert.That(_presentation.Reveals, Is.Zero);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Boot), "Silent additions preserve existing active-scene intent.");
            Assert.That(_backend.LoadedScenePaths, Is.EquivalentTo(new[] { Boot }));
        }

        /// <summary>A joining player applies committed plus pending additive state once and acknowledges actual setup before admission.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task JoinCombinesSnapshotAndPendingChangeWithoutIntermediateReveal()
        {
            _adapter.Barrier = new TaskCompletionSource<bool>();
            _adapter.Snapshot = new ForgeSceneSessionSnapshot("session", 7, new[] { Main }, Main,
                new ForgeSceneTicket("change-8", "session", 8,
                    new ForgeSceneRequest(FORGE_SCENE_OPERATION.ADD, FORGE_SCENE_INTENT.SHARED, new[] { Additional }, Additional, true)));
            Task<SceneLoadResult> joining = _network.JoinSessionAsync();
            await Until(() => _adapter.ReadySuccess == 1);
            Assert.That(_backend.LoadedScenePaths, Is.EquivalentTo(new[] { Boot, Main, Additional }));
            Assert.That(_presentation.Reveals, Is.Zero);
            Assert.That(_adapter.JoinSuccess, Is.Zero);
            _adapter.Barrier.SetResult(true);
            Assert.That((await joining).Succeeded, Is.True);
            Assert.That(_presentation.Reveals, Is.EqualTo(1));
            Assert.That(_adapter.JoinSuccess, Is.EqualTo(1));
            Assert.That(_network.CommittedRevision, Is.EqualTo(8));
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Additional));
        }

        /// <summary>Joining bootstrap-only authority unloads local gameplay and pending removals still reach the normal barrier.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task EmptySnapshotAndPendingRemovalRetainOnlyBootstrap()
        {
            _backend.Scenes.Add(Main);
            _adapter.Snapshot = new ForgeSceneSessionSnapshot("session", 2, new[] { Main }, Main,
                Ticket(3, FORGE_SCENE_OPERATION.REMOVE, Main));
            Assert.That((await _network.JoinSessionAsync()).Succeeded, Is.True);
            Assert.That(_backend.LoadedScenePaths, Is.EquivalentTo(new[] { Boot }));
            Assert.That(_adapter.ReadySuccess, Is.EqualTo(1));
            Assert.That(_adapter.JoinSuccess, Is.EqualTo(1));
        }

        /// <summary>An idle-session join remains covered until authority admits the prepared snapshot.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task JoinAdmissionIsConfirmedBeforeLocalReveal()
        {
            _adapter.JoinAdmission = new TaskCompletionSource<bool>();
            _adapter.Snapshot = new ForgeSceneSessionSnapshot("session", 1, new[] { Main }, Main);
            Task<SceneLoadResult> joining = _network.JoinSessionAsync();
            await Until(() => _adapter.JoinSuccess == 1);
            Assert.That(_presentation.Reveals, Is.Zero);
            Assert.That(joining.IsCompleted, Is.False);
            _adapter.JoinAdmission.SetResult(true);
            Assert.That((await joining).Succeeded, Is.True);
            Assert.That(_presentation.Reveals, Is.EqualTo(1));
        }

        /// <summary>Removing the adapter during a noncooperative barrier releases the network wait and rejects late reveal.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task DisposeCancelsNonCooperativeBarrierAndLateCompletionCannotReveal()
        {
            Assert.That((await _network.JoinSessionAsync()).Succeeded, Is.True);
            _presentation.Reveals = 0;
            _adapter.Barrier = new TaskCompletionSource<bool>();
            Task<SceneLoadResult> loading = _network.AcceptAuthorizedAsync(Ticket(1, FORGE_SCENE_OPERATION.REPLACE, Main));
            await Until(() => _adapter.ReadySuccess == 1);
            _network.Dispose();
            Assert.That((await loading).Succeeded, Is.False);
            await _service.WhenIdle;
            _adapter.Barrier.SetResult(true);
            await Task.Yield();
            Assert.That(_presentation.Reveals, Is.Zero);
            Assert.That(_adapter.SubscriberCount, Is.Zero);
            Assert.That(_service.CanRetry, Is.False, "A local Retry must never replay an old shared approval.");
            Assert.That((await _service.LoadAdditiveAsync(Additional)).Succeeded, Is.True, "Detaching the network adapter does not stop local scene loading.");
        }

        /// <summary>Configured deadlines bound noncooperative adapter waits and never create local scene work after timing out.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task SnapshotTimeoutIgnoresLateAdapterCompletion()
        {
            _settings.operationTimeoutSeconds = 0.1f;
            _adapter.SnapshotWait = new TaskCompletionSource<ForgeSceneSessionSnapshot>();
            var result = await _network.JoinSessionAsync();
            Assert.That(result.Succeeded, Is.False);
            _adapter.SnapshotWait.SetResult(new ForgeSceneSessionSnapshot("session", 1, new[] { Main }, Main));
            await Task.Yield();
            Assert.That(_backend.Loads, Is.Zero);
            Assert.That(_adapter.JoinSuccess, Is.Zero);
        }

        /// <summary>Invalid timeout configuration rejects admission without sending requests or retaining a busy flag.</summary>
        /// <param name="timeout">Caller-supplied float input selecting the timeout for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(-1f)]
        [TestCase(0.09f)]
        [TestCase(86401f)]
        [TestCase(3000000f)]
        [TestCase(float.MaxValue)]
        public async Task InvalidTimeoutRejectsRequestAndJoinWithoutStrandingAdmission(float timeout)
        {
            _settings.operationTimeoutSeconds = timeout;
            SceneLoadResult request = await _network.RequestSharedAsync(Request(FORGE_SCENE_OPERATION.REPLACE, Main));
            Assert.That(request.Succeeded, Is.False);
            Assert.That(request.Error, Does.Contain("0.1 and 86400"));
            Assert.That(_network.Busy, Is.False);
            Assert.That((await _network.JoinSessionAsync()).Succeeded, Is.False);
            Assert.That(_network.Busy, Is.False);
            Assert.That(_adapter.Requests, Is.Zero);
            Assert.That(_backend.Loads, Is.Zero);
            _settings.operationTimeoutSeconds = 3;
            Assert.That((await _network.RequestSharedAsync(Request(FORGE_SCENE_OPERATION.REPLACE, Main))).Succeeded, Is.True,
                "Correcting the settings must permit a subsequent request on this same orchestrator.");
        }

        /// <summary>Both supported timeout endpoints create valid timers and finish ordinary synchronous work.</summary>
        /// <param name="timeout">Caller-supplied float input selecting the timeout for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TestCase(0.1f)]
        [TestCase(86400f)]
        public async Task SupportedTimeoutEndpointsPermitRequests(float timeout)
        {
            _settings.operationTimeoutSeconds = timeout;
            Assert.That((await _network.RequestSharedAsync(Request(FORGE_SCENE_OPERATION.REPLACE, Main))).Succeeded, Is.True);
            Assert.That(_network.Busy, Is.False);
        }

        /// <summary>An incoming ticket rejected for invalid configuration leaves its revision available after correction.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task HugeTimeoutCannotStrandAnIncomingTicketOrConsumeItsRevision()
        {
            Assert.That((await _network.JoinSessionAsync()).Succeeded, Is.True);
            _settings.operationTimeoutSeconds = 3000000f;
            ForgeSceneTicket ticket = Ticket(1, FORGE_SCENE_OPERATION.REPLACE, Main);
            Task<SceneLoadResult> invalid = _network.AcceptAuthorizedAsync(ticket);
            Assert.That(await Task.WhenAny(invalid, Task.Delay(2000)), Is.SameAs(invalid), "Rejected admission must settle its completion task.");
            Assert.That((await invalid).Succeeded, Is.False);
            Assert.That(_network.Busy, Is.False);
            Assert.That(_network.CommittedRevision, Is.Zero);
            _settings.operationTimeoutSeconds = 3;
            Assert.That((await _network.AcceptAuthorizedAsync(ticket)).Succeeded, Is.True);
            Assert.That(_network.CommittedRevision, Is.EqualTo(1));
        }

        /// <summary>Settings edited during adapter work cannot strand synchronization or break failure reporting cleanup.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task TimeoutChangedDuringSnapshotUnwindsSynchronizationAndCanBeCorrected()
        {
            _adapter.Snapshot = new ForgeSceneSessionSnapshot("session", 0, Array.Empty<string>(), "",
                Ticket(1, FORGE_SCENE_OPERATION.REPLACE, Main));
            _adapter.OnSnapshotRequested = () => _settings.operationTimeoutSeconds = 3000000f;
            Task<SceneLoadResult> joining = _network.JoinSessionAsync();
            Assert.That(await Task.WhenAny(joining, Task.Delay(2000)), Is.SameAs(joining));
            Assert.That((await joining).Succeeded, Is.False);
            Assert.That(_network.Busy, Is.False);
            Assert.That(_network.HasJoinedSession, Is.False);
            Assert.That(_backend.Loads, Is.Zero);
            _settings.operationTimeoutSeconds = 3;
            _adapter.OnSnapshotRequested = null;
            Assert.That((await _network.JoinSessionAsync()).Succeeded, Is.True);
            Assert.That(_network.HasJoinedSession, Is.True);
        }

        /// <summary>Adapter cancellation/unsubscription exceptions cannot retain tickets, subscriptions or admission ownership on stop.</summary>
        /// <param name="unsubscribeThrows">Caller-supplied bool input selecting the unsubscribe throws for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TestCase(false)]
        [TestCase(true)]
        public async Task DisposeSettlesQueuedWorkWhenAdapterCleanupCallbacksThrow(bool unsubscribeThrows)
        {
            _adapter.SnapshotWait = new TaskCompletionSource<ForgeSceneSessionSnapshot>();
            _adapter.ThrowOnUnsubscribe = unsubscribeThrows;
            IDisposable registration = null;
            _adapter.ObserveSnapshotCancellation = token => registration = token.Register(() =>
                throw new InvalidOperationException("The adapter cancellation callback failed."));
            try
            {
                Task<SceneLoadResult> joining = _network.JoinSessionAsync();
                _adapter.Emit(Ticket(1, FORGE_SCENE_OPERATION.ADD, Main));
                Task<SceneLoadResult> queued = _network.LastOperation;
                Assert.That(queued.IsCompleted, Is.False);
                Assert.DoesNotThrow(() => _network.Dispose());
                Assert.That(await Task.WhenAny(joining, Task.Delay(2000)), Is.SameAs(joining));
                Assert.That(await Task.WhenAny(queued, Task.Delay(2000)), Is.SameAs(queued));
                Assert.That((await joining).Succeeded, Is.False);
                Assert.That((await queued).Succeeded, Is.False);
                Assert.That(_network.Busy, Is.False);
                Assert.That(_adapter.SubscriberCount, Is.Zero);
                Assert.DoesNotThrow(() => _network.Dispose(), "Repeated disposal is harmless after failed external cleanup.");
            }
            finally { registration?.Dispose(); }
        }

        /// <summary>Tickets arriving during snapshot acquisition wait for trusted session identity and are then applied once.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task SnapshotRaceQueuesAuthorizedChangeUntilSessionEstablished()
        {
            _adapter.SnapshotWait = new TaskCompletionSource<ForgeSceneSessionSnapshot>();
            Task<SceneLoadResult> joining = _network.JoinSessionAsync();
            _adapter.Emit(Ticket(1, FORGE_SCENE_OPERATION.ADD, Main));
            Assert.That(_backend.Loads, Is.Zero);
            _adapter.SnapshotWait.SetResult(_adapter.Snapshot);
            Assert.That((await joining).Succeeded, Is.True);
            Assert.That(_backend.Loads, Is.EqualTo(1));
            Assert.That(_network.CommittedRevision, Is.EqualTo(1));
        }

        /// <summary>Builds an owned request with the selected operation and destination.</summary>
        private static ForgeSceneRequest Request(FORGE_SCENE_OPERATION operation, string path) =>
            new ForgeSceneRequest(operation, FORGE_SCENE_INTENT.SHARED, new[] { path }, path);
        /// <summary>Creates a test authorization ticket at the specified revision.</summary>
        private static ForgeSceneTicket Ticket(long revision, FORGE_SCENE_OPERATION operation, string path) =>
            new ForgeSceneTicket("change-" + revision, "session", revision, Request(operation, path));
        /// <summary>Yields while waiting for an asynchronous fixture condition to become true.</summary>
        private static async Task Until(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(2);
            while (!condition() && DateTime.UtcNow < deadline) await Task.Yield();
            Assert.That(condition(), Is.True, "Expected asynchronous boundary was not reached.");
        }

        /// <summary>Simulates a set of loaded scenes and active selection for network workflow tests.</summary>
        private sealed class FakeBackend : ISceneBackend
        {
            internal readonly List<string> Scenes = new List<string> { Boot };
            internal int Loads;
            public IReadOnlyList<string> LoadedScenePaths => Scenes;
            public string ActiveScenePath { get; private set; } = Boot;
            /// <summary>Marks fixture paths available to the coordinated loader.</summary>
            public bool CanLoadScene(string path, out string reason) { reason = null; return true; }
            /// <summary>Checks whether the network fixture has loaded the requested scene.</summary>
            public bool IsLoaded(string path) => Scenes.Contains(path);
            /// <summary>Adds the authorized path to the fixture's loaded scene state.</summary>
            public Task LoadAsync(string path, Action<float> progress, CancellationToken token)
            { Loads++; Scenes.Add(path); progress?.Invoke(1); return Task.CompletedTask; }
            /// <summary>Removes the requested path from the fixture's loaded scenes.</summary>
            public Task UnloadAsync(string path, CancellationToken token) { Scenes.Remove(path); return Task.CompletedTask; }
            /// <summary>Records the scene made active by the coordinated transition.</summary>
            public void SetActiveScene(string path) { ActiveScenePath = path; }
        }

        /// <summary>Counts cover and reveal calls without running presentation effects.</summary>
        private sealed class FakePresentation : IScenePresentation
        {
            internal int Covers, Reveals;
            /// <summary>Records each coordinated cover operation.</summary>
            public Task CoverAsync(ScenePresentationSettings settings, CancellationToken token) { Covers++; return Task.CompletedTask; }
            /// <summary>Records each coordinated reveal operation.</summary>
            public Task RevealAsync(ScenePresentationSettings settings, CancellationToken token) { Reveals++; return Task.CompletedTask; }
            /// <summary>Accepts a loading screen request as a no-effect fixture operation.</summary>
            public void ShowLoading(ScenePresentationSettings settings) { }
            /// <summary>Accepts progress as a no-effect fixture operation.</summary>
            public void UpdateProgress(SceneLoadProgress progress) { }
            /// <summary>Accepts a hide request without changing visual state.</summary>
            public void HideLoading() { }
            /// <summary>Accepts an error notification without creating a view.</summary>
            public void ShowError(SceneLoadFailure failure) { }
            /// <summary>Resets the no-effect presentation fixture state.</summary>
            public void Reset() { }
        }

        /// <summary>Supplies controlled scene tickets, snapshots and readiness barriers for the network service.</summary>
        private sealed class FakeAdapter : IForgeSceneNetworkCoordinator
        {
            public bool IsConnected { get; set; } = true;
            public bool HasSceneAuthority { get; set; } = true;
            private Action<ForgeSceneTicket> _authorized;
            public event Action<ForgeSceneTicket> ChangeAuthorized
            {
                add { _authorized += value; }
                remove
                {
                    _authorized -= value;
                    if (ThrowOnUnsubscribe) throw new InvalidOperationException("The adapter unsubscribe callback failed.");
                }
            }
            internal ForgeSceneSessionSnapshot Snapshot = new ForgeSceneSessionSnapshot("session", 0, Array.Empty<string>(), "");
            internal TaskCompletionSource<ForgeSceneSessionSnapshot> SnapshotWait;
            internal TaskCompletionSource<bool> Barrier, JoinAdmission;
            internal bool BroadcastRequestTwice;
            internal Action OnSnapshotRequested;
            internal Action<CancellationToken> ObserveSnapshotCancellation;
            internal bool ThrowOnUnsubscribe;
            internal int Requests, ReadySuccess, JoinSuccess;
            internal int SubscriberCount => _authorized?.GetInvocationList().Length ?? 0;
            /// <summary>Records the request and returns its authorized ticket, with optional repeat delivery.</summary>
            public Task<ForgeSceneTicket> RequestChangeAsync(ForgeSceneRequest request, CancellationToken token)
            {
                Requests++;
                var ticket = new ForgeSceneTicket("change-1", "session", 1, request);
                if (BroadcastRequestTwice) { Emit(ticket); Emit(ticket); }
                return Task.FromResult(ticket);
            }
            /// <summary>Records successful readiness from the local scene operation.</summary>
            public Task ReportReadyAsync(ForgeSceneTicket ticket, bool success, string reason, CancellationToken token)
            { if (success) ReadySuccess++; return Task.CompletedTask; }
            /// <summary>Returns the controlled readiness barrier or an already completed task.</summary>
            public Task WaitForPlayersReadyAsync(ForgeSceneTicket ticket, CancellationToken token) => Barrier?.Task ?? Task.CompletedTask;
            /// <summary>Captures the snapshot request and its cancellation token before returning the selected result.</summary>
            public Task<ForgeSceneSessionSnapshot> GetSessionSnapshotAsync(CancellationToken token)
            { OnSnapshotRequested?.Invoke(); ObserveSnapshotCancellation?.Invoke(token); return SnapshotWait?.Task ?? Task.FromResult(Snapshot); }
            /// <summary>Records successful snapshot readiness and optionally waits for join admission.</summary>
            public Task ReportSnapshotReadyAsync(ForgeSceneSessionSnapshot snapshot, bool success, string reason, CancellationToken token)
            { if (success) JoinSuccess++; return success && JoinAdmission != null ? JoinAdmission.Task : Task.CompletedTask; }
            /// <summary>Delivers a scene ticket to the currently subscribed network handler.</summary>
            internal void Emit(ForgeSceneTicket ticket) => _authorized?.Invoke(ticket);
        }
    }
}
