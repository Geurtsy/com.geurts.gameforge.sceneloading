// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Geurts.GameForge.SceneLoading.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.SceneLoading.Tests
{
    /// <summary>Exercises real asset ownership and recovery guards without entering Play or replacing the user's scene setup.</summary>
    public sealed class SceneLoadingPlayModeTests
    {
        private const string CopyParent = "Assets/_Generated/GeurtsSceneLoadingPlay";
        private static readonly Type _handler = typeof(SceneLoadingWindow).Assembly.GetType("Geurts.GameForge.SceneLoading.Editor.SceneLoadingPlayMode", true);
        private readonly List<string> _assets = new List<string>();
        private readonly List<(string path, string guid)> _folders = new List<(string, string)>();
        private string _root;
        private object _plan;
        private SceneAsset _previousStart;
        private object _previousPlan;
        private string[] _originalScenes;
        private string _link;

        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp]
        public void SetUp()
        {
            Assert.That(EditorApplication.isPlayingOrWillChangePlaymode, Is.False, "These ownership checks run only in Edit Mode.");
            _previousPlan = _handler.GetField("_plan", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            Assert.That(_previousPlan, Is.Null, "Do not interfere with a pending user Play session or cleanup recovery.");
            _previousStart = EditorSceneManager.playModeStartScene;
            _originalScenes = SceneSnapshot();
            string token = Guid.NewGuid().ToString("N");
            _root = CopyParent + "/" + token;
            _plan = New("PlayPlan");
            Set(_plan, "token", token);
            Set(_plan, "copyRoot", _root);
            Set(_plan, "bootstrap", "Assets/Bootstrap.unity");
            Set(_plan, "runtimeBootstrap", "Assets/Bootstrap.unity");
            Set(_plan, "previousStartScene", "");
        }

        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown]
        public void TearDown()
        {
            _handler.GetField("_plan", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, _previousPlan);
            EditorSceneManager.playModeStartScene = _previousStart;
            // Remove only fixture-created paths. Never recursively delete a generated hierarchy.
            if (!string.IsNullOrEmpty(_link) && Directory.Exists(_link)) Directory.Delete(_link);
            _link = null;
            foreach (string asset in _assets.AsEnumerable().Reverse())
            {
                Assert.That(asset.StartsWith(_root + "/", StringComparison.Ordinal), Is.True);
                Invoke("RequireSafePath", asset);
                if (File.Exists(asset)) AssetDatabase.DeleteAsset(asset);
                if (File.Exists(asset + ".meta")) File.Delete(asset + ".meta");
            }
            foreach (var folder in _folders.AsEnumerable().Reverse())
            {
                Invoke("RequireSafePath", folder.path);
                if (Directory.Exists(folder.path) && !Directory.EnumerateFileSystemEntries(folder.path).Any()
                    && AssetDatabase.AssetPathToGUID(folder.path) == folder.guid)
                    AssetDatabase.DeleteAsset(folder.path);
            }
            _assets.Clear(); _folders.Clear();
            Assert.That(SceneSnapshot(), Is.EqualTo(_originalScenes), "Tests must preserve the user's original scene paths, order, active state, dirty state and root identities.");
        }

        /// <summary>Asserts scene Paths Are Canonical Asset Paths using isolated fixture state.</summary>
        /// <param name="path">Explicit destination or lookup path interpreted by this owner&apos;s documented asset or filesystem contract.</param>
        /// <param name="accepted">Caller-supplied bool input selecting the accepted for this operation.</param>
        [TestCase("Assets/Scenes/Gameplay.unity", true)]
        [TestCase("Packages/com.example.scenes/Scene.unity", true)]
        [TestCase("Assets/Scene With Spaces.unity", true)]
        [TestCase("Assets/../Outside.unity", false)]
        [TestCase("Assets/./Scene.unity", false)]
        [TestCase("Assets//Scene.unity", false)]
        [TestCase("Assets\\Scene.unity", false)]
        [TestCase("/Assets/Scene.unity", false)]
        [TestCase("Assets/Scene.unity/", false)]
        [TestCase("Assets/Scene.prefab", false)]
        [TestCase(null, false)]
        public void ScenePathsAreCanonicalAssetPaths(string path, bool accepted)
        {
            Assert.That((bool)Invoke("ValidScenePath", path), Is.EqualTo(accepted));
        }

        /// <summary>Asserts storage Cannot Escape The Project Through Traversal Or Prefix Similarity using isolated fixture state.</summary>
        /// <param name="target">Caller-supplied string input selecting the target for this operation.</param>
        [TestCase("parent")]
        [TestCase("sibling")]
        [TestCase("root")]
        public void StorageCannotEscapeTheProjectThroughTraversalOrPrefixSimilarity(string target)
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string path = target == "parent" ? Path.Combine(project, "../PlaySession.json")
                : target == "sibling" ? project + "-Sibling/PlaySession.json" : project;
            Assert.Throws<IOException>(() => Invoke("RequireSafePath", path));
        }

        /// <summary>Asserts missing Storage Inside The Project Is Allowed Without Creating It using isolated fixture state.</summary>
        [Test]
        public void MissingStorageInsideTheProjectIsAllowedWithoutCreatingIt()
        {
            string path = _root + "/Uncreated/Scene.unity";
            Assert.DoesNotThrow(() => Invoke("RequireSafePath", path));
            Assert.That(Directory.Exists(_root), Is.False);
        }

        /// <summary>Asserts altered Cleanup Targets Are Rejected Before An Owned Asset Is Deleted using isolated fixture state.</summary>
        /// <param name="invalid">Caller-supplied string input selecting the invalid for this operation.</param>
        [TestCase("outside")]
        [TestCase("nested")]
        [TestCase("traversal")]
        public void AlteredCleanupTargetsAreRejectedBeforeAnOwnedAssetIsDeleted(string invalid)
        {
            string asset = CreateScene("Owned");
            AddFile(asset);
            object rogue = New("OwnedFile");
            Set(rogue, "path", invalid == "outside" ? "Assets/Unrelated.unity"
                : invalid == "nested" ? _root + "/Nested/Unrelated.unity" : _root + "/../Unrelated.unity");
            List(_plan, "files").Add(rogue);

            Assert.Throws<IOException>(() => Invoke("Cleanup", _plan));

            Assert.That(File.Exists(asset), Is.True, "The complete journal must validate before any file deletion begins.");
        }

        /// <summary>Asserts unchanged Owned Assets And Empty Owned Folders Are Removed Idempotently using isolated fixture state.</summary>
        [Test]
        public void UnchangedOwnedAssetsAndEmptyOwnedFoldersAreRemovedIdempotently()
        {
            string asset = CreateScene("Owned");
            AddFile(asset);
            AddRootFolder();

            Invoke("Cleanup", _plan);
            Invoke("Cleanup", _plan);

            Assert.That(File.Exists(asset), Is.False);
            Assert.That(File.Exists(asset + ".meta"), Is.False);
            Assert.That(Directory.Exists(_root), Is.False);
        }

        /// <summary>Asserts serialized Recovery Plan Retains Exact Ownership For Cleanup After Reload using isolated fixture state.</summary>
        [Test]
        public void SerializedRecoveryPlanRetainsExactOwnershipForCleanupAfterReload()
        {
            string asset = CreateScene("Owned");
            AddFile(asset); AddRootFolder();
            string json = JsonUtility.ToJson(_plan);
            object recovered = JsonUtility.FromJson(json, _plan.GetType());

            Invoke("Cleanup", recovered);

            Assert.That(File.Exists(asset), Is.False);
            Assert.That(File.Exists(asset + ".meta"), Is.False);
            Assert.That(Directory.Exists(_root), Is.False, "Recovery must retain folder GUID and metadata ownership across serialization.");
        }

        /// <summary>Asserts mismatched Or Incomplete Play Ownership Preserves Assets For Manual Inspection using isolated fixture state.</summary>
        /// <param name="change">Caller-supplied string input selecting the change for this operation.</param>
        [TestCase("asset-hash")]
        [TestCase("metadata")]
        [TestCase("incomplete")]
        public void MismatchedOrIncompletePlayOwnershipPreservesAssetsForManualInspection(string change)
        {
            string asset = CreateScene("Owned");
            object owned = AddFile(asset);
            if (change == "asset-hash")
            {
                // A stale ownership record must not authorize deletion of the current asset.
                // Exercise that boundary without authoring or replacing any open Unity scene.
                Set(owned, "hash", Convert.ToBase64String(new byte[32]));
            }
            else if (change == "metadata")
            {
                AssetImporter importer = AssetImporter.GetAtPath(asset);
                importer.userData = "User changed this Play copy";
                importer.SaveAndReimport();
            }
            else Set(owned, "hash", "");
            string bytes = Hash(asset), meta = Hash(asset + ".meta");

            Invoke("Cleanup", _plan);

            Assert.That(Hash(asset), Is.EqualTo(bytes));
            Assert.That(Hash(asset + ".meta"), Is.EqualTo(meta));
        }

        /// <summary>Asserts unknown Content Prevents Owned Folder Removal using isolated fixture state.</summary>
        [Test]
        public void UnknownContentPreventsOwnedFolderRemoval()
        {
            string asset = CreateScene("Owned");
            AddFile(asset); AddRootFolder();
            string unknown = _root + "/Keep.txt";
            _assets.Add(unknown);
            File.WriteAllText(unknown, "User-created content in the generated folder.");
            AssetDatabase.ImportAsset(unknown, ImportAssetOptions.ForceSynchronousImport);
            string before = Hash(unknown);

            Invoke("Cleanup", _plan);

            Assert.That(File.Exists(asset), Is.False);
            Assert.That(Directory.Exists(_root), Is.True);
            Assert.That(Hash(unknown), Is.EqualTo(before));
        }

        /// <summary>Asserts changed Folder Identity Prevents Its Removal using isolated fixture state.</summary>
        [Test]
        public void ChangedFolderIdentityPreventsItsRemoval()
        {
            EnsureRoot();
            object folder = AddRootFolder();
            Set(folder, "guid", Guid.NewGuid().ToString("N"));

            Invoke("Cleanup", _plan);

            Assert.That(Directory.Exists(_root), Is.True, "A path alone is not folder ownership.");
        }

        /// <summary>Asserts changed Folder Metadata Prevents Its Removal using isolated fixture state.</summary>
        [Test]
        public void ChangedFolderMetadataPreventsItsRemoval()
        {
            EnsureRoot(); AddRootFolder();
            AssetImporter importer = AssetImporter.GetAtPath(_root);
            importer.userData = "Preserve my folder metadata";
            importer.SaveAndReimport();
            string before = Hash(_root + ".meta");

            Invoke("Cleanup", _plan);

            Assert.That(Directory.Exists(_root), Is.True, "An unchanged GUID does not authorize deleting changed folder metadata.");
            Assert.That(Hash(_root + ".meta"), Is.EqualTo(before));
        }

        /// <summary>Asserts start Scene Recovery Restores Only The Setting Still Owned By The Session using isolated fixture state.</summary>
        /// <param name="anotherToolChangedIt">Caller-supplied bool input selecting the another tool changed it for this operation.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void StartSceneRecoveryRestoresOnlyTheSettingStillOwnedByTheSession(bool anotherToolChangedIt)
        {
            string previous = CreateScene("Previous"), owned = CreateScene("OwnedBootstrap"), other = CreateScene("OtherTool");
            Set(_plan, "previousStartScene", previous);
            Set(_plan, "runtimeBootstrap", owned);
            _handler.GetField("_plan", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, _plan);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(anotherToolChangedIt ? other : owned);

            Invoke("RestoreStartScene");

            Assert.That(AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene), Is.EqualTo(anotherToolChangedIt ? other : previous));
        }

        /// <summary>Asserts start Scene Recovery Restores An Originally Unset Override using isolated fixture state.</summary>
        [Test]
        public void StartSceneRecoveryRestoresAnOriginallyUnsetOverride()
        {
            string owned = CreateScene("OwnedBootstrap");
            Set(_plan, "runtimeBootstrap", owned);
            _handler.GetField("_plan", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, _plan);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(owned);

            Invoke("RestoreStartScene");

            Assert.That(EditorSceneManager.playModeStartScene, Is.Null);
        }

        /// <summary>Asserts a Linked Storage Parent Is Rejected Without Inspecting Its Target using isolated fixture state.</summary>
        [Test]
        public void ALinkedStorageParentIsRejectedWithoutInspectingItsTarget()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) Assert.Ignore("This native symbolic-link fixture targets Windows.");
            EnsureRoot();
            string target = Path.GetFullPath(_root);
            _link = Path.Combine(target, "LinkedParent");
            if (!CreateSymbolicLink(_link, target, 3))
                Assert.Ignore("Windows symbolic-link creation is unavailable (error " + Marshal.GetLastWin32Error() + "). This is skipped coverage.");

            Assert.Throws<IOException>(() => Invoke("RequireSafePath", Path.Combine(_link, "Uncreated/Scene.unity")));
        }

        /// <summary>Creates and saves a scene inside the disposable Play Mode fixture.</summary>
        private string CreateScene(string name)
        {
            EnsureRoot();
            string path = _root + "/" + name + ".unity";
            _assets.Add(path);
            // Use the same supported copy operation as Play preparation. This works even
            // with an untitled scene open and preserves its path, dirty state and contents.
            Scene original = SceneManager.GetActiveScene();
            Assert.That(original.IsValid() && original.isLoaded, Is.True);
            Assert.That(EditorSceneManager.SaveScene(original, path, true), Is.True);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return path;
        }

        /// <summary>Creates the fixture-owned parent folders used for temporary scene copies.</summary>
        private void EnsureRoot()
        {
            string parent = "Assets";
            foreach (string part in _root.Split('/').Skip(1))
            {
                string path = parent + "/" + part;
                Invoke("RequireSafePath", path);
                if (!AssetDatabase.IsValidFolder(path))
                {
                    Assert.That(Directory.Exists(path) || File.Exists(path), Is.False, "A fixture must not take ownership of existing unimported content.");
                    string guid = AssetDatabase.CreateFolder(parent, part);
                    Assert.That(AssetDatabase.GUIDToAssetPath(guid), Is.EqualTo(path));
                    _folders.Add((path, guid));
                }
                parent = path;
            }
        }

        /// <summary>Records the path and current ownership evidence for one test file.</summary>
        private object AddFile(string path)
        {
            object file = New("OwnedFile");
            Set(file, "path", path); Set(file, "hash", Hash(path)); Set(file, "metaHash", Hash(path + ".meta"));
            List(_plan, "files").Add(file);
            return file;
        }

        /// <summary>Records the fixture folder and serializes the ownership needed by cleanup.</summary>
        private object AddRootFolder()
        {
            object folder = New("OwnedFolder");
            Set(folder, "path", _root); Set(folder, "guid", AssetDatabase.AssetPathToGUID(_root));
            // The owner stores this alongside GUID so edits to metadata are preserved too.
            FieldInfo metadata = folder.GetType().GetField("metaHash");
            if (metadata != null) metadata.SetValue(folder, Hash(_root + ".meta"));
            List(_plan, "folders").Add(folder);
            return folder;
        }

        /// <summary>Creates one private Play plan record for the authoring fixture.</summary>
        private static object New(string name) => Activator.CreateInstance(_handler.GetNestedType(name, BindingFlags.NonPublic), true);
        /// <summary>Assigns one field on the reflected test plan record.</summary>
        private static void Set(object value, string name, object fieldValue) => value.GetType().GetField(name).SetValue(value, fieldValue);
        /// <summary>Returns the mutable list field used to prepare fixture ownership evidence.</summary>
        private static IList List(object value, string name) => (IList)value.GetType().GetField(name).GetValue(value);

        /// <summary>Invokes the selected Play plan method and exposes its underlying fixture error.</summary>
        private static object Invoke(string name, params object[] arguments)
        {
            try { return _handler.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, arguments); }
            catch (TargetInvocationException error) when (error.InnerException != null)
            { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
        }

        /// <summary>Computes a file digest for before-and-after ownership checks.</summary>
        private static string Hash(string path)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        /// <summary>Captures the current Editor scene arrangement for preservation comparisons.</summary>
        private static string[] SceneSnapshot()
        {
            return Enumerable.Range(0, SceneManager.sceneCount).Select(index =>
            {
                Scene scene = SceneManager.GetSceneAt(index);
                return scene.handle + ":" + scene.path + ":" + scene.isLoaded + ":" + scene.isDirty + ":" + (scene == SceneManager.GetActiveScene()) + ":" +
                    (scene.isLoaded ? string.Join(",", scene.GetRootGameObjects().Select(root => EntityId.ToULong(root.GetEntityId()).ToString("X16"))) : "");
            }).ToArray();
        }

        /// <summary>Creates a Windows symbolic link for testing path-boundary rejection.</summary>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateSymbolicLinkW")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool CreateSymbolicLink(string link, string target, int flags);
    }
}
