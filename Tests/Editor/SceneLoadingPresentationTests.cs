// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
    /// <summary>Exercises Scene Loading Presentation behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class SceneLoadingPresentationTests
    {
        private GameObject _owner;
        private SceneLoadingPresentation _presentation;

        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp]
        public void SetUp()
        {
            _owner = new GameObject("Scene loading presentation test");
            _presentation = new SceneLoadingPresentation(_owner.transform);
        }

        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown]
        public void TearDown()
        {
            _presentation?.Dispose();
            if (_owner) UnityEngine.Object.DestroyImmediate(_owner);
        }

        /// <summary>Asserts runtime Panel Has The Packaged Theme Before Use using isolated fixture state.</summary>
        [Test]
        public void RuntimePanelHasThePackagedThemeBeforeUse()
        {
            PanelSettings panel = Field<PanelSettings>("_panel");
            Assert.That(panel.themeStyleSheet, Is.Not.Null);
            Assert.That(panel.themeStyleSheet.name, Is.EqualTo("GeurtsSceneLoading"));
        }

        /// <summary>Asserts throwing Screen Cleanup Still Releases Transition And Keeps Recovery Usable using isolated fixture state.</summary>
        [Test]
        public void ThrowingScreenCleanupStillReleasesTransitionAndKeepsRecoveryUsable()
        {
            var screen = ScriptableObject.CreateInstance<ThrowingReleaseScreen>();
            var transition = ScriptableObject.CreateInstance<CountingReleaseTransition>();
            SetField("_customScreen", screen);
            SetField("_customTransition", transition);
            CountingReleaseTransition.Releases = 0;
            _presentation.ShowError(new SceneLoadFailure("Load failed.", null, false, false, ""));
            Assert.That(_presentation.CleanupFailure, Does.Contain("Screen release failed"));
            Assert.That(CountingReleaseTransition.Releases, Is.EqualTo(1));
            Assert.That(screen == null, Is.True);
            Assert.That(transition == null, Is.True);
            Assert.That(Field<VisualElement>("_error").style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        /// <summary>Asserts recovery Rejection Appears In The Existing Error View using isolated fixture state.</summary>
        [Test]
        public void RecoveryRejectionAppearsInTheExistingErrorView()
        {
            _presentation.ShowError(new SceneLoadFailure("Original load failed.", null, false, false, "missing"));
            Func<Task<SceneLoadResult>> recovery = () => Task.FromResult(SceneLoadResult.Rejected("Destination is not configured: missing"));
            typeof(SceneLoadingPresentation).GetMethod("RunRecovery", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_presentation, new object[] { recovery });
            Assert.That(Field<Label>("_recoveryResult").text, Does.Contain("Destination is not configured: missing"));
        }

        /// <summary>Asserts each Transition Starts With Its Own Unmodified Layer using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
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

        /// <summary>Asserts disposal Is Idempotent And Removes Owned Document And Panel using isolated fixture state.</summary>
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

        /// <summary>Reads the selected private field from the owned presentation fixture.</summary>
        private T Field<T>(string name) => (T)typeof(SceneLoadingPresentation).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_presentation);
        /// <summary>Sets one fixture field to exercise the presentation lifecycle in isolation.</summary>
        private void SetField(string name, object value) => typeof(SceneLoadingPresentation).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_presentation, value);
    }

    /// <summary>Exercises Throwing Release Screen behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ThrowingReleaseScreen : SceneLoadingScreenAsset
    {
        /// <summary>Creates a minimal real UI Toolkit view for release-failure validation.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <returns>The VisualElement result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public override VisualElement CreateView(ScenePresentationSettings settings) => new VisualElement();
        /// <summary>Receives progress without changing this release-only fixture.</summary>
        /// <param name="progress">Caller-supplied SceneLoadProgress input selecting the progress for this operation.</param>
        public override void Report(SceneLoadProgress progress) { }
        /// <summary>Represents an extension failure; other owned extensions must still be cleaned up.</summary>
        public override void Release() => throw new InvalidOperationException("Screen release failed");
    }

    /// <summary>Exercises Counting Release Transition behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class CountingReleaseTransition : SceneTransitionAsset
    {
        internal static int Releases;
        /// <summary>Completes immediately; this fixture isolates ownership cleanup.</summary>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public override Task CoverAsync(SceneTransitionContext context, CancellationToken cancellationToken) => Task.CompletedTask;
        /// <summary>Completes immediately; this fixture isolates ownership cleanup.</summary>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public override Task RevealAsync(SceneTransitionContext context, CancellationToken cancellationToken) => Task.CompletedTask;
        /// <summary>Records release so cleanup can prove it survived an earlier extension exception.</summary>
        public override void Release() => Releases++;
    }
}
