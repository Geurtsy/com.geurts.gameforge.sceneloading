// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Geurts.GameForge.Examples.Tests
{
    /// <summary>Creates only the documented scenes and settings in an explicitly marked, empty disposable fixture.</summary>
    public static class SceneRecipeFixtureSetup
    {
        /// <summary>Preflights every mutation before creating scenes through Unity APIs; existing content is never replaced.</summary>
        public static void Prepare()
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string marker = Path.Combine(root, "integration_recipes_fixture.txt");
            if (!File.Exists(marker) || (File.GetAttributes(marker) & FileAttributes.ReparsePoint) != 0 || File.ReadAllText(marker).Trim() != "Geurts disposable integration recipes v1")
                throw new InvalidOperationException("Run the published fixture import with explicit disposable-project consent first.");
            if (EditorApplication.isPlaying || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer || BuildProfile.GetActiveBuildProfile() != null)
                throw new InvalidOperationException("Use an idle disposable project with the global scene list and no selected Build Profile.");
            string[] paths = { "Assets/_Project/Scenes/Boot/SCN_BigBang.unity", "Assets/_Project/Scenes/Test/SCN_DevPlayground.unity",
                "Assets/_Project/Scenes/Test/SCN_Recipe_First.unity", "Assets/_Project/Scenes/Test/SCN_Recipe_Second.unity" };
            string settings = Path.Combine(root, "ProjectSettings/GeurtsGameForge/com.geurts.gameforge.sceneloading.json");
            if (File.Exists(settings) || EditorBuildSettings.scenes.Length != 0)
                throw new InvalidOperationException("Fixture scenes/settings already exist. Use a fresh disposable project; nothing was replaced.");
            foreach (var loaded in EnumerableScenes())
                if (loaded.isDirty || !string.IsNullOrEmpty(loaded.path)) throw new InvalidOperationException("Close saved or dirty scenes before setup.");
            foreach (string path in new[] { paths[0], paths[1], paths[2], paths[3], settings })
            {
                string full = Path.GetFullPath(Path.Combine(root, path));
                if (full.Length + 40 >= 260 || File.Exists(full) || File.Exists(full + ".meta"))
                    throw new InvalidOperationException("Conflicting or overlong fixture path: " + full + " (" + full.Length + " characters).");
                for (var current = new DirectoryInfo(Path.GetDirectoryName(full)); current != null; current = current.Parent)
                    if (current.Exists && (current.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Linked fixture path: " + current.FullName);
            }
            foreach (string folder in new[] { "Assets/_Project", "Assets/_Project/Scenes", "Assets/_Project/Scenes/Boot", "Assets/_Project/Scenes/Test" })
            {
                if (AssetDatabase.IsValidFolder(folder)) continue;
                string guid = AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
                if (AssetDatabase.GUIDToAssetPath(guid) != folder) throw new InvalidOperationException("Exact folder creation failed: " + folder);
            }
            // All fixture paths were checked before mutation. Save each new scene explicitly, never global user assets.
            for (int index = 0; index < paths.Length; index++)
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (index == 0)
                {
                    var owner = new GameObject("CTRL_Recipe_Bootstrap"); owner.SetActive(false);
                    var bootstrap = owner.AddComponent<ForgeBootstrap>();
                    using (var data = new SerializedObject(bootstrap)) { data.FindProperty("_loadOnStart").boolValue = false; data.ApplyModifiedPropertiesWithoutUndo(); }
                    owner.SetActive(true);
                }
                if (!EditorSceneManager.SaveScene(scene, paths[index])) throw new IOException("Scene save failed: " + paths[index]);
            }
            EditorBuildSettings.scenes = Array.ConvertAll(paths, path => new EditorBuildSettingsScene(path, true));
            new BrickSettingsStore(Path.GetDirectoryName(settings)).SetEnabled("com.geurts.gameforge.sceneloading", false);
            Debug.Log("SCENE_RECIPE_FIXTURE_READY: four saved scenes and the isolated Scene Loading disabled flag.");
        }
        /// <summary>Enumerates loaded Editor scenes so setup can refuse saved or dirty user content.</summary>
        /// <returns>The actual loaded Editor scene objects.</returns>
        private static System.Collections.Generic.IEnumerable<UnityEngine.SceneManagement.Scene> EnumerableScenes()
        {
            for (int index = 0; index < EditorSceneManager.sceneCount; index++) yield return EditorSceneManager.GetSceneAt(index);
        }
    }
}
