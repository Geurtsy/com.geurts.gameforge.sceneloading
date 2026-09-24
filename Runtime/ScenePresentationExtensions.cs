// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        public abstract Task CoverAsync(SceneTransitionContext context, CancellationToken cancellationToken);
        /// <summary>Reveals ready gameplay after loading, setup and shared-player readiness.</summary>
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
        public abstract VisualElement CreateView(ScenePresentationSettings settings);
        /// <summary>Updates the current operation; never derive a percentage from elapsed time.</summary>
        public abstract void Report(SceneLoadProgress progress);
        /// <summary>Releases view callbacks and resources when hidden or the brick stops.</summary>
        public virtual void Release() { }
    }

    /// <summary>A project hook can coordinate its own gameplay input while leaving UI, console and recovery usable.</summary>
    public abstract class SceneInputBlockerAsset : ScriptableObject
    {
        /// <summary>Acquires input blocking until disposal; shared map ownership is available through God's input suspension service.</summary>
        public abstract IDisposable Acquire(ScenePresentationSettings settings);
    }
}
