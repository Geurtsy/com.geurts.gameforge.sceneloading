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
    /// <summary>Scene-owned asynchronous setup hooks. Register by Awake/sceneLoaded, dispose when the owner unloads.</summary>
    public sealed class SceneReadinessRegistry
    {
        private readonly Dictionary<string, List<Registration>> _hooks = new Dictionary<string, List<Registration>>(StringComparer.Ordinal);

        /// <summary>Registers setup invoked after its scene finishes loading and before reveal. An ordinary scene needs no hook.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="prepare">Caller-supplied Func&lt;CancellationToken, Task&gt; input selecting the prepare for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public IDisposable Register(string scenePath, Func<CancellationToken, Task> prepare)
        {
            if (string.IsNullOrWhiteSpace(scenePath)) throw new ArgumentException("A canonical scene path is required.", nameof(scenePath));
            if (prepare == null) throw new ArgumentNullException(nameof(prepare));
            if (!_hooks.TryGetValue(scenePath, out List<Registration> hooks)) _hooks.Add(scenePath, hooks = new List<Registration>());
            var registration = new Registration(this, scenePath, prepare);
            hooks.Add(registration);
            return registration;
        }

        /// <summary>Runs the current registered hooks once. Registrations made after this call belong to a later request.</summary>
        /// <param name="scenePath">Caller-supplied string input selecting the scene path for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public async Task PrepareAsync(string scenePath, CancellationToken cancellationToken)
        {
            _hooks.TryGetValue(scenePath, out List<Registration> hooks);
            Registration[] snapshot = hooks == null ? Array.Empty<Registration>() : hooks.ToArray();
            foreach (Registration hook in snapshot)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (hook.IsDisposed) continue;
                Task setup = hook.Prepare(cancellationToken);
                if (setup == null) throw new InvalidOperationException("A scene readiness hook returned a null task: " + scenePath);
                await setup;
            }
            cancellationToken.ThrowIfCancellationRequested();
            var scene = SceneManager.GetSceneByPath(UnitySceneBackend.RuntimePath(scenePath));
            if (!scene.IsValid() || !scene.isLoaded) return;
            // Discover declarations even when no pooling provider exists: required work must fail visibly.
            var declarations = new List<IForgePoolScenePreparation>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (component.isActiveAndEnabled && component is IForgePoolScenePreparation declaration && declaration.RequiresBlockingPreparation) declarations.Add(declaration);
            foreach (var declaration in declarations)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await declaration.PreparePoolsAsync(cancellationToken);
                if (result.Code == FORGE_POOL_RESULT.CANCELLED) throw new OperationCanceledException(cancellationToken);
                if (!result.Success) throw new InvalidOperationException("Required pool preparation failed: " + result.Code + ". " + result.Message);
            }
            cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>Releases registrations at brick shutdown; running hooks retain their operation cancellation token.</summary>
        public void Clear() => _hooks.Clear();

        private sealed class Registration : IDisposable
        {
            private readonly SceneReadinessRegistry _owner;
            private readonly string _path;
            internal readonly Func<CancellationToken, Task> Prepare;
            internal bool IsDisposed;
            internal Registration(SceneReadinessRegistry owner, string path, Func<CancellationToken, Task> prepare)
            { _owner = owner; _path = path; Prepare = prepare; }
            /// <summary>Removes this scene owner's hook once; disposal after registry shutdown is harmless.</summary>
            public void Dispose()
            {
                if (IsDisposed) return;
                IsDisposed = true;
                if (!_owner._hooks.TryGetValue(_path, out List<Registration> hooks)) return;
                hooks.Remove(this);
                if (hooks.Count == 0) _owner._hooks.Remove(_path);
            }
        }
    }
}
