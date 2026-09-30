// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.SceneLoading;
using UnityEngine.UIElements;
public sealed class ActionProbeScreen : SceneLoadingScreenAsset
{
    public int Invocations;
    private Label _label;
    public override VisualElement CreateView(ScenePresentationSettings settings)
    {
        SceneActionProbe.InstanceOnly &= Invocations++ == 0; SceneActionProbe.Screens++;
        return _label = new Label("Preparing destination");
    }
    public override void Report(SceneLoadProgress progress) { SceneActionProbe.Reports++; _label.text = progress.Message; }
    public override void Release() { SceneActionProbe.ScreenReleases++; _label = null; }
}
