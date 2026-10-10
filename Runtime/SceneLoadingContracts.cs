// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Scene operations use canonical paths and complete only after actual engine work has settled.</summary>
    public interface ISceneBackend
    {
        IReadOnlyList<string> LoadedScenePaths { get; }
        string ActiveScenePath { get; }
        /// <summary>Checks destination availability before outgoing gameplay is unloaded.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        bool CanLoadScene(string scenePath, out string reason);
        /// <summary>Reports whether the canonical scene path is currently loaded.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        bool IsLoaded(string scenePath);
        /// <summary>Loads additively, reporting measured engine progress. Cancellation prevents new work but never abandons an already-started engine operation.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="progress">Caller-supplied Action&lt;float&gt; input selecting the progress for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task LoadAsync(string scenePath, Action<float> progress, CancellationToken cancellationToken);
        /// <summary>Unloads one scene. The task remains pending until actual engine completion even after cancellation.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task UnloadAsync(string scenePath, CancellationToken cancellationToken);
        /// <summary>Selects an already loaded scene as active.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        void SetActiveScene(string scenePath);
    }

    /// <summary>One local presentation owner. Methods run on the service caller's synchronization context.</summary>
    public interface IScenePresentation
    {
        /// <summary>Covers the outgoing view and honors cancellation by settling owned effects.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task CoverAsync(ScenePresentationSettings settings, CancellationToken cancellationToken);
        /// <summary>Reveals prepared gameplay and honors cancellation by settling owned effects.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task RevealAsync(ScenePresentationSettings settings, CancellationToken cancellationToken);
        /// <summary>Shows the selected loading screen once its configured delay elapses.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        void ShowLoading(ScenePresentationSettings settings);
        /// <summary>Receives actual stage and progress data, including indeterminate readiness.</summary>
        /// <param name="progress">Caller-supplied SceneLoadProgress input selecting the progress for this operation.</param>
        void UpdateProgress(SceneLoadProgress progress);
        /// <summary>Hides any loading screen and releases its resources.</summary>
        void HideLoading();
        /// <summary>Shows recoverable failure, including why retry may currently be unavailable.</summary>
        /// <param name="failure">Caller-supplied SceneLoadFailure input selecting the failure for this operation.</param>
        void ShowError(SceneLoadFailure failure);
        /// <summary>Removes all owned effects and error UI on stop or a new attempt.</summary>
        void Reset();
    }

    /// <summary>Acquires only gameplay input ownership, preserving independent UI and console controls.</summary>
    public interface ISceneInputBlocker
    {
        /// <summary>Returns a lease which restores only input suspended by this owner.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        IDisposable Acquire(ScenePresentationSettings settings);
    }

    /// <summary>Adapts God's pure session preflight and successful-entry commit without duplicating session state.</summary>
    public interface ISceneEntryPolicy
    {
        /// <summary>Validates entry without changing the current session or destination.</summary>
        /// <param name="destination">Caller-supplied SceneDestination input selecting the destination for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        bool TryEnter(SceneDestination destination, out string reason);
        /// <summary>Revalidates and commits entry after readiness, before destination reveal.</summary>
        /// <param name="destination">Caller-supplied SceneDestination input selecting the destination for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        bool CommitEntry(SceneDestination destination, out string reason);
    }
}
