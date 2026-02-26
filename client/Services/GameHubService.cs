using Client.Models;
using Microsoft.AspNetCore.SignalR.Client;

namespace Client.Services;

public class GameHubService
{
    private HubConnection? _connection;

    public event Action<string, List<PlayerInfo>>? LobbyJoined;
    public event Action<PlayerInfo>? PlayerJoinedLobby;
    public event Action<string>? PlayerLeftLobby;
    public event Action<string, string>? ChallengeReceived;
    public event Action? ChallengeDeclined;
    public event Action<string, string, string, bool>? GameStarted;
    public event Action? OpponentShipsPlaced;
    public event Action? BothShipsPlaced;
    public event Action<int, int, string, bool, bool, string?>? ShotResult;
    public event Action<string>? ChatMessageReceived;
    public event Action<string, int>? TurnChanged;
    public event Action<bool, string?, string?, bool, int, int[][], int[][]>? ReconnectResult;
    public event Action? OpponentDisconnected;
    public event Action? OpponentReconnected;
    public event Action<string>? ShipPlacementError;
    public event Action<string>? GameTimeout;
    public event Action<Exception?>? Disconnected;
    public event Action? Reconnected;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    public async Task ConnectAsync(string serverUrl)
    {
        _connection = new HubConnectionBuilder()
            .WithUrl(serverUrl)
            .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5)])
            .Build();

        RegisterHandlers();

        _connection.Closed += ex =>
        {
            Disconnected?.Invoke(ex);
            return Task.CompletedTask;
        };

        _connection.Reconnected += _ =>
        {
            Reconnected?.Invoke();
            return Task.CompletedTask;
        };

        await _connection.StartAsync();
    }

    public async Task DisconnectAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();
    }

    public async Task JoinLobbyAsync(string playerName)
    {
        if (_connection is null) return;
        await _connection.InvokeAsync("JoinLobby", playerName);
    }

    public async Task ReconnectAsync(string playerId)
    {
        if (_connection is null) return;
        await _connection.InvokeAsync("Reconnect", playerId);
    }

    public async Task ChallengePlayerAsync(string targetPlayerId)
    {
        if (_connection is null) return;
        await _connection.InvokeAsync("ChallengePlayer", targetPlayerId);
    }

    public async Task AcceptChallengeAsync(string challengerId)
    {
        if (_connection is null) return;
        await _connection.InvokeAsync("AcceptChallenge", challengerId);
    }

    public async Task DeclineChallengeAsync(string challengerId)
    {
        if (_connection is null) return;
        await _connection.InvokeAsync("DeclineChallenge", challengerId);
    }

    public async Task PlaceShipsAsync(string playerId, IEnumerable<ShipPlacement> placements)
    {
        if (_connection is null) return;
        await _connection.InvokeAsync("PlaceShips", playerId, placements);
    }

    public async Task ShootAsync(string playerId, int row, int col)
    {
        if (_connection is null) return;
        await _connection.InvokeAsync("Shoot", playerId, row, col);
    }

    public async Task SendChatAsync(string playerId, string text)
    {
        if (_connection is null) return;
        await _connection.InvokeAsync("SendChatMessage", playerId, text);
    }

    private void RegisterHandlers()
    {
        if (_connection is null) return;

        _connection.On<string, List<PlayerInfo>>("LobbyJoined",
            (playerId, players) => LobbyJoined?.Invoke(playerId, players));

        _connection.On<PlayerInfo>("PlayerJoinedLobby",
            player => PlayerJoinedLobby?.Invoke(player));

        _connection.On<string>("PlayerLeftLobby",
            playerId => PlayerLeftLobby?.Invoke(playerId));

        _connection.On<string, string>("ChallengeReceived",
            (challengerId, challengerName) => ChallengeReceived?.Invoke(challengerId, challengerName));

        _connection.On("ChallengeDeclined",
            () => ChallengeDeclined?.Invoke());

        _connection.On<string, string, string, bool>("GameStarted",
            (gameId, playerId, opponentName, isYourTurn) =>
                GameStarted?.Invoke(gameId, playerId, opponentName, isYourTurn));

        _connection.On("OpponentShipsPlaced",
            () => OpponentShipsPlaced?.Invoke());

        _connection.On("BothShipsPlaced",
            () => BothShipsPlaced?.Invoke());

        _connection.On<int, int, string, bool, bool, string?>("ShotResult",
            (row, col, result, isYourShot, gameOver, winnerName) =>
                ShotResult?.Invoke(row, col, result, isYourShot, gameOver, winnerName));

        _connection.On<string, string, DateTime>("ChatMessageReceived",
            (senderName, text, sentAt) =>
                ChatMessageReceived?.Invoke($"[{sentAt:HH:mm}] {senderName}: {text}"));

        _connection.On<string, int>("TurnChanged",
            (playerName, secondsLeft) => TurnChanged?.Invoke(playerName, secondsLeft));

        _connection.On<bool, string?, string?, bool, int, int[][], int[][]>("ReconnectResult",
            (success, gameId, opponentName, isYourTurn, phase, yourBoard, opponentBoard) =>
                ReconnectResult?.Invoke(success, gameId, opponentName, isYourTurn, phase, yourBoard, opponentBoard));

        _connection.On("OpponentDisconnected",
            () => OpponentDisconnected?.Invoke());

        _connection.On("OpponentReconnected",
            () => OpponentReconnected?.Invoke());

        _connection.On<string>("ShipPlacementError",
            msg => ShipPlacementError?.Invoke(msg));

        _connection.On<string>("GameTimeout",
            winnerName => GameTimeout?.Invoke(winnerName));
    }
}
