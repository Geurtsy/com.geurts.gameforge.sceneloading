// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>
    /// Single-owner orchestration for local scene changes. Call on Unity's main thread.
    /// Timeout ends the request, but the operation lock remains held until real engine work and cleanup finish.
    /// </summary>
    public sealed class SceneLoadingService
    {
        private readonly SceneLoadingSettings _settings;
        private readonly ISceneBackend _backend;
        private readonly IScenePresentation _presentation;
        private readonly ISceneInputBlocker _inputBlocker;
        private readonly ISceneEntryPolicy _policy;
        private readonly string _bootstrapScenePath;
        private readonly Func<bool> _admissionGuard;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private CancellationTokenSource _operationCancellation;
        private IDisposable _inputLease;
        private SceneLoadRequest _retryRequest;
        private Task _runner = Task.CompletedTask;
        private bool _stopped;
        private readonly HashSet<string> _unpreparedScenes = new HashSet<string>(StringComparer.Ordinal);

        public SceneReadinessRegistry Readiness { get; }
        public bool Busy { get; private set; }
        public bool CanRetry => !_stopped && !Busy && _retryRequest != null;
        public SceneLoadFailure Failure { get; private set; }
        public SceneLoadProgress Progress { get; private set; } = new SceneLoadProgress(SCENE_LOAD_STAGE.IDLE, "Ready.");
        public Task WhenIdle => _runner;
        // Explicit Enumerable calls avoid binding unrelated Immutable extension overloads in Unity's reference pack.
        public IReadOnlyList<string> GameplayScenePaths => Enumerable.ToArray(Enumerable.Where(_backend.LoadedScenePaths, path => path != _bootstrapScenePath));
        /// <summary>Reports stages, scenes and distinct normalized loading measurements.</summary>
        public event Action<SceneLoadProgress> ProgressChanged;
        public event Action<SceneLoadFailure> Failed;

        /// <summary>Creates a service using God settings and explicitly supplied engine/presentation adapters.</summary>
        public SceneLoadingService(SceneLoadingSettings settings, ISceneBackend backend, IScenePresentation presentation,
            ISceneInputBlocker inputBlocker, SceneReadinessRegistry readinessRegistry = null, ISceneEntryPolicy policy = null,
            Func<bool> admissionGuard = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _bootstrapScenePath = settings.bootstrapScenePath;
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _presentation = presentation ?? throw new ArgumentNullException(nameof(presentation));
            _inputBlocker = inputBlocker;
            _policy = policy;
            _admissionGuard = admissionGuard;
            Readiness = readinessRegistry ?? new SceneReadinessRegistry();
            ForgeLog.RegisterTopics("Scene Loading");
        }

        /// <summary>Replaces gameplay with the configured destination, unloading outgoing scenes first and retaining bootstrap.</summary>
        /// <param name="destinationId">Caller-supplied string input selecting the destination id for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<SceneLoadResult> LoadDestinationAsync(string destinationId, CancellationToken cancellationToken = default)
        {
            SceneDestination destination = _settings.FindDestination(destinationId);
            return destination == null
                ? Task.FromResult(SceneLoadResult.Rejected("Destination is not configured: " + destinationId))
                : LoadDestinationAsync(destination, cancellationToken);
        }

        /// <summary>Loads an explicit destination snapshot, including Editor startup groups or network-authorized destinations.</summary>
        /// <param name="destination">Caller-supplied SceneDestination input selecting the destination for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<SceneLoadResult> LoadDestinationAsync(SceneDestination destination, CancellationToken cancellationToken = default)
            => ExecuteAsync(new SceneLoadRequest(SCENE_LOAD_MODE.REPLACE_GAMEPLAY, destination, true, true), cancellationToken);

        /// <summary>Loads an individual scene without effects or input blocking unless presentation is explicitly requested.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="withPresentation">Caller-supplied bool input selecting the with presentation for this operation.</param>
        /// <param name="setActive">Caller-supplied bool input selecting the set active for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<SceneLoadResult> LoadAdditiveAsync(string scenePath, bool withPresentation = false, bool setActive = false, CancellationToken cancellationToken = default)
            => ExecuteAsync(new SceneLoadRequest(SCENE_LOAD_MODE.LOAD_ADDITIVE, SingleScene(scenePath), withPresentation, setActive), cancellationToken);

        /// <summary>Unloads one gameplay scene, retaining bootstrap and leaving other scenes running.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="withPresentation">Caller-supplied bool input selecting the with presentation for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<SceneLoadResult> UnloadAsync(string scenePath, bool withPresentation = false, CancellationToken cancellationToken = default)
            => ExecuteAsync(new SceneLoadRequest(SCENE_LOAD_MODE.UNLOAD, SingleScene(scenePath), withPresentation), cancellationToken);

        /// <summary>Retries a failed snapshot after native work and cleanup have drained.</summary>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<SceneLoadResult> RetryAsync(CancellationToken cancellationToken = default)
            => CanRetry ? ExecuteAsync(_retryRequest, cancellationToken)
                : Task.FromResult(SceneLoadResult.Rejected(Busy ? "Wait for the previous engine operation and cleanup to finish before retrying."
                    : !string.IsNullOrEmpty(Failure?.RetryUnavailableReason) ? Failure.RetryUnavailableReason : "There is no failed request available to retry."));

        /// <summary>Loads the configured safe destination after any pending engine operation has drained.</summary>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<SceneLoadResult> ReturnToSafeDestinationAsync(CancellationToken cancellationToken = default)
            => string.IsNullOrWhiteSpace(_settings.safeDestinationId)
                ? Task.FromResult(SceneLoadResult.Rejected("Configure a safe destination in Scene Loading settings."))
                : LoadDestinationAsync(_settings.safeDestinationId, cancellationToken);

        /// <summary>Accepts one validated operation; rejects overlaps without altering the active operation.</summary>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<SceneLoadResult> ExecuteAsync(SceneLoadRequest request, CancellationToken cancellationToken = default)
        {
            if (_stopped) return Task.FromResult(SceneLoadResult.Rejected("Scene Loading is stopped. Enable the brick before loading scenes."));
            if (Busy) return Task.FromResult(SceneLoadResult.Rejected("Another scene operation or its cleanup is still running."));
            if (cancellationToken.IsCancellationRequested) return Task.FromResult(SceneLoadResult.Rejected("The request was canceled before it started."));
            SceneLoadRequest snapshot = request?.Copy();
            string validation;
            try { validation = Validate(snapshot); }
            catch (Exception exception) { return Task.FromResult(SceneLoadResult.Rejected("Scene validation failed: " + exception.Message)); }
            if (validation != null) return Task.FromResult(SceneLoadResult.Rejected(validation));
            ScenePresentationSettings presentation = snapshot.Presentation ?? _settings.ResolvePresentation(snapshot.Destination.mainScenePath);
            validation = ValidatePresentation(presentation);
            if (snapshot.UsePresentation && validation != null) return Task.FromResult(SceneLoadResult.Rejected(validation));
            if (snapshot.UsePresentation && presentation.inputBlocking != SCENE_INPUT_BLOCKING.NONE && _inputBlocker == null)
                return Task.FromResult(SceneLoadResult.Rejected("Configure a gameplay input-blocking adapter, or explicitly select no input blocking."));
            Busy = true;
            Failure = null;
            var completion = new TaskCompletionSource<SceneLoadResult>();
            _runner = RunAsync(snapshot, presentation, completion, cancellationToken);
            return completion.Task;
        }

        /// <summary>Cancels future work, releases owned input/UI immediately, and waits for accepted native work to settle and clean up.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public async Task StopAsync()
        {
            if (!_stopped)
            {
                _stopped = true;
                CancelSafely(_lifetime);
                CancelSafely(_operationCancellation);
                ReleaseInput();
                TryResetPresentation();
                Readiness.Clear();
                Progress = new SceneLoadProgress(SCENE_LOAD_STAGE.STOPPED, "Scene Loading stopped.");
                Notify(ProgressChanged, Progress);
            }
            await _runner;
        }

        /// <summary>Runs one scene operation with timeout, native draining and owned cleanup.</summary>
        /// <param name="request">The admitted operation snapshot.</param>
        /// <param name="settings">The resolved presentation choices.</param>
        /// <param name="completion">Receives the operation result once it is known.</param>
        /// <param name="callerToken">The caller's cancellation token.</param>
        /// <returns>The task that completes when the owned runner finishes cleanup.</returns>
        private async Task RunAsync(SceneLoadRequest request, ScenePresentationSettings settings, TaskCompletionSource<SceneLoadResult> completion, CancellationToken callerToken)
        {
            var attemptedLoads = new List<string>();
            using (var operation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token, callerToken))
            {
                _operationCancellation = operation;
                Task work = null;
                Exception failure = null;
                bool timedOut = false;
                try
                {
                    if (request.UsePresentation) _presentation.Reset();
                    work = PerformAsync(request, settings, attemptedLoads, operation.Token);
                    // A settled request has no remaining work for a timer or cancellation race to observe.
                    if (!work.IsCompleted)
                    {
                        using var timerCancellation = new CancellationTokenSource();
                        Task timeout = Task.Delay(TimeSpan.FromSeconds(_settings.operationTimeoutSeconds), timerCancellation.Token);
                        Task first;
                        try
                        {
                            Task canceled = Task.Delay(Timeout.Infinite, operation.Token);
                            first = await Task.WhenAny(work, timeout, canceled);
                        }
                        finally { timerCancellation.Cancel(); }
                        if (first != work)
                        {
                            timedOut = first == timeout;
                            failure = timedOut
                                ? new TimeoutException("Scene loading timed out. Already-started Unity operations cannot be canceled; wait for them and cleanup before retrying.")
                                : new OperationCanceledException("Scene loading was canceled; accepted engine work is draining.");
                            CancelSafely(operation);
                            SetFailure(request, failure, timedOut, !work.IsCompleted);
                            completion.TrySetResult(SceneLoadResult.Failed(Failure));
                        }
                    }
                    try { await work; }
                    catch (Exception exception) { if (failure == null) failure = exception; }
                    if (failure == null)
                    {
                        operation.Token.ThrowIfCancellationRequested();
                        _retryRequest = null;
                        Publish(new SceneLoadProgress(SCENE_LOAD_STAGE.COMPLETE, "Scene operation complete."), request.UsePresentation);
                    }
                }
                catch (Exception exception) { if (failure == null) failure = exception; }
                finally
                {
                    if (failure != null)
                    {
                        if (Failure == null) SetFailure(request, failure, timedOut, true);
                        completion.TrySetResult(SceneLoadResult.Failed(Failure));
                        // Even an adapter/cancellation callback failure cannot abandon accepted native work.
                        CancelSafely(operation);
                        if (work != null && !work.IsCompleted)
                            try { await work; } catch { /* Original failure stays primary; real work has now drained. */ }
                        // Record before awaiting: a native load can finish and then throw cancellation.
                        foreach (string path in attemptedLoads) _unpreparedScenes.Add(path);
                        Exception cleanup = await CleanupUnpreparedAsync();
                        if (cleanup != null)
                            SetFailure(request, new AggregateException("Scene operation failed and partial-scene cleanup also failed. Retry will attempt cleanup again.", failure, cleanup), timedOut, false);
                    }
                    ReleaseInput();
                    if (!_stopped && request.UsePresentation)
                    {
                        try { _presentation.HideLoading(); }
                        catch (Exception exception) { SetFailure(request, exception, false, false); }
                    }
                    _operationCancellation = null;
                    Busy = false;
                    if (Failure != null)
                    {
                        Failure.IsDraining = false;
                        if (!_stopped)
                        {
                            try { _presentation.ShowError(Failure); } catch (Exception exception) { LogExtensionFailure(exception); }
                            Notify(Failed, Failure);
                        }
                    }
                    completion.TrySetResult(Failure == null ? SceneLoadResult.Success() : SceneLoadResult.Failed(Failure));
                }
            }
        }

        /// <summary>Performs the accepted transition, retaining bootstrap and tracking newly loaded scenes for failure cleanup.</summary>
        /// <param name="request">The accepted scene operation and destination.</param>
        /// <param name="settings">The operation's presentation snapshot.</param>
        /// <param name="attemptedLoads">Scene paths whose native loads were attempted by this operation.</param>
        /// <param name="token">Cancellation for work not yet accepted by Unity.</param>
        /// <returns>Completion after scene changes, readiness and presentation have settled.</returns>
        private async Task PerformAsync(SceneLoadRequest request, ScenePresentationSettings settings, List<string> attemptedLoads, CancellationToken token)
        {
            if (request.UsePresentation)
            {
                token.ThrowIfCancellationRequested();
                if (settings.inputBlocking != SCENE_INPUT_BLOCKING.NONE)
                    _inputLease = _inputBlocker?.Acquire(settings);
                Publish(new SceneLoadProgress(SCENE_LOAD_STAGE.COVERING, "Preparing transition."), true);
                await _presentation.CoverAsync(settings, token);
                token.ThrowIfCancellationRequested();
            }
            using (var loadingCancellation = request.UsePresentation && settings.loadingScreenEnabled
                ? CancellationTokenSource.CreateLinkedTokenSource(token) : null)
            {
                Task loadingScreen = loadingCancellation != null
                    ? ShowLoadingAfterDelayAsync(settings, loadingCancellation.Token) : Task.CompletedTask;
                try
                {
                    Exception cleanup = await CleanupUnpreparedAsync();
                    if (cleanup != null) throw cleanup;
                    token.ThrowIfCancellationRequested();
                    var targets = new HashSet<string>(request.Destination.scenePaths, StringComparer.Ordinal);
                    string[] outgoing = request.Mode == SCENE_LOAD_MODE.REPLACE_GAMEPLAY
                        ? Enumerable.ToArray(Enumerable.Where(_backend.LoadedScenePaths, path => path != _bootstrapScenePath && !targets.Contains(path)))
                        : request.Mode == SCENE_LOAD_MODE.UNLOAD ? Enumerable.ToArray(targets) : Array.Empty<string>();
                    if (Enumerable.Contains(outgoing, _backend.ActiveScenePath) && _backend.IsLoaded(_bootstrapScenePath)) _backend.SetActiveScene(_bootstrapScenePath);
                    for (int i = 0; i < outgoing.Length; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        if (!_backend.IsLoaded(outgoing[i])) continue;
                        Publish(new SceneLoadProgress(SCENE_LOAD_STAGE.UNLOADING, "Unloading outgoing scene.", outgoing[i], i + 1, outgoing.Length), request.UsePresentation);
                        await _backend.UnloadAsync(outgoing[i], token);
                    }
                    if (request.Mode != SCENE_LOAD_MODE.UNLOAD)
                    {
                        for (int i = 0; i < request.Destination.scenePaths.Count; i++)
                        {
                            token.ThrowIfCancellationRequested();
                            string path = request.Destination.scenePaths[i];
                            if (_backend.IsLoaded(path)) continue;
                            attemptedLoads.Add(path);
                            int sceneIndex = i + 1;
                            float? lastFraction = 0f;
                            Publish(new SceneLoadProgress(SCENE_LOAD_STAGE.LOADING, "Loading scene.", path, sceneIndex, targets.Count, lastFraction), request.UsePresentation);
                            await _backend.LoadAsync(path, fraction =>
                            {
                                if (token.IsCancellationRequested || _stopped) return;
                                var normalized = SceneLoadProgress.NormalizeFraction(fraction);
                                if (normalized == lastFraction) return;
                                lastFraction = normalized;
                                Publish(new SceneLoadProgress(SCENE_LOAD_STAGE.LOADING, "Loading scene.", path, sceneIndex, targets.Count, normalized), request.UsePresentation);
                            }, token);
                        }
                        foreach (string path in request.Destination.scenePaths)
                        {
                            token.ThrowIfCancellationRequested();
                            // Retained scenes have already been prepared; re-running setup could restore
                            // a save or spawn a player twice on a duplicate additive/group request.
                            if (!attemptedLoads.Contains(path)) continue;
                            Publish(new SceneLoadProgress(SCENE_LOAD_STAGE.WAITING_FOR_READINESS, "Waiting for scene setup.", path), request.UsePresentation);
                            await Readiness.PrepareAsync(path, token);
                        }
                        token.ThrowIfCancellationRequested();
                    }
                    if (request.ReadyBarrier != null)
                    {
                        Publish(new SceneLoadProgress(SCENE_LOAD_STAGE.WAITING_FOR_READINESS, "Waiting for players."), request.UsePresentation);
                        Task barrier = request.ReadyBarrier(token);
                        if (barrier == null) throw new InvalidOperationException("The player-readiness barrier returned a null task.");
                        await barrier;
                        token.ThrowIfCancellationRequested();
                    }
                    if (request.Mode != SCENE_LOAD_MODE.UNLOAD)
                    {
                        if (_policy != null && !_policy.CommitEntry(request.Destination, out string reason))
                            throw new InvalidOperationException(reason ?? "The gameplay session rejected destination entry.");
                        if (request.SetActiveScene) _backend.SetActiveScene(request.Destination.mainScenePath);
                    }
                }
                finally
                {
                    CancelSafely(loadingCancellation);
                    await loadingScreen;
                }
            }
            token.ThrowIfCancellationRequested();
            if (request.UsePresentation)
            {
                _presentation.HideLoading();
                Publish(new SceneLoadProgress(SCENE_LOAD_STAGE.REVEALING, "Revealing ready scenes."), true);
                await _presentation.RevealAsync(settings, token);
            }
            token.ThrowIfCancellationRequested();
        }

        /// <summary>Shows the configured loading presentation only if its delay completes during the request.</summary>
        /// <param name="settings">The settings for this request's loading presentation.</param>
        /// <param name="token">The operation token that stops a delayed presentation.</param>
        /// <returns>The task that observes the delay and any presentation update.</returns>
        private async Task ShowLoadingAfterDelayAsync(ScenePresentationSettings settings, CancellationToken token)
        {
            try
            {
                if (settings.loadingScreenDelaySeconds > 0f)
                    await Task.Delay(TimeSpan.FromSeconds(settings.loadingScreenDelaySeconds), token);
                token.ThrowIfCancellationRequested();
                _presentation.ShowLoading(settings);
                _presentation.UpdateProgress(Progress);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }

        /// <summary>Unloads tracked partial scenes and retains failed cleanup entries for a later attempt.</summary>
        /// <returns>The combined cleanup failure, or null when all tracked cleanup succeeds.</returns>
        private async Task<Exception> CleanupUnpreparedAsync()
        {
            List<Exception> failures = null;
            foreach (string path in Enumerable.ToArray(_unpreparedScenes))
            {
                try
                {
                    if (path != _bootstrapScenePath && _backend.IsLoaded(path))
                    {
                        if (_backend.ActiveScenePath == path && _backend.IsLoaded(_bootstrapScenePath)) _backend.SetActiveScene(_bootstrapScenePath);
                        await _backend.UnloadAsync(path, CancellationToken.None);
                    }
                    _unpreparedScenes.Remove(path);
                }
                catch (Exception exception)
                {
                    if (failures == null) failures = new List<Exception>();
                    failures.Add(exception);
                }
            }
            return failures == null ? null : new AggregateException("Partial scenes could not be unloaded.", failures);
        }

        /// <summary>Checks request admission and resolves scene policy before any transition work starts.</summary>
        /// <param name="request">The proposed operation whose destination may receive the resolved no-cheats policy.</param>
        /// <returns>An actionable rejection reason, or null when the request is valid.</returns>
        private string Validate(SceneLoadRequest request)
        {
            if (_admissionGuard != null && !_admissionGuard()) return "Bootstrap initialization must finish before gameplay scene operations can start.";
            if (request?.Destination == null) return "Provide a destination with scene paths and one designated main scene.";
            if (!Enum.IsDefined(typeof(SCENE_LOAD_MODE), request.Mode)) return "The scene operation mode is invalid.";
            if (!_backend.IsLoaded(_bootstrapScenePath)) return "Bootstrap must finish loading before a gameplay scene request can start.";
            if (!SceneLoadingRules.ValidTimeout(_settings.operationTimeoutSeconds))
                return "Set the operation timeout to a finite value between 0.1 seconds and 24 hours.";
            SceneDestination destination = request.Destination;
            string structural = SceneLoadingRules.ValidateDestination(destination, request.Mode, _bootstrapScenePath,
                path => _backend.CanLoadScene(path, out string reason) ? null : reason ?? "Scene cannot be loaded: " + path);
            if (structural != null) return structural;
            if (request.Mode != SCENE_LOAD_MODE.UNLOAD)
            {
                if (!destination.noCheats) destination.noCheats = RequiresNoCheats(destination, request.Mode);
                if (_policy != null && !_policy.TryEnter(destination, out string denied)) return denied ?? "The gameplay session rejected destination entry.";
            }
            return null;
        }

        /// <summary>Checks whether configured restrictions cover incoming or retained gameplay scenes.</summary>
        /// <param name="destination">The validated destination snapshot.</param>
        /// <param name="mode">The load mode controlling whether current gameplay remains loaded.</param>
        /// <returns>True when any protected configuration overlaps the resulting scene group.</returns>
        private bool RequiresNoCheats(SceneDestination destination, SCENE_LOAD_MODE mode)
        {
            if (_settings.destinations == null) return false;
            HashSet<string> remaining = null;
            foreach (SceneDestination configured in _settings.destinations)
            {
                if (configured == null || !configured.noCheats || configured.scenePaths == null || configured.scenePaths.Count == 0)
                    continue;

                // Only protected configurations need the scene set. Additive loads retain current gameplay.
                if (remaining == null)
                {
                    remaining = new HashSet<string>(destination.scenePaths, StringComparer.Ordinal);
                    if (mode == SCENE_LOAD_MODE.LOAD_ADDITIVE)
                    {
                        foreach (string path in _backend.LoadedScenePaths)
                            if (path != _bootstrapScenePath) remaining.Add(path);
                    }
                }
                if (remaining.Overlaps(configured.scenePaths)) return true;
            }
            return false;
        }

        /// <summary>Checks the selected presentation and input settings for a blocking source issue.</summary>
        /// <param name="settings">The effective scene operation settings.</param>
        /// <returns>The first problem or null if valid.</returns>
        private static string ValidatePresentation(ScenePresentationSettings settings) => SceneLoadingRules.ValidatePresentation(settings);

        /// <summary>Retains the failed operation, eligible recovery and whether native work is still draining.</summary>
        /// <param name="request">The admitted request that failed.</param>
        /// <param name="exception">The error that stopped successful completion.</param>
        /// <param name="timedOut">Whether the configured deadline elapsed.</param>
        /// <param name="draining">Whether accepted native work is still settling.</param>
        private void SetFailure(SceneLoadRequest request, Exception exception, bool timedOut, bool draining)
        {
            _retryRequest = request.AllowRetry ? request : null;
            Failure = new SceneLoadFailure(exception.Message, exception, timedOut, draining, _settings.safeDestinationId);
            if (!request.AllowRetry) Failure.RetryUnavailableReason = "Request a fresh scene change through the owning coordinator; this request's authorization cannot be reused.";
            if (_stopped) return;
            Publish(new SceneLoadProgress(SCENE_LOAD_STAGE.FAILED, exception.Message), false);
            try { _presentation.HideLoading(); _presentation.ShowError(Failure); } catch (Exception presentationException) { LogExtensionFailure(presentationException); }
            Notify(Failed, Failure);
        }

        /// <summary>Stores truthful operation progress and notifies the active presentation and subscribers.</summary>
        /// <param name="progress">The progress state to publish.</param>
        /// <param name="present">Whether this operation is showing a loading presentation.</param>
        private void Publish(SceneLoadProgress progress, bool present)
        {
            if (_stopped) return;
            Progress = progress;
            if (present) _presentation.UpdateProgress(progress);
            Notify(ProgressChanged, progress);
        }

        /// <summary>Disposes the current operation's input lease and clears its ownership reference.</summary>
        private void ReleaseInput()
        {
            IDisposable lease = _inputLease;
            _inputLease = null;
            try { lease?.Dispose(); } catch (Exception exception) { LogExtensionFailure(exception); }
        }

        /// <summary>Resets the owned presentation and isolates extension cleanup failures.</summary>
        private void TryResetPresentation() { try { _presentation.Reset(); } catch (Exception exception) { LogExtensionFailure(exception); } }

        // Subscribers inspect state; their exceptions cannot take ownership of engine work or break cleanup.
        /// <summary>Notifies each listener independently so observer errors cannot interrupt scene ownership.</summary>
        /// <typeparam name="T">The type of notification supplied to each listener.</typeparam>
        /// <param name="listeners">The registered listeners to notify.</param>
        /// <param name="value">The completed observation passed to each listener.</param>
        private static void Notify<T>(Action<T> listeners, T value)
        {
            if (listeners == null) return;
            foreach (Action<T> listener in listeners.GetInvocationList())
                try { listener(value); } catch (Exception exception) { LogExtensionFailure(exception); }
        }

        /// <summary>Reports an extension or observer exception through shared Scene Loading diagnostics.</summary>
        /// <param name="exception">The exception raised by the extension.</param>
        private static void LogExtensionFailure(Exception exception) => ForgeLog.Exception(exception, null, "Scene Loading");

        /// <summary>Requests cancellation while reporting exceptions from application callbacks.</summary>
        /// <param name="source">The lifetime or operation token source to cancel.</param>
        private static void CancelSafely(CancellationTokenSource source)
        {
            try { source?.Cancel(); } catch (Exception exception) { LogExtensionFailure(exception); }
        }

        /// <summary>Creates a single-scene destination snapshot for an explicit scene path.</summary>
        /// <param name="path">The authored scene path to select.</param>
        /// <returns>A destination containing that path as its main scene.</returns>
        private static SceneDestination SingleScene(string path) => new SceneDestination { id = path, mainScenePath = path, scenePaths = new List<string> { path } };
    }
}
