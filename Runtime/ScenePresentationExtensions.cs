// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Project-owned transitions are ordinary Resources assets; the loader owns each per-operation instance.</summary>
    public abstract class SceneTransitionAsset : ScriptableObject
    {
        /// <summary>Covers outgoing gameplay before any unload begins.</summary>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public abstract Task CoverAsync(SceneTransitionContext context, CancellationToken cancellationToken);
        /// <summary>Reveals ready gameplay after loading, setup and shared-player readiness.</summary>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public abstract Task RevealAsync(SceneTransitionContext context, CancellationToken cancellationToken);
        /// <summary>Releases any custom objects or subscriptions on success, failure, timeout or brick stop.</summary>
        public virtual void Release() { }
    }

    /// <summary>One owned visual layer and the resolved destination settings, shared by built-in and project transitions.</summary>
    public sealed class SceneTransitionContext
    {
        public VisualElement Layer { get; }
        public ScenePresentationSettings Settings { get; }
        /// <summary>Creates an operation-scoped transition context.</summary>
        public SceneTransitionContext(VisualElement layer, ScenePresentationSettings settings) { Layer = layer; Settings = settings; }

        /// <summary>Animates unscaled opacity and checks cancellation every frame; zero duration completes immediately.</summary>
        /// <param name="from">Caller-supplied float input selecting the from for this operation.</param>
        /// <param name="to">Caller-supplied float input selecting the to for this operation.</param>
        /// <param name="seconds">Caller-supplied float input selecting the seconds for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public async Task FadeAsync(float from, float to, float seconds, CancellationToken cancellationToken)
        {
            Layer.style.display = DisplayStyle.Flex;
            Color cover = Settings.backdropColor;
            cover.a = 1f;
            Layer.style.backgroundColor = cover;
            Layer.style.opacity = from;
            double start = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - start < seconds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Layer.style.opacity = Mathf.Lerp(from, to, (float)((Time.realtimeSinceStartupAsDouble - start) / seconds));
                await Awaitable.NextFrameAsync();
            }
            cancellationToken.ThrowIfCancellationRequested();
            Layer.style.opacity = to;
        }
    }

    /// <summary>Custom loading screens receive the same measured progress and indeterminate setup stages as the built-in screen.</summary>
    public abstract class SceneLoadingScreenAsset : ScriptableObject
    {
        /// <summary>Creates content inside an owned full-screen layer. Do not create another EventSystem or console.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <returns>The VisualElement result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public abstract VisualElement CreateView(ScenePresentationSettings settings);
        /// <summary>Updates the current operation; never derive a percentage from elapsed time.</summary>
        /// <param name="progress">Caller-supplied SceneLoadProgress input selecting the progress for this operation.</param>
        public abstract void Report(SceneLoadProgress progress);
        /// <summary>Releases view callbacks and resources when hidden or the brick stops.</summary>
        public virtual void Release() { }
    }

    /// <summary>A project hook can coordinate its own gameplay input while leaving UI, console and recovery usable.</summary>
    public abstract class SceneInputBlockerAsset : ScriptableObject
    {
        /// <summary>Acquires input blocking until disposal; shared map ownership is available through God's input suspension service.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public abstract IDisposable Acquire(ScenePresentationSettings settings);
    }
}
