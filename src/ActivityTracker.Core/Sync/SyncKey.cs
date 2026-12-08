using System.Security.Cryptography;
using System.Text;

namespace ActivityTracker.Core.Sync;

/// <summary>
/// The secret key shared by linked devices (#214, sync #49), given by a QR code or a code to copy. Only the devices
/// know it: they encrypt the data with it, and derive from it the mailbox's address (<see cref="Room"/>) and the token
/// that opens it (<see cref="Token"/>). The relay only sees those two, never the key.
/// </summary>
public sealed class SyncKey
{
    /// <summary>Starts every code, so a scanned QR code from elsewhere is recognized as not ours.</summary>
    public const string Prefix = "ATS1-";

    private SyncKey(byte[] bytes)
    {
        Bytes = bytes;
        Code = Prefix + Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Room = Hash("room");
        Token = Hash("token");
    }

    /// <summary>The 32 bytes of the AES-256 key.</summary>
    public byte[] Bytes { get; }

    /// <summary>The code shown as a QR code: <c>ATS1-</c> and the key in base64url.</summary>
    public string Code { get; }

    /// <summary>The mailbox's address on the relay: 64 hex characters.</summary>
    public string Room { get; }

    /// <summary>The token that opens the mailbox: 64 hex characters.</summary>
    public string Token { get; }

    public string Base64 => Convert.ToBase64String(Bytes);

    public static SyncKey Create() => new(RandomNumberGenerator.GetBytes(32));

    /// <summary>Reads a code (spaces and case of the prefix forgiven); null when it is not a link code.</summary>
    public static SyncKey? Parse(string? code)
    {
        var text = string.Concat((code ?? "").Where(c => !char.IsWhiteSpace(c)));
        if (!text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var b64 = text[Prefix.Length..].Replace('-', '+').Replace('_', '/');
        b64 += new string('=', (4 - b64.Length % 4) % 4);
        try
        {
            var bytes = Convert.FromBase64String(b64);
            return bytes.Length == 32 ? new SyncKey(bytes) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private string Hash(string purpose) =>
        Convert.ToHexStringLower(SHA256.HashData([.. Encoding.UTF8.GetBytes($"activity-tracker-{purpose}:"), .. Bytes]));
}
