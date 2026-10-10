// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.SceneLoading;
namespace Geurts.GameForge.Examples
{
    /// <summary>Loads a configured gameplay destination through the existing service while retaining bootstrap ownership.</summary>
    public static class GameDestinationFlow
    {
        /// <summary>Observes this attempt, waits for engine cleanup and returns the actual success or failure.</summary>
        /// <param name="service">Ready SceneLoadingRuntime.Service, supplied after bootstrap startup.</param>
        /// <param name="destinationId">Authored lower_snake_case destination ID.</param>
        /// <param name="progress">Caller-owned loading status; it must not throw or start another scene request.</param>
        /// <param name="cancellation">Cancels through Scene Loading; native operations still have to drain.</param>
        /// <returns>The structured operation result; a failure must remain visible even without Diagnostics.</returns>
        public static async Task<SceneLoadResult> EnterAsync(SceneLoadingService service, string destinationId,
            Action<SceneLoadProgress> progress, CancellationToken cancellation = default)
        {
            if (service == null) throw new InvalidOperationException("Enable Scene Loading and complete bootstrap startup first.");
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            service.ProgressChanged += progress;
            try
            {
                var result = await service.LoadDestinationAsync(destinationId, cancellation);
                await service.WhenIdle;
                return result;
            }
            finally { service.ProgressChanged -= progress; }
        }
    }
}
