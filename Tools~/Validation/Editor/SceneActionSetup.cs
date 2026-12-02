// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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

/// <summary>Supplies the isolated scene action setup validation workflow; it is not imported as ordinary package functionality.</summary>
[InitializeOnLoad]
public static class SceneActionSetup
{
    /// <summary>Registers the fixture completion callback on Editor load.</summary>
    static SceneActionSetup() { EditorApplication.playModeStateChanged += Changed; }
    /// <summary>Authors the isolated fixture and enters Play through the production bootstrap handler.</summary>
    public static void RunEditor() { Prepare(); SessionState.SetBool("SceneActionValidation.Running", true); SessionState.SetBool("SceneActionValidation.Finished", false); EditorApplication.isPlaying = true; }
    /// <summary>Exits the isolated Editor after its functional scenario returns to Edit Mode.</summary>
    /// <param name="state">The Editor Play Mode transition.</param>
    private static void Changed(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool("SceneActionValidation.Running", false) && SessionState.GetBool("SceneActionValidation.Finished", false))
        { SessionState.SetBool("SceneActionValidation.Running", false); EditorApplication.Exit(SessionState.GetBool("SceneActionValidation.Passed", false) ? 0 : 1); }
    }
    /// <summary>Builds the isolated Windows x64 player with IL2CPP and High stripping.</summary>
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
    /// <summary>Authors the confirmed disposable scenes, action assets and shared settings used by the native fixture.</summary>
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
        var invalid = Action("InvalidId", "A", SCENE_LOAD_MODE.REPLACE_GAMEPLAY, presentation);
        var invalidEdit = new SerializedObject(invalid); invalidEdit.FindProperty("_destination").FindPropertyRelative("id").stringValue = "invalid-id"; invalidEdit.ApplyModifiedPropertiesWithoutUndo();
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
        probe.InvalidId = invalid;
        EditorSceneManager.SaveScene(boot, SceneActionProbe.Root + "/Bootstrap.unity");
        var store = new BrickSettingsStore(Path.Combine(project, "ProjectSettings/GeurtsGameForge"));
        store.Save(SceneLoadingBrick.PackageId, new SceneLoadingSettings { bootstrapScenePath = SceneActionProbe.Root + "/Bootstrap.unity" }); store.SetEnabled(SceneLoadingBrick.PackageId, true);
        EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(SceneActionProbe.Root + "/Bootstrap.unity", true), new EditorBuildSettingsScene(SceneActionProbe.Root + "/A.unity", true), new EditorBuildSettingsScene(SceneActionProbe.Root + "/B.unity", true) };
    }
    /// <summary>Authors and serializes a destination action for the functional scene scenario.</summary>
    /// <param name="name">The fixture asset name and action identity source.</param>
    /// <param name="scene">The target fixture scene name.</param>
    /// <param name="mode">The explicit scene transition operation.</param>
    /// <param name="presentation">An optional authored transition presentation.</param>
    /// <returns>The configured action asset.</returns>
    private static SceneLoadAction Action(string name, string scene, SCENE_LOAD_MODE mode, SceneLoadingPresentationAsset presentation)
    {
        var action = Asset<SceneLoadAction>(name); var edit = new SerializedObject(action); var target = edit.FindProperty("_destination");
        target.FindPropertyRelative("id").stringValue = name.ToLowerInvariant(); target.FindPropertyRelative("mainScenePath").stringValue = SceneActionProbe.Root + "/" + scene + ".unity";
        var paths = target.FindPropertyRelative("scenePaths"); paths.arraySize = 1; paths.GetArrayElementAtIndex(0).stringValue = SceneActionProbe.Root + "/" + scene + ".unity";
        edit.FindProperty("_mode").enumValueIndex = (int)mode;
        edit.FindProperty("_setActiveScene").boolValue = mode == SCENE_LOAD_MODE.REPLACE_GAMEPLAY;
        edit.FindProperty("_usePresentation").boolValue = presentation; edit.FindProperty("_presentation").objectReferenceValue = presentation;
        edit.ApplyModifiedPropertiesWithoutUndo(); return action;
    }
    /// <summary>Loads or creates a typed Unity asset at its designated fixture path.</summary>
    /// <param name="name">The asset base name inside the fixture root.</param>
    /// <typeparam name="T">The ScriptableObject type used by the fixture.</typeparam>
    /// <returns>The existing or newly created asset.</returns>
    private static T Asset<T>(string name) where T : ScriptableObject
    { var path = SceneActionProbe.Root + "/" + name + ".asset"; var asset = AssetDatabase.LoadAssetAtPath<T>(path); if (!asset) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); } return asset; }
    /// <summary>Creates missing Unity folders and refuses alternate names allocated by the Asset Database.</summary>
    /// <param name="path">The project asset folder required by the fixture.</param>
    private static void Folder(string path)
    { var parent = "Assets"; foreach (var name in path.Split('/')) { if (name == "Assets") continue; var next = parent + "/" + name; if (!AssetDatabase.IsValidFolder(next)) { var guid = AssetDatabase.CreateFolder(parent, name); if (AssetDatabase.GUIDToAssetPath(guid) != next) throw new Exception("Folder conflict: " + next); } parent = next; } }
    /// <summary>Reads a required launch argument for the isolated fixture.</summary>
    /// <param name="name">The argument name to locate.</param>
    /// <returns>The following command-line value.</returns>
    private static string Argument(string name) { var args = Environment.GetCommandLineArgs(); for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name) return args[i + 1]; throw new Exception("Missing " + name); }
}

/// <summary>Persists native build evidence before any post-build assembly reload.</summary>
public sealed class SceneActionBuildReport : IPostprocessBuildWithReport
{
    public int callbackOrder => int.MaxValue;
    /// <summary>Writes the build result beside the isolated output executable.</summary>
    /// <param name="report">Unity's actual build report.</param>
    public void OnPostprocessBuild(BuildReport report)
    {
        var project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        if (!File.Exists(Path.Combine(project, "SCENE_ACTION_VALIDATION_ONLY.txt"))) return;
        File.WriteAllText(report.summary.outputPath + ".build.txt", report.summary.result + "; errors=" + report.summary.totalErrors + "; warnings=" + report.summary.totalWarnings);
    }
}
