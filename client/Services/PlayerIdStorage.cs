using System.Diagnostics;
using System.Text.Json;

namespace Client.Services;

public record SavedSession(string PlayerId, string PlayerName, int ProcessId);

public static class PlayerIdStorage
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SeaBattle", "session.json");

    public static void Save(string playerId, string playerName)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var session = new SavedSession(playerId, playerName, Environment.ProcessId);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(session));
    }

    public static SavedSession? Load()
    {
        if (!File.Exists(FilePath)) return null;
        try
        {
            var session = JsonSerializer.Deserialize<SavedSession>(File.ReadAllText(FilePath));
            if (session is null) return null;

            if (session.ProcessId != Environment.ProcessId && IsProcessRunning(session.ProcessId))
                return null;

            return session;
        }
        catch { return null; }
    }

    public static void Clear()
    {
        if (File.Exists(FilePath)) File.Delete(FilePath);
    }

    private static bool IsProcessRunning(int pid)
    {
        try { Process.GetProcessById(pid); return true; }
        catch (ArgumentException) { return false; }
    }
}
