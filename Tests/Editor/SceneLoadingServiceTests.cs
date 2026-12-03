// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading.Tests
{
    /// <summary>Exercises Scene Loading Service behavior with isolated inputs and owned fixture cleanup.</summary>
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

        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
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

        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TearDown]
        public async Task TearDown() { await _service.StopAsync(); }

        /// <summary>Asserts replacement Unloads Outgoing Before First Incoming And Retains Bootstrap using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts existing Incoming Scene Is Retained Without Duplicate Native Load using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task ExistingIncomingSceneIsRetainedWithoutDuplicateNativeLoad()
        {
            _backend.Loaded.Add(First);
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.True);
            Assert.That(_backend.Actions, Does.Not.Contain("load:" + First));
            Assert.That(_backend.Actions, Does.Not.Contain("unload:" + First));
        }

        /// <summary>Asserts additive Default Is Silent Nonblocking And Preserves Active Scene using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts background Unload Does Not Change Other Active Scene using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task BackgroundUnloadDoesNotChangeOtherActiveScene()
        {
            _backend.Loaded.Add(First);
            Assert.That((await _service.UnloadAsync(First)).Succeeded, Is.True);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Old));
            Assert.That(_presentation.Actions, Is.Empty);
            Assert.That(_input.Acquisitions, Is.Zero);
        }

        /// <summary>Asserts unloading Active Gameplay Falls Back To Retained Bootstrap using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task UnloadingActiveGameplayFallsBackToRetainedBootstrap()
        {
            Assert.That((await _service.UnloadAsync(Old)).Succeeded, Is.True);
            Assert.That(_backend.ActiveScenePath, Is.EqualTo(Bootstrap));
            Assert.That(_backend.IsLoaded(Bootstrap), Is.True);
        }

        /// <summary>Asserts bootstrap And Duplicate Destination Requests Are Rejected Before Mutation using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task BootstrapAndDuplicateDestinationRequestsAreRejectedBeforeMutation()
        {
            Assert.That((await _service.UnloadAsync(Bootstrap)).Succeeded, Is.False);
            Assert.That((await _service.LoadDestinationAsync(Destination("invalid", First, First))).Succeeded, Is.False);
            Assert.That(_backend.Actions, Is.Empty);
        }

        /// <summary>Asserts unavailable Destination Is Rejected Before Outgoing Scene Unloads using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts missing Main Scene Is Rejected Without Mutation using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task MissingMainSceneIsRejectedWithoutMutation()
        {
            SceneDestination destination = Destination("invalid", First);
            destination.mainScenePath = Second;
            Assert.That((await _service.LoadDestinationAsync(destination)).Succeeded, Is.False);
            Assert.That(_backend.Actions, Is.Empty);
        }

        /// <summary>Asserts group Selects Main Scene Override And Copies Mutable Presentation using isolated fixture state.</summary>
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

        /// <summary>Asserts zero Delay Shows Immediately And Disabled Screen Is Separate using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts fast Load Does Not Flash Positive Delay Screen using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task FastLoadDoesNotFlashPositiveDelayScreen()
        {
            _settings.presentationDefaults.loadingScreenDelaySeconds = 10;
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.True);
            Assert.That(_presentation.Actions, Does.Not.Contain("show"));
        }

        /// <summary>Asserts long Setup Shows Delayed Screen With Indeterminate Readiness using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts readiness Registered During Scene Load Holds Reveal And Active Scene using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts overlapping Operation Is Rejected Without Competing Effects using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts timeout Retains Lock Until Late Native Completion And Cleans Partial Scene using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Checks caller cancellation reports promptly while accepted native work drains and releases its partial scene.</summary>
        /// <returns>The completed cancellation and cleanup verification.</returns>
        [Test]
        public async Task CallerCancellationRetainsLockUntilNativeDrain()
        {
            using var caller = new CancellationTokenSource();
            var native = new TaskCompletionSource<bool>();
            _backend.BeforeLoad = (path, token) => native.Task;
            Task<SceneLoadResult> operation = _service.LoadAdditiveAsync(First, cancellationToken: caller.Token);
            try
            {
                caller.Cancel();
                Assert.That(await Task.WhenAny(operation, Task.Delay(2000)), Is.SameAs(operation));
                SceneLoadResult result = await operation;
                Assert.That(result.Succeeded, Is.False);
                Assert.That(result.Failure.TimedOut, Is.False);
                Assert.That(result.Failure.IsDraining, Is.True);
                Assert.That(_service.Busy, Is.True);
                Assert.That((await _service.LoadAdditiveAsync(Second)).Succeeded, Is.False);
            }
            finally
            {
                native.TrySetResult(true);
                await _service.WhenIdle;
            }
            Assert.That(_service.Busy, Is.False);
            Assert.That(_backend.IsLoaded(First), Is.False);
            Assert.That(_backend.IsLoaded(Old), Is.True);
            Assert.That(_backend.IsLoaded(Bootstrap), Is.True);
            Assert.That(_presentation.Actions, Does.Not.Contain("reveal"));
        }

        /// <summary>Asserts failed Readiness Cleans Partial Loads Then Retry And Safe Destination Work using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts stop Releases Input And Presentation Before Uncancelable Native Drain using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts entry Policy Is Pure Before Loading And Commit Waits For Readiness using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts shared Readiness Barrier Follows Local Hooks And Precedes Active Scene And Reveal using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts accepted Destination Is Independent Of Later Authoring Mutation using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts shared Empty Unload Still Waits For Players And Cannot Reuse Failed Authorization using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts commit Denial Cleans Loaded Scenes Without Reveal using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts explicit Additive Cannot Weaken Configured Or Retained No Cheats Content using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Reads loaded scenes only when current restrictions can affect additive admission.</summary>
        /// <returns>The completed validation and fixture cleanup task.</returns>
        [Test]
        public async Task RestrictionAdmissionUsesCurrentSettingsAndRetainedScenes()
        {
            var policy = new Policy { Allow = false };
            await _service.StopAsync();
            _service = new SceneLoadingService(_settings, _backend, _presentation, _input, policy: policy);

            Assert.That((await _service.LoadAdditiveAsync(First)).Error, Is.EqualTo("Entry denied."));
            Assert.That(policy.LastNoCheats, Is.False);
            Assert.That(_backend.LoadedScenePathReads, Is.Zero);

            _settings.destinations[1].noCheats = true;
            Assert.That((await _service.LoadAdditiveAsync(First)).Error, Is.EqualTo("Entry denied."));
            Assert.That(policy.LastNoCheats, Is.True);
            Assert.That(_backend.LoadedScenePathReads, Is.EqualTo(1));

            Assert.That((await _service.LoadDestinationAsync("next")).Error, Is.EqualTo("Entry denied."));
            Assert.That(policy.LastNoCheats, Is.False);
            Assert.That(_backend.LoadedScenePathReads, Is.EqualTo(1));
            Assert.That(_backend.Actions, Is.Empty);
        }

        /// <summary>Asserts partial Unload Failure Is Reported And Next Attempt Repeats Cleanup Before Loading using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts bootstrap Identity Cannot Change During Settings Editing using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task BootstrapIdentityCannotChangeDuringSettingsEditing()
        {
            _settings.bootstrapScenePath = Old;
            Assert.That((await _service.LoadDestinationAsync("next")).Succeeded, Is.True);
            Assert.That(_backend.IsLoaded(Bootstrap), Is.True);
            Assert.That(_backend.IsLoaded(Old), Is.False);
        }

        /// <summary>Asserts canonical Path Validation Rejects Aliases Before Mutation using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task CanonicalPathValidationRejectsAliasesBeforeMutation()
        {
            Assert.That((await _service.LoadAdditiveAsync("Assets/Other/../First.unity")).Succeeded, Is.False);
            Assert.That((await _service.LoadAdditiveAsync("Assets//First.unity")).Succeeded, Is.False);
            Assert.That((await _service.LoadAdditiveAsync("First.unity")).Succeeded, Is.False);
            Assert.That(_backend.Actions, Is.Empty);
        }

        /// <summary>Asserts ordinary Scene Readiness Does Not Need Registrations And Reports Measured Progress Only using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Coalesces identical presented measurements for each scene and retains distinct values and stages.</summary>
        [Test]
        public async Task LoadingProgressPublishesDistinctMeasurementsForEachScene()
        {
            _backend.Samples = new[] { 0f, -0.1f, 0.25f, 0.25f, float.NaN, float.PositiveInfinity, 0.2f, 1.5f, 1f };
            var events = new List<SceneLoadProgress>();
            var displayed = new List<SceneLoadProgress>();
            _service.ProgressChanged += events.Add;
            _presentation.OnProgress = displayed.Add;

            var result = await _service.LoadDestinationAsync("next");
            Assert.That(result.Succeeded, Is.True);
            Assert.That(displayed, Is.EqualTo(events));
            foreach (string path in new[] { First, Second })
            {
                var fractions = events.Where(state => state.Stage == SCENE_LOAD_STAGE.LOADING && state.ScenePath == path)
                    .Select(state => state.Fraction);
                Assert.That(fractions, Is.EqualTo(new float?[] { 0f, 0.25f, null, 0.2f, 1f }), path);
            }
            Assert.That(events.Exists(state => state.Stage == SCENE_LOAD_STAGE.WAITING_FOR_READINESS), Is.True);
            Assert.That(events.Exists(state => state.Stage == SCENE_LOAD_STAGE.COMPLETE), Is.True);
        }

        /// <summary>Asserts retained Scenes Do Not Repeat Setup During Duplicate Additive Or Group Loads using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts physical Bootstrap Presence Cannot Bypass Initialization Admission using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts explicit Presentation Overrides Project Settings Without Changing Them using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts presentation Snapshot And Retry Retain Accepted Configuration using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts invalid Presentation Override Is Rejected Before Outgoing Scenes Unload using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task InvalidPresentationOverrideIsRejectedBeforeOutgoingScenesUnload()
        {
            var request = new SceneLoadRequest(SCENE_LOAD_MODE.REPLACE_GAMEPLAY, Destination("asset", First), true, true,
                presentation: new ScenePresentationSettings { fadeSeconds = float.NaN });
            Assert.That((await _service.ExecuteAsync(request)).Succeeded, Is.False);
            Assert.That(_backend.Actions, Is.Empty);
            Assert.That(_backend.IsLoaded(Old), Is.True);
        }

        /// <summary>Creates an authored test destination whose first scene is the main scene.</summary>
        private static SceneDestination Destination(string id, params string[] paths)
            => new SceneDestination { id = id, scenePaths = new List<string>(paths), mainScenePath = paths[0] };

        /// <summary>Simulates scene ownership and loading failures without changing Unity scenes.</summary>
        private sealed class Backend : ISceneBackend
        {
            internal readonly List<string> Loaded;
            internal readonly List<string> Actions = new List<string>();
            internal readonly HashSet<string> Unavailable = new HashSet<string>();
            internal readonly HashSet<string> FailUnloads = new HashSet<string>();
            internal Func<string, CancellationToken, Task> BeforeLoad;
            internal Action<string> OnLoaded;
            internal float[] Samples = { 0.3f };
            internal int LoadedScenePathReads;
            /// <summary>Records each request for the currently loaded scene inventory.</summary>
            public IReadOnlyList<string> LoadedScenePaths
            {
                get
                {
                    LoadedScenePathReads++;
                    return Loaded;
                }
            }
            public string ActiveScenePath { get; set; }
            /// <summary>Seeds the controlled backend with the supplied loaded scene paths.</summary>
            internal Backend(params string[] paths) { Loaded = new List<string>(paths); }
            /// <summary>Reports the configured availability of a scene and its blocking reason.</summary>
            public bool CanLoadScene(string path, out string reason) { reason = Unavailable.Contains(path) ? "Scene unavailable: " + path : ""; return reason.Length == 0; }
            /// <summary>Checks whether the fixture backend currently owns the loaded scene.</summary>
            public bool IsLoaded(string path) => Loaded.Contains(path);
            /// <summary>Applies controlled completion, cancellation or failure to the requested load.</summary>
            public async Task LoadAsync(string path, Action<float> progress, CancellationToken token)
            {
                Actions.Add("load:" + path);
                foreach (float sample in Samples) progress(sample);
                if (BeforeLoad != null) await BeforeLoad(path, token);
                Loaded.Add(path);
                OnLoaded?.Invoke(path);
                progress(1f);
                token.ThrowIfCancellationRequested();
            }
            /// <summary>Removes the requested scene from fixture ownership or returns the configured failure.</summary>
            public Task UnloadAsync(string path, CancellationToken token)
            {
                Actions.Add("unload:" + path);
                if (FailUnloads.Contains(path)) return Task.FromException(new InvalidOperationException("Unload failed: " + path));
                Loaded.Remove(path);
                return Task.CompletedTask;
            }
            /// <summary>Records the active scene selected by the service.</summary>
            public void SetActiveScene(string path) { ActiveScenePath = path; Actions.Add("active:" + path); }
        }

        /// <summary>Records the service's presentation sequence and current settings.</summary>
        private sealed class Presentation : IScenePresentation
        {
            internal readonly List<string> Actions = new List<string>();
            internal ScenePresentationSettings LastSettings;
            internal Action<SceneLoadProgress> OnProgress;
            /// <summary>Records the cover operation and the effective presentation settings.</summary>
            public Task CoverAsync(ScenePresentationSettings settings, CancellationToken token) { LastSettings = settings; Actions.Add("cover"); return Task.CompletedTask; }
            /// <summary>Records the reveal operation and the effective presentation settings.</summary>
            public Task RevealAsync(ScenePresentationSettings settings, CancellationToken token) { Actions.Add("reveal"); return Task.CompletedTask; }
            /// <summary>Records when the loading screen becomes visible.</summary>
            public void ShowLoading(ScenePresentationSettings settings) => Actions.Add("show");
            /// <summary>Accepts progress without starting presentation work.</summary>
            public void UpdateProgress(SceneLoadProgress progress) => OnProgress?.Invoke(progress);
            /// <summary>Records when the loading screen is hidden.</summary>
            public void HideLoading() => Actions.Add("hide");
            /// <summary>Records that the service presented the operation error.</summary>
            public void ShowError(SceneLoadFailure failure) => Actions.Add("error");
            /// <summary>Records the presentation reset requested by the service.</summary>
            public void Reset() => Actions.Add("reset");
        }

        /// <summary>Counts acquired and released blocker leases for service lifecycle checks.</summary>
        private sealed class InputBlocker : ISceneInputBlocker
        {
            internal int Active;
            internal int Acquisitions;
            internal int Disposals;
            /// <summary>Acquires a tracked blocker lease and increments the active count.</summary>
            public IDisposable Acquire(ScenePresentationSettings settings) { Active++; Acquisitions++; return new Lease(this); }
            /// <summary>Owns one fixture blocker acquisition until it is released.</summary>
            private sealed class Lease : IDisposable
            {
                private InputBlocker _owner;
                /// <summary>Records the blocker whose acquisition this token owns.</summary>
                internal Lease(InputBlocker owner) { _owner = owner; }
                /// <summary>Releases the acquisition once and records the disposal.</summary>
                public void Dispose() { if (_owner == null) return; _owner.Active--; _owner.Disposals++; _owner = null; }
            }
        }

        /// <summary>Supplies controlled entry admission and commit results for the service.</summary>
        private sealed class Policy : ISceneEntryPolicy
        {
            internal bool Allow;
            internal bool AllowCommit = true;
            internal int Commits;
            internal bool LastNoCheats;
            /// <summary>Records the destination's cheat policy and returns the configured admission result.</summary>
            public bool TryEnter(SceneDestination destination, out string reason) { LastNoCheats = destination.noCheats; reason = Allow ? "" : "Entry denied."; return Allow; }
            /// <summary>Records a commit attempt and reports the configured policy result.</summary>
            public bool CommitEntry(SceneDestination destination, out string reason) { Commits++; reason = AllowCommit ? "" : "Entry policy changed."; return AllowCommit; }
        }
    }
}
