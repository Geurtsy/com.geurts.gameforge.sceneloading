// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Suspends only explicitly named gameplay maps and shares restoration ownership with God's console bridge.</summary>
    public sealed class SceneInputBlocking : ISceneInputBlocker
    {
        /// <summary>Acquires an operation-scoped map lease or project-owned hook.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public IDisposable Acquire(ScenePresentationSettings settings)
        {
            if (settings.inputBlocking == SCENE_INPUT_BLOCKING.NONE) return new ForgeRegistration(() => { });
            if (settings.inputBlocking == SCENE_INPUT_BLOCKING.CUSTOM)
            {
                var source = settings.InputBlockerAsset ? settings.InputBlockerAsset : Resources.Load<SceneInputBlockerAsset>(settings.customInputBlockerResource);
                if (!source) throw new InvalidOperationException("Custom input blocker is missing. Select a SceneInputBlockerAsset in Resources: " + settings.customInputBlockerResource);
                var instance = UnityEngine.Object.Instantiate(source);
                try
                {
                    var lease = instance.Acquire(settings);
                    if (lease == null) throw new InvalidOperationException("The custom input blocker returned no ownership token.");
                    return new ForgeRegistration(() => { try { lease.Dispose(); } finally { UnityEngine.Object.Destroy(instance); } });
                }
                catch { UnityEngine.Object.Destroy(instance); throw; }
            }
            return new MapLease(settings.gameplayActionMaps);
        }

        /// <summary>Owns one scene transition's suspension of selected gameplay input maps.</summary>
        private sealed class MapLease : IDisposable
        {
            private readonly HashSet<string> _names;
            private readonly ForgeInputSuspensionLease _lease;
            private bool _refreshing, _disposed;

            /// <summary>Starts scoped suspension and watches for newly available or re-enabled gameplay maps.</summary>
            /// <param name="names">The configured map names excluding reserved console and UI controls.</param>
            internal MapLease(IEnumerable<string> names)
            {
                _names = new HashSet<string>(names ?? Array.Empty<string>(), StringComparer.Ordinal);
                // Reserved control maps must stay usable even when a configuration accidentally lists them.
                _names.Remove("UI"); _names.Remove("Console"); _names.Remove("QuantumConsole");
                _lease = ForgeInputSuspension.Acquire(Maps());
                SceneManager.sceneLoaded += SceneLoaded;
                InputSystem.onActionChange += ActionChanged;
            }

            /// <summary>Enumerates the selected maps on the currently active PlayerInput components.</summary>
            /// <returns>The gameplay maps covered by this lease.</returns>
            private IEnumerable<InputActionMap> Maps()
            {
                foreach (var player in PlayerInput.all)
                    if (player.actions)
                        foreach (var map in player.actions.actionMaps)
                            if (_names.Contains(map.name)) yield return map;
            }

            /// <summary>Refreshes lease coverage when a scene adds input owners.</summary>
            /// <param name="scene">The scene Unity has loaded.</param>
            /// <param name="mode">The mode that loaded the scene.</param>
            private void SceneLoaded(Scene scene, LoadSceneMode mode) => Refresh();
            /// <summary>Reapplies the selected-map suspension after an input action or map is enabled.</summary>
            /// <param name="value">The Input System change source.</param>
            /// <param name="change">The reported input change.</param>
            private void ActionChanged(object value, InputActionChange change)
            {
                if (change == InputActionChange.ActionMapEnabled || change == InputActionChange.ActionEnabled) Refresh();
            }

            /// <summary>Extends suspension to discovered maps while preventing reentrant refresh.</summary>
            private void Refresh()
            {
                if (_disposed || _refreshing) return;
                _refreshing = true;
                try { _lease.Add(Maps()); _lease.Refresh(); }
                finally { _refreshing = false; }
            }

            /// <summary>Releases only this transition's input suspension and unregisters its listeners.</summary>
            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                SceneManager.sceneLoaded -= SceneLoaded;
                InputSystem.onActionChange -= ActionChanged;
                _lease.Dispose();
            }
        }
    }
}
