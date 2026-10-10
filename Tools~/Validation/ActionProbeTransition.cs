// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.SceneLoading;
/// <summary>Supplies the isolated action probe transition validation workflow; it is not imported as ordinary package functionality.</summary>
public sealed class ActionProbeTransition : SceneTransitionAsset
{
    public int Invocations;
    /// <summary>Runs the test transition's cover phase and returns its actual asynchronous completion.</summary>
    /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
    /// <param name="token">Caller-supplied CancellationToken input selecting the token for this operation.</param>
    /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
    public override async Task CoverAsync(SceneTransitionContext context, CancellationToken token)
    {
        SceneActionProbe.InstanceOnly &= Invocations++ == 0;
        SceneActionProbe.Covers++;
        await context.FadeAsync(0, 1, .05f, token);
        await Task.Delay(150, token);
    }
    /// <summary>Runs the test transition's reveal phase and returns its actual asynchronous completion.</summary>
    /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
    /// <param name="token">Caller-supplied CancellationToken input selecting the token for this operation.</param>
    /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
    public override async Task RevealAsync(SceneTransitionContext context, CancellationToken token)
    { SceneActionProbe.Reveals++; await context.FadeAsync(1, 0, .05f, token); }
    /// <summary>Releases only this provider's owned test presentation or transition resources.</summary>
    public override void Release() { SceneActionProbe.TransitionReleases++; }
}
