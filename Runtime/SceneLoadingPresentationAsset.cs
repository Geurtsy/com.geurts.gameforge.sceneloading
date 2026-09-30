// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Reusable loading effects and input policy referenced by scene-load actions.</summary>
    [CreateAssetMenu(fileName = "Loading_Presentation", menuName = "Geurts Game Forge/Scene Loading/Loading Presentation")]
    public sealed class SceneLoadingPresentationAsset : ScriptableObject
    {
        [SerializeField, InlineProperty(LabelWidth = 250), HideLabel, Tooltip("Complete presentation for this action. It replaces project/main-scene defaults, rather than merging individual fields.")]
        private ScenePresentationSettings _settings = new ScenePresentationSettings();
        [SerializeField, ShowIf(nameof(UsesCustomTransition)), Tooltip("Optional custom transition asset. A direct reference takes precedence over the Resources key and needs no Resources folder.")]
        private SceneTransitionAsset _transition;
        [SerializeField, Tooltip("Optional custom loading-screen asset. A direct reference takes precedence over the Resources key; enable Loading Screen to display it.")]
        private SceneLoadingScreenAsset _loadingScreen;
        [SerializeField, ShowIf(nameof(UsesCustomInput)), Tooltip("Optional custom input-blocker asset. A direct reference takes precedence over the Resources key.")]
        private SceneInputBlockerAsset _inputBlocker;

        private bool UsesCustomTransition => _settings != null && _settings.transition == SCENE_TRANSITION.CUSTOM;
        private bool UsesCustomInput => _settings != null && _settings.inputBlocking == SCENE_INPUT_BLOCKING.CUSTOM;

        /// <summary>Copies configuration for one operation; editing the source cannot change an accepted load.</summary>
        /// <returns>A detached settings snapshot with references to the selected extension templates.</returns>
        public ScenePresentationSettings CreateSettings()
        {
            var settings = (_settings ?? new ScenePresentationSettings()).Copy();
            settings.TransitionAsset = _transition;
            settings.LoadingScreenAsset = _loadingScreen;
            settings.InputBlockerAsset = _inputBlocker;
            return settings;
        }
    }
}
