// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Geurts.GameForge.SceneLoading;
/// <summary>Supplies the isolated action probe input validation workflow; it is not imported as ordinary package functionality.</summary>
public sealed class ActionProbeInput : SceneInputBlockerAsset
{
    public int Invocations;
    /// <summary>Creates an owned test input-blocking lease whose disposal releases only that acquisition.</summary>
    /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
    /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
    public override IDisposable Acquire(ScenePresentationSettings settings)
    {
        SceneActionProbe.InstanceOnly &= Invocations++ == 0; SceneActionProbe.Acquires++;
        return new ForgeRegistration(() => SceneActionProbe.Disposes++);
    }
}
