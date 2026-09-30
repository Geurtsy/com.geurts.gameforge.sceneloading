// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.SceneLoading;
public sealed class ActionProbeTransition : SceneTransitionAsset
{
    public int Invocations;
    public override async Task CoverAsync(SceneTransitionContext context, CancellationToken token)
    {
        SceneActionProbe.InstanceOnly &= Invocations++ == 0;
        SceneActionProbe.Covers++;
        await context.FadeAsync(0, 1, .05f, token);
        await Task.Delay(150, token);
    }
    public override async Task RevealAsync(SceneTransitionContext context, CancellationToken token)
    { SceneActionProbe.Reveals++; await context.FadeAsync(1, 0, .05f, token); }
    public override void Release() { SceneActionProbe.TransitionReleases++; }
}
