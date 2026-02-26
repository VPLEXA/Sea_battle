namespace Server.Services;

public class TurnTimerService
{
    private readonly Dictionary<string, CancellationTokenSource> _timers = [];
    public const int TurnSeconds = 30;

    public void StartTimer(string gameId, Func<Task> onTick, Func<Task> onExpired)
    {
        CancelTimer(gameId);

        var cts = new CancellationTokenSource();
        _timers[gameId] = cts;

        _ = RunTimerAsync(gameId, TurnSeconds, onTick, onExpired, cts.Token);
    }

    public void CancelTimer(string gameId)
    {
        if (_timers.TryGetValue(gameId, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
            _timers.Remove(gameId);
        }
    }

    private static async Task RunTimerAsync(
        string gameId,
        int seconds,
        Func<Task> onTick,
        Func<Task> onExpired,
        CancellationToken token)
    {
        for (int remaining = seconds; remaining >= 0; remaining--)
        {
            if (token.IsCancellationRequested)
                return;

            await onTick();

            if (remaining == 0)
            {
                await onExpired();
                return;
            }

            try { await Task.Delay(1000, token); }
            catch (TaskCanceledException) { return; }
        }
    }
}
