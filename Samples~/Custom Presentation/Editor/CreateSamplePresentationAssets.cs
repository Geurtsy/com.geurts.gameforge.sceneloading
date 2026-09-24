// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading.Samples.Editor
{
    /// <summary>Explicit, create-only setup for the imported custom presentation examples.</summary>
    public static class CreateSamplePresentationAssets
    {
        private const string AssetFolder = "Assets/_Project/Settings/Resources/GeurtsSceneLoadingSamples";

        /// <summary>Creates uniquely named Resources assets with Undo, selects them, and reports their exact keys.</summary>
        [MenuItem("Tools/Geurts Game Forge/Scene Loading Samples/Create Presentation Assets")]
        public static void Create()
        {
            ForgeLog.RegisterTopics("SceneLoading");
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                ForgeLog.Warning("Sample assets cannot be created while Play or compilation is active. Stop Play and wait for compilation, then choose Create Presentation Assets again.",
                    FORGE_AUDIENCE.DEVELOPER, null, "SceneLoading");
                return;
            }
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create scene loading sample presentation assets");
            try
            {
                EnsureFolder(AssetFolder);
                string transitionPath = AssetDatabase.GenerateUniqueAssetPath(AssetFolder + "/ParticleBurst.asset");
                string screenPath = AssetDatabase.GenerateUniqueAssetPath(AssetFolder + "/StageCard.asset");
                var transition = CreateAsset<ParticleBurstTransition>(transitionPath);
                var screen = CreateAsset<StageCardLoadingScreen>(screenPath);
                Selection.objects = new UnityEngine.Object[] { transition, screen };
                EditorGUIUtility.PingObject(transition);
                ForgeLog.Info("Created custom scene presentation assets. Set Transition to CUSTOM and Custom Transition Resource to '" + ResourceKey(transitionPath) +
                    "'. Set Custom Loading Screen Resource to '" + ResourceKey(screenPath) +
                    "'. Use project defaults or a main-scene override in Scene Loading and Bootstrap, then Save settings. Open scenes and current settings were not changed.",
                    FORGE_AUDIENCE.DEVELOPER, transition, "SceneLoading");
            }
            catch (Exception error)
            {
                ForgeLog.Exception(error, null, "SceneLoading");
                ForgeLog.Warning("Sample asset creation did not finish. Any assets already created remain selected or visible in " + AssetFolder +
                    "; inspect them before retrying. Retry creates unique names and never overwrites existing assets.", FORGE_AUDIENCE.DEVELOPER, null, "SceneLoading");
            }
            finally { Undo.CollapseUndoOperations(undoGroup); }
        }

        private static T CreateAsset<T>(string path) where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            Undo.RegisterCreatedObjectUndo(asset, "Create " + typeof(T).Name);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string parent = parts[0];
            for (int index = 1; index < parts.Length; index++)
            {
                string current = parent + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(current) && string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, parts[index])))
                    throw new InvalidOperationException("Cannot create sample asset folder " + current + ". Resolve any conflicting file and retry.");
                parent = current;
            }
        }

        private static string ResourceKey(string path)
        {
            const string marker = "/Resources/";
            int start = path.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
            return path.Substring(start, path.Length - start - ".asset".Length);
        }
    }
}
