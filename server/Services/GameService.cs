using System.Collections.Concurrent;
using Server.Models;

namespace Server.Services;

public class GameService
{
    private readonly ConcurrentDictionary<string, Game> _games = new();
    private readonly ConcurrentDictionary<string, string> _playerToGame = new();

    public Game CreateGame(Player playerOne, Player playerTwo)
    {
        var game = new Game
        {
            PlayerOne = playerOne,
            PlayerTwo = playerTwo,
            CurrentTurnPlayerId = playerOne.Id
        };
        _games[game.Id] = game;
        _playerToGame[playerOne.Id] = game.Id;
        _playerToGame[playerTwo.Id] = game.Id;
        return game;
    }

    public Game? GetGameByPlayer(string playerId)
    {
        if (!_playerToGame.TryGetValue(playerId, out var gameId))
            return null;
        return _games.GetValueOrDefault(gameId);
    }

    public Game? GetGameById(string gameId) =>
        _games.GetValueOrDefault(gameId);

    public void RemoveGame(string gameId)
    {
        if (!_games.TryRemove(gameId, out var game))
            return;

        _playerToGame.TryRemove(game.PlayerOne.Id, out _);
        _playerToGame.TryRemove(game.PlayerTwo.Id, out _);
    }
}
