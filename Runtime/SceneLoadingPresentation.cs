// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using QFSW.QC;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>One persistent UI Toolkit surface for local fades, measured loading and actionable recovery.</summary>
    public sealed class SceneLoadingPresentation : IScenePresentation, IDisposable
    {
        private readonly GameObject _owner;
        private readonly PanelSettings _panel;
        private readonly VisualElement _root, _loading, _error;
        private VisualElement _transition;
        private Label _stage, _percent;
        private VisualElement _bar;
        private SceneTransitionAsset _customTransition;
        private SceneLoadingScreenAsset _customScreen;
        private IVisualElementScheduledItem _errorRefresh;
        private SceneLoadProgress _progress;
        private QuantumConsole _console;
        private Label _recoveryResult;
        private bool _disposed;
        /// <summary>Retained presentation cleanup failure, also shown in recovery, even when logging is unavailable.</summary>
        public string CleanupFailure { get; private set; }
        public Func<bool> CanRetry;
        public Func<bool> CanReturnSafely;
        public Func<string> RecoveryUnavailableReason;
        public Func<Task<SceneLoadResult>> Retry;
        public Func<Task<SceneLoadResult>> SafeDestination;

        /// <summary>Creates one owned document below the supplied persistent runtime host.</summary>
        public SceneLoadingPresentation(Transform parent)
        {
            var theme = Resources.Load<ThemeStyleSheet>("GeurtsSceneLoading");
            if (!theme) throw new InvalidOperationException("The Scene Loading runtime theme is missing. Reimport the Scene Loading package's Resources assets.");
            _owner = new GameObject("UI_SceneLoading_Presentation", typeof(UIDocument));
            _owner.transform.SetParent(parent, false);
            _panel = ScriptableObject.CreateInstance<PanelSettings>();
            _panel.name = "DATA_SceneLoading_RuntimePanel";
            _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panel.referenceResolution = new Vector2Int(1920, 1080);
            _panel.themeStyleSheet = theme;
            _panel.sortingOrder = 0;
            var document = _owner.GetComponent<UIDocument>();
            document.panelSettings = _panel;
            _root = document.rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _root.style.unityFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _root.style.color = Color.white;
            _root.style.fontSize = 24;
            _transition = Layer("Transition", PickingMode.Ignore);
            _loading = Layer("Loading", PickingMode.Ignore);
            _error = Layer("Recovery", PickingMode.Position);
            _root.Add(_transition); _root.Add(_loading); _root.Add(_error);
            SceneManager.sceneLoaded += SceneLoaded;
            RefreshConsoleOrdering();
        }

        /// <summary>Updates the owner panel's relative order when newly loaded scenes introduce UI.</summary>
        /// <param name="scene">The newly loaded scene.</param>
        /// <param name="mode">The mode that loaded the scene.</param>
        private void SceneLoaded(Scene scene, LoadSceneMode mode) => RefreshConsoleOrdering();

        /// <summary>Keeps the Scene Loading presentation in the intended range beneath the shared developer console.</summary>
        private void RefreshConsoleOrdering()
        {
            if (_disposed) return;
            QuantumConsole current = QuantumConsole.Instance;
            if (!ReferenceEquals(current, _console))
            {
                if (!ReferenceEquals(_console, null)) { _console.OnActivate -= RefreshConsoleOrdering; _console.OnDeactivate -= RefreshConsoleOrdering; }
                _console = current;
                if (_console) { _console.OnActivate += RefreshConsoleOrdering; _console.OnDeactivate += RefreshConsoleOrdering; }
            }
            if (!_console) { _panel.sortingOrder = 0; return; }
            // UI Toolkit and uGUI share sort ordering and raycast priority. Our cover remains
            // visible throughout readiness while the existing console stays above it and clickable.
            Canvas canvas = _console.GetComponentInParent<Canvas>();
            float order = canvas ? canvas.rootCanvas.sortingOrder : float.PositiveInfinity;
            foreach (Canvas child in _console.GetComponentsInChildren<Canvas>(true))
                order = Math.Min(order, child.rootCanvas.sortingOrder);
            _panel.sortingOrder = float.IsPositiveInfinity(order) ? 0 : order - 1f;
        }

        /// <summary>Creates the full-coverage element used by one presentation layer.</summary>
        /// <param name="name">The name of the owned layer.</param>
        /// <param name="picking">The layer's pointer picking behavior.</param>
        /// <returns>The positioned presentation element.</returns>
        private static VisualElement Layer(string name, PickingMode picking)
        {
            var layer = new VisualElement { name = name, pickingMode = picking };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.right = layer.style.top = layer.style.bottom = 0;
            layer.style.display = DisplayStyle.None;
            return layer;
        }

        /// <summary>Runs the selected cover before outgoing scenes are removed.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public async Task CoverAsync(ScenePresentationSettings settings, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            RefreshConsoleOrdering();
            // A custom extension receives a fresh layer; opacity, transforms and other inline
            // styles from a prior fade/custom effect cannot invisibly affect the next effect.
            ReleaseTransition();
            _transition.RemoveFromHierarchy();
            _transition = Layer("Transition", PickingMode.Ignore);
            _root.Insert(0, _transition);
            if (settings.transition == SCENE_TRANSITION.NONE) return;
            _transition.style.display = DisplayStyle.Flex;
            var context = new SceneTransitionContext(_transition, settings);
            if (settings.transition == SCENE_TRANSITION.CUSTOM)
            {
                var source = settings.TransitionAsset ? settings.TransitionAsset : Resources.Load<SceneTransitionAsset>(settings.customTransitionResource);
                if (!source) throw new InvalidOperationException("Custom transition is missing. Select a SceneTransitionAsset in Resources: " + settings.customTransitionResource);
                _customTransition = UnityEngine.Object.Instantiate(source);
                await _customTransition.CoverAsync(context, cancellationToken);
            }
            else await context.FadeAsync(0, 1, settings.fadeSeconds, cancellationToken);
        }

        /// <summary>Runs the selected reveal only after the service completes readiness.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public async Task RevealAsync(ScenePresentationSettings settings, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            var context = new SceneTransitionContext(_transition, settings);
            if (_customTransition) await _customTransition.RevealAsync(context, cancellationToken);
            else if (settings.transition == SCENE_TRANSITION.FADE) await context.FadeAsync(1, 0, settings.fadeSeconds, cancellationToken);
            _transition.style.display = DisplayStyle.None;
            ReleaseTransition();
        }

        /// <summary>Shows the loading screen only when the service's separate delay policy permits it.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        public void ShowLoading(ScenePresentationSettings settings)
        {
            ThrowIfDisposed();
            RefreshConsoleOrdering();
            HideLoading();
            _loading.style.backgroundColor = settings.backdropColor;
            _loading.style.display = DisplayStyle.Flex;
            if (settings.LoadingScreenAsset || !string.IsNullOrWhiteSpace(settings.customLoadingScreenResource))
            {
                var source = settings.LoadingScreenAsset ? settings.LoadingScreenAsset : Resources.Load<SceneLoadingScreenAsset>(settings.customLoadingScreenResource);
                if (!source) throw new InvalidOperationException("Custom loading screen is missing. Select a SceneLoadingScreenAsset in Resources: " + settings.customLoadingScreenResource);
                _customScreen = UnityEngine.Object.Instantiate(source);
                var view = _customScreen.CreateView(settings);
                if (view == null) throw new InvalidOperationException("The custom loading screen returned no view.");
                _loading.Add(view);
            }
            else
            {
                var container = new VisualElement { pickingMode = PickingMode.Ignore };
                container.style.position = Position.Absolute;
                container.style.left = Length.Percent(15); container.style.right = Length.Percent(15);
                if (settings.loadingBarPlacement == SCENE_LOADING_BAR_PLACEMENT.TOP) container.style.top = Length.Percent(12);
                else if (settings.loadingBarPlacement == SCENE_LOADING_BAR_PLACEMENT.CENTER) container.style.top = Length.Percent(45);
                else container.style.bottom = Length.Percent(12);
                _stage = new Label("Preparing scenes…");
                _stage.style.whiteSpace = WhiteSpace.Normal;
                _percent = new Label();
                var track = new VisualElement();
                track.style.height = 12; track.style.marginTop = 14;
                track.style.backgroundColor = new Color(1, 1, 1, .15f);
                _bar = new VisualElement { pickingMode = PickingMode.Ignore };
                _bar.style.height = Length.Percent(100); _bar.style.backgroundColor = settings.loadingBarColor;
                track.Add(_bar); container.Add(_stage); container.Add(_percent); container.Add(track);
                _loading.Add(container);
            }
            if (_progress != null) UpdateProgress(_progress);
        }

        /// <summary>Displays percentages only for a measured native scene load; setup remains a named stage.</summary>
        /// <param name="progress">Caller-supplied SceneLoadProgress input selecting the progress for this operation.</param>
        public void UpdateProgress(SceneLoadProgress progress)
        {
            if (_disposed) return;
            _progress = progress;
            if (_customScreen) { _customScreen.Report(progress); return; }
            if (_stage == null) return;
            _stage.text = progress.Message;
            _percent.text = progress.Fraction.HasValue ? "Current scene: " + Mathf.RoundToInt(progress.Fraction.Value * 100) + "%" : "";
            _bar.style.width = Length.Percent(progress.Fraction.GetValueOrDefault() * 100);
            _bar.parent.style.display = progress.Fraction.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Releases the current custom screen as well as built-in visual references.</summary>
        public void HideLoading()
        {
            _loading.style.display = DisplayStyle.None;
            Exception releaseFailure = null;
            if (_customScreen)
            {
                try { _customScreen.Release(); }
                catch (Exception error) { releaseFailure = error; }
                finally { DestroyOwned(_customScreen); _customScreen = null; }
            }
            _loading.Clear(); _stage = null; _percent = null; _bar = null;
            if (releaseFailure != null) LogCleanupFailure(releaseFailure);
        }

        /// <summary>Retains a usable error screen while native work drains and explains disabled recovery.</summary>
        /// <param name="failure">Caller-supplied SceneLoadFailure input selecting the failure for this operation.</param>
        public void ShowError(SceneLoadFailure failure)
        {
            if (_disposed) return;
            Reset();
            RefreshConsoleOrdering();
            _error.style.display = DisplayStyle.Flex;
            _error.style.backgroundColor = new Color(.04f, .055f, .065f, .98f);
            _error.style.justifyContent = Justify.Center; _error.style.alignItems = Align.Center;
            var card = new VisualElement(); card.style.width = Length.Percent(75); card.style.maxWidth = 1000;
            var title = new Label("Scene loading failed"); title.style.fontSize = 34;
            var details = new Label(failure.Message + (CleanupFailure == null ? "" : "\nPresentation cleanup: " + CleanupFailure)); details.style.whiteSpace = WhiteSpace.Normal; details.style.marginTop = 18;
            var reason = new Label(); reason.style.whiteSpace = WhiteSpace.Normal; reason.style.marginTop = 18;
            _recoveryResult = new Label(); _recoveryResult.style.whiteSpace = WhiteSpace.Normal; _recoveryResult.style.marginTop = 18;
            var retry = RecoveryButton("Retry", () => RunRecovery(Retry));
            var safe = RecoveryButton("Return to safe destination", () => RunRecovery(SafeDestination));
            card.Add(title); card.Add(details); card.Add(reason); card.Add(_recoveryResult); card.Add(retry); card.Add(safe); _error.Add(card);
            void Refresh()
            {
                bool ready = CanRetry?.Invoke() == true;
                retry.SetEnabled(ready && Retry != null);
                safe.SetEnabled((CanReturnSafely?.Invoke() ?? ready) && SafeDestination != null && !string.IsNullOrWhiteSpace(failure.SafeDestinationId));
                reason.text = !ready ? RecoveryUnavailableReason?.Invoke() ?? "Recovery is waiting for already-started work to finish. Unity scene operations cannot be canceled. The console remains available."
                    : string.IsNullOrWhiteSpace(failure.SafeDestinationId) ? "Retry is available. To enable safe return, configure a safe destination in Scene Loading settings." : "Retry the request or return to the configured safe destination.";
            }
            Refresh(); _errorRefresh = _error.schedule.Execute(Refresh).Every(100);
        }

        /// <summary>Creates one recovery action with the owner panel's supported style.</summary>
        /// <param name="label">The displayed recovery action text.</param>
        /// <param name="action">The callback for the requested recovery.</param>
        /// <returns>The recovery action control.</returns>
        private static Button RecoveryButton(string label, Action action)
        {
            var button = new Button(action) { text = label };
            button.style.marginTop = 18; button.style.paddingTop = button.style.paddingBottom = 12;
            button.style.backgroundColor = new Color(.15f, .25f, .20f); button.style.color = Color.white;
            button.style.fontSize = 24;
            return button;
        }

        /// <summary>Runs recovery and observes the result without allowing concurrent recovery actions.</summary>
        /// <param name="action">The selected retry or safe-destination callback.</param>
        private async void RunRecovery(Func<Task<SceneLoadResult>> action)
        {
            if (_disposed || action == null) return;
            try
            {
                SceneLoadResult result = await action();
                if (_disposed) return;
                if (result == null || !result.Succeeded)
                {
                    string reason = result?.Error ?? "Recovery returned no result. Correct the recovery adapter and retry.";
                    if (_recoveryResult != null) _recoveryResult.text = "Recovery unavailable: " + reason;
                    else ShowError(new SceneLoadFailure(reason, null, false, false, ""));
                }
            }
            catch (Exception error)
            {
                if (!_disposed && _recoveryResult != null) _recoveryResult.text = "Recovery failed: " + error.Message;
                ForgeLog.Exception(error, null, "SceneLoading");
            }
        }

        /// <summary>Releases the owned transition implementation and removes its temporary presentation.</summary>
        private void ReleaseTransition()
        {
            if (!_customTransition) return;
            Exception releaseFailure = null;
            try { _customTransition.Release(); }
            catch (Exception error) { releaseFailure = error; }
            finally { DestroyOwned(_customTransition); _customTransition = null; }
            if (releaseFailure != null) LogCleanupFailure(releaseFailure);
        }

        /// <summary>Clears operation-owned visuals without changing the console or unrelated UI.</summary>
        public void Reset()
        {
            _errorRefresh?.Pause(); _errorRefresh = null;
            HideLoading(); ReleaseTransition();
            _transition.Clear(); _transition.style.display = DisplayStyle.None;
            _error.Clear(); _error.style.display = DisplayStyle.None;
            _recoveryResult = null;
        }

        /// <summary>Disposes the document, custom instances and panel when the brick stops.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            SceneManager.sceneLoaded -= SceneLoaded;
            if (!ReferenceEquals(_console, null)) { _console.OnActivate -= RefreshConsoleOrdering; _console.OnDeactivate -= RefreshConsoleOrdering; }
            _console = null;
            try { Reset(); }
            finally { DestroyOwned(_owner); DestroyOwned(_panel); }
        }

        /// <summary>Rejects presentation operations after their owner has been disposed.</summary>
        private void ThrowIfDisposed() { if (_disposed) throw new ObjectDisposedException(nameof(SceneLoadingPresentation)); }

        /// <summary>Destroys only the supplied owner-created Unity object using the correct editor or player lifetime.</summary>
        /// <param name="value">The object owned by this presentation.</param>
        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (!value) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(value);
            else UnityEngine.Object.DestroyImmediate(value);
        }

        /// <summary>Retains the root cleanup failure and reports it through shared diagnostics.</summary>
        /// <param name="error">The presentation cleanup exception.</param>
        private void LogCleanupFailure(Exception error) { CleanupFailure = error.GetBaseException().Message; ForgeLog.Exception(error, null, "SceneLoading"); }
    }
}
