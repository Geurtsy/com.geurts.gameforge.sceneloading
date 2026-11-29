// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;
using Sirenix.OdinInspector;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Derive in a game to restore saves, spawn players or perform other setup before the destination is revealed.</summary>
    public abstract class SceneReadinessBehaviour : MonoBehaviour
    {
        /// <summary>Retains the most recent owned cancellation/cleanup failure independently of optional logging.</summary>
        [ShowInInspector, ReadOnly, FoldoutGroup("Lifecycle diagnostics")]
        public string CancellationFailure { get; private set; }
        private IDisposable _registration;
        private CancellationTokenSource _enabledLifetime;

        /// <summary>Registers readiness for this enabled lifetime. Overrides must call the base implementation.</summary>
        protected virtual void OnEnable()
        {
            SceneLoadingRuntime.ServiceChanged -= Register;
            SceneLoadingRuntime.ServiceChanged += Register;
            Register();
        }
        // One lifecycle scan also covers Enter Play Mode with both domain and scene reload disabled.
        /// <summary>Rebinds enabled loaded readiness components when the runtime host changes.</summary>
        internal static void RebindExisting()
        {
            foreach (var behaviour in UnityEngine.Object.FindObjectsByType<SceneReadinessBehaviour>(FindObjectsInactive.Include))
            {
                if (!behaviour.isActiveAndEnabled) continue;
                SceneLoadingRuntime.ServiceChanged -= behaviour.Register;
                SceneLoadingRuntime.ServiceChanged += behaviour.Register;
                behaviour.Register();
            }
        }
        /// <summary>Cancels this owner's running hooks and removes registration. Overrides must call the base implementation.</summary>
        protected virtual void OnDisable() => ReleaseLifetime();

        /// <summary>Releases lifetime ownership when destroyed. Overrides must call the base implementation.</summary>
        protected virtual void OnDestroy() => ReleaseLifetime();

        /// <summary>Cancels and disposes this component's readiness lifetime and withdraws its registration.</summary>
        private void ReleaseLifetime()
        {
            SceneLoadingRuntime.ServiceChanged -= Register;
            IDisposable registration = _registration;
            CancellationTokenSource lifetime = _enabledLifetime;
            _registration = null;
            _enabledLifetime = null;
            try { lifetime?.Cancel(); }
            catch (Exception error) { CancellationFailure = error.GetBaseException().Message; ForgeLog.Exception(error, null, "SceneLoading"); }
            finally
            {
                try { registration?.Dispose(); }
                catch (Exception error) { CancellationFailure = (CancellationFailure == null ? "" : CancellationFailure + " ") + error.GetBaseException().Message; ForgeLog.Exception(error, null, "SceneLoading"); }
                finally { lifetime?.Dispose(); }
            }
        }
        /// <summary>Registers the enabled component against the current loaded scene and readiness registry.</summary>
        private void Register()
        {
            _registration?.Dispose(); _registration = null;
            if (!this || !isActiveAndEnabled) return;
            if (_enabledLifetime == null) _enabledLifetime = new CancellationTokenSource();
            CancellationToken ownerToken = _enabledLifetime.Token;
            if (SceneLoadingRuntime.Readiness != null && gameObject.scene.IsValid())
                _registration = SceneLoadingRuntime.Readiness.Register(UnitySceneBackend.Logical(gameObject.scene.path),
                    operationToken => PrepareOwnedAsync(operationToken, ownerToken));
        }

        /// <summary>Runs component readiness under both operation cancellation and the component's enabled lifetime.</summary>
        /// <param name="operationToken">The current scene operation's cancellation token.</param>
        /// <param name="ownerToken">The component's enabled lifetime token captured when registered.</param>
        /// <returns>The task that observes authored readiness and linked cancellation.</returns>
        private async Task PrepareOwnedAsync(CancellationToken operationToken, CancellationToken ownerToken)
        {
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(operationToken, ownerToken))
            {
                linked.Token.ThrowIfCancellationRequested();
                Task preparation = PrepareAsync(linked.Token);
                if (preparation == null) throw new InvalidOperationException("A scene readiness behaviour returned a null task.");
                // Retain the original task until it drains, even when game code ignores cancellation.
                await preparation;
                linked.Token.ThrowIfCancellationRequested();
            }
        }

        /// <summary>Completes when this scene is ready. The supplied token cancels on operation cancellation, disable or destruction.
        /// Honor cancellation; work that ignores it must still finish before scene cleanup can drain safely.</summary>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public abstract Task PrepareAsync(CancellationToken cancellationToken);
    }
}
