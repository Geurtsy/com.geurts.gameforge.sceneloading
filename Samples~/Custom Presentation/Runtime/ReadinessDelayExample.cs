// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading.Samples
{
    /// <summary>A deliberately visible, cancellable readiness demonstration; it implements no save, spawning, or network system.</summary>
    [AddComponentMenu("Geurts Game Forge/Scene Loading Samples/Readiness Delay Example")]
    public sealed class ReadinessDelayExample : SceneReadinessBehaviour
    {
        [InfoBox("Demonstration only: this timer makes the readiness stage visible. Replace its work with your own asynchronous setup; never turn elapsed time into a loading percentage.")]
        [BoxGroup("Demonstration"), SerializeField, MinValue(0), MaxValue(30), Tooltip("Unscaled demonstration delay before this scene reports ready. Zero completes immediately.")]
        private float _preparationSeconds = 0.75f;

        [BoxGroup("Live state"), ShowInInspector, ReadOnly, Tooltip("Observed state of this readiness hook, useful while testing setup and cancellation.")]
        private string _status = "Not registered";

        private CancellationTokenSource _lifetime;
        private int _generation;

        /// <summary>The same observed readiness state displayed by the Odin inspector.</summary>
        public string Status => _status;

        protected override void OnEnable()
        {
            _lifetime = new CancellationTokenSource();
            _status = "Registered";
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _generation++;
            _lifetime?.Cancel();
            _lifetime?.Dispose();
            _lifetime = null;
            _status = "Stopped";
        }

        /// <summary>Demonstrates awaited setup and owner cancellation before the loader reveals this scene.</summary>
        /// <param name="cancellationToken">The loading operation's cancellation request.</param>
        /// <returns>Completion after the demonstration timer, or cancellation when the operation/owner ends.</returns>
        public override async Task PrepareAsync(CancellationToken cancellationToken)
        {
            if (_lifetime == null) throw new InvalidOperationException("The readiness example is disabled.");
            int generation = ++_generation;
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token))
            {
                _status = "Waiting for demonstration setup";
                try
                {
                    double deadline = Time.realtimeSinceStartupAsDouble + Mathf.Clamp(_preparationSeconds, 0, 30);
                    while (Time.realtimeSinceStartupAsDouble < deadline)
                        await Awaitable.NextFrameAsync(linked.Token);
                    linked.Token.ThrowIfCancellationRequested();
                    if (generation == _generation) _status = "Ready";
                }
                catch (OperationCanceledException)
                {
                    if (generation == _generation) _status = "Cancelled";
                    throw;
                }
            }
        }
    }
}
