// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Geurts.GameForge.SceneLoading.Editor;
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

        [SetUp]
        public void SetUp()
        {
            _originalDraft = SessionState.GetString(DraftKey, _missing);
            _originalBaseline = SessionState.GetString(BaselineKey, _missing);
            _settingsBefore = SettingsSnapshot();
            SessionState.EraseString(DraftKey);
            SessionState.EraseString(BaselineKey);
        }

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

        private static SceneLoadingWindow NewWindow()
        {
            var window = ScriptableObject.CreateInstance<SceneLoadingWindow>();
            // Close requires a native parent; use our own utility window instead of acquiring a user's existing window.
            window.ShowUtility();
            if (window.rootVisualElement.childCount == 0) window.CreateGUI();
            return window;
        }

        private static SceneLoadingSettings Settings(SceneLoadingWindow window)
        {
            var view = (SceneLoadingSettingsView)typeof(SceneLoadingWindow).GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
            Assert.That(view, Is.Not.Null, "The real window must construct its authoring view.");
            return view.settings;
        }

        private static bool HasDurationError(SceneLoadingSettings settings) =>
            SceneLoadingSetup.Validate(settings, false).Any(error => error.Contains("transition duration"));

        private void Restore(string key, string value)
        {
            if (value == _missing) SessionState.EraseString(key);
            else SessionState.SetString(key, value);
        }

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
