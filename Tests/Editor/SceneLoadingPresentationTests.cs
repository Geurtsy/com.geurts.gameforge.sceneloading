// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.SceneLoading.Tests
{
    public sealed class SceneLoadingPresentationTests
    {
        private GameObject _owner;
        private SceneLoadingPresentation _presentation;

        [SetUp]
        public void SetUp()
        {
            _owner = new GameObject("Scene loading presentation test");
            _presentation = new SceneLoadingPresentation(_owner.transform);
        }

        [TearDown]
        public void TearDown()
        {
            _presentation?.Dispose();
            if (_owner) UnityEngine.Object.DestroyImmediate(_owner);
        }

        [Test]
        public void RuntimePanelHasThePackagedThemeBeforeUse()
        {
            PanelSettings panel = Field<PanelSettings>("_panel");
            Assert.That(panel.themeStyleSheet, Is.Not.Null);
            Assert.That(panel.themeStyleSheet.name, Is.EqualTo("GeurtsSceneLoading"));
        }

        [Test]
        public void ThrowingScreenCleanupStillReleasesTransitionAndKeepsRecoveryUsable()
        {
            var screen = ScriptableObject.CreateInstance<ThrowingReleaseScreen>();
            var transition = ScriptableObject.CreateInstance<CountingReleaseTransition>();
            SetField("_customScreen", screen);
            SetField("_customTransition", transition);
            CountingReleaseTransition.Releases = 0;
            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: Screen release failed"));
            _presentation.ShowError(new SceneLoadFailure("Load failed.", null, false, false, ""));
            Assert.That(CountingReleaseTransition.Releases, Is.EqualTo(1));
            Assert.That(screen == null, Is.True);
            Assert.That(transition == null, Is.True);
            Assert.That(Field<VisualElement>("_error").style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void RecoveryRejectionAppearsInTheExistingErrorView()
        {
            _presentation.ShowError(new SceneLoadFailure("Original load failed.", null, false, false, "missing"));
            Func<Task<SceneLoadResult>> recovery = () => Task.FromResult(SceneLoadResult.Rejected("Destination is not configured: missing"));
            typeof(SceneLoadingPresentation).GetMethod("RunRecovery", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_presentation, new object[] { recovery });
            Assert.That(Field<Label>("_recoveryResult").text, Does.Contain("Destination is not configured: missing"));
        }

        [Test]
        public async Task EachTransitionStartsWithItsOwnUnmodifiedLayer()
        {
            var settings = new ScenePresentationSettings { fadeSeconds = 0 };
            await _presentation.CoverAsync(settings, CancellationToken.None);
            await _presentation.RevealAsync(settings, CancellationToken.None);
            VisualElement oldLayer = Field<VisualElement>("_transition");
            Assert.That(oldLayer.style.opacity.value, Is.Zero);
            settings.transition = SCENE_TRANSITION.NONE;
            await _presentation.CoverAsync(settings, CancellationToken.None);
            VisualElement fresh = Field<VisualElement>("_transition");
            Assert.That(fresh, Is.Not.SameAs(oldLayer));
            Assert.That(oldLayer.parent, Is.Null);
            Assert.That(fresh.style.opacity.keyword, Is.EqualTo(StyleKeyword.Null));
        }

        [Test]
        public void DisposalIsIdempotentAndRemovesOwnedDocumentAndPanel()
        {
            GameObject document = Field<GameObject>("_owner");
            PanelSettings panel = Field<PanelSettings>("_panel");
            _presentation.Dispose();
            _presentation.Dispose();
            Assert.That(document == null, Is.True);
            Assert.That(panel == null, Is.True);
            Assert.That(_owner.transform.childCount, Is.Zero);
        }

        private T Field<T>(string name) => (T)typeof(SceneLoadingPresentation).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_presentation);
        private void SetField(string name, object value) => typeof(SceneLoadingPresentation).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_presentation, value);
    }

    public sealed class ThrowingReleaseScreen : SceneLoadingScreenAsset
    {
        /// <summary>Creates a minimal real UI Toolkit view for release-failure validation.</summary>
        public override VisualElement CreateView(ScenePresentationSettings settings) => new VisualElement();
        /// <summary>Receives progress without changing this release-only fixture.</summary>
        public override void Report(SceneLoadProgress progress) { }
        /// <summary>Represents an extension failure; other owned extensions must still be cleaned up.</summary>
        public override void Release() => throw new InvalidOperationException("Screen release failed");
    }

    public sealed class CountingReleaseTransition : SceneTransitionAsset
    {
        internal static int Releases;
        /// <summary>Completes immediately; this fixture isolates ownership cleanup.</summary>
        public override Task CoverAsync(SceneTransitionContext context, CancellationToken cancellationToken) => Task.CompletedTask;
        /// <summary>Completes immediately; this fixture isolates ownership cleanup.</summary>
        public override Task RevealAsync(SceneTransitionContext context, CancellationToken cancellationToken) => Task.CompletedTask;
        /// <summary>Records release so cleanup can prove it survived an earlier extension exception.</summary>
        public override void Release() => Releases++;
    }
}
