// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using Geurts.GameForge.God.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading.Editor
{
    /// <summary>Thin owner context binding around God's canonical theme, findings and Odin grouping.</summary>
    internal abstract class SceneLoadingValidationEditor : OdinEditor
    {
        private ForgeEditorTheme _theme; private ForgeAuthoringValidation _validation;
        protected abstract IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring();
        protected override void OnEnable() { base.OnEnable(); SceneLoadingAuthoringContext.Changed += ContextChanged; }
        private void ContextChanged() { _validation?.Invalidate(); Repaint(); }
        public override void OnInspectorGUI()
        {
            _theme = _theme ?? new ForgeEditorTheme();
            if (_validation == null) { _validation = new ForgeAuthoringValidation(EvaluateAuthoring); _validation.Invalidated += Repaint; }
            using (_theme.Scope()) using (ForgeAuthoringPresentation.Scope(_validation, _theme)) using (new EditorGUILayout.VerticalScope(_theme.Card))
            {
                GUILayout.Label("GEURTS / GAME FORGE", _theme.Eyebrow);
                GUILayout.Label(ForgeAuthoringPresentation.Header("Selection", _validation), _theme.Small);
                EditorGUI.BeginChangeCheck();
                try { base.OnInspectorGUI(); } finally { if (EditorGUI.EndChangeCheck()) _validation.Invalidate(); }
            }
        }
        protected override void OnDisable()
        {
            SceneLoadingAuthoringContext.Changed -= ContextChanged; _validation?.Dispose(); _validation = null;
            _theme?.Dispose(); _theme = null; base.OnDisable();
        }
    }

    /// <summary>Relevant saved-settings/build-profile changes invalidate owning caches; no project scan or mutation runs in repaint.</summary>
    [InitializeOnLoad]
    internal static class SceneLoadingAuthoringContext
    {
        internal static event Action Changed;
        private static double _next; private static DateTime _stamp; private static BuildProfile _profile; private static bool _readable = true;
        static SceneLoadingAuthoringContext() { EditorApplication.update += Tick; EditorBuildSettings.sceneListChanged += SignalChanged; }
        internal static void SignalChanged() => Changed?.Invoke();
        private static void Tick()
        {
            if (Changed == null || EditorApplication.timeSinceStartup < _next) return; _next = EditorApplication.timeSinceStartup + .5;
            var profile = BuildProfile.GetActiveBuildProfile(); DateTime stamp; bool readable = true;
            try { stamp = File.GetLastWriteTimeUtc(Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings/GeurtsGameForge", SceneLoadingBrick.PackageId + ".json")); }
            catch (IOException) { stamp = DateTime.MinValue; readable = false; }
            catch (UnauthorizedAccessException) { stamp = DateTime.MinValue; readable = false; }
            if (stamp == _stamp && profile == _profile && readable == _readable) return;
            _stamp = stamp; _profile = profile; _readable = readable; SignalChanged();
        }
    }
}
