// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.SceneLoading.Samples
{
    /// <summary>A project-owned transition showing animated UI particles over an opaque scene cover.</summary>
    [CreateAssetMenu(fileName = "ParticleBurst", menuName = "Geurts Game Forge/Scene Loading Samples/Particle Burst Transition")]
    public sealed class ParticleBurstTransition : SceneTransitionAsset
    {
        [BoxGroup("Motion"), SerializeField, MinValue(0), MaxValue(3), Tooltip("Unscaled duration of each cover and reveal. Zero finishes immediately.")]
        private float _durationSeconds = 0.4f;
        [BoxGroup("Motion"), SerializeField, MinValue(8), MaxValue(128), Tooltip("Number of lightweight UI Toolkit particles created once per operation.")]
        private int _particleCount = 36;
        [BoxGroup("Motion"), SerializeField, MinValue(10), MaxValue(120), Tooltip("Maximum burst radius as a percentage of the viewport width and height.")]
        private float _radiusPercent = 65f;
        [BoxGroup("Appearance"), SerializeField, Tooltip("Opaque cover color. Alpha is forced to one so outgoing scenes can safely unload.")]
        private Color _coverColor = new Color(0.025f, 0.04f, 0.06f, 1f);
        [BoxGroup("Appearance"), SerializeField, Tooltip("UI particle tint; no textures, world camera or ParticleSystem are required.")]
        private Color _particleColor = new Color(0.43f, 0.95f, 0.62f, 1f);
        [BoxGroup("Appearance"), SerializeField, MinValue(2), MaxValue(48), Tooltip("Maximum particle diameter in UI panel units.")]
        private float _particleSize = 18f;

        private VisualElement _container;
        private VisualElement _backdrop;
        private VisualElement[] _particles;
        private int _generation;

        /// <summary>Converges a UI particle burst while covering the outgoing scenes completely.</summary>
        /// <param name="context">The current operation's visual layer and presentation settings.</param>
        /// <param name="cancellationToken">Cancels animation and future work; the loader then releases the instance.</param>
        /// <returns>Completion after the cover is fully opaque.</returns>
        public override async Task CoverAsync(SceneTransitionContext context, CancellationToken cancellationToken)
        {
            Release();
            cancellationToken.ThrowIfCancellationRequested();
            context.Layer.style.display = DisplayStyle.Flex;
            context.Layer.style.opacity = 1;
            context.Layer.style.backgroundColor = Color.clear;
            _container = FullScreen("ParticleBurstTransition");
            _container.style.overflow = Overflow.Hidden;
            _backdrop = FullScreen("OpaqueCover");
            Color opaque = _coverColor;
            opaque.a = 1;
            _backdrop.style.backgroundColor = opaque;
            _backdrop.style.opacity = 0;
            _container.Add(_backdrop);
            _particles = new VisualElement[Mathf.Clamp(_particleCount, 8, 128)];
            for (int index = 0; index < _particles.Length; index++)
            {
                float size = Mathf.Clamp(_particleSize, 2, 48) * (0.45f + 0.55f * ((index * 17 % 31) / 30f));
                var particle = new VisualElement { name = "BurstParticle", pickingMode = PickingMode.Ignore };
                particle.style.position = Position.Absolute;
                particle.style.width = particle.style.height = size;
                particle.style.marginLeft = particle.style.marginTop = -size * 0.5f;
                particle.style.borderTopLeftRadius = particle.style.borderTopRightRadius = size;
                particle.style.borderBottomLeftRadius = particle.style.borderBottomRightRadius = size;
                particle.style.backgroundColor = _particleColor;
                _particles[index] = particle;
                _container.Add(particle);
            }
            context.Layer.Add(_container);
            await AnimateAsync(true, _generation, cancellationToken);
        }

        /// <summary>Expands the UI particles while revealing scenes only after the loader's readiness barrier.</summary>
        /// <param name="context">The same operation context supplied for covering.</param>
        /// <param name="cancellationToken">Cancels the reveal animation.</param>
        /// <returns>Completion after the ready scenes are visible.</returns>
        public override Task RevealAsync(SceneTransitionContext context, CancellationToken cancellationToken)
        {
            if (_container == null) throw new InvalidOperationException("Cover must finish before the particle transition can reveal.");
            return AnimateAsync(false, _generation, cancellationToken);
        }

        private async Task AnimateAsync(bool covering, int generation, CancellationToken cancellationToken)
        {
            float duration = Mathf.Clamp(_durationSeconds, 0, 3);
            double start = Time.realtimeSinceStartupAsDouble;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (generation != _generation) throw new OperationCanceledException("The operation released its transition.");
                float normalized = duration <= 0 ? 1 : Mathf.Clamp01((float)((Time.realtimeSinceStartupAsDouble - start) / duration));
                float eased = normalized * normalized * (3 - 2 * normalized);
                _backdrop.style.opacity = covering ? eased : 1 - eased;
                float radius = Mathf.Clamp(_radiusPercent, 10, 120) * (covering ? 1 - eased : eased);
                for (int index = 0; index < _particles.Length; index++)
                {
                    float angle = (index / (float)_particles.Length) * Mathf.PI * 2 + normalized * 0.25f;
                    float spread = 0.55f + 0.45f * ((index * 13 % 29) / 28f);
                    _particles[index].style.left = Length.Percent(50 + Mathf.Cos(angle) * radius * spread);
                    _particles[index].style.top = Length.Percent(50 + Mathf.Sin(angle) * radius * spread);
                    _particles[index].style.opacity = Mathf.Sin(normalized * Mathf.PI);
                }
                if (normalized >= 1) return;
                await Awaitable.NextFrameAsync(cancellationToken);
            }
        }

        /// <summary>Removes only this operation's UI elements, including on timeout or brick shutdown.</summary>
        public override void Release()
        {
            _generation++;
            _container?.RemoveFromHierarchy();
            _container = null;
            _backdrop = null;
            _particles = null;
        }

        private static VisualElement FullScreen(string name)
        {
            var element = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            element.style.position = Position.Absolute;
            element.style.left = element.style.right = element.style.top = element.style.bottom = 0;
            return element;
        }
    }
}
