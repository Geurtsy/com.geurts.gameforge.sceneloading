// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Pool;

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
            var declarations = FindBlockingDeclarations(scene);
            for (int index = 0; index < declarations.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await declarations[index].PreparePoolsAsync(cancellationToken);
                if (result.Code == FORGE_POOL_RESULT.CANCELLED) throw new OperationCanceledException(cancellationToken);
                if (!result.Success) throw new InvalidOperationException("Required pool preparation failed: " + result.Code + ". " + result.Message);
            }
            cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>Finds active required pool declarations in scene hierarchy order before any asynchronous preparation begins.</summary>
        /// <remarks>Runs even without a pool provider so required preparation failures remain visible.</remarks>
        /// <param name="scene">The loaded native scene to scan.</param>
        /// <returns>A snapshot of required declarations, or the shared empty array.</returns>
        private static IReadOnlyList<IForgePoolScenePreparation> FindBlockingDeclarations(Scene scene)
        {
            // Reuse Unity traversal buffers and return them before awaiting project callbacks.
            using var rootLease = ListPool<GameObject>.Get(out var roots);
            using var componentLease = ListPool<IForgePoolScenePreparation>.Get(out var components);
            scene.GetRootGameObjects(roots);
            List<IForgePoolScenePreparation> declarations = null;
            foreach (var root in roots)
            {
                if (!root || !root.activeInHierarchy) continue;
                root.GetComponentsInChildren(false, components);
                foreach (var declaration in components)
                {
                    // The typed traversal only returns providers. Disabled behaviours still need a native active-state check.
                    if (declaration is MonoBehaviour component && component && component.isActiveAndEnabled && declaration.RequiresBlockingPreparation)
                        (declarations ??= new List<IForgePoolScenePreparation>()).Add(declaration);
                }
            }
            return declarations == null ? Array.Empty<IForgePoolScenePreparation>() : declarations;
        }

        /// <summary>Releases registrations at brick shutdown; running hooks retain their operation cancellation token.</summary>
        public void Clear() => _hooks.Clear();

        /// <summary>Owns one ordered scene readiness hook until its token is disposed.</summary>
        private sealed class Registration : IDisposable
        {
            private readonly SceneReadinessRegistry _owner;
            private readonly string _path;
            internal readonly Func<CancellationToken, Task> Prepare;
            internal bool IsDisposed;
            /// <summary>Records the scene path and callback owned by one hook registration.</summary>
            /// <param name="owner">The registry that owns this registration.</param>
            /// <param name="path">The canonical scene path.</param>
            /// <param name="prepare">The authored asynchronous hook to invoke.</param>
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
