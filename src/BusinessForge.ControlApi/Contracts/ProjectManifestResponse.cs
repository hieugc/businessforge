public sealed record ProjectManifestResponse(
    string ProjectId, string SchemaVersion, Guid? RevisionId, string Digest, string CanonicalSnapshot);
