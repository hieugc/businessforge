using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using BusinessForge.Application.Abstractions.Git;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace BusinessForge.ControlApi.GitHub;

public sealed record GitHubAppOptions(string? AppId, string? PrivateKeyPem, long? DefaultInstallationId)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(AppId) && !string.IsNullOrWhiteSpace(PrivateKeyPem);

    public static GitHubAppOptions FromConfiguration(IConfiguration configuration)
    {
        var appId = FirstNonEmpty(configuration["GitHubApp:AppId"], configuration["GitHubAppId"]);
        var pem = FirstNonEmpty(configuration["GitHubApp:PrivateKeyPem"], configuration["GitHubAppPrivateKeyPem"]);
        if (string.IsNullOrWhiteSpace(pem))
        {
            var keyPath = FirstNonEmpty(configuration["GitHubApp:PrivateKeyPath"], configuration["GitHubAppPrivateKeyPath"]);
            if (!string.IsNullOrWhiteSpace(keyPath) && File.Exists(keyPath))
                pem = File.ReadAllText(keyPath);
        }
        var installRaw = FirstNonEmpty(configuration["GitHubApp:InstallationId"], configuration["GitHubInstallId"]);
        long? installId = long.TryParse(installRaw, out var parsed) && parsed > 0 ? parsed : null;
        return new GitHubAppOptions(appId, pem, installId);
    }

    private static string? FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}

public sealed class GitHubAppHttpClient : IGitHubInstallationClient, IGitHubRepositoryClient
{
    private readonly HttpClient _http;
    private readonly GitHubAppOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<GitHubAppHttpClient> _logger;

    public GitHubAppHttpClient(
        HttpClient http,
        GitHubAppOptions options,
        ILogger<GitHubAppHttpClient> logger,
        TimeProvider? timeProvider = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<GitHubInstallationInfo> VerifyInstallationAsync(
        long installationId, string secretReference, CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
            return new GitHubInstallationInfo(GitHubClientOutcome.NotConfigured);

        using var req = CreateAppRequest(HttpMethod.Get, $"https://api.github.com/app/installations/{installationId}");
        using var resp = await _http.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode)
            return new GitHubInstallationInfo(MapStatus(resp.StatusCode));

        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var account = doc.RootElement.TryGetProperty("account", out var acc) && acc.TryGetProperty("login", out var login)
            ? login.GetString()
            : null;
        var repoIds = await FetchInstallationRepoIdsAsync(installationId, cancellationToken);
        return new GitHubInstallationInfo(GitHubClientOutcome.Ok, account, repoIds);
    }

    public async Task<GitHubMintedToken> MintInstallationTokenAsync(
        long installationId, long repositoryId, RepositoryContentsPermission permission,
        string secretReference, CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
            return new GitHubMintedToken(GitHubClientOutcome.NotConfigured);

        using var req = CreateAppRequest(HttpMethod.Post, $"https://api.github.com/app/installations/{installationId}/access_tokens");
        var permValue = permission == RepositoryContentsPermission.Write ? "write" : "read";
        req.Content = JsonContent.Create(new
        {
            repository_ids = new[] { repositoryId },
            permissions = new { contents = permValue }
        });

        using var resp = await _http.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogWarning("GitHub App token mint failed with HTTP {StatusCode} for installation {InstallationId}",
                (int)resp.StatusCode, installationId);
            return new GitHubMintedToken(MapStatus(resp.StatusCode));
        }

        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var token = doc.RootElement.GetProperty("token").GetString();
        var expiresAt = doc.RootElement.GetProperty("expires_at").GetDateTimeOffset();
        return string.IsNullOrWhiteSpace(token)
            ? new GitHubMintedToken(GitHubClientOutcome.Unavailable)
            : new GitHubMintedToken(GitHubClientOutcome.Ok, token, expiresAt);
    }

    public async Task<GitHubRepositoryDescriptor?> ResolveRepositoryAsync(long repositoryId, CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured || !_options.DefaultInstallationId.HasValue)
            return null;

        var token = await MintAnyInstallationTokenAsync(_options.DefaultInstallationId.Value, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
            return null;

        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repositories/{repositoryId}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.UserAgent.ParseAdd("BusinessForge-ControlApi");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await _http.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode)
            return null;

        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var root = doc.RootElement;
        var fullName = root.GetProperty("full_name").GetString() ?? repositoryId.ToString();
        var cloneUrl = root.GetProperty("clone_url").GetString()!;
        var defaultBranch = root.TryGetProperty("default_branch", out var b) ? b.GetString() ?? "main" : "main";
        return new GitHubRepositoryDescriptor(repositoryId, fullName, new Uri(cloneUrl), defaultBranch, true);
    }

    private async Task<HashSet<long>?> FetchInstallationRepoIdsAsync(long installationId, CancellationToken cancellationToken)
    {
        var token = await MintAnyInstallationTokenAsync(installationId, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
            return null;

        using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/installation/repositories?per_page=100");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.UserAgent.ParseAdd("BusinessForge-ControlApi");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await _http.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode)
            return null;

        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var ids = new HashSet<long>();
        if (doc.RootElement.TryGetProperty("repositories", out var repos))
        {
            foreach (var repo in repos.EnumerateArray())
                if (repo.TryGetProperty("id", out var idEl) && idEl.TryGetInt64(out var id))
                    ids.Add(id);
        }
        return ids;
    }

    private async Task<string?> MintAnyInstallationTokenAsync(long installationId, CancellationToken cancellationToken)
    {
        using var req = CreateAppRequest(HttpMethod.Post, $"https://api.github.com/app/installations/{installationId}/access_tokens");
        req.Content = JsonContent.Create(new { });
        using var resp = await _http.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode)
            return null;

        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return doc.RootElement.TryGetProperty("token", out var tok) ? tok.GetString() : null;
    }

    private HttpRequestMessage CreateAppRequest(HttpMethod method, string url)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateAppJwt());
        req.Headers.UserAgent.ParseAdd("BusinessForge-ControlApi");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        return req;
    }

    internal string CreateAppJwt()
    {
        if (!_options.IsConfigured)
            throw new InvalidOperationException("GitHub App credentials are not configured.");

        using var rsa = RSA.Create();
        rsa.ImportFromPem(_options.PrivateKeyPem!);
        var credentials = new SigningCredentials(new RsaSecurityKey(rsa.ExportParameters(true)), SecurityAlgorithms.RsaSha256);
        var now = _timeProvider.GetUtcNow();
        var token = new JwtSecurityToken(
            issuer: _options.AppId,
            claims: [new Claim(JwtRegisteredClaimNames.Iat, now.AddSeconds(-60).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)],
            notBefore: now.AddSeconds(-60).UtcDateTime,
            expires: now.AddMinutes(9).UtcDateTime,
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static GitHubClientOutcome MapStatus(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.NotFound => GitHubClientOutcome.InstallationRevoked,
        HttpStatusCode.Forbidden or HttpStatusCode.UnprocessableEntity => GitHubClientOutcome.RepositoryNotGranted,
        HttpStatusCode.TooManyRequests => GitHubClientOutcome.RateLimited,
        _ => GitHubClientOutcome.Unavailable
    };
}
