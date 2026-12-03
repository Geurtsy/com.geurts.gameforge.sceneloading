// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Immutable field context for shared structural rules. Evaluation never changes authored data or starts a service.</summary>
    public sealed class SceneLoadingRuleIssue
    {
        public string Section { get; }
        public string Field { get; }
        public string Message { get; }
        /// <summary>Records a scene authoring finding attached to a specific section and field.</summary>
        /// <param name="section">The affected authoring section.</param>
        /// <param name="field">The affected field or invariant.</param>
        /// <param name="message">The actionable validation description.</param>
        internal SceneLoadingRuleIssue(string section, string field, string message) { Section = section; Field = field; Message = message; }
    }

    /// <summary>Shared read-only predicates. Runtime retains first-failure admission; Editor can collect every applicable structural finding.</summary>
    public static class SceneLoadingRules
    {
        /// <summary>Checks the supported stable action-ID syntax without renaming existing authored references.</summary>
        /// <param name="value">The SceneDestination value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>True when the supplied value meets the shared predicate; otherwise false.</returns>
        public static bool ValidActionIdentifier(SceneDestination value) => value != null && !string.IsNullOrEmpty(value.id) && Regex.IsMatch(value.id, "^[a-z0-9]+(?:_[a-z0-9]+)*$");
        /// <summary>Checks that every supplied numeric component is finite.</summary>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>True when the supplied value meets the shared predicate; otherwise false.</returns>
        public static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        /// <summary>Checks that the operation timeout is finite and lies within the supported bounded range.</summary>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>True when the supplied value meets the shared predicate; otherwise false.</returns>
        public static bool ValidTimeout(float value) => Finite(value) && value >= 0.1f && value <= 86400f;
        /// <summary>Checks that the supplied scene path is an ordinary canonical project-relative Unity scene path.</summary>
        /// <param name="path">Explicit destination or lookup path interpreted by this owner&apos;s documented asset or filesystem contract.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool CanonicalScenePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(".unity", StringComparison.Ordinal) ||
                !(path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal)))
                return false;

            int segmentStart = 0;
            for (int index = 0; index < path.Length; index++)
            {
                char character = path[index];
                if (character == '\\') return false;
                if (character != '/') continue;

                int length = index - segmentStart;
                if (length == 0 || (path[segmentStart] == '.' &&
                    (length == 1 || (length == 2 && path[segmentStart + 1] == '.'))))
                    return false;
                segmentStart = index + 1;
            }

            // The required suffix makes the final segment nonempty and rules out "." and "..".
            return true;
        }
        /// <summary>Evaluates the destination's scene paths, mode and bootstrap ownership using the shared read-only admission rules.</summary>
        /// <param name="destination">Caller-supplied SceneDestination input selecting the destination for this operation.</param>
        /// <param name="mode">Caller-supplied SCENE_LOAD_MODE input selecting the mode for this operation.</param>
        /// <param name="bootstrap">Caller-supplied string input selecting the bootstrap for this operation.</param>
        /// <param name="loadability">Caller-supplied Func&lt;string, string&gt; input selecting the loadability for this operation.</param>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public static string ValidateDestination(SceneDestination destination, SCENE_LOAD_MODE mode, string bootstrap, Func<string, string> loadability = null)
            => DestinationRules(destination, mode, bootstrap, loadability, null);
        /// <summary>Returns the owner&apos;s actionable configuration findings without repairing the inspected values.</summary>
        /// <param name="destination">Caller-supplied SceneDestination input selecting the destination for this operation.</param>
        /// <param name="mode">Caller-supplied SCENE_LOAD_MODE input selecting the mode for this operation.</param>
        /// <param name="bootstrap">Caller-supplied string input selecting the bootstrap for this operation.</param>
        /// <param name="loadability">Caller-supplied Func&lt;string, string&gt; input selecting the loadability for this operation.</param>
        /// <returns>The IReadOnlyList&lt;SceneLoadingRuleIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<SceneLoadingRuleIssue> DestinationIssues(SceneDestination destination, SCENE_LOAD_MODE mode, string bootstrap, Func<string, string> loadability = null)
        {
            var issues = new List<SceneLoadingRuleIssue>(); DestinationRules(destination, mode, bootstrap, loadability, issues); return issues.AsReadOnly();
        }
        /// <summary>Validates destination identity and scene eligibility using the supplied loadability policy.</summary>
        /// <param name="destination">The authored destination to validate.</param>
        /// <param name="mode">The intended operation mode.</param>
        /// <param name="bootstrap">The retained bootstrap scene path.</param>
        /// <param name="loadability">The optional check for each authored scene path.</param>
        /// <param name="issues">Receives all findings when supplied.</param>
        /// <returns>The first blocking reason in fail-first mode, or null when complete.</returns>
        private static string DestinationRules(SceneDestination destination, SCENE_LOAD_MODE mode, string bootstrap, Func<string, string> loadability, List<SceneLoadingRuleIssue> issues)
        {
            if (destination == null) { const string message = "Provide a destination with scene paths and one designated main scene."; Report(issues, "Scene change", "Destination", message); return message; }
            if (!Enum.IsDefined(typeof(SCENE_LOAD_MODE), mode)) { const string message = "The scene operation mode is invalid."; Report(issues, "Scene change", "Mode", message); return message; }
            var paths = destination.scenePaths ?? new List<string>();
            const string empty = "Add at least one scene to the destination.";
            if (paths.Count == 0 && mode != SCENE_LOAD_MODE.UNLOAD && Report(issues, "Scene change", "scenePaths", empty)) return empty;
            var unique = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < paths.Count; index++)
            {
                string path = paths[index];
                if (!CanonicalScenePath(path))
                {
                    const string message = "Use a canonical Assets/ or Packages/ scene asset path ending in .unity, with forward slashes and no traversal segments.";
                    if (ReportScenePath(issues, index, message)) return message; continue;
                }
                if (!unique.Add(path)) { string message = "Remove the duplicate scene path: " + path; if (ReportScenePath(issues, index, message)) return message; continue; }
                if (path == bootstrap)
                {
                    const string message = "Bootstrap is retained separately and cannot be a gameplay load/unload target.";
                    if (ReportScenePath(issues, index, message)) return message; continue;
                }
                if (mode != SCENE_LOAD_MODE.UNLOAD && loadability != null)
                {
                    string message = loadability(path); if (message != null && ReportScenePath(issues, index, message)) return message;
                }
            }
            const string main = "Select exactly one main scene from the destination's scene paths.";
            if (unique.Count > 0 && !unique.Contains(destination.mainScenePath) && Report(issues, "Scene change", "mainScenePath", main)) return main;
            return null;
        }
        /// <summary>Evaluates presentation options using the same read-only rules used by the runtime loader.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <returns>An actionable invalid-input reason, or an empty string/null for supported values as defined by this owner.</returns>
        public static string ValidatePresentation(ScenePresentationSettings settings) => PresentationRules(settings, null);
        /// <summary>Returns the owner&apos;s actionable configuration findings without repairing the inspected values.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <returns>The IReadOnlyList&lt;SceneLoadingRuleIssue&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<SceneLoadingRuleIssue> PresentationIssues(ScenePresentationSettings settings)
        {
            var issues = new List<SceneLoadingRuleIssue>(); PresentationRules(settings, issues); return issues.AsReadOnly();
        }
        /// <summary>Checks the presentation, screen and input choices for a scene operation.</summary>
        /// <param name="settings">The effective presentation settings.</param>
        /// <param name="issues">Receives all findings when supplied.</param>
        /// <returns>The first blocking reason in fail-first mode, or null when complete.</returns>
        private static string PresentationRules(ScenePresentationSettings settings, List<SceneLoadingRuleIssue> issues)
        {
            if (settings == null) { const string missing = "Presentation settings are missing."; Report(issues, "Presentation", "Settings", missing); return missing; }
            const string option = "Choose valid transition, input-blocking and loading-bar placement options.";
            if (!Enum.IsDefined(typeof(SCENE_TRANSITION), settings.transition) && Report(issues, "Transition", "transition", option)) return option;
            if (!Enum.IsDefined(typeof(SCENE_INPUT_BLOCKING), settings.inputBlocking) && Report(issues, "Gameplay input", "inputBlocking", option)) return option;
            if (!Enum.IsDefined(typeof(SCENE_LOADING_BAR_PLACEMENT), settings.loadingBarPlacement) && Report(issues, "Loading screen", "loadingBarPlacement", option)) return option;
            const string duration = "Transition duration and loading-screen delay must be finite, non-negative values.";
            if ((!Finite(settings.fadeSeconds) || settings.fadeSeconds < 0) && Report(issues, "Transition", "fadeSeconds", duration)) return duration;
            if ((!Finite(settings.loadingScreenDelaySeconds) || settings.loadingScreenDelaySeconds < 0) && Report(issues, "Loading screen", "loadingScreenDelaySeconds", duration)) return duration;
            const string transition = "Choose a custom transition asset or Resources key, or select a built-in transition.";
            if (settings.transition == SCENE_TRANSITION.CUSTOM && !settings.TransitionAsset && string.IsNullOrWhiteSpace(settings.customTransitionResource) && Report(issues, "Transition", "customTransitionResource", transition)) return transition;
            const string input = "Choose a custom input hook asset or Resources key, or another input-blocking option.";
            if (settings.inputBlocking == SCENE_INPUT_BLOCKING.CUSTOM && !settings.InputBlockerAsset && string.IsNullOrWhiteSpace(settings.customInputBlockerResource) && Report(issues, "Gameplay input", "customInputBlockerResource", input)) return input;
            return null;
        }
        /// <summary>Builds an indexed path label only when supplying a collected authoring finding.</summary>
        /// <param name="issues">The Editor's finding list, or null for fail-first validation.</param>
        /// <param name="index">The path's position in the authored destination.</param>
        /// <param name="message">The reason the path failed admission.</param>
        /// <returns>True when validation stops at the first failure.</returns>
        private static bool ReportScenePath(List<SceneLoadingRuleIssue> issues, int index, string message) =>
            issues == null || Report(issues, "Scene change", "scenePaths[" + index + "]", message);

        /// <summary>Reports a finding and signals whether the caller should return immediately.</summary>
        /// <param name="issues">The optional collection for all findings.</param>
        /// <param name="section">The affected authoring section.</param>
        /// <param name="field">The affected field.</param>
        /// <param name="message">The actionable validation explanation.</param>
        /// <returns>Whether the caller is in fail-first mode.</returns>
        private static bool Report(List<SceneLoadingRuleIssue> issues, string section, string field, string message)
        { if (issues == null) return true; issues.Add(new SceneLoadingRuleIssue(section, field, message)); return false; }
    }
}
