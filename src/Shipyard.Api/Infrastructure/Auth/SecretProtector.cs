using Microsoft.AspNetCore.DataProtection;

namespace Shipyard.Api.Infrastructure.Auth;

/// <summary>
/// Encrypts secrets stored in the database (Laravel: the "encrypted" cast / Crypt facade backed by APP_KEY).
/// Data Protection keys are persisted in Postgres so every instance can decrypt.
/// </summary>
public sealed class SecretProtector(IDataProtectionProvider provider)
{
    private readonly IDataProtector _webhookSecrets = provider.CreateProtector("Shipyard.Projects.WebhookSecret");

    public string ProtectWebhookSecret(string plain) => _webhookSecrets.Protect(plain);

    public string? UnprotectWebhookSecret(string? cipher) =>
        string.IsNullOrEmpty(cipher) ? null : _webhookSecrets.Unprotect(cipher);
}
