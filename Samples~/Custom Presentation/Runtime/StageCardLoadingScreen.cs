// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.IO;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.SceneLoading.Samples
{
    /// <summary>A custom UI Toolkit screen consuming the exact same progress snapshots as the built-in screen.</summary>
    [CreateAssetMenu(fileName = "StageCard", menuName = "Geurts Game Forge/Scene Loading Samples/Stage Card Loading Screen")]
    public sealed class StageCardLoadingScreen : SceneLoadingScreenAsset
    {
        [BoxGroup("Content"), SerializeField, Required, Tooltip("Heading shown above the real loading stage.")]
        private string _heading = "Preparing the next scene";
        [BoxGroup("Content"), SerializeField, Tooltip("Optional informational text. This sample does not intercept console or recovery input.")]
        private string _footer = "Scene setup and player readiness may take additional time.";
        [BoxGroup("Appearance"), SerializeField, Tooltip("Card surface color. The outer backdrop still comes from the destination's presentation settings.")]
        private Color _cardColor = new Color(0.07f, 0.10f, 0.14f, 0.98f);
        [BoxGroup("Appearance"), SerializeField, Tooltip("Readable foreground text color for this custom screen.")]
        private Color _textColor = new Color(0.93f, 0.96f, 1f, 1f);
        [BoxGroup("Appearance"), SerializeField, MinValue(280), MaxValue(1200), Tooltip("Maximum card width in UI panel units; it also shrinks to fit narrow displays.")]
        private float _maximumWidth = 780;

        private VisualElement _root;
        private VisualElement _track;
        private VisualElement _fill;
        private Label _stage;
        private Label _detail;
        private Label _measurement;

        /// <summary>Builds one operation-owned card; creates no camera, canvas, console, or EventSystem.</summary>
        /// <param name="settings">Resolved destination appearance, including accent and placement.</param>
        /// <returns>The operation's view for attachment to the loader-owned layer.</returns>
        public override VisualElement CreateView(ScenePresentationSettings settings)
        {
            Release();
            _root = new VisualElement { name = "StageCardLoadingScreen", pickingMode = PickingMode.Ignore };
            _root.style.flexGrow = 1;
            _root.style.alignItems = Align.Center;
            _root.style.justifyContent = settings.loadingBarPlacement == SCENE_LOADING_BAR_PLACEMENT.TOP ? Justify.FlexStart
                : settings.loadingBarPlacement == SCENE_LOADING_BAR_PLACEMENT.BOTTOM ? Justify.FlexEnd : Justify.Center;
            _root.style.paddingTop = _root.style.paddingBottom = Length.Percent(10);
            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.style.width = Length.Percent(80);
            card.style.maxWidth = Mathf.Clamp(_maximumWidth, 280, 1200);
            card.style.paddingLeft = card.style.paddingRight = 28;
            card.style.paddingTop = card.style.paddingBottom = 24;
            card.style.backgroundColor = _cardColor;
            card.style.color = _textColor;
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius = 12;
            card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 12;
            var heading = Text(_heading);
            heading.style.fontSize = 30;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stage = Text("Waiting for progress");
            _stage.style.marginTop = 18;
            _detail = Text("");
            _detail.style.fontSize = 19;
            _detail.style.marginTop = 8;
            _measurement = Text("No measured percentage is available.");
            _measurement.style.fontSize = 19;
            _measurement.style.marginTop = 18;
            _track = new VisualElement { pickingMode = PickingMode.Ignore };
            _track.style.height = 10;
            _track.style.marginTop = 10;
            _track.style.backgroundColor = new Color(1, 1, 1, 0.14f);
            _track.style.display = DisplayStyle.None;
            _fill = new VisualElement { pickingMode = PickingMode.Ignore };
            _fill.style.height = Length.Percent(100);
            _fill.style.backgroundColor = settings.loadingBarColor;
            _track.Add(_fill);
            var footer = Text(_footer);
            footer.style.fontSize = 17;
            footer.style.marginTop = 20;
            card.Add(heading); card.Add(_stage); card.Add(_detail); card.Add(_measurement); card.Add(_track); card.Add(footer);
            _root.Add(card);
            return _root;
        }

        /// <summary>Shows only measured current-operation percentages; readiness remains an indeterminate named stage.</summary>
        /// <param name="progress">Actual stage and optional measured current-operation fraction.</param>
        public override void Report(SceneLoadProgress progress)
        {
            if (_root == null || progress == null) return;
            _stage.text = progress.Message;
            string sceneName = string.IsNullOrEmpty(progress.ScenePath) ? "" : Path.GetFileNameWithoutExtension(progress.ScenePath);
            _detail.text = progress.SceneCount > 0 ? "Scene " + progress.SceneIndex + " of " + progress.SceneCount + (sceneName.Length == 0 ? "" : " · " + sceneName) : sceneName;
            bool measured = progress.Fraction.HasValue;
            _track.style.display = measured ? DisplayStyle.Flex : DisplayStyle.None;
            if (measured)
            {
                float percentage = Mathf.Clamp01(progress.Fraction.Value) * 100;
                _fill.style.width = Length.Percent(percentage);
                _measurement.text = "Current scene operation: " + Mathf.RoundToInt(percentage) + "%";
            }
            else
            {
                _fill.style.width = 0;
                _measurement.text = progress.Stage == SCENE_LOAD_STAGE.WAITING_FOR_READINESS
                    ? "Waiting for setup or player readiness. No measured percentage is available."
                    : "This stage does not supply a measured percentage.";
            }
        }

        /// <summary>Releases all per-operation view references; this screen owns no scheduled callbacks.</summary>
        public override void Release()
        {
            _root?.RemoveFromHierarchy();
            _root = null; _track = null; _fill = null; _stage = null; _detail = null; _measurement = null;
        }

        private static Label Text(string value)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }
    }
}
