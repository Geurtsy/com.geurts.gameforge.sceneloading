// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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

    /// <summary>Shows source validation with the native Scene Loading settings fields.</summary>
    [CustomEditor(typeof(SceneLoadingSettingsView)), CanEditMultipleObjects]
    internal sealed class SceneLoadingSettingsEditor : SceneLoadingValidationEditor
    {
        /// <summary>Validates each selected settings view through the shared owner rules.</summary>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring() { foreach (var item in targets) yield return SceneLoadingAuthoringRules.Settings(((SceneLoadingSettingsView)item).settings, item.name + " [" + item.GetEntityId() + "]"); }
    }

    /// <summary>Provides common inspection for typed scene extension assets and components.</summary>
    internal abstract class SceneLoadingExtensionEditor : SceneLoadingValidationEditor
    {
        /// <summary>Reports the extension's actual inspection scope without running it.</summary>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring() { foreach (var item in targets) yield return new ForgeAuthoringObjectResult(item ? item.name + " [" + item.GetEntityId() + "]" : "Missing extension", FORGE_AUTHORING_STATE.NOT_CHECKED, detail: "Custom extension fields and behavior need the game's own shared validation; generic scene checks do not certify this implementation."); }
    }
    /// <summary>Presents the themed Scene Transition extension inspector.</summary>
    [CustomEditor(typeof(SceneTransitionAsset), true), CanEditMultipleObjects]
    internal sealed class SceneTransitionEditor : SceneLoadingExtensionEditor { }
    /// <summary>Presents the themed Loading Screen extension inspector.</summary>
    [CustomEditor(typeof(SceneLoadingScreenAsset), true), CanEditMultipleObjects]
    internal sealed class SceneLoadingScreenEditor : SceneLoadingExtensionEditor { }
    /// <summary>Presents the themed Scene Input Blocker extension inspector.</summary>
    [CustomEditor(typeof(SceneInputBlockerAsset), true), CanEditMultipleObjects]
    internal sealed class SceneInputBlockerEditor : SceneLoadingExtensionEditor { }
    /// <summary>Presents the themed Scene Readiness component inspector.</summary>
    [CustomEditor(typeof(SceneReadinessBehaviour), true), CanEditMultipleObjects]
    internal sealed class SceneReadinessEditor : SceneLoadingExtensionEditor { }

    /// <summary>UI Toolkit setup shell reuses God's theme and Odin for grouped settings and validation.</summary>
    public sealed class SceneLoadingWindow : EditorWindow
    {
        private const string DraftKey = "Geurts.GameForge.SceneLoading.SettingsDraft";
        private const string BaselineKey = "Geurts.GameForge.SceneLoading.SettingsDraftBaseline";
        private SceneLoadingSettingsView _view;
        private UnityEditor.Editor _inspector;
        private HelpBox _message, _availability;
        private ForgeAuthoringValidation _validation;
        private ForgeAuthoringSection _settingsSection;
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
            _settingsSection?.Dispose(); _settingsSection = null; _validation?.Dispose(); _validation = null;
            rootVisualElement.Clear();
            ForgeEditorTheme.ApplyToolkit(rootVisualElement);
            rootVisualElement.style.paddingLeft = rootVisualElement.style.paddingRight = 12;
            rootVisualElement.style.paddingTop = 12;
            var title = new Label("Scene Loading and Bootstrap"); title.style.fontSize = 20;
            rootVisualElement.Add(title);
            var summary = new Label("Keep bootstrap running; author single scenes and groups, local presentation and recovery. Settings use God's existing store.");
            summary.style.whiteSpace = WhiteSpace.Normal; summary.style.marginTop = 8; rootVisualElement.Add(summary);
            var actions = new VisualElement(); actions.style.flexDirection = FlexDirection.Row; actions.style.flexWrap = Wrap.Wrap;
            _save = new Button(Save) { text = "Save settings", name = "scene-save" };
            _validate = new Button(Validate) { text = "Validate setup", name = "scene-validate" };
            actions.Add(_save); actions.Add(new Button(Reload) { text = "Reload settings", name = "scene-reload" }); actions.Add(_validate);
            rootVisualElement.Add(actions);
            _availability = new HelpBox("", HelpBoxMessageType.Info) { name = "scene-availability" };
            _availability.style.whiteSpace = WhiteSpace.Normal;
            _availability.style.marginTop = 8;
            rootVisualElement.Add(_availability);
            _message = new HelpBox("Information · Settings have not been saved by this window.", HelpBoxMessageType.Info) { name = "scene-result" }; _message.style.whiteSpace = WhiteSpace.Normal; _message.style.marginTop = _message.style.marginBottom = 8;
            rootVisualElement.Add(_message);
            var scroll = new ScrollView { name = "scene-settings-scroll" }; scroll.style.flexGrow = 1;
            rootVisualElement.Add(scroll);
            if (!_view) RestoreOrLoad();
            _validation = new ForgeAuthoringValidation(() => new[] { SceneLoadingAuthoringRules.Settings(_view ? _view.settings : null) });
            _settingsSection = new ForgeAuthoringSection("Scene settings", "", _validation, true, "SceneLoadingSettings");
            _settingsSection.Root.name = "scene-settings-section"; _settingsSection.Controls.Add(new IMGUIContainer(DrawInspector)); scroll.Add(_settingsSection.Root);
            ExplainAvailability();
        }

        /// <summary>Observes Editor changes and initializes the retained authoring window.</summary>
        private void OnEnable()
        {
            EditorApplication.playModeStateChanged -= PlayStateChanged;
            EditorApplication.playModeStateChanged += PlayStateChanged;
            Undo.undoRedoPerformed -= AuthoringChanged;
            Undo.undoRedoPerformed += AuthoringChanged;
            SceneLoadingAuthoringContext.Changed -= ContextChanged; SceneLoadingAuthoringContext.Changed += ContextChanged;
        }

        private static BrickSettingsStore Store => new BrickSettingsStore(Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings/GeurtsGameForge"));

        /// <summary>Restores a retained draft or reads the current saved Scene Loading settings.</summary>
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
                ShowMessage("Restored unsaved edits from this Editor session. Save settings to apply them, or use Reload settings to discard them explicitly.");
            }
            catch (Exception error) { ShowMessage("Failed to restore settings. The retained draft was not discarded: " + error.Message, true); ForgeLog.Exception(error, this, "SceneLoading.Editor"); }
        }

        /// <summary>Creates the temporary settings view and the Odin inspector owned by the window.</summary>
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
            _validation?.Invalidate();
        }

        /// <summary>Loads current saved settings into a new editable view.</summary>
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

        /// <summary>Explicitly reloads current saved settings and replaces the retained draft.</summary>
        private void Reload()
        {
            if (HasDraft)
            {
                int choice = EditorUtility.DisplayDialogComplex("Reload Scene Loading settings?",
                    "This window contains unsaved edits. Save them first, keep editing, or discard them and load the saved project defaults.",
                    "Save and reload", "Keep editing", "Discard and reload");
                if (choice == 1 || (choice == 0 && !SaveSettings())) return;
            }
            try { LoadSaved(); ShowMessage("Reloaded saved settings. Open scenes and Build Profiles were preserved."); }
            catch (Exception error) { ShowMessage("Failed to reload settings. Your current edits were retained: " + error.Message, true); ForgeLog.Exception(error, this, "SceneLoading.Editor"); }
            ExplainAvailability();
        }

        /// <summary>Dispatches the Save control through the guarded settings save workflow.</summary>
        private void Save() => SaveSettings();

        /// <summary>Revalidates and commits the current draft when saving is available.</summary>
        private bool SaveSettings()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !_view)
            {
                ExplainAvailability();
                ShowMessage(!_view ? "Settings are unavailable. Reload or resolve the reported draft error before saving."
                    : "Settings were not saved during Play. Stop Play, then Save settings; the authoring draft remains available.", true);
                return false;
            }
            try
            {
                var errors = SceneLoadingSetup.Validate(_view.settings, false);
                if (errors.Count != 0)
                {
                    PersistDraft();
                    ShowMessage("Settings were not saved. Fix the following configuration issues; your edits remain in the draft:\n" + string.Join("\n", errors), true);
                    return false;
                }
                var outcome = SceneLoadingAutomationProvider.SaveSettings(new ForgeOperationRequest(SceneLoadingBrick.PackageId, "save_settings"), _view.settings);
                if (outcome.Status != FORGE_OPERATION_STATUS.SUCCEEDED) { ShowMessage(outcome.Detail, true); return false; }
                _baselineJson = JsonUtility.ToJson(_view.settings);
                _savedSettingsChanged = false;
                PersistDraft();
                SceneLoadingAuthoringContext.SignalChanged();
                ShowMessage("Saved. Changes apply next Play session; open scenes and Build Profiles were preserved.");
                ExplainAvailability();
                return true;
            }
            catch (Exception error) { ShowMessage("Failed to save settings. Your edits remain in the draft: " + error.Message, true); ForgeLog.Exception(error, this, "SceneLoading.Editor"); return false; }
        }

        /// <summary>Reports the current draft's validation result without saving changes.</summary>
        private void Validate()
        {
            if (!_view) { ExplainAvailability(); return; }
            try
            {
                var errors = SceneLoadingSetup.Validate(_view.settings, true);
                ShowMessage(errors.Count == 0 ? "Configuration checks passed. Runtime, visual and player behavior still require validation." : "Setup needs attention:\n" + string.Join("\n", errors), errors.Count > 0);
            }
            catch (Exception error) { ShowMessage("Validation could not finish: " + error.Message, true); ForgeLog.Exception(error, this, "SceneLoading.Editor"); }
        }

        /// <summary>Draws the temporary Inspector and invalidates findings after a relevant edit.</summary>
        private void DrawInspector()
        {
            if (!_inspector) return;
            using (var change = new EditorGUI.ChangeCheckScope())
            {
                _inspector.OnInspectorGUI();
                if (change.changed) AuthoringChanged();
            }
        }

        /// <summary>Invalidates findings and preserves the current draft after an authored edit.</summary>
        private void AuthoringChanged()
        {
            _validation?.Invalidate();
            PersistDraft();
            ExplainAvailability();
        }
        /// <summary>Rechecks whether project settings changed while the current draft was retained.</summary>
        private void ContextChanged()
        {
            _validation?.Invalidate();
            if (_view)
            {
                try { _savedSettingsChanged = JsonUtility.ToJson(Store.Load<SceneLoadingSettings>(SceneLoadingBrick.PackageId)) != _baselineJson; }
                catch (Exception error) { ShowMessage("Saved settings could not be inspected. Your draft is retained: " + error.Message, true); ForgeLog.Exception(error, _view, "SceneLoading.Editor"); }
            }
            ExplainAvailability();
        }
        /// <summary>Shows an informational or error message for the current Editor action.</summary>
        private void ShowMessage(string message, bool failed = false)
        {
            if (_message == null) return; _message.text = (failed ? "Error · " : "Information · ") + message;
            _message.messageType = failed ? HelpBoxMessageType.Error : HelpBoxMessageType.Info;
        }

        /// <summary>Retains unsaved changes for this Editor session and clears an unchanged draft.</summary>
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

        /// <summary>Updates action availability when Unity changes its Play state.</summary>
        private void PlayStateChanged(PlayModeStateChange state) => ExplainAvailability();
        /// <summary>Explains why the current draft actions are available or blocked.</summary>
        private void ExplainAvailability()
        {
            bool busy = EditorApplication.isPlayingOrWillChangePlaymode;
            _save?.SetEnabled(!busy && _view);
            _validate?.SetEnabled(_view);
            if (_availability == null) return;
            _availability.messageType = !_view || busy || _savedSettingsChanged ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info;
            _availability.text = (!_view || busy || _savedSettingsChanged ? "Warning · " : "Information · ") + (!_view ? "Save and Validate are unavailable because settings could not be loaded. Resolve the reported error or explicitly reload saved settings."
                : busy ? "Save is unavailable during Play. Stop Play to save project defaults. " + SceneLoadingRuntime.Describe()
                : "Use the browse button beside each scene field to choose a .unity scene file; its project-relative path is filled in automatically. Custom extension keys are paths inside Resources, without a file extension.");
            if (HasDraft) _availability.text += "\nUnsaved edits are retained across window closure and script reload for this Editor session. Save before quitting Unity.";
            if (_savedSettingsChanged) _availability.text += "\nSaved settings changed while this draft was retained. Reload to inspect the current saved values, or Save to replace them with this draft.";
        }
        /// <summary>Retains the draft and disposes the window's subscriptions and temporary assets.</summary>
        private void OnDisable()
        {
            PersistDraft();
            EditorApplication.playModeStateChanged -= PlayStateChanged;
            Undo.undoRedoPerformed -= AuthoringChanged;
            SceneLoadingAuthoringContext.Changed -= ContextChanged;
            _settingsSection?.Dispose(); _settingsSection = null; _validation?.Dispose(); _validation = null;
            if (_inspector) DestroyImmediate(_inspector);
            if (_view) DestroyImmediate(_view);
            _inspector = null; _view = null;
        }
    }

    /// <summary>Read-only configuration and effective Build Profile validation. It never modifies another profile.</summary>
    public static class SceneLoadingSetup
    {
        /// <summary>Retains the public error-message API; both Save and build validation use these same collected rules.</summary>
        /// <param name="settings">Caller-supplied SceneLoadingSettings input selecting the settings for this operation.</param>
        /// <param name="build">Caller-supplied bool input selecting the build for this operation.</param>
        /// <returns>The List&lt;string&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static List<string> Validate(SceneLoadingSettings settings, bool build) => ValidateIssues(settings, build)
            .Where(issue => issue.Severity == FORGE_AUTHORING_SEVERITY.ERROR).Select(issue => issue.Message).ToList();

        /// <summary>Reports all applicable read-only project findings with their actual section and field context.</summary>
        /// <param name="settings">Caller-supplied SceneLoadingSettings input selecting the settings for this operation.</param>
        /// <param name="build">Caller-supplied bool input selecting the build for this operation.</param>
        /// <returns>The IReadOnlyList&lt;ForgeAuthoringFinding&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<ForgeAuthoringFinding> ValidateIssues(SceneLoadingSettings settings, bool build)
        {
            var findings = new List<ForgeAuthoringFinding>();
            if (settings == null) { findings.Add(ForgeAuthoringFinding.Detailed("Bootstrap", "Settings", "Settings are missing. Reload the Scene Loading settings.", ruleId: "settings_missing", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving.")); return findings.AsReadOnly(); }
            // Share lookups within this validation while keeping each field's own result and message.
            var sceneAvailability = new Dictionary<string, bool>(StringComparer.Ordinal);
            bool SceneExists(string path)
            {
                if (path == null) return AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
                if (!sceneAvailability.TryGetValue(path, out bool exists))
                {
                    exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
                    sceneAvailability.Add(path, exists);
                }
                return exists;
            }

            if (!SceneExists(settings.bootstrapScenePath)) findings.Add(ForgeAuthoringFinding.Detailed("Bootstrap", "bootstrapScenePath", "Bootstrap scene is missing. Run Build Forge setup or select the existing SCN_BigBang scene.", ruleId: "bootstrap_scene", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving."));
            if (!SceneLoadingRules.ValidTimeout(settings.operationTimeoutSeconds)) findings.Add(ForgeAuthoringFinding.Detailed("Recovery", "operationTimeoutSeconds", "Set the operation timeout to a finite value between 0.1 seconds and 24 hours (86400 seconds).", ruleId: "operation_timeout", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving."));
            var ids = new HashSet<string>(StringComparer.Ordinal); int index = 0;
            Func<string, string> loadability = path => SceneExists(path) ? null : "Missing scene: " + path;
            foreach (var destination in settings.destinations ?? new List<SceneDestination>())
            {
                string field = "destinations[" + index++ + "]";
                if (destination == null || string.IsNullOrWhiteSpace(destination.id) || !ids.Add(destination.id)) { findings.Add(ForgeAuthoringFinding.Detailed("Destinations", field + ".id", "Every destination needs one unique identifier.", ruleId: "destination_identity", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving.")); continue; }
                foreach (var issue in SceneLoadingRules.DestinationIssues(destination, SCENE_LOAD_MODE.REPLACE_GAMEPLAY, settings.bootstrapScenePath, loadability))
                    findings.Add(ForgeAuthoringFinding.Detailed("Destinations", field + "." + issue.Field, destination.id + ": " + issue.Message, ruleId: "destination_scenes", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving."));
                if (!SceneLoadingRules.ValidActionIdentifier(destination)) findings.Add(ForgeAuthoringFinding.Detailed("Destinations", field + ".id",
                    "Existing identifier '" + destination.id + "' is retained. Use lower_snake_case for newly authored identifiers; review callers before any deliberate rename.", FORGE_AUTHORING_SEVERITY.WARNING, ruleId: "legacy_destination_identity", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving."));
            }
            foreach (var selection in new[] { (settings.startingDestinationId, "Bootstrap", "startingDestinationId"), (settings.safeDestinationId, "Recovery", "safeDestinationId") })
                if (!string.IsNullOrWhiteSpace(selection.Item1) && !ids.Contains(selection.Item1)) findings.Add(ForgeAuthoringFinding.Detailed(selection.Item2, selection.Item3, "Destination '" + selection.Item1 + "' is not configured. Add it or clear the selection.", ruleId: "selected_destination", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving."));
            findings.AddRange(SceneLoadingAuthoringRules.Presentation(settings.presentationDefaults, "Defaults", "Presentation"));
            var overrides = new HashSet<string>(StringComparer.Ordinal); index = 0;
            foreach (var entry in settings.sceneOverrides ?? new List<ScenePresentationOverride>())
            {
                string field = "sceneOverrides[" + index++ + "]";
                if (entry == null || !overrides.Add(entry.scenePath ?? "") || !SceneExists(entry.scenePath)) { findings.Add(ForgeAuthoringFinding.Detailed("Presentation", field + ".scenePath", "Each presentation override needs a unique existing scene path.", ruleId: "presentation_override", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving.")); continue; }
                findings.AddRange(SceneLoadingAuthoringRules.Presentation(entry.presentation, field + " (" + entry.scenePath + ")", "Presentation"));
            }
            if (build)
            {
                BuildProfile profile = BuildProfile.GetActiveBuildProfile();
                var enabledPaths = new HashSet<string>(StringComparer.Ordinal);
                string firstEnabledPath = null;
                foreach (var scene in profile != null && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.globalScenes)
                {
                    if (!scene.enabled) continue;
                    if (enabledPaths.Count == 0) firstEnabledPath = scene.path;
                    enabledPaths.Add(scene.path);
                }
                if (enabledPaths.Count == 0 || firstEnabledPath != settings.bootstrapScenePath) findings.Add(ForgeAuthoringFinding.Detailed("Bootstrap", "Build Profile", "Set bootstrap first in the selected Build Profile's enabled scene list.", ruleId: "bootstrap_build_order", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving."));
                foreach (var destination in settings.destinations ?? new List<SceneDestination>())
                    foreach (string path in destination?.scenePaths ?? new List<string>())
                        if (!enabledPaths.Contains(path)) findings.Add(ForgeAuthoringFinding.Detailed("Destinations", destination.id + " / Build Profile", "Enable destination scene in the selected Build Profile: " + path, ruleId: "destination_build_inclusion", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the reported configuration in the Scene Loading draft and review before saving."));
            }
            return findings.AsReadOnly();
        }
    }
    /// <summary>Blocks enabled Scene Loading builds that fail the effective scene-list checks.</summary>
    internal sealed class SceneLoadingBuildValidation : IPreprocessBuildWithReport
    {
        public int callbackOrder => 100;
        /// <summary>Inspects the supplied on preprocess build source using the owner rules without applying changes.</summary>
        public void OnPreprocessBuild(BuildReport report)
        {
            var store = new BrickSettingsStore(Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings/GeurtsGameForge"));
            if (!store.Read(SceneLoadingBrick.PackageId).enabled) return;
            var errors = SceneLoadingSetup.Validate(store.Load<SceneLoadingSettings>(SceneLoadingBrick.PackageId), true);
            if (errors.Count > 0) throw new BuildFailedException("Scene Loading setup requires attention:\n" + string.Join("\n", errors));
        }
    }
}
