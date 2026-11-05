// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Sirenix.OdinInspector;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Reusable loading effects and input policy referenced by scene-load actions.</summary>
    [CreateAssetMenu(fileName = "DATA_SceneLoading_LoadingPresentation", menuName = "Geurts Game Forge/Scene Loading/Loading Presentation")]
    public sealed class SceneLoadingPresentationAsset : ScriptableObject
    {
        [SerializeField, ForgeSection("Presentation"), BoxGroup("Presentation/Values", false), InlineProperty(LabelWidth = 230), HideLabel, Tooltip("Complete presentation for this action. It replaces project/main-scene defaults, rather than merging individual fields.")]
        private ScenePresentationSettings _settings = new ScenePresentationSettings();
        [SerializeField, ForgeSection("Templates"), BoxGroup("Templates/Values", false), ShowIf(nameof(UsesCustomTransition)), Tooltip("Optional custom transition asset. A direct reference takes precedence over the Resources key and needs no Resources folder.")]
        private SceneTransitionAsset _transition = null;
        [SerializeField, ForgeSection("Templates"), BoxGroup("Templates/Values", false), Tooltip("Optional custom loading-screen asset. A direct reference takes precedence over the Resources key; enable Loading Screen to display it.")]
        private SceneLoadingScreenAsset _loadingScreen = null;
        [SerializeField, ForgeSection("Templates"), BoxGroup("Templates/Values", false), ShowIf(nameof(UsesCustomInput)), Tooltip("Optional custom input-blocker asset. A direct reference takes precedence over the Resources key.")]
        private SceneInputBlockerAsset _inputBlocker = null;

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
