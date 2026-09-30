// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Geurts.GameForge.SceneLoading;
public sealed class ActionProbeInput : SceneInputBlockerAsset
{
    public int Invocations;
    public override IDisposable Acquire(ScenePresentationSettings settings)
    {
        SceneActionProbe.InstanceOnly &= Invocations++ == 0; SceneActionProbe.Acquires++;
        return new ForgeRegistration(() => SceneActionProbe.Disposes++);
    }
}
