// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;

[assembly: InternalsVisibleTo("Geurts.GameForge.SceneLoading.Editor.Tests")]

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>
    /// Coordinates authority-approved changes with local scene setup and presentation through a selected-network adapter.
    /// Call on Unity's main thread. This contains no transport, authentication or concrete network-framework integration.
    /// </summary>
    public sealed class SceneNetworkOrchestrator : IDisposable
    {
        /// <summary>Holds one deferred authority ticket and its result during snapshot synchronization.</summary>
        private sealed class QueuedTicket
        {
            internal ForgeSceneTicket Ticket;
            internal readonly TaskCompletionSource<SceneLoadResult> Completion = new TaskCompletionSource<SceneLoadResult>();
        }

        private readonly SceneLoadingService _service;
        private readonly SceneLoadingSettings _settings;
        private readonly IForgeSceneNetworkCoordinator _adapter;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly List<QueuedTicket> _queued = new List<QueuedTicket>();
        private ForgeSceneTicket _lastTicket, _activeTicket;
        private Task<SceneLoadResult> _lastTask;
        private ForgeSceneRequest _requestedIntent;
        private CancellationToken _requestToken;
        private long _acceptedRevision;
        private bool _requesting, _synchronizing, _disposed, _sessionReady;

        public string SessionId { get; private set; }
        public long CommittedRevision { get; private set; }
        public bool HasJoinedSession => _sessionReady;
        public string LastError { get; private set; } = string.Empty;
        public Task<SceneLoadResult> LastOperation { get; private set; } = Task.FromResult(SceneLoadResult.Success());
        public bool Busy => _requesting || _synchronizing || _activeTicket != null || _service.Busy;

        /// <summary>Subscribes to one adapter. Dispose before replacing/stopping it; local service calls remain independent.</summary>
        /// <param name="service">Existing local scene service; never creates a second loader.</param>
        /// <param name="settings">Local timeout, authored destination policy and presentation defaults.</param>
        /// <param name="adapter">Selected network implementation, registered as a God capability.</param>
        public SceneNetworkOrchestrator(SceneLoadingService service, SceneLoadingSettings settings, IForgeSceneNetworkCoordinator adapter)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
            ForgeLog.RegisterTopics("SceneLoading", "Multiplayer");
            _adapter.ChangeAuthorized += Authorized;
        }

        /// <summary>Requests a shared change only with live scene authority, then uses the exact approved ticket once.</summary>
        /// <param name="request">Shared intent; local/additive work should call the local service directly.</param>
        /// <param name="cancellationToken">Cancels this request's waits and future work, not accepted native operations.</param>
        /// <returns>Local completion after authority's readiness barrier, or an actionable rejection/failure.</returns>
        public async Task<SceneLoadResult> RequestSharedAsync(ForgeSceneRequest request, CancellationToken cancellationToken = default)
        {
            if (request == null || request.Intent != FORGE_SCENE_INTENT.SHARED) return Reject("Provide explicit SHARED scene intent; local operations use the local scene service.");
            if (!Available(out string unavailable)) return Reject(unavailable);
            if (!_adapter.HasSceneAuthority) return Reject("The connected network adapter has not granted scene authority to this player.");
            if (Busy) return Reject("Another local/shared scene operation or session synchronization is still running.");
            if (!ValidTimeout(out string timeoutError)) return Reject(timeoutError);
            _requesting = true;
            CancellationTokenSource requestScope = null;
            try
            {
                requestScope = Scope(cancellationToken);
                if (!_sessionReady)
                {
                    SceneLoadResult joined = await SynchronizeAsync(requestScope.Token);
                    if (!joined.Succeeded) return joined;
                }
                requestScope.Token.ThrowIfCancellationRequested();
                if (!Available(out unavailable) || !_adapter.HasSceneAuthority)
                    return Reject(unavailable ?? "Scene authority changed before the request could be sent.");
                _requestedIntent = request;
                _requestToken = requestScope.Token;
                ForgeSceneTicket ticket = await AwaitAdapter(_adapter.RequestChangeAsync(request, requestScope.Token), requestScope.Token);
                requestScope.Token.ThrowIfCancellationRequested();
                if (ticket == null || !SameRequest(request, ticket.Request)) return Reject("Authority returned a different scene intent; request a fresh session snapshot.");
                LastOperation = AcceptAuthorizedAsync(ticket, requestScope.Token);
                return await LastOperation;
            }
            catch (Exception error) { return Reject("Shared scene request failed: " + Explain(error)); }
            finally
            {
                // Scope creation and cancellation callbacks can fail; admission ownership still always unwinds.
                ReleaseScope(requestScope);
                _requesting = false; _requestedIntent = null; _requestToken = default;
            }
        }

        /// <summary>Synchronizes committed or pending authority state in one local operation, then confirms join readiness.</summary>
        /// <param name="cancellationToken">Cancels synchronization and future local work.</param>
        /// <returns>Whether the authoritative snapshot and any queued accepted changes were prepared.</returns>
        public async Task<SceneLoadResult> JoinSessionAsync(CancellationToken cancellationToken = default)
        {
            if (!Available(out string unavailable)) return Reject(unavailable);
            if (Busy) return Reject("Wait for the current scene operation before joining or refreshing a network session.");
            if (!ValidTimeout(out string timeoutError)) return Reject(timeoutError);
            CancellationTokenSource scope = null;
            try
            {
                scope = Scope(cancellationToken);
                return await SynchronizeAsync(scope.Token);
            }
            catch (Exception error) { return Reject("Joining the scene session failed: " + Explain(error)); }
            finally { ReleaseScope(scope); }
        }

        /// <summary>Accepts a ticket delivered by this trusted adapter; duplicates share one task and stale/conflicting tickets never load.</summary>
        /// <param name="ticket">Adapter-authenticated authority ticket. Calling this method is not an authorization bypass.</param>
        /// <param name="cancellationToken">Optional local operation cancellation.</param>
        /// <returns>The existing or newly started local operation result.</returns>
        internal Task<SceneLoadResult> AcceptAuthorizedAsync(ForgeSceneTicket ticket, CancellationToken cancellationToken = default)
        {
            if (!Available(out string unavailable)) return Task.FromResult(Reject(unavailable));
            if (ticket == null) return Task.FromResult(Reject("The adapter delivered no scene ticket."));
            if (!ValidTimeout(out string timeoutError)) return Task.FromResult(Reject(timeoutError));
            if (_synchronizing || SessionId == null) return Queue(ticket);
            if (!_sessionReady) return ticket.SessionId == SessionId
                ? RejectTicket(ticket, "Local shared scene state needs a fresh authoritative snapshot before applying another change.")
                : Task.FromResult(Reject("Scene ticket belongs to another session; request a fresh snapshot."));
            return StartTicket(ticket, null, cancellationToken);
        }

        /// <summary>Unsubscribes and cancels owned network waits. The local scene service drains native work through its own lifetime.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _sessionReady = false;
            try { _adapter.ChangeAuthorized -= Authorized; }
            catch (Exception error) { Reject("The network adapter failed to unsubscribe scene callbacks: " + Explain(error)); }
            try { _lifetime.Cancel(); }
            catch (Exception error) { Reject("A network scene cancellation callback failed during stop: " + Explain(error)); }
            finally
            {
                // An external cancellation callback must never prevent queued callers or owned resources from settling.
                RejectQueued("Network scene cooperation stopped; join again after an adapter is available.");
                _lifetime.Dispose();
            }
        }

        /// <summary>Reconciles the local scene group with the current authoritative session snapshot.</summary>
        /// <param name="token">The caller's synchronization token.</param>
        /// <returns>The task reporting readiness or an actionable rejection.</returns>
        private async Task<SceneLoadResult> SynchronizeAsync(CancellationToken token)
        {
            _synchronizing = true;
            _sessionReady = false;
            ForgeSceneSessionSnapshot snapshot = null;
            try
            {
                token.ThrowIfCancellationRequested();
                snapshot = await AwaitAdapter(_adapter.GetSessionSnapshotAsync(token), token);
                token.ThrowIfCancellationRequested();
                if (!Available(out string unavailable)) return Reject(unavailable);
                if (snapshot == null) return Reject("The adapter returned no authoritative session snapshot.");
                SessionId = snapshot.SessionId;
                CommittedRevision = _acceptedRevision = snapshot.Revision;
                _lastTicket = null;
                _lastTask = null;
                SceneLoadResult result;
                if (snapshot.PendingOperation != null)
                {
                    SceneDestination effective = EffectiveDestination(snapshot);
                    result = await StartTicket(snapshot.PendingOperation, effective, token, snapshot);
                }
                else
                {
                    SceneDestination destination = Destination(snapshot.ScenePaths, snapshot.MainScenePath);
                    result = await _service.ExecuteAsync(SynchronizationRequest(destination,
                        cancellation => ConfirmSnapshotReady(snapshot, cancellation)), token);
                    await _service.WhenIdle;
                }
                token.ThrowIfCancellationRequested();
                if (!result.Succeeded)
                {
                    await ReportSnapshotFailure(snapshot, result.Error);
                    RejectQueued("Snapshot setup failed; request a fresh snapshot before applying later changes.");
                    return Reject(result.Error);
                }
                while (_queued.Count != 0)
                {
                    QueuedTicket queued = _queued[0];
                    _queued.RemoveAt(0);
                    if (queued.Ticket.SessionId != SessionId || (queued.Ticket.Revision <= CommittedRevision &&
                        (_lastTicket == null || !SameTicket(queued.Ticket, _lastTicket))))
                    {
                        // An event may have been sent before the snapshot was captured. Its state is already
                        // superseded by that snapshot; reject its individual delivery without undoing the join.
                        queued.Completion.TrySetResult(Reject("A queued ticket was superseded by the authoritative snapshot."));
                        continue;
                    }
                    SceneLoadResult next = await StartTicket(queued.Ticket, null, token);
                    queued.Completion.TrySetResult(next);
                    if (!next.Succeeded)
                    {
                        RejectQueued("A queued scene change failed; request a fresh authoritative snapshot.");
                        return next;
                    }
                }
                LastError = string.Empty;
                _sessionReady = true;
                return SceneLoadResult.Success();
            }
            catch (Exception error)
            {
                if (snapshot != null) await ReportSnapshotFailure(snapshot, Explain(error));
                RejectQueued("Synchronization failed; request a fresh authoritative snapshot.");
                throw;
            }
            finally { _synchronizing = false; }
        }

        /// <summary>Admits one current authorized ticket while reusing the result of an exact duplicate.</summary>
        /// <param name="ticket">The authority ticket to admit.</param>
        /// <param name="joiningDestination">The effective destination for a joining snapshot, when applicable.</param>
        /// <param name="token">The caller's scene operation token.</param>
        /// <param name="joiningSnapshot">The joining snapshot to acknowledge after readiness.</param>
        /// <returns>The shared result for this ticket or its rejection.</returns>
        private Task<SceneLoadResult> StartTicket(ForgeSceneTicket ticket, SceneDestination joiningDestination, CancellationToken token,
            ForgeSceneSessionSnapshot joiningSnapshot = null)
        {
            if (!Available(out string unavailable)) return Task.FromResult(Reject(unavailable));
            if (ticket.SessionId != SessionId) return Task.FromResult(Reject("Scene ticket belongs to another session; request a fresh snapshot."));
            if (_lastTicket != null && (ticket.OperationId == _lastTicket.OperationId || ticket.Revision == _lastTicket.Revision))
                return SameTicket(ticket, _lastTicket) ? _lastTask : Task.FromResult(Reject("Conflicting scene ticket correlation or revision was rejected."));
            if (ticket.Revision <= _acceptedRevision) return Task.FromResult(Reject("Stale scene ticket was rejected; current scene revision is newer."));
            if (!ValidTimeout(out string timeoutError)) return Task.FromResult(Reject(timeoutError));
            if (_activeTicket != null || _service.Busy) return RejectTicket(ticket, "A conflicting scene operation is still running; authority must serialize changes.");
            if (_requestedIntent != null && !SameRequest(_requestedIntent, ticket.Request)) return Task.FromResult(Reject("The authorized scene intent differs from the current request."));
            token.ThrowIfCancellationRequested();
            _acceptedRevision = ticket.Revision;
            _lastTicket = _activeTicket = ticket;
            var completion = new TaskCompletionSource<SceneLoadResult>();
            _lastTask = LastOperation = completion.Task;
            // ExecuteTicket catches all errors and resolves completion, including synchronously completed adapters.
            _ = ExecuteTicket(ticket, joiningDestination, joiningSnapshot, token, completion);
            return completion.Task;
        }

        /// <summary>Executes the authorized scene operation through the shared local service and readiness barrier.</summary>
        /// <param name="ticket">The accepted authority ticket.</param>
        /// <param name="joiningDestination">The effective destination for a joining snapshot, when applicable.</param>
        /// <param name="joiningSnapshot">The joining snapshot to acknowledge after readiness.</param>
        /// <param name="token">The caller's operation cancellation token.</param>
        /// <param name="completion">Receives the result after operation ownership settles.</param>
        /// <returns>The task that observes local work, authority waits and scope cleanup.</returns>
        private async Task ExecuteTicket(ForgeSceneTicket ticket, SceneDestination joiningDestination,
            ForgeSceneSessionSnapshot joiningSnapshot, CancellationToken token,
            TaskCompletionSource<SceneLoadResult> completion)
        {
            CancellationTokenSource scope = null;
            SceneLoadResult result = SceneLoadResult.Rejected("Shared scene setup did not complete.");
            try
            {
                scope = Scope(token);
                SceneLoadRequest local;
                if (joiningDestination != null)
                    local = SynchronizationRequest(joiningDestination, async cancellation =>
                    {
                        await Ready(ticket, cancellation);
                        await ConfirmSnapshotReady(joiningSnapshot, cancellation);
                    });
                else
                {
                    ForgeSceneRequest request = ticket.Request;
                    var mode = request.Operation == FORGE_SCENE_OPERATION.REPLACE ? SCENE_LOAD_MODE.REPLACE_GAMEPLAY
                        : request.Operation == FORGE_SCENE_OPERATION.ADD ? SCENE_LOAD_MODE.LOAD_ADDITIVE : SCENE_LOAD_MODE.UNLOAD;
                    SceneDestination destination = Destination(request.ScenePaths,
                        string.IsNullOrEmpty(request.MainScenePath) ? request.ScenePaths[0] : request.MainScenePath);
                    local = new SceneLoadRequest(mode, destination, mode == SCENE_LOAD_MODE.REPLACE_GAMEPLAY,
                        request.SetActiveScene, cancellation => Ready(ticket, cancellation), false);
                }
                result = await _service.ExecuteAsync(local, scope.Token);
                await _service.WhenIdle;
                scope.Token.ThrowIfCancellationRequested();
                if (result.Succeeded)
                {
                    EnsureCurrent(ticket, scope.Token);
                    CommittedRevision = ticket.Revision;
                    LastError = string.Empty;
                }
                else await ReportTicketFailure(ticket, result.Error);
            }
            catch (Exception error)
            {
                result = Reject("Shared scene change failed: " + Explain(error));
                await ReportTicketFailure(ticket, result.Error);
            }
            finally
            {
                ReleaseScope(scope);
                if (ReferenceEquals(_activeTicket, ticket)) _activeTicket = null;
                if (!result.Succeeded)
                {
                    _sessionReady = false;
                    LastError = result.Error + " Request a fresh authoritative session snapshot before another shared change.";
                }
                completion.TrySetResult(result);
            }
        }

        /// <summary>Reports local readiness and waits for the authority's player barrier before proceeding.</summary>
        /// <param name="ticket">The current accepted authority ticket.</param>
        /// <param name="token">The operation's readiness token.</param>
        /// <returns>The task that completes once the authority barrier is satisfied.</returns>
        private async Task Ready(ForgeSceneTicket ticket, CancellationToken token)
        {
            EnsureCurrent(ticket, token);
            await AwaitAdapter(_adapter.ReportReadyAsync(ticket, true, string.Empty, token), token);
            EnsureCurrent(ticket, token);
            await AwaitAdapter(_adapter.WaitForPlayersReadyAsync(ticket, token), token);
            EnsureCurrent(ticket, token);
        }

        /// <summary>Acknowledges the joining snapshot after verifying the network scope is still current.</summary>
        /// <param name="snapshot">The authoritative snapshot that was applied.</param>
        /// <param name="token">The synchronization token.</param>
        /// <returns>The completed acknowledgment or an exception if the session changed.</returns>
        private async Task ConfirmSnapshotReady(ForgeSceneSessionSnapshot snapshot, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (snapshot == null || snapshot.SessionId != SessionId) throw new InvalidOperationException("The joining snapshot is no longer current.");
            if (!Available(out string reason)) throw new InvalidOperationException(reason);
            await AwaitAdapter(_adapter.ReportSnapshotReadyAsync(snapshot, true, string.Empty, token), token);
            token.ThrowIfCancellationRequested();
            if (!Available(out reason)) throw new InvalidOperationException(reason);
        }

        /// <summary>Builds the local scene action required to reconcile an authoritative scene group.</summary>
        /// <param name="destination">The desired shared scene group.</param>
        /// <param name="barrier">The optional readiness acknowledgment to await before success.</param>
        /// <returns>A replacement request or an unload request for an empty group.</returns>
        private SceneLoadRequest SynchronizationRequest(SceneDestination destination, Func<CancellationToken, Task> barrier = null)
        {
            if (destination.scenePaths.Count != 0)
                return new SceneLoadRequest(SCENE_LOAD_MODE.REPLACE_GAMEPLAY, destination, true, true, barrier, false);
            var outgoing = new List<string>(_service.GameplayScenePaths);
            return new SceneLoadRequest(SCENE_LOAD_MODE.UNLOAD,
                Destination(outgoing, outgoing.Count == 0 ? string.Empty : outgoing[0]), true, false, barrier, false);
        }

        /// <summary>Resolves the authored scene group and main scene after the pending shared operation.</summary>
        /// <param name="snapshot">The session's current scene group and pending request.</param>
        /// <returns>The resulting destination without changing the supplied snapshot.</returns>
        private SceneDestination EffectiveDestination(ForgeSceneSessionSnapshot snapshot)
        {
            ForgeSceneRequest request = snapshot.PendingOperation.Request;
            if (request.Operation == FORGE_SCENE_OPERATION.REPLACE) return Destination(request.ScenePaths, request.MainScenePath);
            var paths = new List<string>(snapshot.ScenePaths);
            if (request.Operation == FORGE_SCENE_OPERATION.ADD)
                foreach (string path in request.ScenePaths) { if (!paths.Contains(path)) paths.Add(path); }
            else paths.RemoveAll(path => Enumerable.Contains(request.ScenePaths, path));
            string main = request.Operation == FORGE_SCENE_OPERATION.ADD && request.SetActiveScene ? request.MainScenePath : snapshot.MainScenePath;
            if (!paths.Contains(main)) main = paths.Count == 0 ? string.Empty : paths[0];
            return Destination(paths, main);
        }

        /// <summary>Builds a destination from authorized paths and applies matching local restrictions.</summary>
        /// <param name="paths">The authored scene paths authorized by the authority.</param>
        /// <param name="main">The designated main scene path.</param>
        /// <returns>The destination used by the local scene service.</returns>
        private SceneDestination Destination(IEnumerable<string> paths, string main)
        {
            var destination = new SceneDestination { id = "network:" + main, mainScenePath = main, scenePaths = new List<string>(paths) };
            // Restrictions are local authored policy, never a permissive flag received from the network.
            if (_settings.destinations != null)
                foreach (SceneDestination configured in _settings.destinations)
                {
                    if (configured == null || configured.mainScenePath != main) continue;
                    destination.noCheats |= configured.noCheats;
                    if (configured.scenePaths != null && configured.scenePaths.Count == destination.scenePaths.Count &&
                        new HashSet<string>(configured.scenePaths, StringComparer.Ordinal).SetEquals(destination.scenePaths))
                        destination.id = configured.id;
                }
            return destination;
        }

        /// <summary>Defers an authority ticket during synchronization subject to identity and queue limits.</summary>
        /// <param name="ticket">The ticket to queue or match to an existing pending request.</param>
        /// <returns>The existing, new or rejected ticket result.</returns>
        private Task<SceneLoadResult> Queue(ForgeSceneTicket ticket)
        {
            foreach (QueuedTicket queued in _queued)
                if (queued.Ticket.OperationId == ticket.OperationId || (queued.Ticket.SessionId == ticket.SessionId && queued.Ticket.Revision == ticket.Revision))
                    return SameTicket(queued.Ticket, ticket) ? queued.Completion.Task : Task.FromResult(Reject("Conflicting scene tickets arrived during snapshot synchronization."));
            if (_queued.Count >= 32) return Task.FromResult(Reject("Too many scene changes arrived during synchronization; request a fresh snapshot."));
            var next = new QueuedTicket { Ticket = ticket };
            _queued.Add(next);
            return next.Completion.Task;
        }

        /// <summary>Submits an authority-delivered ticket through the same admission path as direct callers.</summary>
        /// <param name="ticket">The delivered authority ticket.</param>
        private void Authorized(ForgeSceneTicket ticket)
        {
            try { LastOperation = AcceptAuthorizedAsync(ticket, _requestedIntent == null ? default : _requestToken); }
            catch (Exception error) { LastOperation = Task.FromResult(Reject("Scene ticket delivery failed: " + Explain(error))); }
        }

        /// <summary>Checks whether the current adapter can participate in shared scene operations.</summary>
        /// <param name="reason">Receives an actionable explanation if unavailable.</param>
        /// <returns>Whether the coordinator is active and connected.</returns>
        private bool Available(out string reason)
        {
            reason = _disposed ? "Network scene cooperation is stopped." : !_adapter.IsConnected ? "No connected network scene adapter is available." : null;
            return reason == null;
        }

        /// <summary>Checks cancellation, connectivity and exact ticket ownership before a readiness phase.</summary>
        /// <param name="ticket">The ticket expected to still own the operation.</param>
        /// <param name="token">The operation token to check.</param>
        private void EnsureCurrent(ForgeSceneTicket ticket, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (!Available(out string reason)) throw new InvalidOperationException(reason);
            if (!ReferenceEquals(_activeTicket, ticket) || ticket.SessionId != SessionId || ticket.Revision != _acceptedRevision)
                throw new InvalidOperationException("Scene approval is no longer current; request a fresh authority ticket.");
        }

        /// <summary>Creates a bounded cancellation scope for shared scene operations.</summary>
        /// <param name="token">The caller's cancellation token to link to the coordinator.</param>
        /// <returns>The linked timeout scope owned by the current operation.</returns>
        private CancellationTokenSource Scope(CancellationToken token)
        {
            if (!ValidTimeout(out string reason)) throw new InvalidOperationException(reason);
            float timeout = _settings.operationTimeoutSeconds;
            var scope = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token, token);
            try { scope.CancelAfter(TimeSpan.FromSeconds(timeout)); return scope; }
            catch { scope.Dispose(); throw; }
        }

        /// <summary>Checks the configured shared-scene timeout is finite and within the supported bounds.</summary>
        /// <param name="reason">Receives the correction when the timeout is invalid.</param>
        /// <returns>Whether the timeout can be used.</returns>
        private bool ValidTimeout(out string reason)
        {
            float timeout = _settings.operationTimeoutSeconds;
            bool valid = !float.IsNaN(timeout) && !float.IsInfinity(timeout) && timeout >= 0.1f && timeout <= 86400f;
            reason = valid ? null : "Set the operation timeout to a finite value between 0.1 and 86400 seconds.";
            return valid;
        }

        /// <summary>Cancels and disposes the operation's shared scope while reporting callback errors.</summary>
        /// <param name="scope">The operation scope being released.</param>
        private void ReleaseScope(CancellationTokenSource scope)
        {
            if (scope == null) return;
            try { scope.Cancel(); }
            catch (Exception error) { Reject("A network cancellation callback failed: " + Explain(error)); }
            finally { scope.Dispose(); }
        }

        /// <summary>Reports scene preparation failure to the available authority without extending local ownership.</summary>
        /// <param name="ticket">The ticket whose preparation failed.</param>
        /// <param name="reason">The reported failure reason.</param>
        /// <returns>The task that observes the bounded failure notification.</returns>
        private async Task ReportTicketFailure(ForgeSceneTicket ticket, string reason)
        {
            if (_disposed || !_adapter.IsConnected) return;
            try
            {
                using (var scope = Scope(CancellationToken.None))
                    await AwaitAdapter(_adapter.ReportReadyAsync(ticket, false, reason, scope.Token), scope.Token);
            }
            catch (Exception error) { Reject("Scene failure could not be reported to authority: " + Explain(error)); }
        }

        /// <summary>Records a local ticket rejection and reports its reason to the authority when reachable.</summary>
        /// <param name="ticket">The ticket that cannot proceed.</param>
        /// <param name="reason">The rejection explanation.</param>
        /// <returns>The rejected scene operation result.</returns>
        private async Task<SceneLoadResult> RejectTicket(ForgeSceneTicket ticket, string reason)
        {
            SceneLoadResult result = Reject(reason);
            await ReportTicketFailure(ticket, reason);
            return result;
        }

        /// <summary>Reports a failed join snapshot to the available authority.</summary>
        /// <param name="snapshot">The authoritative snapshot the client could not apply.</param>
        /// <param name="reason">The reported synchronization failure.</param>
        /// <returns>The task that observes the bounded failure notification.</returns>
        private async Task ReportSnapshotFailure(ForgeSceneSessionSnapshot snapshot, string reason)
        {
            if (_disposed || !_adapter.IsConnected) return;
            try
            {
                using (var scope = Scope(CancellationToken.None))
                    await AwaitAdapter(_adapter.ReportSnapshotReadyAsync(snapshot, false, reason, scope.Token), scope.Token);
            }
            catch (Exception error) { Reject("Join failure could not be reported to authority: " + Explain(error)); }
        }

        /// <summary>Completes every pending ticket with its rejection reason and clears the queue.</summary>
        /// <param name="reason">The reason pending operations cannot proceed.</param>
        private void RejectQueued(string reason)
        {
            foreach (QueuedTicket queued in _queued) queued.Completion.TrySetResult(SceneLoadResult.Rejected(reason));
            _queued.Clear();
        }

        /// <summary>Records and logs the rejection of a shared scene operation.</summary>
        /// <param name="reason">The actionable rejection detail.</param>
        /// <returns>The rejected operation result with that detail.</returns>
        private SceneLoadResult Reject(string reason)
        {
            LastError = reason ?? "Network scene operation was rejected.";
            ForgeLog.Warning(LastError, FORGE_AUDIENCE.DEVELOPER, null, "SceneLoading", "Multiplayer");
            return SceneLoadResult.Rejected(LastError);
        }

        /// <summary>Formats exception details for scene-operation recovery, including cancellation and draining.</summary>
        /// <param name="error">The asynchronous operation exception.</param>
        /// <returns>The actionable failure description.</returns>
        private static string Explain(Exception error) => error is OperationCanceledException
            ? "Canceled or timed out; accepted Unity work must still drain before another operation." : error.Message;

        /// <summary>Checks whether two authority tickets identify the same revision and exact request.</summary>
        /// <param name="a">The first authority ticket.</param>
        /// <param name="b">The second authority ticket.</param>
        /// <returns>Whether the ticket identities and request contents match.</returns>
        private static bool SameTicket(ForgeSceneTicket a, ForgeSceneTicket b) => a.OperationId == b.OperationId &&
            a.SessionId == b.SessionId && a.Revision == b.Revision && SameRequest(a.Request, b.Request);

        /// <summary>Compares the exact shared request fields and ordered authored scene paths.</summary>
        /// <param name="a">The first request snapshot.</param>
        /// <param name="b">The second request snapshot.</param>
        /// <returns>True when both requests describe the same operation.</returns>
        private static bool SameRequest(ForgeSceneRequest a, ForgeSceneRequest b) => a.Operation == b.Operation &&
            a.Intent == b.Intent && a.MainScenePath == b.MainScenePath && a.SetActiveScene == b.SetActiveScene && Enumerable.SequenceEqual(a.ScenePaths, b.ScenePaths);

        // Cancelling a network wait is safe; unlike native Unity loading, its late result need not retain the scene lock.
        /// <summary>Awaits the adapter under the operation token while observing faults from abandoned waits.</summary>
        /// <param name="task">The adapter operation to observe.</param>
        /// <param name="token">The bounded wait token.</param>
        /// <returns>The task that completes when the adapter finishes or the wait is cancelled.</returns>
        private static async Task AwaitAdapter(Task task, CancellationToken token)
        {
            if (task == null) throw new InvalidOperationException("The network adapter returned a null task.");
            var canceled = new TaskCompletionSource<bool>();
            using (token.Register(() => canceled.TrySetResult(true)))
            {
                if (await Task.WhenAny(task, canceled.Task) != task)
                {
                    _ = task.ContinueWith(completed => { var observed = completed.Exception; }, CancellationToken.None,
                        TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                    throw new OperationCanceledException(token);
                }
                await task;
                token.ThrowIfCancellationRequested();
            }
        }

        /// <summary>Awaits a typed adapter result under the same cancellation and fault-observation policy.</summary>
        /// <typeparam name="T">The type of adapter result.</typeparam>
        /// <param name="task">The typed adapter operation.</param>
        /// <param name="token">The bounded wait token.</param>
        /// <returns>The adapter's completed typed result.</returns>
        private static async Task<T> AwaitAdapter<T>(Task<T> task, CancellationToken token)
        {
            await AwaitAdapter((Task)task, token);
            return await task;
        }
    }
}
