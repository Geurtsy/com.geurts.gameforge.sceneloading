// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Sirenix.OdinInspector;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading
{
    public enum SCENE_TRANSITION { NONE, FADE, CUSTOM }
    public enum SCENE_LOADING_BAR_PLACEMENT { TOP, CENTER, BOTTOM }
    public enum SCENE_INPUT_BLOCKING { NONE, CONFIGURED_ACTION_MAPS, CUSTOM }
    public enum SCENE_LOAD_MODE { REPLACE_GAMEPLAY, LOAD_ADDITIVE, UNLOAD }
    public enum SCENE_LOAD_STAGE { IDLE, COVERING, UNLOADING, LOADING, WAITING_FOR_READINESS, REVEALING, COMPLETE, FAILED, STOPPED }

    /// <summary>God-owned JSON settings payload for this brick. Scene references use full project paths.</summary>
    [Serializable]
    public sealed class SceneLoadingSettings : IValidatedBrickSettings
    {
        [ForgeSection("Bootstrap"), BoxGroup("Bootstrap/Values", false), FilePath(Extensions = "unity", AbsolutePath = false, UseBackslashes = false, IncludeFileExtension = true), Tooltip("Choose the persistent bootstrap scene (.unity). It is never unloaded by this service.")]
        public string bootstrapScenePath = "Assets/_Project/Scenes/Boot/SCN_BigBang.unity";
        [ForgeSection("Bootstrap"), BoxGroup("Bootstrap/Values", false), Tooltip("Destination loaded after bootstrap in a built player. Empty keeps bootstrap only.")]
        public string startingDestinationId = "";
        [ForgeSection("Recovery"), BoxGroup("Recovery/Values", false), Tooltip("Destination offered by the failure screen. Empty disables this recovery action.")]
        public string safeDestinationId = "";
        [ForgeSection("Recovery"), BoxGroup("Recovery/Values", false), MinValue(0.1), MaxValue(86400), Tooltip("Maximum seconds for the whole operation, up to 24 hours. Unity work already started must still finish before retry.")]
        public float operationTimeoutSeconds = 45f;
        [ForgeSection("Presentation"), BoxGroup("Presentation/Values", false), InlineProperty, HideLabel, Tooltip("Defaults used unless the destination's main scene has an override.")]
        public ScenePresentationSettings presentationDefaults = new ScenePresentationSettings();
        [ForgeSection("Destinations"), BoxGroup("Destinations/Values", false), Tooltip("Named single scenes or scene groups. Each group has one main scene included in its paths.")]
        public List<SceneDestination> destinations = new List<SceneDestination>();
        [ForgeSection("Presentation"), BoxGroup("Presentation/Values", false), Tooltip("One override per scene path. A group selects the override of its designated main scene.")]
        public List<ScenePresentationOverride> sceneOverrides = new List<ScenePresentationOverride>();
        /// <summary>Checks stored timeout and collection shape without loading scenes, acquiring input or changing defaults.</summary>
        /// <returns>An unsupported settings reason, or null when the payload can be used for further destination-specific validation.</returns>
        public string ValidateSettings() => !SceneLoadingRules.ValidTimeout(operationTimeoutSeconds) ? "operationTimeoutSeconds must be finite and from 0.1 to 86400 seconds." :
            destinations == null || sceneOverrides == null || presentationDefaults == null ? "Destination, override and default presentation collections must be present." : null;

        /// <summary>Finds the named destination without creating or changing settings.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <returns>The SceneDestination result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public SceneDestination FindDestination(string id)
        {
            if (destinations == null) return null;
            return destinations.Find(item => item != null && string.Equals(item.id, id, StringComparison.Ordinal));
        }

        /// <summary>Returns an independent snapshot of presentation selected by the destination main scene.</summary>
        /// <param name="mainScenePath">Caller-supplied string input selecting the main scene path for this operation.</param>
        /// <returns>The ScenePresentationSettings result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ScenePresentationSettings ResolvePresentation(string mainScenePath)
        {
            if (sceneOverrides != null)
                foreach (ScenePresentationOverride item in sceneOverrides)
                    if (item != null && string.Equals(item.scenePath, mainScenePath, StringComparison.Ordinal))
                        return (item.presentation ?? presentationDefaults ?? new ScenePresentationSettings()).Copy();
            return (presentationDefaults ?? new ScenePresentationSettings()).Copy();
        }
    }

    /// <summary>A named destination with exactly one main scene for active-scene and presentation intent.</summary>
    [Serializable]
    public sealed class SceneDestination
    {
        [Tooltip("Stable, unique destination identifier for gameplay calls and recovery.")]
        public string id = "";
        [FilePath(Extensions = "unity", AbsolutePath = false, UseBackslashes = false, IncludeFileExtension = true), Tooltip("Choose scene files (.unity), without duplicates. Bootstrap must not be included.")]
        public List<string> scenePaths = new List<string>();
        [FilePath(Extensions = "unity", AbsolutePath = false, UseBackslashes = false, IncludeFileExtension = true), Tooltip("Choose one scene from this group; it becomes active after scene setup completes.")]
        public string mainScenePath = "";
        [Tooltip("Ask God's gameplay-session policy to prohibit entry by cheat-enabled sessions.")]
        public bool noCheats;

        /// <summary>Copies destination data so later authoring edits cannot change an operation in flight.</summary>
        /// <returns>The SceneDestination result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public SceneDestination Copy() => new SceneDestination
        {
            id = id, mainScenePath = mainScenePath, noCheats = noCheats,
            scenePaths = scenePaths == null ? new List<string>() : new List<string>(scenePaths)
        };
    }

    /// <summary>Presentation chosen when this scene is a request's designated main scene.</summary>
    [Serializable]
    public sealed class ScenePresentationOverride
    {
        [FilePath(Extensions = "unity", AbsolutePath = false, UseBackslashes = false, IncludeFileExtension = true), Tooltip("Choose a scene file (.unity). Group requests consult only their main scene's override.")]
        public string scenePath = "";
        [InlineProperty, HideLabel, Tooltip("Complete presentation override for this main scene.")]
        public ScenePresentationSettings presentation = new ScenePresentationSettings();
    }

    /// <summary>Local presentation configuration; it contains no networking or scene-operation authority.</summary>
    [Serializable]
    public sealed class ScenePresentationSettings
    {
        /// <summary>Optional directly referenced template, used instead of the Resources key. Not part of God's JSON settings.</summary>
        public SceneTransitionAsset TransitionAsset { get; internal set; }
        /// <summary>Optional directly referenced screen template. Instances remain operation-owned.</summary>
        public SceneLoadingScreenAsset LoadingScreenAsset { get; internal set; }
        /// <summary>Optional directly referenced input template. Instances remain operation-owned.</summary>
        public SceneInputBlockerAsset InputBlockerAsset { get; internal set; }
        [ForgeSection("Transition"), BoxGroup("Transition/Values", false), Tooltip("A built-in fade, no effect, or a developer-provided transition.")]
        public SCENE_TRANSITION transition = SCENE_TRANSITION.FADE;
        [ForgeSection("Transition"), BoxGroup("Transition/Values", false), ShowIf("transition", SCENE_TRANSITION.CUSTOM), Tooltip("Resources key for a custom SceneTransitionAsset.")]
        public string customTransitionResource = "";
        [ForgeSection("Transition"), BoxGroup("Transition/Values", false), MinValue(0), Tooltip("Unscaled seconds for each fade direction.")]
        public float fadeSeconds = 0.2f;
        [ForgeSection("Loading screen"), BoxGroup("Loading screen/Values", false), Tooltip("Enable the loading screen separately from its delay; disabled means never display it.")]
        public bool loadingScreenEnabled = true;
        [ForgeSection("Loading screen"), BoxGroup("Loading screen/Values", false), MinValue(0), Tooltip("Unscaled delay after cover; zero displays immediately. Fast operations do not flash a delayed screen.")]
        public float loadingScreenDelaySeconds = 0.15f;
        [ForgeSection("Loading screen"), BoxGroup("Loading screen/Values", false), Tooltip("Optional Resources key for a custom SceneLoadingScreenAsset. Empty selects the built-in screen.")]
        public string customLoadingScreenResource = "";
        [ForgeSection("Loading screen"), BoxGroup("Loading screen/Values", false), Tooltip("Built-in loading-bar color.")]
        public Color loadingBarColor = new Color(0.43f, 0.95f, 0.62f, 1f);
        [ForgeSection("Loading screen"), BoxGroup("Loading screen/Values", false), Tooltip("Built-in loading-screen backdrop color, including opacity.")]
        public Color backdropColor = new Color(0.04f, 0.06f, 0.07f, 1f);
        [ForgeSection("Loading screen"), BoxGroup("Loading screen/Values", false), Tooltip("Built-in loading-bar placement.")]
        public SCENE_LOADING_BAR_PLACEMENT loadingBarPlacement = SCENE_LOADING_BAR_PLACEMENT.BOTTOM;
        [ForgeSection("Gameplay input"), BoxGroup("Gameplay input/Values", false), Tooltip("Only explicitly configured gameplay maps or a custom hook are suspended; UI and console input remain available.")]
        public SCENE_INPUT_BLOCKING inputBlocking = SCENE_INPUT_BLOCKING.CONFIGURED_ACTION_MAPS;
        [ForgeSection("Gameplay input"), BoxGroup("Gameplay input/Values", false), Tooltip("Input System action-map names owned by gameplay. Do not include UI or console maps.")]
        public List<string> gameplayActionMaps = new List<string> { "Gameplay" };
        [ForgeSection("Gameplay input"), BoxGroup("Gameplay input/Values", false), Tooltip("Resources key for a custom SceneInputBlockerAsset when CUSTOM is selected.")]
        public string customInputBlockerResource = "";

        /// <summary>Copies all presentation data, including the owned action-map list.</summary>
        /// <returns>The ScenePresentationSettings result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public ScenePresentationSettings Copy()
        {
            var result = (ScenePresentationSettings)MemberwiseClone();
            result.gameplayActionMaps = gameplayActionMaps == null ? new List<string>() : new List<string>(gameplayActionMaps);
            return result;
        }
    }

    /// <summary>One serialized operation. Additive and unload requests are silent unless explicitly requested.</summary>
    public sealed class SceneLoadRequest
    {
        public SCENE_LOAD_MODE Mode { get; }
        public SceneDestination Destination { get; }
        public bool UsePresentation { get; }
        public bool SetActiveScene { get; }
        public Func<CancellationToken, Task> ReadyBarrier { get; }
        public bool AllowRetry { get; }
        /// <summary>Complete optional presentation override, copied when the service accepts this request.</summary>
        public ScenePresentationSettings Presentation { get; }

        /// <summary>Creates an immutable request snapshot. Destination data is copied on service acceptance.</summary>
        public SceneLoadRequest(SCENE_LOAD_MODE mode, SceneDestination destination, bool usePresentation = false, bool setActiveScene = false,
            Func<CancellationToken, Task> readyBarrier = null, bool allowRetry = true, ScenePresentationSettings presentation = null)
        {
            Mode = mode;
            Destination = destination;
            UsePresentation = usePresentation;
            SetActiveScene = setActiveScene;
            ReadyBarrier = readyBarrier;
            AllowRetry = allowRetry;
            Presentation = presentation;
        }

        /// <summary>Copies scene presentation choices before an operation begins.</summary>
        /// <returns>The snapshot used for one operation's presentation.</returns>
        internal SceneLoadRequest Copy() => new SceneLoadRequest(Mode, Destination?.Copy(), UsePresentation, SetActiveScene, ReadyBarrier, AllowRetry, Presentation?.Copy());
    }

    /// <summary>Truthful stage data. Fraction measures the current backend operation only, never setup or total time.</summary>
    public sealed class SceneLoadProgress
    {
        public SCENE_LOAD_STAGE Stage { get; }
        public string ScenePath { get; }
        public int SceneIndex { get; }
        public int SceneCount { get; }
        public float? Fraction { get; }
        public string Message { get; }

        /// <summary>Creates a progress snapshot, omitting a percentage when no measured value is available.</summary>
        public SceneLoadProgress(SCENE_LOAD_STAGE stage, string message, string scenePath = "", int sceneIndex = 0, int sceneCount = 0, float? fraction = null)
        {
            Stage = stage; Message = message; ScenePath = scenePath; SceneIndex = sceneIndex; SceneCount = sceneCount;
            Fraction = NormalizeFraction(fraction);
        }

        /// <summary>Converts an engine sample to the exact fraction presented to observers.</summary>
        /// <param name="fraction">The engine sample, if provided.</param>
        /// <returns>A finite value in the supported range, or null when unavailable.</returns>
        internal static float? NormalizeFraction(float? fraction) =>
            fraction.HasValue && !float.IsNaN(fraction.Value) && !float.IsInfinity(fraction.Value)
                ? Math.Max(0f, Math.Min(1f, fraction.Value)) : (float?)null;
    }

    /// <summary>A recoverable error. Draining means Unity or a readiness hook is still finishing after timeout.</summary>
    public sealed class SceneLoadFailure
    {
        public string Message { get; }
        public Exception Exception { get; }
        public bool TimedOut { get; }
        public bool IsDraining { get; internal set; }
        public string SafeDestinationId { get; }
        public string RetryUnavailableReason { get; internal set; } = "";

        /// <summary>Creates the error state exposed to local presentation and inspection.</summary>
        public SceneLoadFailure(string message, Exception exception, bool timedOut, bool isDraining, string safeDestinationId)
        {
            Message = message; Exception = exception; TimedOut = timedOut; IsDraining = isDraining; SafeDestinationId = safeDestinationId;
        }
    }

    /// <summary>Completion result; rejection and timeout do not imply Unity work was canceled.</summary>
    public sealed class SceneLoadResult
    {
        public bool Succeeded { get; }
        public string Error { get; }
        public SceneLoadFailure Failure { get; }
        /// <summary>Records the successful or failed outcome of one Scene Loading operation.</summary>
        /// <param name="succeeded">Whether the operation succeeded.</param>
        /// <param name="error">The user-visible rejection or failure text.</param>
        /// <param name="failure">Structured recovery details when available.</param>
        private SceneLoadResult(bool succeeded, string error, SceneLoadFailure failure) { Succeeded = succeeded; Error = error; Failure = failure; }
        /// <summary>Returns the successful scene operation result.</summary>
        /// <returns>The success result with no failure metadata.</returns>
        internal static SceneLoadResult Success() => new SceneLoadResult(true, "", null);
        /// <summary>Returns a rejection before a transition can begin.</summary>
        /// <param name="error">The reason the request was rejected.</param>
        /// <returns>The rejected operation result.</returns>
        internal static SceneLoadResult Rejected(string error) => new SceneLoadResult(false, error, null);
        /// <summary>Returns a failed transition with structured recovery details.</summary>
        /// <param name="failure">The recorded failure and recovery context.</param>
        /// <returns>The failed operation result.</returns>
        internal static SceneLoadResult Failed(SceneLoadFailure failure) => new SceneLoadResult(false, failure.Message, failure);
    }
}
