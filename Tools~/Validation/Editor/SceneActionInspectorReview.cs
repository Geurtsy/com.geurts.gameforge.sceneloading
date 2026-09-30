// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

/// <summary>Authorized native capture of the production inspectors in an isolated Editor window.</summary>
public sealed class SceneActionInspectorReview : EditorWindow
{
    private static SceneActionInspectorReview _window;
    private UnityEditor.Editor _inspector;
    private Vector2 _scroll;
    private int _stage;
    private double _next;
    private string _output;
    private bool _expanded;
    private readonly List<string> _captures = new List<string>();

    /// <summary>Opens only the fixture's own review window. This method requires explicit interactive-test authorization.</summary>
    public static void Run()
    {
        var project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        if (!File.Exists(Path.Combine(project, "SCENE_ACTION_VALIDATION_ONLY.txt"))) throw new Exception("Isolated fixture marker required.");
        var args = Environment.GetCommandLineArgs(); string output = null;
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-actionInspectorEvidence") output = args[i + 1];
        if (string.IsNullOrEmpty(output)) throw new Exception("Missing inspector evidence path.");
        Directory.CreateDirectory(output);
        _window = CreateInstance<SceneActionInspectorReview>(); _window._output = output;
        _window.titleContent = new GUIContent("Scene Action Inspector Review");
        _window.minSize = new Vector2(320, 300); _window.Show();
        _window.Configure(); EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!_window) { EditorApplication.update -= Tick; return; }
        _window.Repaint();
        if (EditorApplication.timeSinceStartup < _window._next) return;
        try
        {
            _window.Focus();
            if (!_window._expanded)
            {
                var point = new Vector2(28, _window._stage < 4 ? 203 : 429);
                _window.SendEvent(new Event { type = EventType.MouseDown, mousePosition = point, button = 0, clickCount = 1 });
                _window.SendEvent(new Event { type = EventType.MouseUp, mousePosition = point, button = 0 });
                _window._expanded = true; _window._next = EditorApplication.timeSinceStartup + 1; _window.Repaint(); return;
            }
            var size = _window.position.size;
            var target = RenderTexture.GetTemporary((int)size.x, (int)size.y, 24);
            var previous = RenderTexture.active;
            Texture2D pixels = null;
            try
            {
                if (!InternalEditorUtility.CaptureEditorWindow(_window, target)) throw new Exception("Native Editor capture refused.");
                RenderTexture.active = target; pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
                var name = _window._stage == 9 ? "Action-InvalidId.png" : _window._stage == 8 ? "Presentation-Docked.png" : (_window._stage < 4 ? "Action" : "Presentation") + "-" + (_window._stage % 4 < 2 ? "Normal" : "Narrow") + "-" + (_window._stage % 2 == 0 ? "Top" : "Bottom") + ".png";
                File.WriteAllBytes(Path.Combine(_window._output, name), pixels.EncodeToPNG()); _window._captures.Add(name);
            }
            finally { RenderTexture.active = previous; if (pixels) DestroyImmediate(pixels); RenderTexture.ReleaseTemporary(target); }
            _window._stage++;
            if (_window._stage < 8) { _window.Configure(); return; }
            if (_window._stage == 8)
            {
                var output = _window._output; var captures = _window._captures.ToArray(); _window.Close();
                var scene = GetWindow<SceneView>();
                _window = GetWindow<SceneActionInspectorReview>("Scene Action Inspector Review", true, typeof(SceneView));
                _window._output = output; _window._stage = 8; _window._captures.AddRange(captures); _window.Configure(); return;
            }
            if (_window._stage == 9) { _window.Configure(); return; }
            File.WriteAllText(Path.Combine(_window._output, "Review.json"), JsonUtility.ToJson(new Result { unity = Application.unityVersion, hostSkin = EditorGUIUtility.isProSkin ? "dark" : "light", pixelsPerPoint = EditorGUIUtility.pixelsPerPoint, docked = _window.docked, captures = _window._captures.ToArray() }, true));
            EditorApplication.update -= Tick; _window.Close(); EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(_window._output, "CaptureFailure.txt"), error.ToString());
            EditorApplication.update -= Tick; _window.Close(); EditorApplication.Exit(1);
        }
    }

    private void Configure()
    {
        if (_inspector) DestroyImmediate(_inspector);
        var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(SceneActionProbe.Root + (_stage == 9 ? "/InvalidId.asset" : _stage < 4 ? "/Replace.asset" : "/Presentation.asset"));
        _inspector = UnityEditor.Editor.CreateEditor(asset);
        if (_stage < 8) position = new Rect(80, 80, _stage % 4 < 2 ? 680 : 360, _stage % 2 == 0 ? 900 : 320);
        _expanded = false; _scroll = new Vector2(0, _stage % 2 == 0 ? 0 : 10000); _next = EditorApplication.timeSinceStartup + 2;
        Focus(); Repaint();
    }

    private void OnGUI()
    {
        if (!_inspector) return;
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        _inspector.DrawHeader(); _inspector.OnInspectorGUI();
        EditorGUILayout.EndScrollView();
    }

    private void OnDisable() { if (_inspector) DestroyImmediate(_inspector); }
    [Serializable] private sealed class Result { public string unity, hostSkin; public float pixelsPerPoint; public bool docked; public string[] captures; }
}
