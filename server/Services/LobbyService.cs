using System.Collections.Concurrent;
using Server.Models;

namespace Server.Services;

public class LobbyService
{
    private readonly ConcurrentDictionary<string, Player> _players = new();

    public Player AddPlayer(string connectionId, string name)
    {
        var player = new Player
        {
            Id = Guid.NewGuid().ToString(),
            Name = name,
            ConnectionId = connectionId
        };
        _players[player.Id] = player;
        return player;
    }

    public bool TryUpdateConnection(string playerId, string newConnectionId)
    {
        if (!_players.TryGetValue(playerId, out var player))
            return false;

        player.ConnectionId = newConnectionId;
        return true;
    }

    public void RemovePlayer(string playerId) =>
        _players.TryRemove(playerId, out _);

    public Player? GetById(string playerId) =>
        _players.GetValueOrDefault(playerId);

    public Player? GetByConnectionId(string connectionId) =>
        _players.Values.FirstOrDefault(p => p.ConnectionId == connectionId);

    public IEnumerable<Player> GetAllPlayers() => _players.Values;

    public void MarkDisconnected(string playerId)
    {
        if (_players.TryGetValue(playerId, out var player))
            player.ConnectionId = null;
    }
}
