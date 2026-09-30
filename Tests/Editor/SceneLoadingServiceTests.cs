// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading.Tests
{
    public sealed class SceneLoadingServiceTests
    {
        private const string Bootstrap = "Assets/Bootstrap.unity";
        private const string Old = "Assets/Old.unity";
        private const string First = "Assets/First.unity";
        private const string Second = "Assets/Second.unity";
        private SceneLoadingSettings _settings;
        private Backend _backend;
        private Presentation _presentation;
        private InputBlocker _input;
        private SceneLoadingService _service;

        [SetUp]
        public void SetUp()
        {
            _settings = new SceneLoadingSettings { bootstrapScenePath = Bootstrap };
            _settings.presentationDefaults.fadeSeconds = 0;
            _settings.destinations.Add(Destination("next", First, Second));
            _settings.destinations.Add(Destination("safe", Old));
            _settings.safeDestinationId = "safe";
            _backend = new Backend(Bootstrap, Old) { ActiveScenePath = Old };
            _presentation = new Presentation();
            _input = new InputBlocker();
            _service = new SceneLoadingService(_settings, _backend, _presentation, _input);
        }

        [TearDown]
        public async Task TearDown() { await _service.StopAsync(); }

        [Test]
        public async Task ReplacementUnloadsOutgoingBeforeFirstIncomingAndRetainsBootstrap()
        {
            SceneLoadResult result = await _service.LoadDestinationAsync("next");
            Assert.That(result.Succeeded, Is.True);
            Assert.That(_backend.Actions.IndexOf("unload:" + Old), Is.LessThan(_backend.Actions.IndexOf("load:" + First)));
            Assert.That(_backend.IsLoaded(Bootstrap), Is.True);
            Assert.That(_backend.IsLoaded(Old), Is.False);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(First));
            Assert.That(_input.Active, Is.Zero);
            Assert.That(_service.Busy, Is.False);
        }

        [Test]
        public async Task ExistingIncomingSceneIsRetainedWithoutDuplicateNativeLoad()
        {
            _backend.Loaded.Add(First);
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.True);
            Assert.That(_backend.Actions, Does.Not.Contain("load:" + First));
            Assert.That(_backend.Actions, Does.Not.Contain("unload:" + First));
        }

        [Test]
        public async Task AdditiveDefaultIsSilentNonblockingAndPreservesActiveScene()
        {
            Assert.That((await _service.LoadAdditiveAsync(First)).Succeeded, Is.True);
            Assert.That(_presentation.Actions, Is.Empty);
            Assert.That(_input.Acquisitions, Is.Zero);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Old));
            Assert.That(_backend.IsLoaded(Old), Is.True);
            Assert.That((await _service.LoadAdditiveAsync(First)).Succeeded, Is.True);
            Assert.That(_backend.Actions.FindAll(action => action == "load:" + First).Count, Is.EqualTo(1));
        }

        [Test]
        public async Task BackgroundUnloadDoesNotChangeOtherActiveScene()
        {
            _backend.Loaded.Add(First);
            Assert.That((await _service.UnloadAsync(First)).Succeeded, Is.True);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Old));
            Assert.That(_presentation.Actions, Is.Empty);
            Assert.That(_input.Acquisitions, Is.Zero);
        }

        [Test]
        public async Task UnloadingActiveGameplayFallsBackToRetainedBootstrap()
        {
            Assert.That((await _service.UnloadAsync(Old)).Succeeded, Is.True);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Bootstrap));
            Assert.That(_backend.IsLoaded(Bootstrap), Is.True);
        }

        [Test]
        public async Task BootstrapAndDuplicateDestinationRequestsAreRejectedBeforeMutation()
        {
            Assert.That((await _service.UnloadAsync(Bootstrap)).Succeeded, Is.False);
            Assert.That((await _service.LoadDestinationAsync(Destination("invalid", First, First))).Succeeded, Is.False);
            Assert.That(_backend.Actions, Is.Empty);
        }

        [Test]
        public async Task UnavailableDestinationIsRejectedBeforeOutgoingSceneUnloads()
        {
            _backend.Unavailable.Add(Second);
            SceneLoadResult result = await _service.LoadDestinationAsync("next");
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Error, Does.Contain("unavailable"));
            Assert.That(_backend.IsLoaded(Old), Is.True);
            Assert.That(_backend.Actions, Is.Empty);
        }

        [Test]
        public async Task MissingMainSceneIsRejectedWithoutMutation()
        {
            SceneDestination destination = Destination("invalid", First);
            destination.mainScenePath = Second;
            Assert.That((await _service.LoadDestinationAsync(destination)).Succeeded, Is.False);
            Assert.That(_backend.Actions, Is.Empty);
        }

        [Test]
        public void GroupSelectsMainSceneOverrideAndCopiesMutablePresentation()
        {
            _settings.sceneOverrides.Add(new ScenePresentationOverride
            {
                scenePath = First,
                presentation = new ScenePresentationSettings { transition = SCENE_TRANSITION.CUSTOM, customTransitionResource = "Particle", loadingBarColor = Color.red }
            });
            ScenePresentationSettings resolved = _settings.ResolvePresentation(First);
            Assert.That(resolved.customTransitionResource, Is.EqualTo("Particle"));
            Assert.That(resolved.loadingBarColor, Is.EqualTo(Color.red));
            resolved.gameplayActionMaps.Clear();
            Assert.That(_settings.sceneOverrides[0].presentation.gameplayActionMaps.Count, Is.EqualTo(1));
            Assert.That(_settings.ResolvePresentation(Second).transition, Is.EqualTo(SCENE_TRANSITION.FADE));
        }

        [Test]
        public async Task ZeroDelayShowsImmediatelyAndDisabledScreenIsSeparate()
        {
            _settings.presentationDefaults.loadingScreenDelaySeconds = 0;
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.True);
            Assert.That(_presentation.Actions, Does.Contain("show"));
            _presentation.Actions.Clear();
            _settings.presentationDefaults.loadingScreenEnabled = false;
            Assert.That((await _service.LoadDestinationAsync("safe")).Succeeded, Is.True);
            Assert.That(_presentation.Actions, Does.Not.Contain("show"));
        }

        [Test]
        public async Task FastLoadDoesNotFlashPositiveDelayScreen()
        {
            _settings.presentationDefaults.loadingScreenDelaySeconds = 10;
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.True);
            Assert.That(_presentation.Actions, Does.Not.Contain("show"));
        }

        [Test]
        public async Task LongSetupShowsDelayedScreenWithIndeterminateReadiness()
        {
            _settings.presentationDefaults.loadingScreenDelaySeconds = 0.01f;
            var setup = new TaskCompletionSource<bool>();
            using (_service.Readiness.Register(First, token => setup.Task))
            {
                Task<SceneLoadResult> operation = _service.LoadDestinationAsync("next");
                await Task.Delay(50);
                Assert.That(_presentation.Actions, Does.Contain("show"));
                Assert.That(_service.Progress.Stage, Is.EqualTo(SCENE_LOAD_STAGE.WAITING_FOR_READINESS));
                Assert.That(_service.Progress.Fraction, Is.Null);
                Assert.That(_presentation.Actions, Does.Not.Contain("reveal"));
                setup.SetResult(true);
                Assert.That((await operation).Succeeded, Is.True);
            }
        }

        [Test]
        public async Task ReadinessRegisteredDuringSceneLoadHoldsRevealAndActiveScene()
        {
            var setup = new TaskCompletionSource<bool>();
            IDisposable registration = null;
            _backend.OnLoaded = path => { if (path == First) registration = _service.Readiness.Register(path, token => setup.Task); };
            Task<SceneLoadResult> operation = _service.LoadDestinationAsync("next");
            Assert.That(operation.IsCompleted, Is.False);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Bootstrap));
            Assert.That(_presentation.Actions, Does.Not.Contain("reveal"));
            setup.SetResult(true);
            Assert.That((await operation).Succeeded, Is.True);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(First));
            registration?.Dispose();
        }

        [Test]
        public async Task OverlappingOperationIsRejectedWithoutCompetingEffects()
        {
            var pending = new TaskCompletionSource<bool>();
            _backend.BeforeLoad = (path, token) => pending.Task;
            Task<SceneLoadResult> first = _service.LoadDestinationAsync("next");
            SceneLoadResult second = await _service.LoadAdditiveAsync(Old);
            Assert.That(second.Succeeded, Is.False);
            Assert.That(second.Error, Does.Contain("still running"));
            Assert.That(_presentation.Actions.FindAll(action => action == "cover").Count, Is.EqualTo(1));
            pending.SetResult(true);
            Assert.That((await first).Succeeded, Is.True);
        }

        [Test]
        public async Task TimeoutRetainsLockUntilLateNativeCompletionAndCleansPartialScene()
        {
            _settings.operationTimeoutSeconds = 0.1f;
            var native = new TaskCompletionSource<bool>();
            _backend.BeforeLoad = (path, token) => native.Task;
            SceneLoadResult result = await _service.LoadDestinationAsync("next");
            Assert.That(result.Failure.TimedOut, Is.True);
            Assert.That(_service.Busy, Is.True);
            Assert.That(_service.CanRetry, Is.False);
            Assert.That((await _service.RetryAsync()).Succeeded, Is.False);
            native.SetResult(true);
            await _service.WhenIdle;
            Assert.That(_service.Busy, Is.False);
            Assert.That(_service.CanRetry, Is.True);
            Assert.That(_backend.IsLoaded(First), Is.False);
            Assert.That(_backend.IsLoaded(Bootstrap), Is.True);
            Assert.That(_presentation.Actions, Does.Not.Contain("reveal"));
            Assert.That(_input.Active, Is.Zero);
        }

        [Test]
        public async Task FailedReadinessCleansPartialLoadsThenRetryAndSafeDestinationWork()
        {
            IDisposable registration = _service.Readiness.Register(First, token => Task.FromException(new InvalidOperationException("Setup failed.")));
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.False);
            await _service.WhenIdle;
            Assert.That(_backend.IsLoaded(First), Is.False);
            Assert.That(_backend.IsLoaded(Second), Is.False);
            registration.Dispose();
            Assert.That((await _service.RetryAsync()).Succeeded, Is.True);
            Assert.That((await _service.ReturnToSafeDestinationAsync()).Succeeded, Is.True);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Old));
        }

        [Test]
        public async Task StopReleasesInputAndPresentationBeforeUncancelableNativeDrain()
        {
            var native = new TaskCompletionSource<bool>();
            _backend.BeforeLoad = (path, token) => native.Task;
            Task<SceneLoadResult> operation = _service.LoadDestinationAsync("next");
            Assert.That(_input.Active, Is.EqualTo(1));
            Task stop = _service.StopAsync();
            Assert.That(_input.Active, Is.Zero);
            Assert.That(_presentation.Actions[_presentation.Actions.Count - 1], Is.EqualTo("reset"));
            Assert.That(stop.IsCompleted, Is.False);
            native.SetResult(true);
            await stop;
            Assert.That((await operation).Succeeded, Is.False);
            Assert.That(_backend.IsLoaded(First), Is.False);
            Assert.That((await _service.LoadDestinationAsync("safe")).Succeeded, Is.False);
            Assert.That(_input.Disposals, Is.EqualTo(1));
        }

        [Test]
        public async Task EntryPolicyIsPureBeforeLoadingAndCommitWaitsForReadiness()
        {
            var policy = new Policy { Allow = false };
            await _service.StopAsync();
            _service = new SceneLoadingService(_settings, _backend, _presentation, _input, policy: policy);
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.False);
            Assert.That(policy.Commits, Is.Zero);
            Assert.That(_backend.Actions, Is.Empty);
            policy.Allow = true;
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.True);
            Assert.That(policy.Commits, Is.EqualTo(1));
        }

        [Test]
        public async Task SharedReadinessBarrierFollowsLocalHooksAndPrecedesActiveSceneAndReveal()
        {
            var barrier = new TaskCompletionSource<bool>();
            bool localReady = false;
            _service.Readiness.Register(First, token => { localReady = true; return Task.CompletedTask; });
            var request = new SceneLoadRequest(SCENE_LOAD_MODE.REPLACE_GAMEPLAY, Destination("shared", First), true, true,
                token => { Assert.That(localReady, Is.True); return barrier.Task; });
            Task<SceneLoadResult> operation = _service.ExecuteAsync(request);
            Assert.That(_service.Progress.Message, Is.EqualTo("Waiting for players."));
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Bootstrap));
            barrier.SetResult(true);
            Assert.That((await operation).Succeeded, Is.True);
        }

        [Test]
        public async Task AcceptedDestinationIsIndependentOfLaterAuthoringMutation()
        {
            var pending = new TaskCompletionSource<bool>();
            _backend.BeforeLoad = (path, token) => pending.Task;
            SceneDestination destination = Destination("snapshot", First, Second);
            Task<SceneLoadResult> operation = _service.LoadDestinationAsync(destination);
            destination.scenePaths.Clear();
            destination.mainScenePath = Old;
            pending.SetResult(true);
            Assert.That((await operation).Succeeded, Is.True);
            Assert.That(_backend.IsLoaded(Second), Is.True);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(First));
        }

        [Test]
        public async Task SharedEmptyUnloadStillWaitsForPlayersAndCannotReuseFailedAuthorization()
        {
            var request = new SceneLoadRequest(SCENE_LOAD_MODE.UNLOAD, new SceneDestination { id = "empty" },
                readyBarrier: token => Task.FromException(new InvalidOperationException("Peer disconnected.")), allowRetry: false);
            Assert.That((await _service.ExecuteAsync(request)).Succeeded, Is.False);
            await _service.WhenIdle;
            Assert.That(_service.CanRetry, Is.False);
            Assert.That((await _service.RetryAsync()).Error, Does.Contain("authorization cannot be reused"));
            Assert.That(_backend.Actions, Is.Empty);
        }

        [Test]
        public async Task CommitDenialCleansLoadedScenesWithoutReveal()
        {
            var policy = new Policy { Allow = true, AllowCommit = false };
            await _service.StopAsync();
            _service = new SceneLoadingService(_settings, _backend, _presentation, _input, policy: policy);
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.False);
            await _service.WhenIdle;
            Assert.That(_backend.IsLoaded(First), Is.False);
            Assert.That(_backend.IsLoaded(Second), Is.False);
            Assert.That(_presentation.Actions, Does.Not.Contain("reveal"));
        }

        [Test]
        public async Task ExplicitAdditiveCannotWeakenConfiguredOrRetainedNoCheatsContent()
        {
            var policy = new Policy { Allow = true };
            await _service.StopAsync();
            _service = new SceneLoadingService(_settings, _backend, _presentation, _input, policy: policy);
            _settings.destinations[0].noCheats = true;
            Assert.That((await _service.LoadAdditiveAsync(First)).Succeeded, Is.True);
            Assert.That(policy.LastNoCheats, Is.True);
            Assert.That((await _service.LoadAdditiveAsync("Assets/Unrestricted.unity")).Succeeded, Is.True);
            Assert.That(policy.LastNoCheats, Is.True);
        }

        [Test]
        public async Task PartialUnloadFailureIsReportedAndNextAttemptRepeatsCleanupBeforeLoading()
        {
            IDisposable setup = _service.Readiness.Register(First, token => Task.FromException(new InvalidOperationException("Setup failed.")));
            _backend.FailUnloads.Add(First);
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.False);
            await _service.WhenIdle;
            Assert.That(_service.Failure.Message, Does.Contain("cleanup also failed"));
            setup.Dispose();
            _backend.FailUnloads.Clear();
            _backend.Actions.Clear();
            Assert.That((await _service.RetryAsync()).Succeeded, Is.True);
            Assert.That(_backend.Actions.IndexOf("unload:" + First), Is.LessThan(_backend.Actions.IndexOf("load:" + First)));
        }

        [Test]
        public async Task BootstrapIdentityCannotChangeDuringSettingsEditing()
        {
            _settings.bootstrapScenePath = Old;
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.True);
            Assert.That(_backend.IsLoaded(Bootstrap), Is.True);
            Assert.That(_backend.IsLoaded(Old), Is.False);
        }

        [Test]
        public async Task CanonicalPathValidationRejectsAliasesBeforeMutation()
        {
            Assert.That((await _service.LoadAdditiveAsync("Assets/Other/../First.unity")).Succeeded, Is.False);
            Assert.That((await _service.LoadAdditiveAsync("Assets//First.unity")).Succeeded, Is.False);
            Assert.That((await _service.LoadAdditiveAsync("First.unity")).Succeeded, Is.False);
            Assert.That(_backend.Actions, Is.Empty);
        }

        [Test]
        public async Task OrdinarySceneReadinessDoesNotNeedRegistrationsAndReportsMeasuredProgressOnly()
        {
            var states = new List<SceneLoadProgress>();
            _service.ProgressChanged += states.Add;
            Assert.That((await _service.LoadAdditiveAsync(First)).Succeeded, Is.True);
            Assert.That(states.Exists(state => state.Stage == SCENE_LOAD_STAGE.LOADING && state.Fraction == 0.3f), Is.True);
            Assert.That(states.TrueForAll(state => state.Stage == SCENE_LOAD_STAGE.LOADING || state.Fraction == null), Is.True);
            Assert.That(new SceneLoadProgress(SCENE_LOAD_STAGE.LOADING, "Unknown measurement", fraction: float.NaN).Fraction, Is.Null);
        }

        [Test]
        public async Task RetainedScenesDoNotRepeatSetupDuringDuplicateAdditiveOrGroupLoads()
        {
            int setups = 0;
            _service.Readiness.Register(First, token => { setups++; return Task.CompletedTask; });
            Assert.That((await _service.LoadAdditiveAsync(First)).Succeeded, Is.True);
            Assert.That((await _service.LoadAdditiveAsync(First)).Succeeded, Is.True);
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.True);
            Assert.That(setups, Is.EqualTo(1));
        }

        [Test]
        public async Task PhysicalBootstrapPresenceCannotBypassInitializationAdmission()
        {
            await _service.StopAsync();
            bool initialized = false;
            _service = new SceneLoadingService(_settings, _backend, _presentation, _input, admissionGuard: () => initialized);
            Assert.That((await _service.LoadAdditiveAsync(First)).Succeeded, Is.False);
            Assert.That(_backend.Actions, Is.Empty);
            initialized = true;
            Assert.That((await _service.LoadAdditiveAsync(First)).Succeeded, Is.True);
        }

        [Test]
        public async Task ExplicitPresentationOverridesProjectSettingsWithoutChangingThem()
        {
            var overrideSettings = new ScenePresentationSettings { fadeSeconds = 0.7f, loadingScreenEnabled = false };
            var request = new SceneLoadRequest(SCENE_LOAD_MODE.REPLACE_GAMEPLAY, Destination("asset", First), true, true,
                presentation: overrideSettings);
            Assert.That((await _service.ExecuteAsync(request)).Succeeded, Is.True);
            Assert.That(_presentation.LastSettings.fadeSeconds, Is.EqualTo(0.7f));
            Assert.That(_settings.presentationDefaults.fadeSeconds, Is.Zero);
            Assert.That(_presentation.Actions, Does.Contain("cover").And.Contain("reveal"));
        }

        [Test]
        public async Task PresentationSnapshotAndRetryRetainAcceptedConfiguration()
        {
            var overrideSettings = new ScenePresentationSettings { fadeSeconds = 0.7f, loadingScreenEnabled = false };
            bool fail = true;
            _backend.BeforeLoad = (path, token) =>
            {
                overrideSettings.fadeSeconds = 9f;
                overrideSettings.gameplayActionMaps.Clear();
                return fail ? Task.FromException(new InvalidOperationException("fixture failure")) : Task.CompletedTask;
            };
            var request = new SceneLoadRequest(SCENE_LOAD_MODE.REPLACE_GAMEPLAY, Destination("asset", First), true, true,
                presentation: overrideSettings);
            Assert.That((await _service.ExecuteAsync(request)).Succeeded, Is.False);
            await _service.WhenIdle;
            fail = false;
            Assert.That((await _service.RetryAsync()).Succeeded, Is.True);
            Assert.That(_presentation.LastSettings.fadeSeconds, Is.EqualTo(0.7f));
            Assert.That(_presentation.LastSettings.gameplayActionMaps, Is.EqualTo(new[] { "Gameplay" }));
        }

        [Test]
        public async Task InvalidPresentationOverrideIsRejectedBeforeOutgoingScenesUnload()
        {
            var request = new SceneLoadRequest(SCENE_LOAD_MODE.REPLACE_GAMEPLAY, Destination("asset", First), true, true,
                presentation: new ScenePresentationSettings { fadeSeconds = float.NaN });
            Assert.That((await _service.ExecuteAsync(request)).Succeeded, Is.False);
            Assert.That(_backend.Actions, Is.Empty);
            Assert.That(_backend.IsLoaded(Old), Is.True);
        }

        private static SceneDestination Destination(string id, params string[] paths)
            => new SceneDestination { id = id, scenePaths = new List<string>(paths), mainScenePath = paths[0] };

        private sealed class Backend : ISceneBackend
        {
            internal readonly List<string> Loaded;
            internal readonly List<string> Actions = new List<string>();
            internal readonly HashSet<string> Unavailable = new HashSet<string>();
            internal readonly HashSet<string> FailUnloads = new HashSet<string>();
            internal Func<string, CancellationToken, Task> BeforeLoad;
            internal Action<string> OnLoaded;
            public IReadOnlyList<string> LoadedScenePaths => Loaded;
            public string ActiveScenePath { get; set; }
            internal Backend(params string[] paths) { Loaded = new List<string>(paths); }
            public bool CanLoadScene(string path, out string reason) { reason = Unavailable.Contains(path) ? "Scene unavailable: " + path : ""; return reason.Length == 0; }
            public bool IsLoaded(string path) => Loaded.Contains(path);
            public async Task LoadAsync(string path, Action<float> progress, CancellationToken token)
            {
                Actions.Add("load:" + path);
                progress(0.3f);
                if (BeforeLoad != null) await BeforeLoad(path, token);
                Loaded.Add(path);
                OnLoaded?.Invoke(path);
                progress(1f);
                token.ThrowIfCancellationRequested();
            }
            public Task UnloadAsync(string path, CancellationToken token)
            {
                Actions.Add("unload:" + path);
                if (FailUnloads.Contains(path)) return Task.FromException(new InvalidOperationException("Unload failed: " + path));
                Loaded.Remove(path);
                return Task.CompletedTask;
            }
            public void SetActiveScene(string path) { ActiveScenePath = path; Actions.Add("active:" + path); }
        }

        private sealed class Presentation : IScenePresentation
        {
            internal readonly List<string> Actions = new List<string>();
            internal ScenePresentationSettings LastSettings;
            public Task CoverAsync(ScenePresentationSettings settings, CancellationToken token) { LastSettings = settings; Actions.Add("cover"); return Task.CompletedTask; }
            public Task RevealAsync(ScenePresentationSettings settings, CancellationToken token) { Actions.Add("reveal"); return Task.CompletedTask; }
            public void ShowLoading(ScenePresentationSettings settings) => Actions.Add("show");
            public void UpdateProgress(SceneLoadProgress progress) { }
            public void HideLoading() => Actions.Add("hide");
            public void ShowError(SceneLoadFailure failure) => Actions.Add("error");
            public void Reset() => Actions.Add("reset");
        }

        private sealed class InputBlocker : ISceneInputBlocker
        {
            internal int Active;
            internal int Acquisitions;
            internal int Disposals;
            public IDisposable Acquire(ScenePresentationSettings settings) { Active++; Acquisitions++; return new Lease(this); }
            private sealed class Lease : IDisposable
            {
                private InputBlocker _owner;
                internal Lease(InputBlocker owner) { _owner = owner; }
                public void Dispose() { if (_owner == null) return; _owner.Active--; _owner.Disposals++; _owner = null; }
            }
        }

        private sealed class Policy : ISceneEntryPolicy
        {
            internal bool Allow;
            internal bool AllowCommit = true;
            internal int Commits;
            internal bool LastNoCheats;
            public bool TryEnter(SceneDestination destination, out string reason) { LastNoCheats = destination.noCheats; reason = Allow ? "" : "Entry denied."; return Allow; }
            public bool CommitEntry(SceneDestination destination, out string reason) { Commits++; reason = AllowCommit ? "" : "Entry policy changed."; return AllowCommit; }
        }
    }
}
