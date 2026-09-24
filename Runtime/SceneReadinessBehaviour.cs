// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Derive in a game to restore saves, spawn players or perform other setup before the destination is revealed.</summary>
    public abstract class SceneReadinessBehaviour : MonoBehaviour
    {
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
        internal static void RebindExisting()
        {
            foreach (var behaviour in UnityEngine.Object.FindObjectsByType<SceneReadinessBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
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

        private void ReleaseLifetime()
        {
            SceneLoadingRuntime.ServiceChanged -= Register;
            IDisposable registration = _registration;
            CancellationTokenSource lifetime = _enabledLifetime;
            _registration = null;
            _enabledLifetime = null;
            try { lifetime?.Cancel(); }
            catch (Exception error) { ForgeLog.Exception(error, null, "SceneLoading"); }
            finally
            {
                registration?.Dispose();
                lifetime?.Dispose();
            }
        }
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
        public abstract Task PrepareAsync(CancellationToken cancellationToken);
    }
}
