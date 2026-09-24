// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Editor-only adapters allow unsaved Play copies without adding UnityEditor to the player assembly.</summary>
    public static class SceneLoadingEditorBridge
    {
        public static Func<string, bool> CanLoad;
        public static Func<string, Action<float>, Task> Load;
        public static Func<string, string> ToRuntimePath;
        public static Func<string, string> ToLogicalPath;
        public static Func<SceneDestination> OpenDestination;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { _sessionGeneration++; _pending = Task.CompletedTask; }

        private void EnsureCurrentSession()
        {
            if (_generation != _sessionGeneration) throw new OperationCanceledException("This scene backend belongs to an earlier Play session.");
        }

        public IReadOnlyList<string> LoadedScenePaths
        {
            get
            {
                var result = new List<string>(SceneManager.sceneCount);
                for (int index = 0; index < SceneManager.sceneCount; index++)
                {
                    var scene = SceneManager.GetSceneAt(index);
                    if (scene.isLoaded) result.Add(Logical(scene.path));
                }
                return result;
            }
        }

        public string ActiveScenePath => Logical(SceneManager.GetActiveScene().path);

        /// <summary>Resolves the original path of a generated Play copy.</summary>
        public static string Logical(string path) => SceneLoadingEditorBridge.ToLogicalPath?.Invoke(path) ?? path;

        private static string RuntimePath(string path) => SceneLoadingEditorBridge.ToRuntimePath?.Invoke(path) ?? path;

        /// <summary>Tests the actual loaded Unity scene, including a mapped Play copy.</summary>
        public bool IsLoaded(string scenePath) => SceneManager.GetSceneByPath(RuntimePath(scenePath)).isLoaded;

        /// <summary>Reports an actionable missing scene before outgoing gameplay is unloaded.</summary>
        public bool CanLoadScene(string scenePath, out string reason)
        {
            bool valid = !string.IsNullOrWhiteSpace(scenePath) &&
                (IsLoaded(scenePath) || (SceneLoadingEditorBridge.CanLoad?.Invoke(RuntimePath(scenePath)) ?? Application.CanStreamedLevelBeLoaded(scenePath)));
            reason = valid ? "" : "Scene is unavailable: " + scenePath + ". Add the scene to the selected Build Profile, or correct its path.";
            return valid;
        }

        /// <summary>Loads additively and reports Unity's measured load progress. The task drains even after cancellation.</summary>
        public Task LoadAsync(string scenePath, Action<float> progress, CancellationToken cancellationToken)
        {
            EnsureCurrentSession();
            if (!_pending.IsCompleted) throw new InvalidOperationException("A Unity scene operation is still finishing.");
            cancellationToken.ThrowIfCancellationRequested();
            if (IsLoaded(scenePath)) return Task.CompletedTask;
            _pending = LoadCore(scenePath, progress, cancellationToken);
            return _pending;
        }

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
            await Awaitable.NextFrameAsync();
            EnsureCurrentSession();
            token.ThrowIfCancellationRequested();
            if (progressFailure != null) throw new InvalidOperationException("Scene progress presentation failed after Unity finished loading.", progressFailure);
        }

        /// <summary>Unloads a gameplay scene, retaining bootstrap and draining Unity's uncancellable work.</summary>
        public Task UnloadAsync(string scenePath, CancellationToken cancellationToken)
        {
            EnsureCurrentSession();
            if (scenePath == _bootstrap) throw new InvalidOperationException("The bootstrap scene must remain loaded.");
            if (!_pending.IsCompleted) throw new InvalidOperationException("A Unity scene operation is still finishing.");
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsLoaded(scenePath)) return Task.CompletedTask;
            _pending = UnloadCore(scenePath, cancellationToken);
            return _pending;
        }

        private async Task UnloadCore(string path, CancellationToken token)
        {
            var operation = SceneManager.UnloadSceneAsync(RuntimePath(path));
            if (operation == null) throw new InvalidOperationException("Unity could not start unloading " + path);
            while (!operation.isDone) { EnsureCurrentSession(); await Task.Yield(); }
            EnsureCurrentSession();
            token.ThrowIfCancellationRequested();
        }

        /// <summary>Uses the destination's designated main scene for new objects and lighting.</summary>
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
