// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Geurts.GameForge.SceneLoading.Editor;
using Geurts.GameForge.God.Editor;
using UnityEngine.TestTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.SceneLoading.Tests
{
    /// <summary>Checks invalid authoring input and real window lifetime recovery without saving project settings.</summary>
    public sealed class SceneLoadingAuthoringTests
    {
        private const string DraftKey = "Geurts.GameForge.SceneLoading.SettingsDraft";
        private const string BaselineKey = "Geurts.GameForge.SceneLoading.SettingsDraftBaseline";
        private readonly string _missing = "Missing-" + Guid.NewGuid().ToString("N");
        private string _originalDraft, _originalBaseline;
        private string[] _settingsBefore;
        private SceneLoadingWindow _window;

        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp]
        public void SetUp()
        {
            _originalDraft = SessionState.GetString(DraftKey, _missing);
            _originalBaseline = SessionState.GetString(BaselineKey, _missing);
            _settingsBefore = SettingsSnapshot();
            SessionState.EraseString(DraftKey);
            SessionState.EraseString(BaselineKey);
        }

        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown]
        public void TearDown()
        {
            try
            {
                if (_window) _window.Close();
                Assert.That(SettingsSnapshot(), Is.EqualTo(_settingsBefore), "Authoring validation and draft recovery must not write project settings.");
            }
            finally
            {
                Restore(DraftKey, _originalDraft);
                Restore(BaselineKey, _originalBaseline);
            }
        }

        /// <summary>Asserts timeout Validation Accepts Only The Supported Finite Range using isolated fixture state.</summary>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <param name="rejected">Caller-supplied bool input selecting the rejected for this operation.</param>
        [TestCase(0f, true)]
        [TestCase(0.09f, true)]
        [TestCase(0.1f, false)]
        [TestCase(86400f, false)]
        [TestCase(86401f, true)]
        [TestCase(float.NaN, true)]
        [TestCase(float.PositiveInfinity, true)]
        [TestCase(float.NegativeInfinity, true)]
        public void TimeoutValidationAcceptsOnlyTheSupportedFiniteRange(float value, bool rejected)
        {
            var settings = new SceneLoadingSettings { operationTimeoutSeconds = value };
            var errors = SceneLoadingSetup.Validate(settings, false);
            Assert.That(errors.Any(error => error.Contains("operation timeout")), Is.EqualTo(rejected),
                "An invalid operation deadline can make loading fail immediately or never time out. Other scene setup errors are independent.");
        }
        /// <summary>Asserts shared Settings Findings Keep Independent Hidden Errors And Public Validation Consistent using isolated fixture state.</summary>
        [Test]
        public void SharedSettingsFindingsKeepIndependentHiddenErrorsAndPublicValidationConsistent()
        {
            var settings = new SceneLoadingSettings { bootstrapScenePath = "Assets/DefinitelyMissing.unity", operationTimeoutSeconds = -1, safeDestinationId = "missing_recovery" };
            const string missingScene = "Assets/MissingSharedScene.unity";
            settings.destinations = new List<SceneDestination>
            {
                new SceneDestination { id = "first", mainScenePath = missingScene, scenePaths = new List<string> { missingScene } },
                new SceneDestination { id = "second", mainScenePath = missingScene, scenePaths = new List<string> { missingScene } }
            };
            settings.sceneOverrides = new List<ScenePresentationOverride> { new ScenePresentationOverride { scenePath = missingScene } };
            settings.presentationDefaults.fadeSeconds = float.NaN;
            settings.presentationDefaults.loadingScreenDelaySeconds = -1;
            string before = JsonUtility.ToJson(settings);
            var result = SceneLoadingAuthoringRules.Settings(settings, "Actual fixture", false);
            using (var cache = new ForgeAuthoringValidation(() => new[] { result }))
            {
                foreach (string section in new[] { "Bootstrap", "Recovery", "Presentation/Transition", "Presentation/Loading screen" })
                    Assert.That(cache.Summary(section).Severity, Is.EqualTo(FORGE_AUTHORING_SEVERITY.ERROR), section);
                Assert.That(SceneLoadingSetup.Validate(settings, false), Is.EqualTo(result.Findings.Where(f => f.Severity == FORGE_AUTHORING_SEVERITY.ERROR).Select(f => f.Message)));
                Assert.That(result.Findings.Where(finding => finding.RuleId == "destination_scenes").Select(finding => finding.Message),
                    Is.EqualTo(new[] { "first: Missing scene: " + missingScene, "second: Missing scene: " + missingScene }));
                Assert.That(result.Findings.Single(finding => finding.RuleId == "presentation_override").Field, Is.EqualTo("sceneOverrides[0].scenePath"));
                Assert.That(JsonUtility.ToJson(settings), Is.EqualTo(before)); LogAssert.NoUnexpectedReceived();
            }
        }
        /// <summary>Asserts closed Window Section Retains Draft Controls And Failure Without Saving Or Logging using isolated fixture state.</summary>
        [Test]
        public void ClosedWindowSectionRetainsDraftControlsAndFailureWithoutSavingOrLogging()
        {
            _window = NewWindow(); var settings = Settings(_window); settings.operationTimeoutSeconds = -1;
            typeof(SceneLoadingWindow).GetMethod("AuthoringChanged", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_window, null);
            var cache = (ForgeAuthoringValidation)typeof(SceneLoadingWindow).GetField("_validation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_window);
            var section = (ForgeAuthoringSection)typeof(SceneLoadingWindow).GetField("_settingsSection", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_window);
            section.Root.SetValueWithoutNotify(false); section.Refresh(); StringAssert.Contains("Error", section.Root.text);
            var inspector = section.Controls.Q<IMGUIContainer>(); Assert.That(inspector, Is.Not.Null);
            Assert.That(_window.rootVisualElement.Q<Button>("scene-save").GetFirstAncestorOfType<Foldout>(), Is.Null);
            Assert.That(_window.rootVisualElement.Q<HelpBox>("scene-result").GetFirstAncestorOfType<Foldout>(), Is.Null);
            bool saved = (bool)typeof(SceneLoadingWindow).GetMethod("SaveSettings", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_window, null);
            Assert.That(saved, Is.False); Assert.That(_window.rootVisualElement.Q<HelpBox>("scene-result").text, Does.Contain("Error"));
            settings.operationTimeoutSeconds = 45; cache.Invalidate(); section.Refresh();
            Assert.That(cache.Summary("Recovery").FindingCount, Is.Zero); Assert.That(section.Root.value, Is.False); Assert.That(section.Controls.Q<IMGUIContainer>(), Is.SameAs(inspector));
            LogAssert.NoUnexpectedReceived();
        }
        /// <summary>Asserts shared Destination Rules Preserve First Failure And Never Mutate Protected Intent using isolated fixture state.</summary>
        [Test]
        public void SharedDestinationRulesPreserveFirstFailureAndNeverMutateProtectedIntent()
        {
            var destination = new SceneDestination { id = "gameplay", noCheats = false, mainScenePath = "Assets/Missing.unity", scenePaths = new List<string> { "Assets/../Invalid.unity", "Assets/Good.unity", "Assets/Good.unity" } };
            int availabilityCalls = 0;
            var issues = SceneLoadingRules.DestinationIssues(destination, SCENE_LOAD_MODE.REPLACE_GAMEPLAY, "Assets/Boot.unity", path => { availabilityCalls++; return "Unavailable " + path; });
            Assert.That(issues.Count, Is.EqualTo(4), "Canonical path, availability, duplicate and main-scene issues all remain visible.");
            Assert.That(issues.Select(issue => issue.Field), Is.EqualTo(new[]
                { "scenePaths[0]", "scenePaths[1]", "scenePaths[2]", "mainScenePath" }));
            Assert.That(availabilityCalls, Is.EqualTo(1), "Invalid/duplicate paths never trigger unrelated availability work.");
            Assert.That(SceneLoadingRules.ValidateDestination(destination, SCENE_LOAD_MODE.REPLACE_GAMEPLAY, "Assets/Boot.unity"), Is.EqualTo(issues[0].Message));
            Assert.That(destination.noCheats, Is.False, "Protected-destination policy remains runtime admission's responsibility.");
            Assert.That(SceneLoadingRules.ValidateDestination(new SceneDestination(), SCENE_LOAD_MODE.UNLOAD, "Assets/Boot.unity"), Is.Null, "Preserve the existing empty unload request behavior.");
        }

        /// <summary>Asserts fade And Loading Delay Reject Invalid Durations Independently using isolated fixture state.</summary>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <param name="rejected">Caller-supplied bool input selecting the rejected for this operation.</param>
        [TestCase(-0.01f, true)]
        [TestCase(0f, false)]
        [TestCase(0.2f, false)]
        [TestCase(float.NaN, true)]
        [TestCase(float.PositiveInfinity, true)]
        [TestCase(float.NegativeInfinity, true)]
        public void FadeAndLoadingDelayRejectInvalidDurationsIndependently(float value, bool rejected)
        {
            var settings = new SceneLoadingSettings();
            settings.presentationDefaults.fadeSeconds = value;
            Assert.That(HasDurationError(settings), Is.EqualTo(rejected), "Fade duration must be finite and non-negative.");
            settings.presentationDefaults.fadeSeconds = 0;
            settings.presentationDefaults.loadingScreenDelaySeconds = value;
            Assert.That(HasDurationError(settings), Is.EqualTo(rejected), "Screen delay has the same numeric contract; zero means immediate.");
        }

        /// <summary>Asserts closing And Reopening The Window Retains Unsaved Nested Authoring using isolated fixture state.</summary>
        [Test]
        public void ClosingAndReopeningTheWindowRetainsUnsavedNestedAuthoring()
        {
            _window = NewWindow();
            SceneLoadingSettings draft = Settings(_window);
            draft.operationTimeoutSeconds = 321.5f;
            draft.presentationDefaults.loadingScreenDelaySeconds = 0;
            draft.presentationDefaults.gameplayActionMaps = new List<string> { "Draft movement", "Draft interactions" };
            draft.destinations = new List<SceneDestination>
            {
                new SceneDestination
                {
                    id = "unsaved-test-destination", mainScenePath = "Assets/Unwritten Draft Scene.unity",
                    scenePaths = new List<string> { "Assets/Unwritten Draft Scene.unity" }
                }
            };
            string expected = JsonUtility.ToJson(draft);

            _window.Close();
            Assert.That(_window == null, Is.True, "Exercise the actual window close lifecycle.");
            Assert.That(SessionState.GetString(DraftKey, ""), Is.EqualTo(expected));
            _window = NewWindow();

            Assert.That(JsonUtility.ToJson(Settings(_window)), Is.EqualTo(expected), "Closing the authoring window must not discard unsaved nested edits.");
            Assert.That(_window.rootVisualElement.Query<Label>().ToList().Any(label => label.text.Contains("Restored unsaved edits")), Is.True);
        }

        /// <summary>Asserts fresh Window Recovers Session Draft With Its Baseline And No Existing View using isolated fixture state.</summary>
        [Test]
        public void FreshWindowRecoversSessionDraftWithItsBaselineAndNoExistingView()
        {
            _window = NewWindow();
            string baseline = JsonUtility.ToJson(Settings(_window));
            _window.Close();
            var recovered = JsonUtility.FromJson<SceneLoadingSettings>(baseline);
            recovered.safeDestinationId = "retained-recovery-choice";
            recovered.presentationDefaults.loadingBarPlacement = SCENE_LOADING_BAR_PLACEMENT.TOP;
            recovered.presentationDefaults.loadingBarColor = new Color(0.15f, 0.25f, 0.35f, 0.45f);
            string serialized = JsonUtility.ToJson(recovered);
            // These session values are the state available after assembly reload destroys transient views.
            SessionState.SetString(BaselineKey, baseline);
            SessionState.SetString(DraftKey, serialized);

            _window = NewWindow();

            Assert.That(JsonUtility.ToJson(Settings(_window)), Is.EqualTo(serialized));
            Assert.That(SessionState.GetString(BaselineKey, ""), Is.EqualTo(baseline), "Restoration must not treat an unsaved draft as saved.");
            Assert.That(_window.rootVisualElement.Query<Label>().ToList().Any(label => label.text.Contains("Unsaved edits are retained")), Is.True);
        }

        /// <summary>Creates the test-owned window and builds its native authoring view.</summary>
        private static SceneLoadingWindow NewWindow()
        {
            var window = ScriptableObject.CreateInstance<SceneLoadingWindow>();
            // Close requires a native parent; use our own utility window instead of acquiring a user's existing window.
            window.ShowUtility();
            if (window.rootVisualElement.childCount == 0) window.CreateGUI();
            return window;
        }

        /// <summary>Retrieves the temporary settings draft for the supplied window.</summary>
        private static SceneLoadingSettings Settings(SceneLoadingWindow window)
        {
            var view = (SceneLoadingSettingsView)typeof(SceneLoadingWindow).GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
            Assert.That(view, Is.Not.Null, "The real window must construct its authoring view.");
            return view.settings;
        }

        /// <summary>Checks whether the presentation findings include a duration error.</summary>
        private static bool HasDurationError(SceneLoadingSettings settings) =>
            SceneLoadingSetup.Validate(settings, false).Any(error => error.Contains("transition duration"));

        /// <summary>Restores the original retained session value or its recorded absence.</summary>
        private void Restore(string key, string value)
        {
            if (value == _missing) SessionState.EraseString(key);
            else SessionState.SetString(key, value);
        }

        /// <summary>Captures saved Settings file identities and contents around read-only checks.</summary>
        private static string[] SettingsSnapshot()
        {
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../ProjectSettings"));
            if (!Directory.Exists(directory)) return Array.Empty<string>();
            using (var sha = SHA256.Create())
                return Directory.GetFiles(directory, "*", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal)
                    .Select(path => path + ":" + Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)))).ToArray();
        }
    }
}
