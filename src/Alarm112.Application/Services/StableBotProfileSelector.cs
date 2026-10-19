using System.Text;

namespace Alarm112.Application.Services;

internal static class StableBotProfileSelector
{
    public static int GetIndex(string sessionId, int profileCount)
    {
        ArgumentNullException.ThrowIfNull(sessionId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(profileCount);

        // FNV-1a over UTF-8 keeps the assignment identical across processes and runtimes.
        var hash = 2166136261u;
        foreach (var value in Encoding.UTF8.GetBytes(sessionId))
        {
            hash ^= value;
            hash = unchecked(hash * 16777619u);
        }

        return (int)(hash % (uint)profileCount);
    }
}
