// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
namespace Geurts.GameForge.SceneLoading.Editor
{
    /// <summary>Installed owner automation over existing source rules and explicit authoring services.</summary>
    public sealed class SceneLoadingAutomationProvider : ForgeAutomationProvider
    {
        public override string OwnerPackageId => SceneLoadingBrick.PackageId;
        private static BrickSettingsStore Store => new BrickSettingsStore(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "ProjectSettings/GeurtsGameForge"));
        /// <summary>Reads saved configuration and source assets; does not open scenes or start scene operations.</summary>
        /// <param name="targets">Caller-supplied IEnumerable&lt;Object&gt; input selecting the targets for this operation.</param>
        /// <returns>The IEnumerable&lt;ForgeAuthoringObjectResult&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public override IEnumerable<ForgeAuthoringObjectResult> Inspect(IEnumerable<Object> targets)
        {
            var settings = Store.Load<SceneLoadingSettings>(OwnerPackageId);
            if (targets == null) yield return Owned(SceneLoadingAuthoringRules.Settings(settings));
            foreach (var value in ForgeAutomationUtility.Targets<SceneLoadAction>(targets)) yield return Owned(SceneLoadingAuthoringRules.Action(value, settings));
            foreach (var value in ForgeAutomationUtility.Targets<SceneLoadingPresentationAsset>(targets)) yield return Owned(SceneLoadingAuthoringRules.PresentationAsset(value));
        }
        /// <summary>Declares the guarded inspection and setup operations supported by Scene Loading.</summary>
        protected override IEnumerable<ForgeOperation> Actions()
        {
            yield return new ForgeOperation("save_settings", "Validate and save an explicit Scene Loading settings draft through the same owner service as the window.",
                r => { var issues = SceneLoadingSetup.ValidateIssues(r.RequirePayload<SceneLoadingSettings>(), false); return new ForgeOperationResult(OwnerPackageId, r.OperationId, issues.Any(issue => issue.Severity == FORGE_AUTHORING_SEVERITY.ERROR) ? FORGE_OPERATION_STATUS.BLOCKED : FORGE_OPERATION_STATUS.SUCCEEDED, "Settings source review only; scenes and Build Profiles are preserved.", checkedState: FORGE_VERIFICATION.NOT_APPLICABLE, findings: issues); },
                r => SaveSettings(r, r.RequirePayload<SceneLoadingSettings>()));
        }
        /// <summary>Validates the selected draft before saving, retaining the window's next-Play application boundary.</summary>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <param name="settings">Caller-supplied SceneLoadingSettings input selecting the settings for this operation.</param>
        /// <returns>The ForgeOperationResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeOperationResult SaveSettings(ForgeOperationRequest request, SceneLoadingSettings settings)
        {
            var issue = ForgeSettingsAuthoring.MutationIssue(); if (issue != null) return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.BLOCKED, issue.ToString());
            var errors = SceneLoadingSetup.Validate(settings, false);
            if (errors.Count != 0) return ForgeOperationResult.For(request, FORGE_OPERATION_STATUS.BLOCKED, string.Join("\n", errors));
            string expected = JsonUtility.ToJson(settings); Store.Save(SceneLoadingBrick.PackageId, settings);
            bool verified = JsonUtility.ToJson(Store.Load<SceneLoadingSettings>(SceneLoadingBrick.PackageId)) == expected;
            SceneLoadingAuthoringContext.SignalChanged();
            return new ForgeOperationResult(SceneLoadingBrick.PackageId, request.OperationId, verified ? FORGE_OPERATION_STATUS.SUCCEEDED : FORGE_OPERATION_STATUS.FAILED,
                "Settings saved for next Play. Open scenes and Build Profiles were preserved.", new[] { ForgeTarget.File("ProjectSettings/GeurtsGameForge/" + SceneLoadingBrick.PackageId + ".json") }, verified ? FORGE_VERIFICATION.VERIFIED : FORGE_VERIFICATION.UNKNOWN);
        }
    }
}
