// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>God discovers and owns this optional brick; constructors never create runtime objects.</summary>
    [Brick, Preserve]
    public sealed class SceneLoadingBrick : IBrick, IBrickSettingsValidation
    {
        /// <summary>Checks supported saved configuration while disabled or running, without starting services or repairing stored values.</summary>
        /// <param name="json">The complete object payload from this owner's settings envelope.</param>
        public void ValidateSettingsJson(string json) => BrickSettingsStore.ValidateJson<SceneLoadingSettings>(json);

        public const string PackageId = "com.geurts.gameforge.sceneloading";
        private SceneRuntimeHost _host;
        private GameObject _owner;
        public string Id => PackageId;
        public string DisplayName => "Geurts Game Forge Scene Loading and Bootstrap";
        public string Version => "0.7.18";
        public string[] Dependencies => new[] { BrickHost.GodId };

        /// <summary>Loads God's retained settings and creates one runtime service only during Play.</summary>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        public void Start(BrickContext context)
        {
            ForgeLog.RegisterTopics("SceneLoading");
            if (!Application.isPlaying) return;
            _owner = ForgeBootstrap.CreateRuntimeHost("CTRL_SceneLoading_Runtime");
            _host = _owner.AddComponent<SceneRuntimeHost>();
            _host.Initialize(context, context.Settings.Load<SceneLoadingSettings>(PackageId));
            context.Provide<IForgeSceneStartup>(_host);
            context.Own(ForgeDiagnostics.Register(new ForgeInspection
            {
                Owner = PackageId, Id = "SceneLoading.State", Label = "Scene loading state", Audience = FORGE_AUDIENCE.DEVELOPER,
                Read = () => SceneLoadingRuntime.Describe()
            }));
            context.Own(ForgeDiagnostics.Register(new ForgeHealthCheck
            {
                Owner = PackageId, Id = "SceneLoading.Bootstrap", Description = "Checks retained bootstrap and operation state.",
                Run = () => new ForgeCheckResult("SceneLoading.Bootstrap", _host && _host.BootstrapReady ? FORGE_CHECK_STATUS.PASS : FORGE_CHECK_STATUS.WARNING,
                    SceneLoadingRuntime.Describe(), _host && _host.BootstrapReady ? "" : "Open Scene Loading setup, validate the bootstrap scene, then retry startup.")
            }));
        }

        /// <summary>Immediately withdraws public access and starts safe native-operation draining and resource cleanup.</summary>
        public void Stop()
        {
            if (_host) _host.StopOwnedWork();
            else if (_owner) UnityEngine.Object.Destroy(_owner);
            _host = null; _owner = null;
        }
    }

    /// <summary>The running optional service. Gameplay calls require completed bootstrap initialization.</summary>
    public static class SceneLoadingRuntime
    {
        internal static SceneRuntimeHost Host;
        internal static Task PreviousShutdown = Task.CompletedTask;
        internal static int SessionGeneration;
        internal static readonly HashSet<string> PreparedBootstraps = new HashSet<string>(StringComparer.Ordinal);
        internal static readonly HashSet<string> CompletedStartup = new HashSet<string>(StringComparer.Ordinal);
        public static SceneLoadingService Service => Host ? Host.Service : null;
        public static SceneReadinessRegistry Readiness => Host ? Host.Readiness : null;
        public static bool BootstrapReady => Host && Host.BootstrapReady;
        public static SceneNetworkOrchestrator Network => Host ? Host.Network : null;
        public static event Action ServiceChanged;

        /// <summary>Publishes the current runtime host, rebinds readiness components and notifies service listeners.</summary>
        /// <param name="host">The host for the current runtime session.</param>
        internal static void SetHost(SceneRuntimeHost host)
        {
            Host = host;
            if (host) SceneReadinessBehaviour.RebindExisting();
            if (ServiceChanged == null) return;
            foreach (Action listener in ServiceChanged.GetInvocationList())
                try { listener(); } catch (Exception error) { ForgeLog.Exception(error, null, "SceneLoading"); }
        }

        /// <summary>Clears Scene Loading's static lifetime state for a new Unity play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            // No native work survives the engine's Play-session boundary. Old continuations cannot
            // mark a new session ready, and existing readiness components are rebound on SetHost.
            SessionGeneration++;
            if (Host) Host.StopOwnedWork();
            Host = null;
            PreviousShutdown = Task.CompletedTask;
            PreparedBootstraps.Clear();
            CompletedStartup.Clear();
            ServiceChanged = null;
        }

        /// <summary>Describes actual lifecycle and progress without initiating an operation.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string Describe() => !Host ? "Scene loading is stopped. Enable the brick and enter Play through bootstrap."
            : !Host.BootstrapReady ? (Host.StartupPending ? "Bootstrap is preparing. " : "Bootstrap startup failed. ") + Host.StartupError
            : !string.IsNullOrEmpty(Host.StartupError) ? "Startup failed: " + Host.StartupError
            : Service.Failure != null ? "Failed: " + Service.Failure.Message + (Service.Busy ? " Waiting for native operations to finish."
                : Service.CanRetry ? " Retry is available." : " " + Service.Failure.RetryUnavailableReason)
            : "Bootstrap ready. " + (Service.Progress?.Message ?? "Idle.");

        /// <summary>Loads a configured single scene or group after bootstrap is ready.</summary>
        /// <param name="destinationId">Caller-supplied string input selecting the destination id for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public static Task<SceneLoadResult> LoadDestinationAsync(string destinationId) => RequireReady().LoadDestinationAsync(destinationId);

        /// <summary>Loads an additional scene silently by default.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="withPresentation">Caller-supplied bool input selecting the with presentation for this operation.</param>
        /// <param name="setActive">Caller-supplied bool input selecting the set active for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public static Task<SceneLoadResult> LoadAdditiveAsync(string scenePath, bool withPresentation = false, bool setActive = false) => RequireReady().LoadAdditiveAsync(scenePath, withPresentation, setActive);

        /// <summary>Unloads an additional scene silently by default; bootstrap cannot be unloaded.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="withPresentation">Caller-supplied bool input selecting the with presentation for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public static Task<SceneLoadResult> UnloadAsync(string scenePath, bool withPresentation = false) => RequireReady().UnloadAsync(scenePath, withPresentation);

        /// <summary>Requests a shared change through the selected game's authority adapter; no adapter is installed by this brick.</summary>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public static Task<SceneLoadResult> RequestSharedAsync(ForgeSceneRequest request, CancellationToken cancellationToken = default)
        {
            RequireReady();
            if (Network == null) throw new InvalidOperationException("Register an IForgeSceneNetworkCoordinator from the selected networking integration first.");
            return Network.RequestSharedAsync(request, cancellationToken);
        }

        /// <summary>Joins the selected adapter's current committed or pending scene state.</summary>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public static Task<SceneLoadResult> JoinSessionAsync(CancellationToken cancellationToken = default)
        {
            RequireReady();
            if (Network == null) throw new InvalidOperationException("Register an IForgeSceneNetworkCoordinator before joining scene state.");
            return Network.JoinSessionAsync(cancellationToken);
        }

        /// <summary>Returns the ready service for a supported runtime operation.</summary>
        /// <returns>The active and ready Scene Loading service.</returns>
        internal static SceneLoadingService RequireReady()
        {
            if (!BootstrapReady || Service == null) throw new InvalidOperationException(Describe());
            return Service;
        }
    }

    /// <summary>Owned runtime bridge between God startup, Unity scenes and local presentation.</summary>
    public sealed class SceneRuntimeHost : MonoBehaviour, IForgeSceneStartup
    {
        private SceneLoadingSettings _settings;
        private SceneLoadingPresentation _presentation;
        private CancellationTokenSource _lifetime;
        private Task<SceneLoadResult> _startup;
        private Task _shutdown;
        private Task _previousShutdown;
        private CancellationTokenSource _bootstrapAttempt;
        private int _sessionGeneration;
        private bool _stopping;
        private bool _restoringOpenSetup;
        private BrickContext _context;
        private IForgeSceneNetworkCoordinator _networkAdapter;
        public SceneNetworkOrchestrator Network { get; private set; }
        public bool SharedSession => _networkAdapter?.IsConnected == true;
        public SceneLoadingService Service { get; private set; }
        public SceneReadinessRegistry Readiness { get; private set; }
        public bool BootstrapReady { get; private set; }
        public string StartupError { get; private set; } = "";
        public bool StartupPending => _startup == null || !_startup.IsCompleted;

        /// <summary>Connects God-owned state without starting a second God registry or console.</summary>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <param name="settings">Caller-supplied SceneLoadingSettings input selecting the settings for this operation.</param>
        public void Initialize(BrickContext context, SceneLoadingSettings settings)
        {
            _settings = settings;
            _context = context;
            _sessionGeneration = SceneLoadingRuntime.SessionGeneration;
            _previousShutdown = SceneLoadingRuntime.PreviousShutdown;
            _lifetime = new CancellationTokenSource();
            Readiness = new SceneReadinessRegistry();
            _presentation = new SceneLoadingPresentation(transform);
            Service = new SceneLoadingService(settings, new UnitySceneBackend(settings.bootstrapScenePath), _presentation,
                new SceneInputBlocking(), Readiness, new SessionPolicy(context), () => BootstrapReady && IsCurrent && !_restoringOpenSetup);
            _presentation.CanRetry = () => !_stopping && !SharedSession && (_startup == null || _startup.IsCompleted) && !Service.Busy && (!BootstrapReady || !string.IsNullOrEmpty(StartupError) || Service.CanRetry);
            _presentation.CanReturnSafely = () => !_stopping && !SharedSession && BootstrapReady && !Service.Busy && !StartupPending;
            _presentation.RecoveryUnavailableReason = () => SharedSession ? "Shared recovery requires a fresh request from the game's scene authority. The console remains available."
                : Service.Busy || (_startup != null && !_startup.IsCompleted) ? "Waiting for already-started work to finish. Unity scene operations cannot be canceled."
                : "No local retry is available. Request a new destination or use the configured safe destination.";
            _presentation.Retry = RetryStartupOrOperation;
            _presentation.SafeDestination = () => BootstrapReady ? Service.ReturnToSafeDestinationAsync() : StartBootstrap();
            Service.Failed += failure => ForgeLog.Warning(failure.Message, FORGE_AUDIENCE.PLAYER, null, "SceneLoading");
            Service.ProgressChanged += progress =>
            {
                if (IsCurrent && BootstrapReady && !StartupPending && progress.Stage == SCENE_LOAD_STAGE.COMPLETE)
                {
                    StartupError = "";
                    SceneLoadingRuntime.CompletedStartup.Add(_settings.bootstrapScenePath);
                }
            };
            context.Subscribe<CapabilityChanged>(change => { if (change.Contract == typeof(IForgeSceneNetworkCoordinator)) RefreshNetwork(); });
            SceneLoadingRuntime.SetHost(this);
            // A mid-Play enable does not cause ForgeBootstrap.Start to run again.
            Observe(ResumeExistingBootstrap());
        }

        /// <summary>Prepares a retained bootstrap before resuming the configured startup flow.</summary>
        /// <returns>The task that reports the resumed startup outcome.</returns>
        private async Task<SceneLoadResult> ResumeExistingBootstrap()
        {
            await Awaitable.NextFrameAsync();
            if (!IsCurrent) return SceneLoadResult.Rejected("Scene loading stopped.");
            if (SceneManager.GetSceneByPath(UnitySceneBackend.RuntimePath(_settings.bootstrapScenePath)).isLoaded) return await StartBootstrap();
            return SceneLoadResult.Success();
        }

        private bool IsCurrent => !_stopping && _sessionGeneration == SceneLoadingRuntime.SessionGeneration;

        /// <summary>Attaches or withdraws shared-scene cooperation as the network capability changes.</summary>
        private void RefreshNetwork()
        {
            if (!IsCurrent || !BootstrapReady) return;
            _context.TryGet<IForgeSceneNetworkCoordinator>(out var provider);
            if (ReferenceEquals(provider, _networkAdapter)) return;
            Network?.Dispose(); Network = null; _networkAdapter = provider;
            if (provider != null && !_stopping) Network = new SceneNetworkOrchestrator(Service, _settings, provider);
        }

        /// <summary>Claims only the configured bootstrap; false retains God's legacy behavior.</summary>
        /// <param name="bootstrap">Caller-supplied ForgeBootstrap input selecting the bootstrap for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool TryHandleStartup(ForgeBootstrap bootstrap)
        {
            if (_stopping || bootstrap == null || UnitySceneBackend.Logical(bootstrap.gameObject.scene.path) != _settings.bootstrapScenePath) return false;
            if (_startup == null) Observe(StartBootstrap());
            return true;
        }

        /// <summary>Starts or reuses the outstanding bootstrap operation for this runtime host.</summary>
        /// <returns>The task that reports the bootstrap result.</returns>
        private Task<SceneLoadResult> StartBootstrap()
        {
            if (_startup != null && !_startup.IsCompleted) return _startup;
            _startup = PrepareBootstrap();
            return _startup;
        }

        /// <summary>Prepares the ordinary bootstrap and required startup content before releasing readiness.</summary>
        /// <returns>The task that reports startup success or an actionable failure.</returns>
        private async Task<SceneLoadResult> PrepareBootstrap()
        {
            StartupError = "";
            try
            {
                if (!_previousShutdown.IsCompleted)
                {
                    StartupError = "Waiting for the previous Scene Loading instance and its accepted work to finish.";
                    _presentation.ShowError(new SceneLoadFailure(StartupError, null, false, true, _settings.safeDestinationId));
                }
                await _previousShutdown;
                if (!IsCurrent) return SceneLoadResult.Rejected("Scene loading stopped.");
                _presentation.Reset();
                await Awaitable.NextFrameAsync();
                _lifetime.Token.ThrowIfCancellationRequested();
                if (!IsCurrent) return SceneLoadResult.Rejected("Scene loading stopped.");
                if (!SceneManager.GetSceneByPath(UnitySceneBackend.RuntimePath(_settings.bootstrapScenePath)).isLoaded)
                    throw new InvalidOperationException("The configured bootstrap must be the first loaded scene. Use Scene Loading setup and enter Play again.");
                if (!SceneLoadingRuntime.PreparedBootstraps.Contains(_settings.bootstrapScenePath))
                {
                    using (_bootstrapAttempt = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token))
                    using (var timer = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token))
                    {
                        double timeoutSeconds = ValidTimeout();
                        var preparation = Readiness.PrepareAsync(_settings.bootstrapScenePath, _bootstrapAttempt.Token);
                        var timeout = Task.Delay(TimeSpan.FromSeconds(timeoutSeconds), timer.Token);
                        if (await Task.WhenAny(preparation, timeout) != preparation)
                        {
                            CancelSafely(_bootstrapAttempt);
                            StartupError = "Bootstrap setup timed out. Cancellation was requested; waiting for registered work to finish before retry.";
                            if (IsCurrent) _presentation.ShowError(new SceneLoadFailure(StartupError, null, true, true, _settings.safeDestinationId));
                            try { await preparation; } catch (Exception error) when (error is OperationCanceledException) { }
                            _lifetime.Token.ThrowIfCancellationRequested();
                            throw new TimeoutException("Bootstrap setup exceeded its configured timeout. Retry after correcting the setup hook.");
                        }
                        CancelSafely(timer);
                        await preparation;
                        _bootstrapAttempt.Token.ThrowIfCancellationRequested();
                    }
                    _bootstrapAttempt = null;
                }
                _lifetime.Token.ThrowIfCancellationRequested();
                if (!IsCurrent) return SceneLoadResult.Rejected("Scene loading stopped.");
                SceneLoadingRuntime.PreparedBootstraps.Add(_settings.bootstrapScenePath);
                BootstrapReady = true;
                StartupError = "";
                RefreshNetwork();
                ForgeLog.Info("Bootstrap ready.", FORGE_AUDIENCE.DEVELOPER, this, "SceneLoading");
                if (!SharedSession && SceneLoadingRuntime.CompletedStartup.Contains(_settings.bootstrapScenePath)) return SceneLoadResult.Success();
                SceneLoadResult result;
                if (SharedSession) result = await Network.JoinSessionAsync(_lifetime.Token);
                else
                {
                    SceneDestination open = SceneLoadingEditorBridge.OpenDestination?.Invoke();
                    if (open != null)
                    {
                        // An explicit empty Editor group represents bootstrap-only Play, even when
                        // this project's player has a configured starting destination.
                        result = open.scenePaths.Count > 0 ? await Service.LoadDestinationAsync(open, _lifetime.Token) : SceneLoadResult.Success();
                        if (result.Succeeded)
                        {
                            _lifetime.Token.ThrowIfCancellationRequested();
                            if (!IsCurrent) return SceneLoadResult.Rejected("Scene loading stopped.");
                            Func<Task> restore = SceneLoadingEditorBridge.RestoreOpenSetup;
                            if (restore != null)
                            {
                                _restoringOpenSetup = true;
                                try
                                {
                                    Task restoration = restore();
                                    if (restoration == null) throw new InvalidOperationException("Editor scene setup restoration returned no task.");
                                    await restoration;
                                }
                                finally { _restoringOpenSetup = false; }
                            }
                            _lifetime.Token.ThrowIfCancellationRequested();
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(_settings.startingDestinationId)) result = await Service.LoadDestinationAsync(_settings.startingDestinationId, _lifetime.Token);
                    else result = SceneLoadResult.Success();
                }
                if (result.Succeeded && IsCurrent) SceneLoadingRuntime.CompletedStartup.Add(_settings.bootstrapScenePath);
                else if (!result.Succeeded && result.Failure == null && IsCurrent)
                {
                    StartupError = result.Error;
                    _presentation.ShowError(new SceneLoadFailure(StartupError, null, false, false, _settings.safeDestinationId));
                    ForgeLog.Warning(StartupError, FORGE_AUDIENCE.PLAYER, this, "SceneLoading");
                }
                return result;
            }
            catch (OperationCanceledException) when (_stopping) { return SceneLoadResult.Rejected("Scene loading stopped."); }
            catch (Exception error)
            {
                StartupError = error.Message;
                var failure = new SceneLoadFailure(error.Message, error, error is TimeoutException, false, _settings.safeDestinationId);
                if (IsCurrent) { _presentation.ShowError(failure); ForgeLog.Warning(error.Message, FORGE_AUDIENCE.PLAYER, this, "SceneLoading"); }
                return SceneLoadResult.Failed(failure);
            }
            finally { _bootstrapAttempt = null; }
        }

        /// <summary>Returns the configured startup timeout with a valid fallback.</summary>
        /// <returns>The timeout duration in seconds.</returns>
        private double ValidTimeout()
        {
            float seconds = _settings.operationTimeoutSeconds;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < .1f || seconds > 86400f)
                throw new InvalidOperationException("Configure an operation timeout between 0.1 seconds and 24 hours.");
            return seconds;
        }

        /// <summary>Retries rejected startup admission or the drained local operation that failed.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task<SceneLoadResult> RetryStartupOrOperation() => !BootstrapReady || !string.IsNullOrEmpty(StartupError) ? StartBootstrap() : Service.RetryAsync();

        /// <summary>Observes an owner-started scene task and reports failures that escape normal results.</summary>
        /// <param name="task">The task to observe without blocking the Unity callback.</param>
        private static async void Observe(Task<SceneLoadResult> task)
        {
            try { await task; } catch (Exception error) { ForgeLog.Exception(error, null, "SceneLoading"); }
        }

        /// <summary>Removes admission immediately, releases effects, and waits for already-started Unity work before destroying the owner.</summary>
        public void StopOwnedWork()
        {
            if (_stopping) return;
            _stopping = true; BootstrapReady = false;
            try { Network?.Dispose(); }
            catch (Exception error) { ForgeLog.Exception(error, null, "SceneLoading"); }
            finally { Network = null; }
            if (SceneLoadingRuntime.Host == this) SceneLoadingRuntime.SetHost(null);
            CancelSafely(_bootstrapAttempt);
            CancelSafely(_lifetime);
            _shutdown = StopCore();
            if (_sessionGeneration == SceneLoadingRuntime.SessionGeneration) SceneLoadingRuntime.PreviousShutdown = _shutdown;
            ObserveShutdown(_shutdown);
        }

        /// <summary>Drains active scene work and releases runtime-owned resources before teardown.</summary>
        /// <returns>The task that completes after owned cleanup.</returns>
        private async Task StopCore()
        {
            try
            {
                // StopAsync releases input/UI synchronously before its native drain wait. Dispose runtime
                // presentation immediately even if a custom bootstrap hook ignores cancellation forever.
                Task serviceStop = Service?.StopAsync() ?? Task.CompletedTask;
                _presentation?.Dispose();
                await serviceStop;
                if (_startup != null) await _startup;
            }
            catch (Exception error) { ForgeLog.Exception(error, null, "SceneLoading"); }
            finally { Readiness?.Clear(); _lifetime?.Dispose(); if (this) Destroy(gameObject); }
        }

        /// <summary>Observes asynchronous shutdown and reports unexpected failures.</summary>
        /// <param name="task">The task that completes when the old host has stopped.</param>
        private static async void ObserveShutdown(Task task)
        {
            try { await task; } catch (Exception error) { ForgeLog.Exception(error, null, "SceneLoading"); }
        }

        /// <summary>Requests cancellation and reports cancellation callback failures.</summary>
        /// <param name="source">The cancellation source owned by the stopping operation.</param>
        private static void CancelSafely(CancellationTokenSource source)
        {
            try { source?.Cancel(); } catch (ObjectDisposedException) { }
            catch (Exception error) { ForgeLog.Exception(error, null, "SceneLoading"); }
        }

        /// <summary>Supplies scene-operation policy from the active God-owned session context.</summary>
        private sealed class SessionPolicy : ISceneEntryPolicy
        {
            private readonly BrickContext _context;
            /// <summary>Binds scene-operation policy to the owning brick context.</summary>
            /// <param name="context">The context used to resolve current shared capabilities.</param>
            internal SessionPolicy(BrickContext context) { _context = context; }
            /// <summary>Inspects the supplied try enter source using the owner rules without applying changes.</summary>
            public bool TryEnter(SceneDestination destination, out string reason)
            {
                reason = "";
                return !_context.TryGet<IForgeGameplaySession>(out var session) || !session.Active || session.TryEnter(destination.id, destination.noCheats, out reason);
            }
            /// <summary>Inspects the supplied commit entry source using the owner rules without applying changes.</summary>
            public bool CommitEntry(SceneDestination destination, out string reason)
            {
                reason = "";
                if (!_context.TryGet<IForgeGameplaySession>(out var session) || !session.Active) return true;
                try { session.CommitEntry(destination.id, destination.noCheats); return true; }
                catch (Exception error) { reason = error.Message; return false; }
            }
        }
    }
}
