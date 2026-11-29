// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using Geurts.GameForge.SceneLoading.Editor;
using Geurts.GameForge.God.Editor;
using UnityEngine.UIElements;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading.Tests
{
    /// <summary>Exercises Scene Loading Asset behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class SceneLoadingAssetTests
    {
        private SceneLoadAction _action;
        private SceneLoadingPresentationAsset _profile;

        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp]
        public void SetUp()
        {
            _action = ScriptableObject.CreateInstance<SceneLoadAction>();
            _profile = ScriptableObject.CreateInstance<SceneLoadingPresentationAsset>();
        }

        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown]
        public void TearDown() { Object.DestroyImmediate(_action); Object.DestroyImmediate(_profile); }

        /// <summary>Asserts defaults Describe Presented Replacement And Have No Runtime State using isolated fixture state.</summary>
        [Test]
        public void DefaultsDescribePresentedReplacementAndHaveNoRuntimeState()
        {
            var request = _action.CreateRequest();
            Assert.That(request.Mode, Is.EqualTo(SCENE_LOAD_MODE.REPLACE_GAMEPLAY));
            Assert.That(request.UsePresentation, Is.True);
            Assert.That(request.SetActiveScene, Is.True);
            Assert.That(request.Presentation, Is.Null);
            Assert.That(typeof(SceneLoadAction).GetMethod("Invoke").ReturnType, Is.EqualTo(typeof(void)));
        }

        /// <summary>Asserts destination And Profile Are Copied For Each Invocation using isolated fixture state.</summary>
        [Test]
        public void DestinationAndProfileAreCopiedForEachInvocation()
        {
            var serialized = new SerializedObject(_action);
            var destination = serialized.FindProperty("_destination");
            destination.FindPropertyRelative("id").stringValue = "load_gameplay";
            destination.FindPropertyRelative("mainScenePath").stringValue = "Assets/Next.unity";
            var scenes = destination.FindPropertyRelative("scenePaths");
            scenes.arraySize = 1; scenes.GetArrayElementAtIndex(0).stringValue = "Assets/Next.unity";
            serialized.FindProperty("_presentation").objectReferenceValue = _profile;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var first = _action.CreateRequest();
            first.Destination.scenePaths.Clear(); first.Presentation.gameplayActionMaps.Clear();
            var second = _action.CreateRequest();
            Assert.That(second.Destination.scenePaths, Is.EqualTo(new[] { "Assets/Next.unity" }));
            Assert.That(second.Destination.id, Is.EqualTo("load_gameplay"));
            Assert.That(second.Presentation.gameplayActionMaps, Is.EqualTo(new[] { "Gameplay" }));
        }

        /// <summary>Asserts modes Preserve Active Intent Except Unload using isolated fixture state.</summary>
        /// <param name="mode">Caller-supplied SCENE_LOAD_MODE input selecting the mode for this operation.</param>
        /// <param name="expectedActive">Caller-supplied bool input selecting the expected active for this operation.</param>
        [TestCase(SCENE_LOAD_MODE.REPLACE_GAMEPLAY, true)]
        [TestCase(SCENE_LOAD_MODE.LOAD_ADDITIVE, true)]
        [TestCase(SCENE_LOAD_MODE.UNLOAD, false)]
        public void ModesPreserveActiveIntentExceptUnload(SCENE_LOAD_MODE mode, bool expectedActive)
        {
            var serialized = new SerializedObject(_action);
            serialized.FindProperty("_mode").enumValueIndex = (int)mode;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(_action.CreateRequest().SetActiveScene, Is.EqualTo(expectedActive));
        }

        /// <summary>Asserts silent Action Does Not Read Or Apply Profile using isolated fixture state.</summary>
        [Test]
        public void SilentActionDoesNotReadOrApplyProfile()
        {
            var serialized = new SerializedObject(_action);
            serialized.FindProperty("_presentation").objectReferenceValue = _profile;
            serialized.FindProperty("_usePresentation").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(_action.CreateRequest().UsePresentation, Is.False);
            Assert.That(_action.CreateRequest().Presentation, Is.Null);
        }

        /// <summary>Asserts edit Mode Invocation Returns Actionable Rejection using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test]
        public async Task EditModeInvocationReturnsActionableRejection()
        {
            var result = await _action.ExecuteAsync();
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Error, Is.Not.Empty);
        }

        /// <summary>Asserts asset Profiles Do Not Change Existing Json Settings Shape using isolated fixture state.</summary>
        [Test]
        public void AssetProfilesDoNotChangeExistingJsonSettingsShape()
        {
            var settings = _profile.CreateSettings();
            var json = JsonUtility.ToJson(settings);
            Assert.That(json, Does.Not.Contain("TransitionAsset"));
            Assert.That(json, Does.Not.Contain("LoadingScreenAsset"));
            Assert.That(json, Does.Not.Contain("InputBlockerAsset"));
            Assert.That(JsonUtility.FromJson<ScenePresentationSettings>(json).fadeSeconds, Is.EqualTo(settings.fadeSeconds));
        }
        /// <summary>Supplies a no-effect transition asset for asset routing tests.</summary>
        private sealed class TransitionTemplate : SceneTransitionAsset
        {
            /// <summary>Completes the fixture cover operation without running a visual effect.</summary>
            public override Task CoverAsync(SceneTransitionContext context, CancellationToken cancellationToken) => Task.CompletedTask;
            /// <summary>Completes the fixture reveal operation without running a visual effect.</summary>
            public override Task RevealAsync(SceneTransitionContext context, CancellationToken cancellationToken) => Task.CompletedTask;
        }
        /// <summary>Supplies a minimal loading screen asset for composition tests.</summary>
        private sealed class ScreenTemplate : SceneLoadingScreenAsset
        {
            /// <summary>Creates the empty view needed to represent this fixture loading screen.</summary>
            public override VisualElement CreateView(ScenePresentationSettings settings) => new VisualElement();
            /// <summary>Accepts progress without storing state or changing the fixture view.</summary>
            public override void Report(SceneLoadProgress progress) { }
        }
        /// <summary>Supplies a controlled input blocker asset for ownership tests.</summary>
        private sealed class InputTemplate : SceneInputBlockerAsset
        {
            /// <summary>Creates a no-effect lease for checking input blocker routing.</summary>
            public override IDisposable Acquire(ScenePresentationSettings settings) => new EmptyLease();
            /// <summary>Represents an input blocker lease with no fixture resources to release.</summary>
        private sealed class EmptyLease : IDisposable
        {
            /// <summary>Completes the no-effect blocker lease lifetime.</summary>
            public void Dispose() { }
        }
        }
        /// <summary>Asserts direct Templates Override Missing Keys And Disabled Screen Needs No Resource using isolated fixture state.</summary>
        [Test]
        public void DirectTemplatesOverrideMissingKeysAndDisabledScreenNeedsNoResource()
        {
            var transition = ScriptableObject.CreateInstance<TransitionTemplate>(); var screen = ScriptableObject.CreateInstance<ScreenTemplate>(); var input = ScriptableObject.CreateInstance<InputTemplate>();
            try
            {
                var data = new SerializedObject(_profile); var settings = data.FindProperty("_settings");
                settings.FindPropertyRelative("transition").enumValueIndex = (int)SCENE_TRANSITION.CUSTOM;
                settings.FindPropertyRelative("inputBlocking").enumValueIndex = (int)SCENE_INPUT_BLOCKING.CUSTOM;
                settings.FindPropertyRelative("customTransitionResource").stringValue = "MissingTransition";
                settings.FindPropertyRelative("customInputBlockerResource").stringValue = "MissingInput";
                settings.FindPropertyRelative("customLoadingScreenResource").stringValue = "MissingScreen";
                data.FindProperty("_transition").objectReferenceValue = transition; data.FindProperty("_loadingScreen").objectReferenceValue = screen; data.FindProperty("_inputBlocker").objectReferenceValue = input;
                data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(SceneLoadingAuthoringRules.PresentationAsset(_profile).Findings, Is.Empty);
                data.FindProperty("_loadingScreen").objectReferenceValue = null; settings.FindPropertyRelative("loadingScreenEnabled").boolValue = false; data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(SceneLoadingAuthoringRules.PresentationAsset(_profile).Findings, Is.Empty);
                settings.FindPropertyRelative("loadingScreenEnabled").boolValue = true; data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(SceneLoadingAuthoringRules.PresentationAsset(_profile).Findings.Count, Is.EqualTo(1));
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.DestroyImmediate(transition); Object.DestroyImmediate(screen); Object.DestroyImmediate(input); }
        }
        /// <summary>Asserts native Selected Inspector Caches All Objects And Releases Context And Undo Subscriptions using isolated fixture state.</summary>
        [Test]
        public void NativeSelectedInspectorCachesAllObjectsAndReleasesContextAndUndoSubscriptions()
        {
            var second = ScriptableObject.CreateInstance<SceneLoadingPresentationAsset>();
            UnityEditor.Editor inspector = null; ForgeAuthoringValidation cache = null;
            try
            {
                _profile.name = "DATA_SceneLoading_First"; second.name = "DATA_SceneLoading_Second";
                var secondData = new SerializedObject(second);
                secondData.FindProperty("_settings").FindPropertyRelative("fadeSeconds").floatValue = -2;
                secondData.ApplyModifiedPropertiesWithoutUndo();
                inspector = UnityEditor.Editor.CreateEditor(new Object[] { _profile, second });
                Assert.That(inspector.GetType().Name, Is.EqualTo("SceneLoadingPresentationAssetEditor"));
                var owner = inspector; int evaluations = 0;
                var evaluate = inspector.GetType().GetMethod("EvaluateAuthoring", BindingFlags.Instance | BindingFlags.NonPublic);
                cache = new ForgeAuthoringValidation(() => { evaluations++; return (IEnumerable<ForgeAuthoringObjectResult>)evaluate.Invoke(owner, null); });
                inspector.GetType().BaseType.GetField("_validation", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(inspector, cache);
                Assert.That(cache.Results.Count, Is.EqualTo(2));
                Assert.That(cache.Results.Single(r => r.Owner.Contains(_profile.name)).Findings, Is.Empty);
                Assert.That(cache.Results.Single(r => r.Owner.Contains(second.name)).Findings.Count, Is.EqualTo(1));
                cache.Summary("Presentation/Transition"); Assert.That(evaluations, Is.EqualTo(1), "Hidden headers reuse actual selected-object results.");
                var data = new SerializedObject(_profile);
                data.FindProperty("_settings").FindPropertyRelative("fadeSeconds").floatValue = -1;
                data.ApplyModifiedPropertiesWithoutUndo();
                var context = inspector.GetType().Assembly.GetType("Geurts.GameForge.SceneLoading.Editor.SceneLoadingAuthoringContext");
                context.GetMethod("SignalChanged", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                Assert.That(cache.Summary("Presentation/Transition").FindingCount, Is.EqualTo(2));
                Assert.That(evaluations, Is.EqualTo(2), "The owner's saved-settings/build-context signal refreshes every selected object.");
                Undo.RecordObject(_profile, "Scene presentation validation fixture");
                data.Update(); data.FindProperty("_settings").FindPropertyRelative("fadeSeconds").floatValue = .25f;
                data.ApplyModifiedPropertiesWithoutUndo(); Undo.FlushUndoRecordObjects();
                cache.Invalidate(); Assert.That(cache.Summary().FindingCount, Is.EqualTo(1));
                Undo.PerformUndo(); Assert.That(cache.Summary().FindingCount, Is.EqualTo(2), "Undo refreshes the actual authored values.");
                Object.DestroyImmediate(inspector); inspector = null;
                context.GetMethod("SignalChanged", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                Assert.Throws<ObjectDisposedException>(() => cache.Refresh());
                LogAssert.NoUnexpectedReceived();
            }
            finally { if (inspector) Object.DestroyImmediate(inspector); cache?.Dispose(); Undo.ClearUndo(_profile); Object.DestroyImmediate(second); }
        }
        /// <summary>Asserts action Findings Inspect Actual Selected Data And Respect Silent Presentation using isolated fixture state.</summary>
        [Test]
        public void ActionFindingsInspectActualSelectedDataAndRespectSilentPresentation()
        {
            var data = new SerializedObject(_action); var destination = data.FindProperty("_destination");
            destination.FindPropertyRelative("id").stringValue = "Invalid Id";
            var scenes = destination.FindPropertyRelative("scenePaths"); scenes.arraySize = 1; scenes.GetArrayElementAtIndex(0).stringValue = "Assets/DefinitelyMissing.unity";
            destination.FindPropertyRelative("mainScenePath").stringValue = "Assets/Other.unity";
            data.FindProperty("_presentation").objectReferenceValue = _profile; data.FindProperty("_usePresentation").boolValue = false; data.ApplyModifiedPropertiesWithoutUndo();
            var profile = new SerializedObject(_profile); profile.FindProperty("_settings").FindPropertyRelative("fadeSeconds").floatValue = -1; profile.ApplyModifiedPropertiesWithoutUndo();
            var result = SceneLoadingAuthoringRules.Action(_action, new SceneLoadingSettings());
            Assert.That(result.Findings.Count, Is.EqualTo(3)); Assert.That(result.Owner, Does.Contain(_action.name));
            data.FindProperty("_usePresentation").boolValue = true; data.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(SceneLoadingAuthoringRules.Action(_action, new SceneLoadingSettings()).Findings.Count, Is.EqualTo(4));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
