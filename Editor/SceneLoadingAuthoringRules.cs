// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.SceneLoading.Editor
{
    /// <summary>Read-only owner adapters shared by inspectors, setup validation and the retained draft window.</summary>
    public static class SceneLoadingAuthoringRules
    {
        /// <summary>Reads the supplied scene settings draft and reports validation issues without saving it.</summary>
        /// <param name="settings">Caller-supplied SceneLoadingSettings input selecting the settings for this operation.</param>
        /// <param name="owner">Caller-supplied string input selecting the owner for this operation.</param>
        /// <param name="build">Caller-supplied bool input selecting the build for this operation.</param>
        /// <returns>The ForgeAuthoringObjectResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringObjectResult Settings(SceneLoadingSettings settings, string owner = "Scene Loading settings", bool build = true)
            => new ForgeAuthoringObjectResult(owner, settings == null ? FORGE_AUTHORING_STATE.UNAVAILABLE : FORGE_AUTHORING_STATE.CHECKED,
                SceneLoadingSetup.ValidateIssues(settings, build), settings == null ? "Settings are missing." : "");

        /// <summary>Checks the authored scene-loading destination without loading or unloading scenes.</summary>
        /// <param name="asset">Caller-supplied SceneLoadAction input selecting the asset for this operation.</param>
        /// <param name="settings">Caller-supplied SceneLoadingSettings input selecting the settings for this operation.</param>
        /// <returns>The ForgeAuthoringObjectResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringObjectResult Action(SceneLoadAction asset, SceneLoadingSettings settings)
        {
            if (!asset) return new ForgeAuthoringObjectResult("Missing scene action", FORGE_AUTHORING_STATE.UNAVAILABLE);
            if (settings == null) return new ForgeAuthoringObjectResult(asset.name, FORGE_AUTHORING_STATE.UNAVAILABLE, detail: "Project settings could not be read.");
            var request = asset.CreateRequest(); var findings = new List<ForgeAuthoringFinding>();
            if (!SceneLoadingRules.ValidActionIdentifier(request.Destination)) findings.Add(ForgeAuthoringFinding.Detailed("Scene change", "Destination id", "Enter a destination id in lower_snake_case: lowercase letters/digits with single underscores.", ruleId: "destination_identity", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            foreach (var issue in SceneLoadingRules.DestinationIssues(request.Destination, request.Mode, settings.bootstrapScenePath,
                path => AssetDatabase.LoadAssetAtPath<SceneAsset>(path) ? null : "Scene is unavailable: " + path + ". Choose an existing scene asset."))
                findings.Add(ForgeAuthoringFinding.Detailed(issue.Section, issue.Field, issue.Message, ruleId: "destination_configuration", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            if (request.UsePresentation)
            {
                var presentation = request.Presentation ?? settings.ResolvePresentation(request.Destination?.mainScenePath);
                foreach (var finding in Presentation(presentation, "Action loading effects", "Loading effects")) findings.Add(finding);
            }
            return ForgeAuthoringObjectResult.Checked(asset, findings.Select(finding => finding.ForObject(asset, finding.Field == "Destination id" ? "_destination.id" : "")).ToArray());
        }
        /// <summary>Inspects the supplied presentation asset source using the owner rules without applying changes.</summary>
        /// <param name="asset">Caller-supplied SceneLoadingPresentationAsset input selecting the asset for this operation.</param>
        /// <returns>The ForgeAuthoringObjectResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAuthoringObjectResult PresentationAsset(SceneLoadingPresentationAsset asset) => !asset
            ? new ForgeAuthoringObjectResult("Missing presentation asset", FORGE_AUTHORING_STATE.UNAVAILABLE)
            : ForgeAuthoringObjectResult.Checked(asset, Presentation(asset.CreateSettings(), asset.name, "Presentation").ToArray());

        /// <summary>Direct template references take precedence over Resources keys; disabled loading screens do not require a screen resource.</summary>
        /// <param name="settings">Caller-supplied ScenePresentationSettings input selecting the settings for this operation.</param>
        /// <param name="owner">Caller-supplied string input selecting the owner for this operation.</param>
        /// <param name="section">Caller-supplied string input selecting the section for this operation.</param>
        /// <returns>The IReadOnlyList&lt;ForgeAuthoringFinding&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IReadOnlyList<ForgeAuthoringFinding> Presentation(ScenePresentationSettings settings, string owner, string section)
        {
            var findings = new List<ForgeAuthoringFinding>();
            foreach (var issue in SceneLoadingRules.PresentationIssues(settings))
            {
                string path = issue.Section == "Presentation" ? section : section + "/" + issue.Section;
                string message = issue.Message; if (message.Length > 0) message = char.ToLowerInvariant(message[0]) + message.Substring(1);
                findings.Add(ForgeAuthoringFinding.Detailed(path, owner + " / " + issue.Field, owner + ": " + message, ruleId: "presentation_configuration", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            }
            if (settings == null) return findings.AsReadOnly();
            if (settings.transition == SCENE_TRANSITION.CUSTOM && !settings.TransitionAsset && !string.IsNullOrWhiteSpace(settings.customTransitionResource) && !Resources.Load<SceneTransitionAsset>(settings.customTransitionResource))
                findings.Add(ForgeAuthoringFinding.Detailed(section + "/Transition", owner + " / customTransitionResource", owner + ": choose an existing Resources SceneTransitionAsset for the custom transition.", ruleId: "transition_resource", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            if (settings.loadingScreenEnabled && !settings.LoadingScreenAsset && !string.IsNullOrWhiteSpace(settings.customLoadingScreenResource) && !Resources.Load<SceneLoadingScreenAsset>(settings.customLoadingScreenResource))
                findings.Add(ForgeAuthoringFinding.Detailed(section + "/Loading screen", owner + " / customLoadingScreenResource", owner + ": choose an existing Resources SceneLoadingScreenAsset.", ruleId: "loading_screen_resource", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            if (settings.inputBlocking == SCENE_INPUT_BLOCKING.CUSTOM && !settings.InputBlockerAsset && !string.IsNullOrWhiteSpace(settings.customInputBlockerResource) && !Resources.Load<SceneInputBlockerAsset>(settings.customInputBlockerResource))
                findings.Add(ForgeAuthoringFinding.Detailed(section + "/Gameplay input", owner + " / customInputBlockerResource", owner + ": choose an existing Resources SceneInputBlockerAsset.", ruleId: "input_blocker_resource", ownerPackageId: "com.geurts.gameforge.sceneloading", remedy: "Correct the indicated source using the owner rule detail; inspection changes nothing."));
            return findings.AsReadOnly();
        }
    }
}
