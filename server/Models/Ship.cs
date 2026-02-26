namespace Server.Models;

public class Ship
{
    public List<(int Row, int Col)> Cells { get; } = [];

    public bool IsSunk => Cells.All(c => HitCells.Contains(c));

    public HashSet<(int Row, int Col)> HitCells { get; } = [];

    public bool TryHit(int row, int col)
    {
        if (!Cells.Contains((row, col)))
            return false;

        HitCells.Add((row, col));
        return true;
    }
}
