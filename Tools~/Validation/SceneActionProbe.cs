// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Geurts.GameForge.SceneLoading;
using Geurts.GameForge.UserInterface;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Supplies the isolated scene action probe validation workflow; it is not imported as ordinary package functionality.</summary>
public sealed class SceneActionProbe : MonoBehaviour
{
    public const string Root = "Assets/_Generated/SceneActionValidation";
    public UiAction UiAction;
    public SceneLoadAction Replace, Additive, Unload, InvalidId;
    public SceneLoadingPresentationAsset Presentation;
    public ActionProbeTransition Transition;
    public ActionProbeScreen LoadingScreen;
    public ActionProbeInput Input;
    public static int Covers, Reveals, Screens, Reports, TransitionReleases, ScreenReleases, Acquires, Disposes;
    public static bool InstanceOnly = true;
    private readonly List<string> _checks = new List<string>();

    private async void Start()
    {
        try { await RunAsync(); Complete(""); }
        catch (Exception error) { Complete(error.ToString()); }
    }

    private async Task RunAsync()
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 30;
        while (!SceneLoadingRuntime.BootstrapReady)
        {
            if (Time.realtimeSinceStartupAsDouble > deadline) throw new Exception(SceneLoadingRuntime.Describe());
            await Awaitable.NextFrameAsync();
        }
        Check("Bootstrap starts alone", SceneManager.sceneCount == 1);
        var invalid = await InvalidId.ExecuteAsync();
        Check("Invalid authored action id is rejected before any scene change", !invalid.Succeeded && invalid.Error.Contains("lower_snake_case") && SceneManager.sceneCount == 1);
        Check("Persistent UI callback target survives native asset reload", UiAction && Replace && Presentation && Transition && LoadingScreen && Input);
        UiAction.Invoke();
        Check("UI action begins real presented load", SceneLoadingRuntime.Service.Busy);
        var overlap = await Replace.ExecuteAsync();
        Check("Repeated click rejected while request is active", !overlap.Succeeded && overlap.Error.Contains("Another"));
        await SceneLoadingRuntime.Service.WhenIdle;
        Check("UI action loaded its native destination", SceneManager.GetSceneByPath(Root + "/A.unity").isLoaded);
        Check("Main scene becomes active", SceneManager.GetActiveScene().path == Root + "/A.unity");
        Check("Bootstrap retained after replacement", SceneManager.GetSceneByPath(Root + "/Bootstrap.unity").isLoaded);
        Check("Direct transition covers and reveals", Covers == 1 && Reveals == 1);
        Check("Direct loading screen receives actual progress", Screens == 1 && Reports > 0);
        Check("Owned transition and screen released", TransitionReleases == 1 && ScreenReleases == 1);
        Check("Direct input hook releases its lease", Acquires == 1 && Disposes == 1);
        Check("Extension templates remain unchanged", Transition.Invocations == 0 && LoadingScreen.Invocations == 0 && Input.Invocations == 0 && InstanceOnly);
        var additive = await Additive.ExecuteAsync();
        Check("Silent additive action succeeds", additive.Succeeded);
        Check("Additive retains existing gameplay", SceneManager.GetSceneByPath(Root + "/A.unity").isLoaded && SceneManager.GetSceneByPath(Root + "/B.unity").isLoaded);
        Check("Silent action does not acquire effects or input", Covers == 1 && Acquires == 1);
        var unload = await Unload.ExecuteAsync();
        Check("Silent unload action succeeds", unload.Succeeded && !SceneManager.GetSceneByPath(Root + "/B.unity").isLoaded);
        Check("Unload retains active main scene", SceneManager.GetActiveScene().path == Root + "/A.unity");
        Check("Repeated presented replacement succeeds", (await Replace.ExecuteAsync()).Succeeded);
        Check("Repeated effects have fresh owned instances", Covers == 2 && Reveals == 2 && Acquires == 2 && Disposes == 2 && InstanceOnly);
        Check("Asset configuration survives repeated operations", Replace.CreateRequest().Destination.scenePaths.Count == 1 && Presentation.CreateSettings().transition == SCENE_TRANSITION.CUSTOM);
    }

    private void Check(string description, bool passed)
    {
        _checks.Add(description + ": " + (passed ? "PASS" : "FAIL"));
        if (!passed) throw new Exception(description);
    }

    private void Complete(string error)
    {
        var result = new Result { unity = Application.unityVersion, passed = error.Length == 0, error = error, checks = _checks.ToArray() };
        var args = Environment.GetCommandLineArgs();
        string output = Path.Combine(Application.persistentDataPath, "scene-action-result.json");
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-actionReport") output = args[i + 1];
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        File.WriteAllText(output, JsonUtility.ToJson(result, true));
#if UNITY_EDITOR
        UnityEditor.SessionState.SetBool("SceneActionValidation.Finished", true);
        UnityEditor.SessionState.SetBool("SceneActionValidation.Passed", result.passed);
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit(result.passed ? 0 : 1);
#endif
    }
    [Serializable] private sealed class Result { public string unity, error; public bool passed; public string[] checks; }
}
