// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Geurts.GameForge.God;
using Geurts.GameForge.SceneLoading;
using Geurts.GameForge.UserInterface;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class SceneActionSetup
{
    static SceneActionSetup() { EditorApplication.playModeStateChanged += Changed; }
    public static void GeneratePackageMetadata()
    {
        var project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        if (!File.Exists(Path.Combine(project, "SCENE_ACTION_VALIDATION_ONLY.txt"))) throw new Exception("Isolated fixture marker required.");
        var source = Path.GetFullPath(Argument("-actionSource"));
        if (!File.Exists(Path.Combine(source, "package.json"))) throw new Exception("Owning source checkout required.");
        Folder("Assets/_Generated/ScriptMetadata");
        foreach (var relative in new[] { "Runtime/SceneLoadAction.cs", "Runtime/SceneLoadingPresentationAsset.cs", "Editor/SceneLoadActionEditor.cs", "Tests/Editor/SceneLoadingAssetTests.cs" })
        {
            var target = Path.Combine(source, relative + ".meta");
            if (File.Exists(target)) continue;
            var stub = "Assets/_Generated/ScriptMetadata/" + Path.GetFileName(relative);
            File.WriteAllText(stub, "// Native MonoImporter metadata fixture.\r\n");
            AssetDatabase.ImportAsset(stub, ImportAssetOptions.ForceSynchronousImport);
            File.Copy(stub + ".meta", target);
        }
        EditorApplication.Exit(0);
    }
    public static void RunEditor() { Prepare(); SessionState.SetBool("SceneActionValidation.Running", true); SessionState.SetBool("SceneActionValidation.Finished", false); EditorApplication.isPlaying = true; }
    private static void Changed(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool("SceneActionValidation.Running", false) && SessionState.GetBool("SceneActionValidation.Finished", false))
        { SessionState.SetBool("SceneActionValidation.Running", false); EditorApplication.Exit(SessionState.GetBool("SceneActionValidation.Passed", false) ? 0 : 1); }
    }
    public static void Build()
    {
        Prepare();
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.High);
        PlayerSettings.companyName = "GeurtsValidation"; PlayerSettings.productName = "SceneActionValidation";
        var output = Argument("-actionBuild");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { SceneActionProbe.Root + "/Bootstrap.unity", SceneActionProbe.Root + "/A.unity", SceneActionProbe.Root + "/B.unity" }, locationPathName = output, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        File.WriteAllText(output + ".build.txt", report.summary.result + "; errors=" + report.summary.totalErrors + "; warnings=" + report.summary.totalWarnings);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
    private static void Prepare()
    {
        var project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        if (!File.Exists(Path.Combine(project, "SCENE_ACTION_VALIDATION_ONLY.txt"))) throw new Exception("Isolated fixture marker required.");
        Folder(SceneActionProbe.Root);
        foreach (var name in new[] { "A", "B" })
        { var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single); EditorSceneManager.SaveScene(scene, SceneActionProbe.Root + "/" + name + ".unity"); }
        var transition = Asset<ActionProbeTransition>("Transition"); var screen = Asset<ActionProbeScreen>("LoadingScreen"); var input = Asset<ActionProbeInput>("Input");
        var presentation = Asset<SceneLoadingPresentationAsset>("Presentation");
        var edit = new SerializedObject(presentation); var settings = edit.FindProperty("_settings");
        settings.FindPropertyRelative("transition").enumValueIndex = (int)SCENE_TRANSITION.CUSTOM;
        settings.FindPropertyRelative("customTransitionResource").stringValue = "missing_resource_to_prove_direct_reference";
        settings.FindPropertyRelative("customLoadingScreenResource").stringValue = "missing_resource_to_prove_direct_reference";
        settings.FindPropertyRelative("customInputBlockerResource").stringValue = "missing_resource_to_prove_direct_reference";
        settings.FindPropertyRelative("loadingScreenDelaySeconds").floatValue = 0;
        settings.FindPropertyRelative("inputBlocking").enumValueIndex = (int)SCENE_INPUT_BLOCKING.CUSTOM;
        edit.FindProperty("_transition").objectReferenceValue = transition; edit.FindProperty("_loadingScreen").objectReferenceValue = screen; edit.FindProperty("_inputBlocker").objectReferenceValue = input; edit.ApplyModifiedPropertiesWithoutUndo();
        var replace = Action("Replace", "A", SCENE_LOAD_MODE.REPLACE_GAMEPLAY, presentation);
        var additive = Action("Additive", "B", SCENE_LOAD_MODE.LOAD_ADDITIVE, null); var unload = Action("Unload", "B", SCENE_LOAD_MODE.UNLOAD, null);
        var ui = Asset<UiAction>("UiAction");
        var callbacks = (UnityEvent)typeof(UiAction).GetField("_onInvoke", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
        if (callbacks.GetPersistentEventCount() == 0) UnityEventTools.AddPersistentListener(callbacks, replace.Invoke);
        EditorUtility.SetDirty(ui); AssetDatabase.SaveAssets();
        // Force native disk reload before any runtime use of the configured persistent callback.
        AssetDatabase.ImportAsset(SceneActionProbe.Root + "/UiAction.asset", ImportAssetOptions.ForceUpdate);
        var boot = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        new GameObject("Forge Bootstrap").AddComponent<ForgeBootstrap>();
        var probe = new GameObject("Scene Action Validation").AddComponent<SceneActionProbe>();
        probe.UiAction = AssetDatabase.LoadAssetAtPath<UiAction>(SceneActionProbe.Root + "/UiAction.asset"); probe.Replace = replace; probe.Additive = additive; probe.Unload = unload;
        probe.Presentation = presentation; probe.Transition = transition; probe.LoadingScreen = screen; probe.Input = input;
        EditorSceneManager.SaveScene(boot, SceneActionProbe.Root + "/Bootstrap.unity");
        var store = new BrickSettingsStore(Path.Combine(project, "ProjectSettings/GeurtsGameForge"));
        store.Save(SceneLoadingBrick.PackageId, new SceneLoadingSettings { bootstrapScenePath = SceneActionProbe.Root + "/Bootstrap.unity" }); store.SetEnabled(SceneLoadingBrick.PackageId, true);
        EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(SceneActionProbe.Root + "/Bootstrap.unity", true), new EditorBuildSettingsScene(SceneActionProbe.Root + "/A.unity", true), new EditorBuildSettingsScene(SceneActionProbe.Root + "/B.unity", true) };
    }
    private static SceneLoadAction Action(string name, string scene, SCENE_LOAD_MODE mode, SceneLoadingPresentationAsset presentation)
    {
        var action = Asset<SceneLoadAction>(name); var edit = new SerializedObject(action); var target = edit.FindProperty("_destination");
        target.FindPropertyRelative("id").stringValue = name.ToLowerInvariant(); target.FindPropertyRelative("mainScenePath").stringValue = SceneActionProbe.Root + "/" + scene + ".unity";
        var paths = target.FindPropertyRelative("scenePaths"); paths.arraySize = 1; paths.GetArrayElementAtIndex(0).stringValue = SceneActionProbe.Root + "/" + scene + ".unity";
        edit.FindProperty("_mode").enumValueIndex = (int)mode; edit.FindProperty("_usePresentation").boolValue = presentation; edit.FindProperty("_presentation").objectReferenceValue = presentation;
        edit.ApplyModifiedPropertiesWithoutUndo(); return action;
    }
    private static T Asset<T>(string name) where T : ScriptableObject
    { var path = SceneActionProbe.Root + "/" + name + ".asset"; var asset = AssetDatabase.LoadAssetAtPath<T>(path); if (!asset) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); } return asset; }
    private static void Folder(string path)
    { var parent = "Assets"; foreach (var name in path.Split('/')) { if (name == "Assets") continue; var next = parent + "/" + name; if (!AssetDatabase.IsValidFolder(next)) { var guid = AssetDatabase.CreateFolder(parent, name); if (AssetDatabase.GUIDToAssetPath(guid) != next) throw new Exception("Folder conflict: " + next); } parent = next; } }
    private static string Argument(string name) { var args = Environment.GetCommandLineArgs(); for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name) return args[i + 1]; throw new Exception("Missing " + name); }
}
