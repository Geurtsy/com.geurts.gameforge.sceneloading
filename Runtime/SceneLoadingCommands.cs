// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using QFSW.QC;
using UnityEngine.Scripting;

namespace Geurts.GameForge.SceneLoading
{
    /// <summary>Classified read-only state and ordinary error recovery through the existing Quantum Console.</summary>
    [Preserve]
    public static class SceneLoadingCommands
    {
        /// <summary>Reports bootstrap, active operation and recoverable failure without changing scenes.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.SceneLoading.State", "Shows bootstrap readiness and actual scene-operation state.")]
        [ForgeCommand(FORGE_AUDIENCE.PLAYER)]
        public static string State() => SceneLoadingRuntime.Describe();

        /// <summary>Retries a failed local request; shared changes require fresh authority through their network adapter.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.SceneLoading.Retry", "Retries the last failed local operation after native work has drained.")]
        [ForgeCommand(FORGE_AUDIENCE.PLAYER)]
        public static string Retry()
        {
            var host = SceneLoadingRuntime.Host;
            if (!host) return SceneLoadingRuntime.Describe();
            if (host.SharedSession) return "Shared recovery requires a fresh scene request through the game's authority adapter.";
            if (host.Service.Busy) return "Retry unavailable until native work has finished draining.";
            if (host.BootstrapReady && string.IsNullOrEmpty(host.StartupError) && !host.Service.CanRetry) return "No failed local request is available to retry.";
            Complete(host.RetryStartupOrOperation());
            return "Retry requested.";
        }

        /// <summary>Invokes the game's configured ordinary recovery destination.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        [Command("GeurtsGameForge.SceneLoading.SafeDestination", "Returns to the configured safe destination after a failed local operation.")]
        [ForgeCommand(FORGE_AUDIENCE.PLAYER)]
        public static string SafeDestination()
        {
            var service = SceneLoadingRuntime.RequireReady();
            if (SceneLoadingRuntime.Host.SharedSession) return "Shared recovery requires a safe destination request through the game's authority adapter.";
            if ((service.Failure == null && string.IsNullOrEmpty(SceneLoadingRuntime.Host.StartupError)) || service.Busy) return "Safe return is available after a failed operation has finished draining.";
            Complete(service.ReturnToSafeDestinationAsync());
            return "Safe destination requested.";
        }

        /// <summary>Reports the outcome of an asynchronous recovery command through Forge diagnostics.</summary>
        /// <param name="task">The scene recovery task to observe.</param>
        private static async void Complete(Task<SceneLoadResult> task)
        {
            try
            {
                SceneLoadResult result = await task;
                ForgeLog.CommandResponse(result.Succeeded ? "Scene operation completed." : result.Error, FORGE_AUDIENCE.PLAYER);
            }
            catch (Exception error) { ForgeLog.CommandResponse("Scene operation failed: " + error.Message, FORGE_AUDIENCE.PLAYER); }
        }
    }
}
