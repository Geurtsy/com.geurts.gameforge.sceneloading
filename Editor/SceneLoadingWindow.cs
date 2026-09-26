// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.SceneLoading.Editor
{
    /// <summary>Odin authoring surface; an Editor-session draft is separate from God's saved per-brick settings.</summary>
    public sealed class SceneLoadingSettingsView : ScriptableObject
    {
        [InlineProperty(LabelWidth = 250), HideLabel, SerializeField, Tooltip("Scene loading settings saved through God's existing per-brick store.")]
        public SceneLoadingSettings settings = new SceneLoadingSettings();
    }

    [CustomEditor(typeof(SceneLoadingSettingsView))]
    internal sealed class SceneLoadingSettingsEditor : ForgeThemedEditor { }

    [CustomEditor(typeof(SceneTransitionAsset), true)]
    internal sealed class SceneTransitionEditor : ForgeThemedEditor { }
    [CustomEditor(typeof(SceneLoadingScreenAsset), true)]
    internal sealed class SceneLoadingScreenEditor : ForgeThemedEditor { }
    [CustomEditor(typeof(SceneInputBlockerAsset), true)]
    internal sealed class SceneInputBlockerEditor : ForgeThemedEditor { }
    [CustomEditor(typeof(SceneReadinessBehaviour), true)]
    internal sealed class SceneReadinessEditor : ForgeThemedEditor { }

    /// <summary>UI Toolkit setup shell reuses God's theme and Odin for grouped settings and validation.</summary>
    public sealed class SceneLoadingWindow : EditorWindow
    {
        private const string DraftKey = "Geurts.GameForge.SceneLoading.SettingsDraft";
        private const string BaselineKey = "Geurts.GameForge.SceneLoading.SettingsDraftBaseline";
        private SceneLoadingSettingsView _view;
        private UnityEditor.Editor _inspector;
        private Label _message, _availability;
        private Button _save, _validate;
        private string _baselineJson;
        private bool _savedSettingsChanged;

        private bool HasDraft => _view
            ? JsonUtility.ToJson(_view.settings) != _baselineJson
            : !string.IsNullOrEmpty(SessionState.GetString(DraftKey, ""));

        /// <summary>Opens the brick's setup and retained settings.</summary>
        [MenuItem("Tools/Geurts Game Forge/Scene Loading and Bootstrap")]
        public static void Open() => ForgeEditorTheme.OpenWindow<SceneLoadingWindow>(new Vector2(560, 440), "Scene Loading").Show();

        /// <summary>Constructs a scoped Forge themed surface without changing open scenes or Build Profiles.</summary>
        public void CreateGUI()
        {
            rootVisualElement.Clear();
            ForgeEditorTheme.ApplyToolkit(rootVisualElement);
            rootVisualElement.style.paddingLeft = rootVisualElement.style.paddingRight = 12;
            rootVisualElement.style.paddingTop = 12;
            var title = new Label("Scene Loading and Bootstrap"); title.style.fontSize = 20;
            rootVisualElement.Add(title);
            var summary = new Label("Keep bootstrap running; author single scenes and groups, local presentation and recovery. Settings use God's existing store.");
            summary.style.whiteSpace = WhiteSpace.Normal; summary.style.marginTop = 8; rootVisualElement.Add(summary);
            var actions = new VisualElement(); actions.style.flexDirection = FlexDirection.Row; actions.style.flexWrap = Wrap.Wrap;
            _save = new Button(Save) { text = "Save settings" };
            _validate = new Button(Validate) { text = "Validate setup" };
            actions.Add(_save); actions.Add(new Button(Reload) { text = "Reload settings" }); actions.Add(_validate);
            rootVisualElement.Add(actions);
            _availability = new Label();
            _availability.style.whiteSpace = WhiteSpace.Normal;
            _availability.style.marginTop = 8;
            rootVisualElement.Add(_availability);
            _message = new Label(); _message.style.whiteSpace = WhiteSpace.Normal; _message.style.marginTop = _message.style.marginBottom = 8;
            rootVisualElement.Add(_message);
            var scroll = new ScrollView(); scroll.style.flexGrow = 1;
            scroll.Add(new IMGUIContainer(DrawInspector));
            rootVisualElement.Add(scroll);
            if (!_view) RestoreOrLoad();
            ExplainAvailability();
        }

        private void OnEnable()
        {
            EditorApplication.playModeStateChanged -= PlayStateChanged;
            EditorApplication.playModeStateChanged += PlayStateChanged;
            Undo.undoRedoPerformed -= AuthoringChanged;
            Undo.undoRedoPerformed += AuthoringChanged;
        }

        private static BrickSettingsStore Store => new BrickSettingsStore(Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings/GeurtsGameForge"));

        private void RestoreOrLoad()
        {
            try
            {
                string draft = SessionState.GetString(DraftKey, "");
                if (string.IsNullOrEmpty(draft)) { LoadSaved(); return; }
                SceneLoadingSettings restored = JsonUtility.FromJson<SceneLoadingSettings>(draft);
                if (restored == null) throw new InvalidOperationException("The retained draft could not be read. Reload settings only if you want to discard it.");
                SetView(restored);
                _baselineJson = SessionState.GetString(BaselineKey, "");
                _savedSettingsChanged = JsonUtility.ToJson(Store.Load<SceneLoadingSettings>(SceneLoadingBrick.PackageId)) != _baselineJson;
                _message.text = "Restored unsaved edits from this Editor session. Save settings to apply them, or use Reload settings to discard them explicitly.";
            }
            catch (Exception error) { _message.text = "Failed to restore settings. The retained draft was not discarded: " + error.Message; }
        }

        private void SetView(SceneLoadingSettings settings)
        {
            var nextView = CreateInstance<SceneLoadingSettingsView>();
            nextView.hideFlags = HideFlags.HideAndDontSave;
            nextView.settings = settings;
            UnityEditor.Editor nextInspector = null;
            try { nextInspector = UnityEditor.Editor.CreateEditor(nextView); }
            catch { DestroyImmediate(nextView); throw; }
            if (_inspector) DestroyImmediate(_inspector);
            if (_view) DestroyImmediate(_view);
            _view = nextView;
            _inspector = nextInspector;
        }

        private void LoadSaved()
        {
            // Read first so a failed reload never destroys the working authoring view or its draft.
            SceneLoadingSettings settings = Store.Load<SceneLoadingSettings>(SceneLoadingBrick.PackageId);
            SetView(settings);
            _baselineJson = JsonUtility.ToJson(settings);
            _savedSettingsChanged = false;
            SessionState.EraseString(DraftKey);
            SessionState.EraseString(BaselineKey);
        }

        private void Reload()
        {
            if (HasDraft)
            {
                int choice = EditorUtility.DisplayDialogComplex("Reload Scene Loading settings?",
                    "This window contains unsaved edits. Save them first, keep editing, or discard them and load the saved project defaults.",
                    "Save and reload", "Keep editing", "Discard and reload");
                if (choice == 1 || (choice == 0 && !SaveSettings())) return;
            }
            try { LoadSaved(); _message.text = "Reloaded saved settings. Open scenes and Build Profiles were preserved."; }
            catch (Exception error) { _message.text = "Failed to reload settings. Your current edits were retained: " + error.Message; }
            ExplainAvailability();
        }

        private void Save() => SaveSettings();

        private bool SaveSettings()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !_view)
            {
                ExplainAvailability();
                _message.text = !_view ? "Settings are unavailable. Reload or resolve the reported draft error before saving."
                    : "Settings were not saved during Play. Stop Play, then Save settings; the authoring draft remains available.";
                return false;
            }
            try
            {
                var errors = SceneLoadingSetup.Validate(_view.settings, false);
                if (errors.Count != 0)
                {
                    PersistDraft();
                    _message.text = "Settings were not saved. Fix the following configuration issues; your edits remain in the draft:\n" + string.Join("\n", errors);
                    return false;
                }
                Store.Save(SceneLoadingBrick.PackageId, _view.settings);
                _baselineJson = JsonUtility.ToJson(_view.settings);
                _savedSettingsChanged = false;
                PersistDraft();
                _message.text = "Saved. Changes apply next Play session; open scenes and Build Profiles were preserved.";
                ExplainAvailability();
                return true;
            }
            catch (Exception error) { _message.text = "Failed to save settings. Your edits remain in the draft: " + error.Message; return false; }
        }

        private void Validate()
        {
            if (!_view) { ExplainAvailability(); return; }
            try
            {
                var errors = SceneLoadingSetup.Validate(_view.settings, true);
                _message.text = errors.Count == 0 ? "Configuration checks passed. Runtime, visual and player behavior still require validation." : "Setup needs attention:\n" + string.Join("\n", errors);
            }
            catch (Exception error) { _message.text = "Validation could not finish: " + error.Message; }
        }

        private void DrawInspector()
        {
            if (!_inspector) return;
            using (var change = new EditorGUI.ChangeCheckScope())
            {
                _inspector.OnInspectorGUI();
                if (change.changed) AuthoringChanged();
            }
        }

        private void AuthoringChanged()
        {
            PersistDraft();
            ExplainAvailability();
        }

        private void PersistDraft()
        {
            if (!_view) return;
            string json = JsonUtility.ToJson(_view.settings);
            if (json == _baselineJson)
            {
                SessionState.EraseString(DraftKey);
                SessionState.EraseString(BaselineKey);
            }
            else
            {
                SessionState.SetString(DraftKey, json);
                SessionState.SetString(BaselineKey, _baselineJson ?? "");
            }
        }

        private void PlayStateChanged(PlayModeStateChange state) => ExplainAvailability();
        private void ExplainAvailability()
        {
            bool busy = EditorApplication.isPlayingOrWillChangePlaymode;
            _save?.SetEnabled(!busy && _view);
            _validate?.SetEnabled(_view);
            if (_availability == null) return;
            _availability.text = !_view ? "Save and Validate are unavailable because settings could not be loaded. Resolve the reported error or explicitly reload saved settings."
                : busy ? "Save is unavailable during Play. Stop Play to save project defaults. " + SceneLoadingRuntime.Describe()
                : "Use the browse button beside each scene field to choose a .unity scene file; its project-relative path is filled in automatically. Custom extension keys are paths inside Resources, without a file extension.";
            if (HasDraft) _availability.text += "\nUnsaved edits are retained across window closure and script reload for this Editor session. Save before quitting Unity.";
            if (_savedSettingsChanged) _availability.text += "\nSaved settings changed while this draft was retained. Reload to inspect the current saved values, or Save to replace them with this draft.";
        }
        private void OnDisable()
        {
            PersistDraft();
            EditorApplication.playModeStateChanged -= PlayStateChanged;
            Undo.undoRedoPerformed -= AuthoringChanged;
            if (_inspector) DestroyImmediate(_inspector);
            if (_view) DestroyImmediate(_view);
            _inspector = null; _view = null;
        }
    }

    /// <summary>Read-only configuration and effective Build Profile validation. It never modifies another profile.</summary>
    public static class SceneLoadingSetup
    {
        /// <summary>Reports missing scenes, ambiguous groups and unavailable custom extensions before runtime.</summary>
        public static List<string> Validate(SceneLoadingSettings settings, bool build)
        {
            var errors = new List<string>();
            if (settings == null) { errors.Add("Settings are missing. Reload the Scene Loading settings."); return errors; }
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(settings.bootstrapScenePath)) errors.Add("Bootstrap scene is missing. Run Build Forge setup or select the existing SCN_BigBang scene.");
            if (!IsFinite(settings.operationTimeoutSeconds) || settings.operationTimeoutSeconds < 0.1f || settings.operationTimeoutSeconds > 86400f)
                errors.Add("Set the operation timeout to a finite value between 0.1 seconds and 24 hours (86400 seconds).");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var destination in settings.destinations ?? new List<SceneDestination>())
            {
                if (destination == null || string.IsNullOrWhiteSpace(destination.id) || !ids.Add(destination.id)) { errors.Add("Every destination needs one unique identifier."); continue; }
                if (destination.scenePaths == null || destination.scenePaths.Count == 0 || !destination.scenePaths.Contains(destination.mainScenePath)) errors.Add(destination.id + ": choose exactly one main scene from the nonempty group.");
                var paths = new HashSet<string>(StringComparer.Ordinal);
                foreach (string path in destination.scenePaths ?? new List<string>())
                    if (path == settings.bootstrapScenePath || !paths.Add(path ?? "") || !AssetDatabase.LoadAssetAtPath<SceneAsset>(path)) errors.Add(destination.id + ": missing, duplicate or bootstrap scene: " + path);
            }
            foreach (string id in new[] { settings.startingDestinationId, settings.safeDestinationId })
                if (!string.IsNullOrWhiteSpace(id) && !ids.Contains(id)) errors.Add("Destination '" + id + "' is not configured. Add it or clear the selection.");
            CheckPresentation(settings.presentationDefaults, "Defaults", errors);
            var overrides = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in settings.sceneOverrides ?? new List<ScenePresentationOverride>())
            {
                if (entry == null || !overrides.Add(entry.scenePath ?? "") || !AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.scenePath)) { errors.Add("Each presentation override needs a unique existing scene path."); continue; }
                CheckPresentation(entry.presentation, entry.scenePath, errors);
            }
            if (build)
            {
                BuildProfile profile = BuildProfile.GetActiveBuildProfile();
                var scenes = (profile != null && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.globalScenes).Where(scene => scene.enabled).ToArray();
                if (scenes.Length == 0 || scenes[0].path != settings.bootstrapScenePath) errors.Add("Set bootstrap first in the selected Build Profile's enabled scene list.");
                foreach (var destination in settings.destinations ?? new List<SceneDestination>())
                    foreach (string path in destination?.scenePaths ?? new List<string>())
                        if (!scenes.Any(scene => scene.path == path)) errors.Add("Enable destination scene in the selected Build Profile: " + path);
            }
            return errors;
        }

        private static void CheckPresentation(ScenePresentationSettings settings, string owner, List<string> errors)
        {
            if (settings == null) { errors.Add(owner + ": presentation settings are missing."); return; }
            if (!Enum.IsDefined(typeof(SCENE_TRANSITION), settings.transition)
                || !Enum.IsDefined(typeof(SCENE_INPUT_BLOCKING), settings.inputBlocking)
                || !Enum.IsDefined(typeof(SCENE_LOADING_BAR_PLACEMENT), settings.loadingBarPlacement))
                errors.Add(owner + ": select valid transition, input-blocking and loading-bar placement options.");
            if (!IsFinite(settings.fadeSeconds) || !IsFinite(settings.loadingScreenDelaySeconds) || settings.fadeSeconds < 0 || settings.loadingScreenDelaySeconds < 0)
                errors.Add(owner + ": transition duration and loading-screen delay must be finite, non-negative values. Zero delay means immediate; use the separate switch to disable screens.");
            if (settings.transition == SCENE_TRANSITION.CUSTOM && !Resources.Load<SceneTransitionAsset>(settings.customTransitionResource)) errors.Add(owner + ": choose an existing Resources SceneTransitionAsset for the custom transition.");
            if (!string.IsNullOrWhiteSpace(settings.customLoadingScreenResource) && !Resources.Load<SceneLoadingScreenAsset>(settings.customLoadingScreenResource)) errors.Add(owner + ": choose an existing Resources SceneLoadingScreenAsset.");
            if (settings.inputBlocking == SCENE_INPUT_BLOCKING.CUSTOM && !Resources.Load<SceneInputBlockerAsset>(settings.customInputBlockerResource)) errors.Add(owner + ": choose an existing Resources SceneInputBlockerAsset.");
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    internal sealed class SceneLoadingBuildValidation : IPreprocessBuildWithReport
    {
        public int callbackOrder => 100;
        public void OnPreprocessBuild(BuildReport report)
        {
            var store = new BrickSettingsStore(Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings/GeurtsGameForge"));
            if (!store.Read(SceneLoadingBrick.PackageId).enabled) return;
            var errors = SceneLoadingSetup.Validate(store.Load<SceneLoadingSettings>(SceneLoadingBrick.PackageId), true);
            if (errors.Count > 0) throw new BuildFailedException("Scene Loading setup requires attention:\n" + string.Join("\n", errors));
        }
    }
}
