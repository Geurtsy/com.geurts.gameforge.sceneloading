// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.SceneLoading;
using UnityEngine.UIElements;
/// <summary>Supplies the isolated action probe screen validation workflow; it is not imported as ordinary package functionality.</summary>
public sealed class ActionProbeScreen : SceneLoadingScreenAsset
{
    public int Invocations;
    private Label _label;
    /// <summary>Creates this test's isolated loading-screen view for the supplied parent and appearance.</summary>
    /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
    /// <returns>The VisualElement result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
    public override VisualElement CreateView(ScenePresentationSettings settings)
    {
        SceneActionProbe.InstanceOnly &= Invocations++ == 0; SceneActionProbe.Screens++;
        return _label = new Label("Preparing destination");
    }
    /// <summary>Reports the supplied scene-loading progress into this owned test view.</summary>
    /// <param name="progress">Caller-supplied SceneLoadProgress input selecting the progress for this operation.</param>
    public override void Report(SceneLoadProgress progress) { SceneActionProbe.Reports++; _label.text = progress.Message; }
    /// <summary>Releases only this provider's owned test presentation or transition resources.</summary>
    public override void Release() { SceneActionProbe.ScreenReleases++; _label = null; }
}
