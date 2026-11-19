using BusinessForge.ControlApi.Auth.Models;
using Microsoft.Extensions.Configuration;

namespace BusinessForge.ControlApi.Auth.Configuration
{
    /// <summary>
    /// Represents the configuration section that provides credentials for the initial bootstrap admin user.
    /// </summary>
    public class BootstrapAdminOptions
    {
        /// <summary>
        /// Username for the bootstrap admin.
        /// </summary>
        public string? Username { get; set; }

        /// <summary>
        /// Password for the bootstrap admin.
        /// </summary>
        public string? Password { get; set; }

        /// <summary>
        /// Name of the workspace to be created for the bootstrap admin.
        /// </summary>
        public string? WorkspaceName { get; set; }

        /// <summary>
        /// Optional: explicit workspace ID (Guid) for the bootstrap admin.
        /// If not provided, a workspace will be created automatically.
        /// </summary>
        public string? WorkspaceId { get; set; }

        /// <summary>
        /// Whether to automatically create a workspace if one doesn't already exist.
        /// Set to false if workspace should be pre-existing.
        /// </summary>
        public bool AutoCreateWorkspace { get; set; } = true;
    }
}
