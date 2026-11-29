// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.God;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace Geurts.GameForge.SceneLoading.Editor
{
    /// <summary>Presents scene-action source findings while retaining the themed multi-object inspector.</summary>
    [CustomEditor(typeof(SceneLoadAction)), CanEditMultipleObjects]
    internal sealed class SceneLoadActionEditor : SceneLoadingValidationEditor
    {
        /// <summary>Evaluates each selected action using the active project settings and shared source rules.</summary>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring()
        {
            var store = new BrickSettingsStore(Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath), "ProjectSettings/GeurtsGameForge"));
            var settings = store.Load<SceneLoadingSettings>(SceneLoadingBrick.PackageId);
            foreach (var item in targets) yield return SceneLoadingAuthoringRules.Action((SceneLoadAction)item, settings);
        }
    }

    /// <summary>Presents validation and authoring for selected scene presentation assets.</summary>
    [CustomEditor(typeof(SceneLoadingPresentationAsset)), CanEditMultipleObjects]
    internal sealed class SceneLoadingPresentationAssetEditor : SceneLoadingValidationEditor
    {
        /// <summary>Returns the presentation findings for each selected asset.</summary>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring() { foreach (var item in targets) yield return SceneLoadingAuthoringRules.PresentationAsset((SceneLoadingPresentationAsset)item); }
    }
}
