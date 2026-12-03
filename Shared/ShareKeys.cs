using System.Security.Cryptography;
using System.Text;

namespace RogueToolbox.Sharing;

public static class ShareKeys
{
    /// <summary>
    /// Players see each other only with the same code in the same game server. Only this hash is sent, so the
    /// server learns neither.
    /// </summary>
    public static string Room(string code, string gameServer) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"roguehelper\n{code.Trim()}\n{gameServer}")));

    public const int ShortestCode = 6;

    /// <summary>
    /// A room code nobody will guess. On an open server the code is all that keeps others out of the group.
    /// Without letters and digits that are easily taken for each other.
    /// </summary>
    public static string NewCode() => RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 16);

    /// <summary>The Authorization header's value. Encoded, as headers can't carry letters such as å.</summary>
    public static string Header(string password) => "Bearer " + Convert.ToBase64String(Encoding.UTF8.GetBytes(password));

    public static bool HeaderMatches(string header, string password) => CryptographicOperations.FixedTimeEquals(
        SHA256.HashData(Encoding.UTF8.GetBytes(header)), SHA256.HashData(Encoding.UTF8.GetBytes(Header(password))));
}
