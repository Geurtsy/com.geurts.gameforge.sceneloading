// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        bool CanLoadScene(string scenePath, out string reason);
        /// <summary>Reports whether the canonical scene path is currently loaded.</summary>
        bool IsLoaded(string scenePath);
        /// <summary>Loads additively, reporting measured engine progress. Cancellation prevents new work but never abandons an already-started engine operation.</summary>
        Task LoadAsync(string scenePath, Action<float> progress, CancellationToken cancellationToken);
        /// <summary>Unloads one scene. The task remains pending until actual engine completion even after cancellation.</summary>
        Task UnloadAsync(string scenePath, CancellationToken cancellationToken);
        /// <summary>Selects an already loaded scene as active.</summary>
        void SetActiveScene(string scenePath);
    }

    /// <summary>One local presentation owner. Methods run on the service caller's synchronization context.</summary>
    public interface IScenePresentation
    {
        /// <summary>Covers the outgoing view and honors cancellation by settling owned effects.</summary>
        Task CoverAsync(ScenePresentationSettings settings, CancellationToken cancellationToken);
        /// <summary>Reveals prepared gameplay and honors cancellation by settling owned effects.</summary>
        Task RevealAsync(ScenePresentationSettings settings, CancellationToken cancellationToken);
        /// <summary>Shows the selected loading screen once its configured delay elapses.</summary>
        void ShowLoading(ScenePresentationSettings settings);
        /// <summary>Receives actual stage and progress data, including indeterminate readiness.</summary>
        void UpdateProgress(SceneLoadProgress progress);
        /// <summary>Hides any loading screen and releases its resources.</summary>
        void HideLoading();
        /// <summary>Shows recoverable failure, including why retry may currently be unavailable.</summary>
        void ShowError(SceneLoadFailure failure);
        /// <summary>Removes all owned effects and error UI on stop or a new attempt.</summary>
        void Reset();
    }

    /// <summary>Acquires only gameplay input ownership, preserving independent UI and console controls.</summary>
    public interface ISceneInputBlocker
    {
        /// <summary>Returns a lease which restores only input suspended by this owner.</summary>
        IDisposable Acquire(ScenePresentationSettings settings);
    }

    /// <summary>Adapts God's pure session preflight and successful-entry commit without duplicating session state.</summary>
    public interface ISceneEntryPolicy
    {
        /// <summary>Validates entry without changing the current session or destination.</summary>
        bool TryEnter(SceneDestination destination, out string reason);
        /// <summary>Revalidates and commits entry after readiness, before destination reveal.</summary>
        bool CommitEntry(SceneDestination destination, out string reason);
    }
}
