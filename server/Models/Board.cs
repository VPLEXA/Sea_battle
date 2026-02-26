namespace Server.Models;

public class Board
{
    public const int Size = 10;

    private readonly CellState[,] _grid = new CellState[Size, Size];
    private readonly List<Ship> _ships = [];

    public bool AllShipsSunk => _ships.All(s => s.IsSunk);

    public bool PlaceShips(IEnumerable<ShipPlacementDto> placements)
    {
        var tempGrid = new CellState[Size, Size];
        var tempShips = new List<Ship>();

        foreach (var placement in placements)
        {
            var ship = new Ship();
            var shipCells = new List<(int Row, int Col)>();

            for (int i = 0; i < placement.Size; i++)
            {
                int row = placement.Row + (placement.IsVertical ? i : 0);
                int col = placement.Col + (placement.IsVertical ? 0 : i);

                if (!IsInBounds(row, col) || tempGrid[row, col] != CellState.Empty)
                    return false;

                shipCells.Add((row, col));
                ship.Cells.Add((row, col));
            }

            foreach (var (row, col) in shipCells)
            {
                if (HasAdjacentShip(tempGrid, row, col, shipCells))
                    return false;
            }

            foreach (var (row, col) in shipCells)
                tempGrid[row, col] = CellState.Ship;

            tempShips.Add(ship);
        }

        for (int r = 0; r < Size; r++)
            for (int c = 0; c < Size; c++)
                _grid[r, c] = tempGrid[r, c];

        _ships.AddRange(tempShips);
        return true;
    }

    public ShotResult ReceiveShot(int row, int col)
    {
        if (!IsInBounds(row, col) || _grid[row, col] is CellState.Hit or CellState.Miss)
            return ShotResult.Invalid;

        var ship = _ships.FirstOrDefault(s => s.Cells.Contains((row, col)));

        if (ship is null)
        {
            _grid[row, col] = CellState.Miss;
            return ShotResult.Miss;
        }

        ship.TryHit(row, col);
        _grid[row, col] = CellState.Hit;

        return ship.IsSunk ? ShotResult.Sunk : ShotResult.Hit;
    }

    public CellState[,] GetGrid() => _grid;

    private static bool IsInBounds(int row, int col) =>
        row >= 0 && row < Size && col >= 0 && col < Size;

    private static bool HasAdjacentShip(
        CellState[,] grid, int row, int col,
        IEnumerable<(int Row, int Col)> ownCells)
    {
        var ownSet = new HashSet<(int, int)>(ownCells);
        for (int dr = -1; dr <= 1; dr++)
        for (int dc = -1; dc <= 1; dc++)
        {
            if (dr == 0 && dc == 0) continue;
            int r = row + dr;
            int c = col + dc;
            if (IsInBounds(r, c) && grid[r, c] == CellState.Ship && !ownSet.Contains((r, c)))
                return true;
        }
        return false;
    }
}

public enum ShotResult
{
    Invalid,
    Miss,
    Hit,
    Sunk
}

public class ShipPlacementDto
{
    public int Row { get; set; }
    public int Col { get; set; }
    public int Size { get; set; }
    public bool IsVertical { get; set; }
}
