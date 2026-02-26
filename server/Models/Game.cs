namespace Server.Models;

public enum GamePhase
{
    PlacingShips,
    InProgress,
    Finished
}

public class Game
{
    public string Id { get; } = Guid.NewGuid().ToString();
    public Player PlayerOne { get; set; } = null!;
    public Player PlayerTwo { get; set; } = null!;
    public GamePhase Phase { get; set; } = GamePhase.PlacingShips;
    public string CurrentTurnPlayerId { get; set; } = string.Empty;
    public string? WinnerId { get; set; }

    public Player GetOpponent(string playerId) =>
        PlayerOne.Id == playerId ? PlayerTwo : PlayerOne;

    public Player GetPlayer(string playerId) =>
        PlayerOne.Id == playerId ? PlayerOne : PlayerTwo;

    public bool BothShipsPlaced() => PlayerOne.ShipsPlaced && PlayerTwo.ShipsPlaced;
}
