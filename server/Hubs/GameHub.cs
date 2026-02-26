using Microsoft.AspNetCore.SignalR;
using Server.Models;
using Server.Services;

namespace Server.Hubs;

public class GameHub(LobbyService lobby, GameService gameService, TurnTimerService timerService)
    : Hub
{
    private const string LobbyGroup = "Lobby";

    public override async Task OnConnectedAsync()
    {
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var player = lobby.GetByConnectionId(Context.ConnectionId);
        if (player is null)
        {
            await base.OnDisconnectedAsync(exception);
            return;
        }

        lobby.MarkDisconnected(player.Id);

        var game = gameService.GetGameByPlayer(player.Id);
        if (game is not null)
        {
            var opponent = game.GetOpponent(player.Id);
            if (opponent.IsConnected)
                await Clients.Client(opponent.ConnectionId!).SendAsync("OpponentDisconnected");
        }
        else
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, LobbyGroup);
            await Clients.Group(LobbyGroup).SendAsync("PlayerLeftLobby", player.Id);
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinLobby(string playerName)
    {
        var player = lobby.AddPlayer(Context.ConnectionId, playerName);

        await Groups.AddToGroupAsync(Context.ConnectionId, LobbyGroup);

        var others = lobby.GetAllPlayers()
            .Where(p => p.Id != player.Id && p.IsConnected)
            .Select(p => new PlayerInfoDto(p.Id, p.Name))
            .ToList();

        await Clients.Caller.SendAsync("LobbyJoined", player.Id, others);

        await Clients.GroupExcept(LobbyGroup, Context.ConnectionId)
            .SendAsync("PlayerJoinedLobby", new PlayerInfoDto(player.Id, player.Name));
    }

    public async Task Reconnect(string playerId)
    {
        var player = lobby.GetById(playerId);
        if (player is null)
        {
            await Clients.Caller.SendAsync("ReconnectResult",
                false, null, null, false, (int)GamePhase.PlacingShips, Array.Empty<int[]>(), Array.Empty<int[]>());
            return;
        }

        lobby.TryUpdateConnection(playerId, Context.ConnectionId);

        var game = gameService.GetGameByPlayer(playerId);
        if (game is null)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, LobbyGroup);

            var others = lobby.GetAllPlayers()
                .Where(p => p.Id != playerId && p.IsConnected)
                .Select(p => new PlayerInfoDto(p.Id, p.Name))
                .ToList();

            await Clients.Caller.SendAsync("LobbyJoined", playerId, others);
            return;
        }

        var gameGroup = GetGameGroup(game.Id);
        await Groups.AddToGroupAsync(Context.ConnectionId, gameGroup);

        var opponent = game.GetOpponent(playerId);
        if (opponent.IsConnected)
            await Clients.Client(opponent.ConnectionId!).SendAsync("OpponentReconnected");

        var yourBoard = BoardToArray(game.GetPlayer(playerId).Board.GetGrid(), showShips: true);
        var opponentBoard = BoardToArray(game.GetOpponent(playerId).Board.GetGrid(), showShips: false);

        await Clients.Caller.SendAsync("ReconnectResult",
            true,
            game.Id,
            opponent.Name,
            game.CurrentTurnPlayerId == playerId,
            (int)game.Phase,
            yourBoard,
            opponentBoard);
    }

    public async Task ChallengePlayer(string targetPlayerId)
    {
        var challenger = lobby.GetByConnectionId(Context.ConnectionId);
        if (challenger is null) return;

        var target = lobby.GetById(targetPlayerId);
        if (target is null || !target.IsConnected) return;

        await Clients.Client(target.ConnectionId!)
            .SendAsync("ChallengeReceived", challenger.Id, challenger.Name);
    }

    public async Task AcceptChallenge(string challengerId)
    {
        var acceptor = lobby.GetByConnectionId(Context.ConnectionId);
        if (acceptor is null) return;

        var challenger = lobby.GetById(challengerId);
        if (challenger is null || !challenger.IsConnected) return;

        var game = gameService.CreateGame(challenger, acceptor);
        var gameGroup = GetGameGroup(game.Id);

        await Groups.RemoveFromGroupAsync(challenger.ConnectionId!, LobbyGroup);
        await Groups.RemoveFromGroupAsync(acceptor.ConnectionId!, LobbyGroup);

        await Groups.AddToGroupAsync(challenger.ConnectionId!, gameGroup);
        await Groups.AddToGroupAsync(acceptor.ConnectionId!, gameGroup);

        await Clients.Client(challenger.ConnectionId!)
            .SendAsync("GameStarted", game.Id, challenger.Id, acceptor.Name, true);

        await Clients.Client(acceptor.ConnectionId!)
            .SendAsync("GameStarted", game.Id, acceptor.Id, challenger.Name, false);
    }

    public async Task DeclineChallenge(string challengerId)
    {
        var challenger = lobby.GetById(challengerId);
        if (challenger?.ConnectionId is not null)
            await Clients.Client(challenger.ConnectionId).SendAsync("ChallengeDeclined");
    }

    public async Task PlaceShips(string playerId, ShipPlacementDto[] placements)
    {
        var game = gameService.GetGameByPlayer(playerId);
        if (game is null || game.Phase != GamePhase.PlacingShips) return;

        var player = game.GetPlayer(playerId);
        if (player.ShipsPlaced) return;

        if (!player.Board.PlaceShips(placements))
        {
            await Clients.Caller.SendAsync("ShipPlacementError", "Некорректное расположение кораблей");
            return;
        }

        player.ShipsPlaced = true;

        var opponent = game.GetOpponent(playerId);
        if (opponent.IsConnected)
            await Clients.Client(opponent.ConnectionId!).SendAsync("OpponentShipsPlaced");

        if (!game.BothShipsPlaced()) return;

        game.Phase = GamePhase.InProgress;
        await Clients.Group(GetGameGroup(game.Id)).SendAsync("BothShipsPlaced");
        await StartTurn(game);
    }

    public async Task Shoot(string playerId, int row, int col)
    {
        var game = gameService.GetGameByPlayer(playerId);
        if (game is null || game.Phase != GamePhase.InProgress) return;
        if (game.CurrentTurnPlayerId != playerId) return;

        timerService.CancelTimer(game.Id);

        var opponent = game.GetOpponent(playerId);
        var shotResult = opponent.Board.ReceiveShot(row, col);

        if (shotResult == ShotResult.Invalid) return;

        var resultStr = shotResult.ToString().ToLower();
        var isGameOver = opponent.Board.AllShipsSunk;

        if (isGameOver)
        {
            game.Phase = GamePhase.Finished;
            game.WinnerId = playerId;
        }

        var player = game.GetPlayer(playerId);

        await Clients.Client(player.ConnectionId!)
            .SendAsync("ShotResult", row, col, resultStr, true, isGameOver, isGameOver ? player.Name : null);

        if (opponent.IsConnected)
            await Clients.Client(opponent.ConnectionId!)
                .SendAsync("ShotResult", row, col, resultStr, false, isGameOver, isGameOver ? player.Name : null);

        if (isGameOver)
        {
            gameService.RemoveGame(game.Id);
            return;
        }

        if (shotResult == ShotResult.Miss)
            game.CurrentTurnPlayerId = opponent.Id;

        await StartTurn(game);
    }

    public async Task SendChatMessage(string playerId, string text)
    {
        var game = gameService.GetGameByPlayer(playerId);
        if (game is null) return;

        var player = game.GetPlayer(playerId);
        await Clients.Group(GetGameGroup(game.Id))
            .SendAsync("ChatMessageReceived", player.Name, text, DateTime.UtcNow);
    }

    private async Task StartTurn(Game game)
    {
        var currentPlayer = game.GetPlayer(game.CurrentTurnPlayerId);
        var gameGroup = GetGameGroup(game.Id);

        await Clients.Group(gameGroup)
            .SendAsync("TurnChanged", currentPlayer.Name, TurnTimerService.TurnSeconds);

        timerService.StartTimer(
            game.Id,
            onTick: async () =>
            {
                // timer ticks are handled client-side
                await Task.CompletedTask;
            },
            onExpired: async () =>
            {
                if (game.Phase != GamePhase.InProgress) return;

                game.Phase = GamePhase.Finished;
                var winner = game.GetOpponent(game.CurrentTurnPlayerId);
                game.WinnerId = winner.Id;

                await Clients.Group(gameGroup).SendAsync("GameTimeout", winner.Name);
                gameService.RemoveGame(game.Id);
            });
    }

    private static string GetGameGroup(string gameId) => $"game_{gameId}";

    private static int[][] BoardToArray(CellState[,] grid, bool showShips)
    {
        int size = Board.Size;
        var result = new int[size][];
        for (int r = 0; r < size; r++)
        {
            result[r] = new int[size];
            for (int c = 0; c < size; c++)
            {
                var state = grid[r, c];
                result[r][c] = state switch
                {
                    CellState.Hit => (int)CellState.Hit,
                    CellState.Miss => (int)CellState.Miss,
                    CellState.Ship => showShips ? (int)CellState.Ship : (int)CellState.Empty,
                    _ => (int)CellState.Empty
                };
            }
        }
        return result;
    }
}
