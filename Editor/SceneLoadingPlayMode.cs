// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.SceneLoading.Editor
{
    /// <summary>Starts Play in bootstrap alone and preserves unsaved work through native scene copies and native Edit restoration.</summary>
    [InitializeOnLoad]
    internal static class SceneLoadingPlayMode
    {
        private const string SessionKey = "Geurts.GameForge.SceneLoading.PlaySession";
        private const string CopyParent = "Assets/_Generated/GeurtsSceneLoadingPlay";
        private static readonly string _projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static readonly string _journalPath = Path.Combine(_projectRoot, "Library/GeurtsSceneLoading/PlaySession.json");
        private static PlayPlan _plan;
        private static bool _preparing;

        /// <summary>Subscribes to the Editor Play lifecycle and restores the retained plan after reload.</summary>
        static SceneLoadingPlayMode()
        {
            EditorApplication.playModeStateChanged += StateChanged;
            EditorApplication.quitting += OnQuit;
            try
            {
                string json = SessionState.GetString(SessionKey, "");
                if (!string.IsNullOrEmpty(json))
                {
                    _plan = JsonUtility.FromJson<PlayPlan>(json);
                    ValidatePlan(_plan);
                    InstallBridge();
                }
            }
            catch (Exception error) { Report(error); }
            EditorApplication.delayCall += RecoverIfIdle;
        }

        /// <summary>Routes Play Mode transitions to the matching preparation or restoration step.</summary>
        private static void StateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) Prepare();
            else if (state == PlayModeStateChange.EnteredEditMode) Finish();
        }

        /// <summary>Captures the original Editor setup and prepares isolated copies when Play needs them.</summary>
        private static void Prepare()
        {
            if (_preparing) return;
            _preparing = true;
            try
            {
                if (_plan != null || File.Exists(_journalPath)) Finish();
                if (_plan != null || File.Exists(_journalPath)) throw new IOException("The previous Scene Loading Play session needs cleanup before another session can begin.");
                var store = new BrickSettingsStore(Path.Combine(_projectRoot, "ProjectSettings/GeurtsGameForge"));
                if (!store.Read(SceneLoadingBrick.PackageId).enabled) return;
                var settings = store.Load<SceneLoadingSettings>(SceneLoadingBrick.PackageId);
                string bootstrap = settings.bootstrapScenePath;
                if (!ValidScenePath(bootstrap) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(bootstrap))
                    throw new InvalidOperationException("Scene Loading cannot enter Play: select an existing bootstrap scene in Scene Loading settings.");

                var plan = new PlayPlan
                {
                    token = Guid.NewGuid().ToString("N"), bootstrap = bootstrap, runtimeBootstrap = bootstrap,
                    previousStartScene = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)
                };
                plan.copyRoot = CopyParent + "/" + plan.token;
                for (int index = 0; index < SceneManager.sceneCount; index++)
                {
                    Scene scene = SceneManager.GetSceneAt(index);
                    if (scene.isLoaded && EditorSceneManager.DetectCrossSceneReferences(scene))
                        throw new InvalidOperationException("Scene Loading cannot safely copy cross-scene object references in " + scene.name + ". Replace them with asset references or runtime lookup before Play.");
                    plan.scenes.Add(new SceneEntry
                    {
                        original = scene.path, runtime = scene.path, logical = scene.path,
                        loaded = scene.isLoaded, active = scene == SceneManager.GetActiveScene(), dirty = scene.isDirty,
                        rootIds = scene.isLoaded ? RootIds(scene) : Array.Empty<string>()
                    });
                }
                _plan = plan;
                SavePlan(true);
                for (int index = 0; index < plan.scenes.Count; index++)
                {
                    SceneEntry entry = plan.scenes[index];
                    if (!entry.loaded || (!entry.dirty && !string.IsNullOrEmpty(entry.original))) continue;
                    EnsureCopyFolders(plan);
                    string copy = plan.copyRoot + "/Scene-" + index + ".unity";
                    RequireSafePath(copy);
                    if (File.Exists(copy) || File.Exists(copy + ".meta")) throw new IOException("Play copy target already exists: " + copy);
                    // Persist intent before serialization. Incomplete or subsequently modified files are retained, never guessed safe.
                    var owned = new OwnedFile { path = copy };
                    plan.files.Add(owned);
                    SavePlan();
                    if (!EditorSceneManager.SaveScene(SceneManager.GetSceneAt(index), copy, true))
                        throw new IOException("Unity could not make a temporary Play copy of " + SceneManager.GetSceneAt(index).name + ". Original edits remain open.");
                    AssetDatabase.ImportAsset(copy, ImportAssetOptions.ForceSynchronousImport);
                    RequireSafePath(copy); RequireSafePath(copy + ".meta");
                    owned.hash = Hash(copy); owned.metaHash = Hash(copy + ".meta");
                    entry.runtime = copy;
                    // An untitled scene has no original asset path. Give each one its own session-scoped logical identity.
                    if (string.IsNullOrEmpty(entry.logical)) entry.logical = copy;
                    if (entry.original == bootstrap) plan.runtimeBootstrap = copy;
                    SavePlan();
                }
                AssertOriginalSetup(plan);
                var start = AssetDatabase.LoadAssetAtPath<SceneAsset>(plan.runtimeBootstrap);
                if (!start) throw new IOException("The bootstrap Play asset is unavailable.");
                InstallBridge();
                EditorSceneManager.playModeStartScene = start;
                SavePlan();
                // A later subscriber may cancel entry without EnteredEditMode; inspect again once Unity is idle.
                EditorApplication.delayCall += RecoverIfIdle;
            }
            catch (Exception error)
            {
                EditorApplication.isPlaying = false;
                Report(error);
                Finish();
            }
            finally { _preparing = false; }
        }

        /// <summary>Connects the runtime scene bridge to the current native Editor Play plan.</summary>
        private static void InstallBridge()
        {
            SceneLoadingEditorBridge.CanLoad = path => AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
            SceneLoadingEditorBridge.Load = Load;
            SceneLoadingEditorBridge.ToRuntimePath = path => _plan?.scenes.FirstOrDefault(entry => entry.logical == path)?.runtime ?? path;
            SceneLoadingEditorBridge.ToLogicalPath = path => _plan?.scenes.FirstOrDefault(entry => entry.runtime == path)?.logical ?? path;
            SceneLoadingEditorBridge.OpenDestination = OpenDestination;
            SceneLoadingEditorBridge.RestoreOpenSetup = RestoreOpenSetup;
        }

        /// <summary>Loads the selected scene through the Editor bridge and reports its progress.</summary>
        private static async Task Load(string path, Action<float> progress)
        {
            PlayPlan session = _plan;
            if (session == null || !EditorApplication.isPlaying) throw new OperationCanceledException("The Editor Play session ended.");
            var operation = EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            if (operation == null) throw new InvalidOperationException("Unity could not begin loading " + path);
            while (!operation.isDone)
            {
                if (_plan != session || !EditorApplication.isPlaying) throw new OperationCanceledException("The Editor Play session ended.");
                progress?.Invoke(operation.progress); await Task.Yield();
            }
            if (_plan != session || !EditorApplication.isPlaying) throw new OperationCanceledException("The Editor Play session ended.");
            progress?.Invoke(1f);
        }

        /// <summary>Builds the requested destination from the scenes visible in the original Editor arrangement.</summary>
        private static SceneDestination OpenDestination()
        {
            if (_plan == null) return null;
            var entries = _plan.scenes.Where(entry => entry.loaded && entry.logical != _plan.bootstrap).ToArray();
            return new SceneDestination
            {
                id = "EditorOpenScenes", scenePaths = entries.Select(entry => entry.logical).ToList(),
                mainScenePath = (entries.FirstOrDefault(entry => entry.active) ?? entries.FirstOrDefault())?.logical ?? ""
            };
        }

        /// <summary>Restores the intended Editor scene arrangement through the active Play plan.</summary>
        private static Task RestoreOpenSetup()
        {
            if (_plan == null || !EditorApplication.isPlaying) return Task.CompletedTask;
            var ordered = new List<Scene>();
            foreach (SceneEntry entry in _plan.scenes)
            {
                // Unloaded Editor entries remain metadata only. Native Edit restoration brings their
                // exact positions back; do not load their assets merely to display a Play hierarchy row.
                if (!entry.loaded && entry.logical != _plan.bootstrap) continue;
                Scene scene = SceneManager.GetSceneByPath(entry.runtime);
                if (!scene.IsValid()) throw new InvalidOperationException("Could not restore the open scene arrangement for " + entry.logical);
                ordered.Add(scene);
            }
            // Preserve the relative order of previously loaded scenes after bootstrap finishes.
            for (int index = ordered.Count - 2; index >= 0; index--)
                EditorSceneManager.MoveSceneBefore(ordered[index], ordered[index + 1]);
            if (ordered.Count > 0 && !_plan.scenes.Any(entry => entry.original == _plan.bootstrap))
                EditorSceneManager.MoveSceneAfter(SceneManager.GetSceneByPath(_plan.runtimeBootstrap), ordered[ordered.Count - 1]);
            SceneEntry active = _plan.scenes.FirstOrDefault(entry => entry.active);
            if (active != null)
            {
                Scene scene = SceneManager.GetSceneByPath(active.runtime);
                if (SceneManager.GetActiveScene() != scene && !SceneManager.SetActiveScene(scene))
                    throw new InvalidOperationException("Unity could not restore the original active scene for Play.");
            }
            return Task.CompletedTask;
        }

        /// <summary>Recovers an outstanding Editor Play plan when the Editor is idle.</summary>
        private static void RecoverIfIdle()
        {
            if (!_preparing && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling) Finish();
        }

        /// <summary>Finishes owned cleanup before the Editor quits when the Play plan can be restored.</summary>
        private static void OnQuit()
        {
            // Native Play exit restores original scene contents. Never close or save them during shutdown.
            RestoreStartScene();
            if (!EditorApplication.isPlayingOrWillChangePlaymode) Finish();
        }

        /// <summary>Completes the Play plan and releases only its owned temporary resources.</summary>
        private static void Finish()
        {
            try
            {
                if (_plan == null && File.Exists(_journalPath))
                {
                    RequireSafePath(_journalPath);
                    _plan = JsonUtility.FromJson<PlayPlan>(File.ReadAllText(_journalPath));
                }
                if (_plan == null) return;
                ValidatePlan(_plan);
                RestoreStartScene();
                ClearBridge();
                Cleanup(_plan);
                RequireSafePath(_journalPath);
                if (File.Exists(_journalPath))
                {
                    var saved = JsonUtility.FromJson<PlayPlan>(File.ReadAllText(_journalPath));
                    if (saved?.token != _plan.token) throw new IOException("Scene Loading's cleanup journal was replaced. It has been preserved.");
                    File.Delete(_journalPath);
                }
                _plan = null;
                SessionState.EraseString(SessionKey);
            }
            catch (Exception error) { Report(error); }
        }

        /// <summary>Restores the Editor's previous Play start scene.</summary>
        private static void RestoreStartScene()
        {
            if (_plan == null) return;
            // Respect an explicit change by another tool or the user while Play is active.
            if (AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == _plan.runtimeBootstrap)
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(_plan.previousStartScene) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(_plan.previousStartScene);
        }

        /// <summary>Clears the editor-provided scene bridge callbacks at the end of a plan.</summary>
        private static void ClearBridge()
        {
            SceneLoadingEditorBridge.CanLoad = null; SceneLoadingEditorBridge.Load = null;
            SceneLoadingEditorBridge.ToRuntimePath = null; SceneLoadingEditorBridge.ToLogicalPath = null;
            SceneLoadingEditorBridge.OpenDestination = null; SceneLoadingEditorBridge.RestoreOpenSetup = null;
        }

        /// <summary>Verifies the original scene arrangement and object identities before allowing Play to proceed.</summary>
        private static void AssertOriginalSetup(PlayPlan plan)
        {
            if (SceneManager.sceneCount != plan.scenes.Count) throw new InvalidOperationException("The open scene setup changed while preparing Play. Entry was cancelled.");
            for (int index = 0; index < plan.scenes.Count; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index); SceneEntry entry = plan.scenes[index];
                if (scene.path != entry.original || scene.isLoaded != entry.loaded || scene.isDirty != entry.dirty ||
                    (scene == SceneManager.GetActiveScene()) != entry.active ||
                    (scene.isLoaded && !RootIds(scene).SequenceEqual(entry.rootIds)))
                    throw new InvalidOperationException("The original scene setup changed while preparing Play. Entry was cancelled; original scenes remain open.");
            }
        }

        /// <summary>Creates the isolated plan's owned temporary scene folders and records their identities.</summary>
        private static void EnsureCopyFolders(PlayPlan plan)
        {
            string[] parts = plan.copyRoot.Split('/'); string parent = parts[0];
            for (int index = 1; index < parts.Length; index++)
            {
                string path = parent + "/" + parts[index]; RequireSafePath(path);
                if (!AssetDatabase.IsValidFolder(path))
                {
                    if (Directory.Exists(path) || File.Exists(path) || File.Exists(path + ".meta"))
                        throw new IOException("Temporary Play storage already exists outside Unity's imported folders: " + path);
                    string guid = AssetDatabase.CreateFolder(parent, parts[index]);
                    if (string.IsNullOrEmpty(guid) || AssetDatabase.GUIDToAssetPath(guid) != path)
                        throw new IOException("Could not create the exact temporary Play folder " + path);
                    plan.folders.Add(new OwnedFolder { path = path, guid = guid, metaHash = Hash(path + ".meta") });
                    SavePlan();
                }
                parent = path;
            }
        }

        /// <summary>Captures the ordered identities of the scene's original root objects.</summary>
        private static string[] RootIds(Scene scene) => scene.GetRootGameObjects()
            .Select(root => EntityId.ToULong(root.GetEntityId()).ToString("X16"))
            .ToArray();

        /// <summary>Removes verified owned scene copies and folders without deleting changed or unrelated files.</summary>
        private static void Cleanup(PlayPlan plan)
        {
            ValidatePlan(plan);
            foreach (OwnedFile file in plan.files)
            {
                RequireSafePath(file.path); RequireSafePath(file.path + ".meta");
                bool assetExists = File.Exists(file.path), metaExists = File.Exists(file.path + ".meta");
                if (!assetExists && !metaExists) continue;
                if (string.IsNullOrEmpty(file.hash) || string.IsNullOrEmpty(file.metaHash) ||
                    (assetExists && Hash(file.path) != file.hash) || (metaExists && Hash(file.path + ".meta") != file.metaHash))
                {
                    ForgeLog.Warning("Preserved a changed or incomplete temporary Play asset: " + file.path + ". Inspect it before removing it manually.", FORGE_AUDIENCE.DEVELOPER, null, "SceneLoading");
                    continue;
                }
                RequireSafePath(file.path); RequireSafePath(file.path + ".meta");
                if (assetExists && !AssetDatabase.DeleteAsset(file.path)) throw new IOException("Could not remove owned Play asset " + file.path);
                if (!assetExists && metaExists) File.Delete(file.path + ".meta");
            }
            foreach (OwnedFolder folder in plan.folders.AsEnumerable().Reverse())
            {
                RequireSafePath(folder.path); RequireSafePath(folder.path + ".meta");
                if (!Directory.Exists(folder.path)) continue;
                if (!string.IsNullOrEmpty(folder.metaHash) && File.Exists(folder.path + ".meta") &&
                    Hash(folder.path + ".meta") == folder.metaHash && AssetDatabase.AssetPathToGUID(folder.path) == folder.guid &&
                    !Directory.EnumerateFileSystemEntries(folder.path).Any())
                    if (!AssetDatabase.DeleteAsset(folder.path)) throw new IOException("Could not remove empty Play folder " + folder.path);
            }
        }

        /// <summary>Persists the active plan and its recovery state to the owned Editor journal.</summary>
        private static void SavePlan(bool create = false)
        {
            ValidatePlan(_plan); RequireSafePath(_journalPath);
            Directory.CreateDirectory(Path.GetDirectoryName(_journalPath));
            string json = JsonUtility.ToJson(_plan);
            if (!create && File.Exists(_journalPath))
            {
                var saved = JsonUtility.FromJson<PlayPlan>(File.ReadAllText(_journalPath));
                if (saved?.token != _plan.token) throw new IOException("The Play journal is no longer owned by this session.");
            }
            using (var stream = new FileStream(_journalPath, create ? FileMode.CreateNew : FileMode.Create, FileAccess.Write))
            using (var writer = new StreamWriter(stream)) writer.Write(json);
            SessionState.SetString(SessionKey, json);
        }

        /// <summary>Checks retained plan ownership, paths and required state before recovery.</summary>
        private static void ValidatePlan(PlayPlan plan)
        {
            if (plan == null || !Guid.TryParseExact(plan.token, "N", out _) || plan.copyRoot != CopyParent + "/" + plan.token ||
                plan.files == null || plan.folders == null || plan.scenes == null)
                throw new IOException("Scene Loading's Play journal is invalid; preserved for inspection.");
            foreach (OwnedFile file in plan.files)
                if (!ValidScenePath(file.path) || !file.path.StartsWith(plan.copyRoot + "/", StringComparison.Ordinal) || file.path.Substring(plan.copyRoot.Length + 1).Contains("/"))
                    throw new IOException("A cleanup target is outside the owned Play folder.");
            foreach (OwnedFolder folder in plan.folders)
                if (folder.path != "Assets/_Generated" && folder.path != CopyParent && folder.path != plan.copyRoot)
                    throw new IOException("A cleanup folder is outside the owned Play hierarchy.");
        }

        /// <summary>Checks whether a project-relative path follows the supported Unity scene path format.</summary>
        private static bool ValidScenePath(string path) => !string.IsNullOrWhiteSpace(path) &&
            (path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal)) &&
            path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) && !path.Contains("\\") &&
            !path.Split('/').Any(part => part == ".." || part == "." || part.Length == 0);

        /// <summary>Rejects unsafe paths before inspecting or removing files for the Play plan.</summary>
        private static void RequireSafePath(string path)
        {
            string absolute = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(_projectRoot, path));
            if (!absolute.StartsWith(_projectRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("Play file escaped the project.");
            for (string current = absolute; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
            {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(current); }
                catch (FileNotFoundException) { continue; }
                catch (DirectoryNotFoundException) { continue; }
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Temporary Play storage must not traverse a symbolic link or junction: " + current);
            }
        }

        /// <summary>Streams a file fingerprint for temporary Play ownership and cleanup.</summary>
        /// <param name="path">The guarded scene or sidecar path.</param>
        /// <returns>The Base64 SHA-256 fingerprint stored in the Play journal.</returns>
        private static string Hash(string path)
        {
            using var stream = File.OpenRead(path);
            using var hash = SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(stream));
        }

        /// <summary>Reports a Play preparation or recovery failure through the owner diagnostics route.</summary>
        private static void Report(Exception error)
        {
            ForgeLog.RegisterTopics("SceneLoading");
            ForgeLog.Error(error.Message, FORGE_AUDIENCE.DEVELOPER, null, "SceneLoading");
            ForgeLog.Exception(error, null, "SceneLoading");
        }

        /// <summary>Records the original Editor arrangement and the files owned by one Play session.</summary>
        [Serializable] private sealed class PlayPlan
        {
            public string token, copyRoot, bootstrap, runtimeBootstrap, previousStartScene;
            public List<SceneEntry> scenes = new List<SceneEntry>();
            public List<OwnedFile> files = new List<OwnedFile>();
            public List<OwnedFolder> folders = new List<OwnedFolder>();
        }
        /// <summary>Records an original scene and the runtime path used for its temporary copy when needed.</summary>
        [Serializable] private sealed class SceneEntry
        {
            public string original, runtime, logical;
            public bool loaded, active, dirty;
            public string[] rootIds;
        }
        /// <summary>Stores the retained path and contents of an owned file and its Unity sidecar.</summary>
        [Serializable] private sealed class OwnedFile { public string path, hash, metaHash; }
        /// <summary>Stores an owned folder's path, Unity identity and metadata digest.</summary>
        [Serializable] private sealed class OwnedFolder { public string path, guid, metaHash; }
    }
}
