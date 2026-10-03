// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using Geurts.GameForge.SceneLoading.Editor;
using UnityEngine.UIElements;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading.Tests
{
    public sealed class SceneLoadingAssetTests
    {
        private SceneLoadAction _action;
        private SceneLoadingPresentationAsset _profile;

        [SetUp]
        public void SetUp()
        {
            _action = ScriptableObject.CreateInstance<SceneLoadAction>();
            _profile = ScriptableObject.CreateInstance<SceneLoadingPresentationAsset>();
        }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(_action); Object.DestroyImmediate(_profile); }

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

        [Test]
        public async Task EditModeInvocationReturnsActionableRejection()
        {
            var result = await _action.ExecuteAsync();
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Error, Is.Not.Empty);
        }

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
        private sealed class TransitionTemplate : SceneTransitionAsset
        {
            public override Task CoverAsync(SceneTransitionContext context, CancellationToken cancellationToken) => Task.CompletedTask;
            public override Task RevealAsync(SceneTransitionContext context, CancellationToken cancellationToken) => Task.CompletedTask;
        }
        private sealed class ScreenTemplate : SceneLoadingScreenAsset
        {
            public override VisualElement CreateView(ScenePresentationSettings settings) => new VisualElement();
            public override void Report(SceneLoadProgress progress) { }
        }
        private sealed class InputTemplate : SceneInputBlockerAsset
        {
            public override IDisposable Acquire(ScenePresentationSettings settings) => new EmptyLease();
            private sealed class EmptyLease : IDisposable { public void Dispose() { } }
        }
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
