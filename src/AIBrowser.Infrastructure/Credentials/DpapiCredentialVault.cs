using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AIBrowser.Core.Interfaces;
using AIBrowser.Shared.Constants;

namespace AIBrowser.Infrastructure.Credentials;

/// <summary>
/// Stores sensitive credentials (API keys) encrypted using Windows DPAPI (CurrentUser scope).
/// Never stores plaintext secrets in SQLite or logs.
/// </summary>
public sealed class DpapiCredentialVault : ICredentialVault
{
    private readonly string _vaultFilePath;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public DpapiCredentialVault(string? vaultFilePath = null)
    {
        _vaultFilePath = vaultFilePath ?? AppConstants.CredentialsFilePath;
    }

    public async Task SetSecretAsync(string key, string secret, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        await _lock.WaitAsync(ct);
        try
        {
            var dict = await LoadVaultInternalAsync(ct);
            if (string.IsNullOrEmpty(secret))
                dict.Remove(key);
            else
                dict[key] = secret;

            await SaveVaultInternalAsync(dict, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<string?> GetSecretAsync(string key, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;

        await _lock.WaitAsync(ct);
        try
        {
            var dict = await LoadVaultInternalAsync(ct);
            return dict.TryGetValue(key, out var val) ? val : null;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task DeleteSecretAsync(string key, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var dict = await LoadVaultInternalAsync(ct);
            if (dict.Remove(key))
                await SaveVaultInternalAsync(dict, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<bool> HasSecretAsync(string key, CancellationToken ct = default)
    {
        var secret = await GetSecretAsync(key, ct);
        return !string.IsNullOrWhiteSpace(secret);
    }

    private async Task<Dictionary<string, string>> LoadVaultInternalAsync(CancellationToken ct)
    {
        if (!File.Exists(_vaultFilePath))
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            byte[] encrypted = await File.ReadAllBytesAsync(_vaultFilePath, ct);
            byte[] decrypted = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            string json = Encoding.UTF8.GetString(decrypted);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                   ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private async Task SaveVaultInternalAsync(Dictionary<string, string> dict, CancellationToken ct)
    {
        string? dir = Path.GetDirectoryName(_vaultFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(dict);
        byte[] plain = Encoding.UTF8.GetBytes(json);
        byte[] encrypted = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
        await File.WriteAllBytesAsync(_vaultFilePath, encrypted, ct);
    }
}
