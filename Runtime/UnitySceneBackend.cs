// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Editor-only adapters allow unsaved Play copies without adding UnityEditor to the player assembly.</summary>
    public static class SceneLoadingEditorBridge
    {
        /// <summary>Tests a runtime path using the Editor's active Play plan. The Editor owner clears this on return to Edit Mode.</summary>
        public static Func<string, bool> CanLoad;
        /// <summary>Loads a runtime path additively and completes only after Unity's native operation has finished.</summary>
        public static Func<string, Action<float>, Task> Load;
        /// <summary>Maps an original scene path to its temporary Play copy; unknown paths must pass through unchanged.</summary>
        public static Func<string, string> ToRuntimePath;
        /// <summary>Maps a temporary Play copy to its original scene identity; unknown paths must pass through unchanged.</summary>
        public static Func<string, string> ToLogicalPath;
        /// <summary>Supplies the initial local Editor scene group. Null permits player startup; a nonnull empty group means bootstrap only.</summary>
        public static Func<SceneDestination> OpenDestination;
        /// <summary>Restores the original Editor scene order, unloaded entries and active scene after the initial local group is ready.
        /// The task must drain accepted work and protect against a stale Play plan before every delayed mutation.</summary>
        public static Func<Task> RestoreOpenSetup;
    }

    /// <summary>One Unity operation at a time; cancellation never pretends a native scene operation has stopped.</summary>
    public sealed class UnitySceneBackend : ISceneBackend
    {
        private readonly string _bootstrap;
        private static Task _pending = Task.CompletedTask;
        private static int _sessionGeneration;
        private readonly int _generation;

        /// <summary>Retains the named bootstrap scene through all unload requests.</summary>
        public UnitySceneBackend(string bootstrap) { _bootstrap = bootstrap; _generation = _sessionGeneration; }

        /// <summary>Resets native operation tracking when a new Unity runtime session starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { _sessionGeneration++; _pending = Task.CompletedTask; }

        /// <summary>Rejects backend operations belonging to an earlier Unity runtime session.</summary>
        private void EnsureCurrentSession()
        {
            if (_generation != _sessionGeneration) throw new OperationCanceledException("This scene backend belongs to an earlier Play session.");
            // EnteredEditMode may clear copy mappings before a canceled readiness hook drains.
            // Never let its cleanup resolve and mutate the restored original scenes.
            if (!Application.isPlaying) throw new OperationCanceledException("Scene operations are unavailable outside Play Mode.");
        }

        /// <summary>Lists loaded, addressable authored scenes in native order; pathless scenes remain caller-owned.</summary>
        public IReadOnlyList<string> LoadedScenePaths
        {
            get
            {
                var result = new List<string>(SceneManager.sceneCount);
                for (int index = 0; index < SceneManager.sceneCount; index++)
                {
                    var scene = SceneManager.GetSceneAt(index);
                    // Runtime-created and unsaved scenes cannot be owned by this path-based loader.
                    if (!scene.isLoaded) continue;
                    string nativePath = scene.path;
                    if (string.IsNullOrWhiteSpace(nativePath)) continue;
                    string path = Logical(nativePath);
                    if (!string.IsNullOrWhiteSpace(path)) result.Add(path);
                }
                return result;
            }
        }

        public string ActiveScenePath => Logical(SceneManager.GetActiveScene().path);

        /// <summary>Resolves a generated Play copy to its original scene identity; outside an active Editor plan, returns the supplied path.</summary>
        /// <param name="path">The path Unity reports for a scene.</param>
        /// <returns>The original scene path, or the unchanged path when no mapping applies.</returns>
        public static string Logical(string path) => SceneLoadingEditorBridge.ToLogicalPath?.Invoke(path) ?? path;

        /// <summary>Resolves a scene identity to the path Unity actually loads during Play, including an Editor temporary copy.</summary>
        /// <param name="path">The original or already mapped scene path.</param>
        /// <returns>The active Play copy path, or the unchanged path when no mapping applies.</returns>
        public static string RuntimePath(string path) => SceneLoadingEditorBridge.ToRuntimePath?.Invoke(path) ?? path;

        /// <summary>Tests an addressable loaded Unity scene, including a mapped Play copy; blank paths never select caller-owned scenes.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool IsLoaded(string scenePath)
        {
            if (string.IsNullOrWhiteSpace(scenePath)) return false;
            string path = RuntimePath(scenePath);
            return !string.IsNullOrWhiteSpace(path) && SceneManager.GetSceneByPath(path).isLoaded;
        }

        /// <summary>Reports an actionable missing scene before outgoing gameplay is unloaded.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool CanLoadScene(string scenePath, out string reason)
        {
            bool valid = !string.IsNullOrWhiteSpace(scenePath) &&
                (IsLoaded(scenePath) || (SceneLoadingEditorBridge.CanLoad?.Invoke(RuntimePath(scenePath)) ?? Application.CanStreamedLevelBeLoaded(scenePath)));
            reason = valid ? "" : "Scene is unavailable: " + scenePath + ". Add the scene to the selected Build Profile, or correct its path.";
            return valid;
        }

        /// <summary>Loads additively and reports Unity's measured load progress. The task drains even after cancellation.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="progress">Caller-supplied Action&lt;float&gt; input selecting the progress for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task LoadAsync(string scenePath, Action<float> progress, CancellationToken cancellationToken)
        {
            EnsureCurrentSession();
            if (!_pending.IsCompleted) throw new InvalidOperationException("A Unity scene operation is still finishing.");
            cancellationToken.ThrowIfCancellationRequested();
            if (IsLoaded(scenePath)) return Task.CompletedTask;
            _pending = LoadCore(scenePath, progress, cancellationToken);
            return _pending;
        }

        /// <summary>Starts and drains an additive load, publishing progress and checking session ownership.</summary>
        /// <param name="path">The resolved authored scene path to load.</param>
        /// <param name="progress">The caller's optional progress observer.</param>
        /// <param name="token">The operation token checked before and after accepted native work.</param>
        /// <returns>The task that completes after Unity settles the load.</returns>
        private async Task LoadCore(string path, Action<float> progress, CancellationToken token)
        {
            string actual = RuntimePath(path);
            Exception progressFailure = null;
            Action<float> report = fraction =>
            {
                if (progressFailure != null) return;
                try { progress?.Invoke(fraction); } catch (Exception error) { progressFailure = error; }
            };
            if (SceneLoadingEditorBridge.Load != null) await SceneLoadingEditorBridge.Load(actual, report);
            else
            {
                var operation = SceneManager.LoadSceneAsync(actual, LoadSceneMode.Additive);
                if (operation == null) throw new InvalidOperationException("Unity could not start loading " + actual);
                while (!operation.isDone) { EnsureCurrentSession(); report(operation.progress); await Task.Yield(); }
                report(1f);
            }
            // Permit scene Start registrations as well as Awake registrations before readiness is captured.
            EnsureCurrentSession();
            await Awaitable.NextFrameAsync();
            EnsureCurrentSession();
            token.ThrowIfCancellationRequested();
            if (progressFailure != null) throw new InvalidOperationException("Scene progress presentation failed after Unity finished loading.", progressFailure);
        }

        /// <summary>Unloads a gameplay scene, retaining bootstrap and draining Unity's uncancellable work.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public Task UnloadAsync(string scenePath, CancellationToken cancellationToken)
        {
            if (Logical(scenePath) == Logical(_bootstrap)) throw new InvalidOperationException("The bootstrap scene must remain loaded.");
            EnsureCurrentSession();
            if (!_pending.IsCompleted) throw new InvalidOperationException("A Unity scene operation is still finishing.");
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsLoaded(scenePath)) return Task.CompletedTask;
            _pending = UnloadCore(scenePath, cancellationToken);
            return _pending;
        }

        /// <summary>Starts and drains native removal with scoped pool admission and failure recovery.</summary>
        /// <param name="path">The loaded authored scene path to remove.</param>
        /// <param name="token">The operation token checked around accepted native work.</param>
        /// <returns>The task that completes after Unity settles removal and the pool scope is handled.</returns>
        private async Task UnloadCore(string path, CancellationToken token)
        {
            var scene = SceneManager.GetSceneByPath(RuntimePath(path));
            IForgeObjectPooling pooling = null;
            BrickHost.Current?.TryGet(out pooling);
            if (pooling != null)
            {
                var result = pooling.PrepareForSceneUnload(scene);
                if (!result.Success) throw new InvalidOperationException("Pool pre-unload failed: " + result.Code + ". " + result.Message);
            }
            AsyncOperation operation = null;
            try
            {
                operation = SceneManager.UnloadSceneAsync(scene);
                if (operation == null) throw new InvalidOperationException("Unity could not start unloading " + path);
                while (!operation.isDone) { EnsureCurrentSession(); await Task.Yield(); }
                EnsureCurrentSession();
                token.ThrowIfCancellationRequested();
            }
            catch
            {
                // Never reopen while an accepted native unload may still be mutating this scene.
                if ((operation == null || operation.isDone) && scene.IsValid() && scene.isLoaded) pooling?.ReopenSceneScope(scene);
                throw;
            }
        }

        /// <summary>Uses the destination's designated main scene for new objects and lighting.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        public void SetActiveScene(string scenePath)
        {
            EnsureCurrentSession();
            var scene = SceneManager.GetSceneByPath(RuntimePath(scenePath));
            if (!scene.isLoaded)
                throw new InvalidOperationException("Cannot make the unloaded destination active: " + scenePath);
            if (SceneManager.GetActiveScene() == scene) return;
            SceneManager.SetActiveScene(scene);
            if (SceneManager.GetActiveScene() != scene)
                throw new InvalidOperationException("Unity did not make the requested destination active: " + scenePath);
        }
    }
}
