// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Asset-authored scene change callable by UnityEvents, UI Foundations actions and game scripts.</summary>
    [CreateAssetMenu(fileName = "DATA_SceneLoading_SceneLoadAction", menuName = "Geurts Game Forge/Scene Loading/Scene Load Action")]
    public sealed class SceneLoadAction : ScriptableObject
    {
        [SerializeField, ForgeSection("Scene change"), BoxGroup("Scene change/Values", false), Tooltip("Replace gameplay, load extra scenes, or unload scenes. Bootstrap is always retained. Replacement unloads outgoing gameplay before loading missing destination scenes.")]
        private SCENE_LOAD_MODE _mode = SCENE_LOAD_MODE.REPLACE_GAMEPLAY;
        [SerializeField, ForgeSection("Scene change"), BoxGroup("Scene change/Values", false), InlineProperty(LabelWidth = 230), HideLabel,
            ValidateInput(nameof(HasValidDestinationId), "Enter a destination id in lower_snake_case: lowercase letters/digits with single underscores."),
            Tooltip("The scene or group for this action. Set a meaningful lower_snake_case id, choose its .unity files and choose one main scene from that list. No duplicate entry in project Destinations is required.")]
        private SceneDestination _destination = new SceneDestination();
        [SerializeField, ForgeSection("Scene change"), BoxGroup("Scene change/Values", false), HideIf(nameof(IsUnload)), Tooltip("Make the designated main scene active after loading and readiness finish.")]
        private bool _setActiveScene = true;
        [SerializeField, ForgeSection("Loading effects"), BoxGroup("Loading effects/Values", false), Tooltip("Run loading effects and the selected input policy. Turn off for a silent background operation.")]
        private bool _usePresentation = true;
        [SerializeField, ForgeSection("Loading effects"), BoxGroup("Loading effects/Values", false), ShowIf(nameof(_usePresentation)), Tooltip("Reusable Loading Presentation asset. Empty uses this main scene's project override or project presentation defaults.")]
        private SceneLoadingPresentationAsset _presentation = null;

        private bool IsUnload => _mode == SCENE_LOAD_MODE.UNLOAD;
        /// <summary>Checks whether the action asset's destination identity is admissible.</summary>
        /// <param name="value">The authored destination data.</param>
        /// <returns>Whether the action has a supported destination identifier.</returns>
        private static bool HasValidDestinationId(SceneDestination value) => SceneLoadingRules.ValidActionIdentifier(value);

        /// <summary>Creates a detached request without starting work or mutating this asset.</summary>
        /// <returns>The action's scene and presentation snapshot.</returns>
        public SceneLoadRequest CreateRequest() => new SceneLoadRequest(_mode, _destination?.Copy(), _usePresentation,
            !IsUnload && _setActiveScene, presentation: _usePresentation && _presentation ? _presentation.CreateSettings() : null);

        /// <summary>Runs this local action through the running loader, including validation, readiness and recovery.</summary>
        /// <param name="cancellationToken">Requests cancellation; accepted Unity operations still drain safely.</param>
        /// <returns>A result describing success or an actionable rejection/failure.</returns>
        public Task<SceneLoadResult> ExecuteAsync(CancellationToken cancellationToken = default)
        {
            if (!Application.isPlaying || !SceneLoadingRuntime.BootstrapReady || SceneLoadingRuntime.Service == null)
                return Task.FromResult(SceneLoadResult.Rejected(SceneLoadingRuntime.Describe()));
            if (!HasValidDestinationId(_destination))
                return Task.FromResult(SceneLoadResult.Rejected("Enter a destination id in lower_snake_case: lowercase letters/digits with single underscores."));
            return SceneLoadingRuntime.Service.ExecuteAsync(CreateRequest(), cancellationToken);
        }

        /// <summary>UnityEvent entry point. Observes completion and reports failures through Forge logging.</summary>
        public void Invoke() { _ = InvokeAndReportAsync(); }

        /// <summary>Invokes the configured transition and reports failures through the existing logging path.</summary>
        /// <returns>The task that completes when the operation result has been observed.</returns>
        private async Task InvokeAndReportAsync()
        {
            try
            {
                SceneLoadResult result = await ExecuteAsync();
                if (!result.Succeeded) ForgeLog.Warning("Scene Load Action '" + name + "': " + result.Error,
                    FORGE_AUDIENCE.DEVELOPER, this, "SceneLoading");
            }
            catch (Exception error) { ForgeLog.Exception(error, this, "SceneLoading"); }
        }
    }
}
