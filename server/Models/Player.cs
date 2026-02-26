namespace Server.Models;

public class Player
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ConnectionId { get; set; }
    public bool IsConnected => ConnectionId is not null;
    public Board Board { get; } = new();
    public bool ShipsPlaced { get; set; }
}
