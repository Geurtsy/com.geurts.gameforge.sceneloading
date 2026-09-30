// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God.Editor;
using UnityEditor;

namespace Geurts.GameForge.SceneLoading.Editor
{
    [CustomEditor(typeof(SceneLoadAction))]
    internal sealed class SceneLoadActionEditor : ForgeThemedEditor { }

    [CustomEditor(typeof(SceneLoadingPresentationAsset))]
    internal sealed class SceneLoadingPresentationAssetEditor : ForgeThemedEditor { }
}
