using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Client.Models;
using Client.Services;
using Avalonia.Threading;
using Avalonia.Media;

namespace Client.ViewModels;

public partial class GameViewModel : ViewModelBase
{
    private readonly GameHubService _hubService;
    private readonly Action<ViewModelBase> _navigate;
    private readonly string _gameId;
    private readonly string _playerId;

    public const int BoardSize = 10;

    [ObservableProperty] private string _playerName;
    [ObservableProperty] private string _opponentName;
    [ObservableProperty] private bool _isMyTurn;
    [ObservableProperty] private string _turnInfo = string.Empty;
    [ObservableProperty] private int _timerSeconds = 30;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _chatInput = string.Empty;
    [ObservableProperty] private bool _isPlacingShips = true;
    [ObservableProperty] private bool _opponentReady;
    [ObservableProperty] private bool _gameOver;
    [ObservableProperty] private string _gameOverMessage = string.Empty;
    [ObservableProperty] private bool _opponentDisconnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OrientationLabel))]
    private bool _isVertical;

    public string OrientationLabel => IsVertical ? "↕ Вертикально" : "↔ Горизонтально";

    public string[] ColLabels { get; } = ["А", "Б", "В", "Г", "Д", "Е", "Ж", "З", "И", "К"];
    public string[] RowLabels { get; } = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10"];

    public ObservableCollection<CellViewModel> MyBoard { get; } = [];
    public ObservableCollection<CellViewModel> OpponentBoard { get; } = [];
    public ObservableCollection<string> ChatMessages { get; } = [];
    public ObservableCollection<ShipSizeInfo> ShipsToPlace { get; } = [];

    private readonly List<ShipPlacement> _placedShips = [];
    private DispatcherTimer? _turnTimer;

    public GameViewModel(
        GameHubService hubService,
        Action<ViewModelBase> navigate,
        string gameId,
        string playerId,
        string playerName,
        string opponentName,
        bool isMyTurn)
    {
        _hubService = hubService;
        _navigate = navigate;
        _gameId = gameId;
        _playerId = playerId;
        _playerName = playerName;
        _opponentName = opponentName;
        _isMyTurn = isMyTurn;

        InitializeBoards();
        InitializeShipsToPlace();
        RegisterHandlers();

        StatusMessage = "Расставьте корабли — кликайте по своему полю";
    }

    private void InitializeBoards()
    {
        for (int i = 0; i < BoardSize * BoardSize; i++)
        {
            var row = i / BoardSize;
            var col = i % BoardSize;

            var myCell = new CellViewModel(row, col, isOwn: true);
            myCell.Clicked += OnMyCellClicked;
            MyBoard.Add(myCell);

            var oppCell = new CellViewModel(row, col, isOwn: false);
            oppCell.Clicked += OnOpponentCellClicked;
            OpponentBoard.Add(oppCell);
        }
    }

    private void InitializeShipsToPlace()
    {
        ShipsToPlace.Add(new ShipSizeInfo(4, 1));
        ShipsToPlace.Add(new ShipSizeInfo(3, 2));
        ShipsToPlace.Add(new ShipSizeInfo(2, 3));
        ShipsToPlace.Add(new ShipSizeInfo(1, 4));
        UpdateActiveShip();
    }

    private void UpdateActiveShip()
    {
        bool found = false;
        foreach (var ship in ShipsToPlace)
        {
            ship.IsActive = !found && ship.Remaining > 0;
            if (ship.IsActive) found = true;
        }
    }

    [RelayCommand]
    private void ToggleOrientation() => IsVertical = !IsVertical;

    [RelayCommand]
    private async Task PlaceShipsAsync()
    {
        if (_placedShips.Count != 10)
        {
            StatusMessage = "Расставьте все корабли перед началом!";
            return;
        }

        IsPlacingShips = false;
        StatusMessage = "Корабли расставлены. Ожидаем противника...";
        await _hubService.PlaceShipsAsync(_playerId, _placedShips);
    }

    [RelayCommand]
    private void ResetPlacement()
    {
        _placedShips.Clear();
        foreach (var cell in MyBoard)
            cell.State = CellState.Empty;

        ShipsToPlace.Clear();
        InitializeShipsToPlace();
        StatusMessage = "Расставьте корабли на своём поле";
    }

    [RelayCommand]
    private async Task SendChatAsync()
    {
        if (string.IsNullOrWhiteSpace(ChatInput)) return;
        var text = ChatInput;
        ChatInput = string.Empty;
        await _hubService.SendChatAsync(_playerId, text);
    }

    private void OnMyCellClicked(CellViewModel cell)
    {
        if (!IsPlacingShips) return;

        var currentShip = ShipsToPlace.FirstOrDefault(s => s.Remaining > 0);
        if (currentShip is null) return;

        var placement = new ShipPlacement
        {
            Row = cell.Row,
            Col = cell.Col,
            Size = currentShip.Size,
            IsVertical = IsVertical
        };

        if (!TryPlaceOnBoard(placement)) return;

        currentShip.Remaining--;
        _placedShips.Add(placement);
        UpdateActiveShip();

        if (ShipsToPlace.All(s => s.Remaining == 0))
            StatusMessage = "Все корабли расставлены! Нажмите «Готов»";
    }

    private bool TryPlaceOnBoard(ShipPlacement placement)
    {
        var cells = new List<(int, int)>();

        for (int i = 0; i < placement.Size; i++)
        {
            int r = placement.Row + (placement.IsVertical ? i : 0);
            int c = placement.Col + (placement.IsVertical ? 0 : i);

            if (r >= BoardSize || c >= BoardSize) return false;
            if (MyBoard[r * BoardSize + c].State == CellState.Ship) return false;

            cells.Add((r, c));
        }

        var cellSet = new HashSet<(int, int)>(cells);
        foreach (var (r, c) in cells)
        {
            if (HasAdjacentShip(r, c, cellSet)) return false;
        }

        foreach (var (r, c) in cells)
            MyBoard[r * BoardSize + c].State = CellState.Ship;

        return true;
    }

    private bool HasAdjacentShip(int row, int col, HashSet<(int, int)>? ownCells = null)
    {
        for (int dr = -1; dr <= 1; dr++)
        for (int dc = -1; dc <= 1; dc++)
        {
            if (dr == 0 && dc == 0) continue;
            int r = row + dr;
            int c = col + dc;
            if (r < 0 || r >= BoardSize || c < 0 || c >= BoardSize) continue;
            if (ownCells?.Contains((r, c)) == true) continue;
            if (MyBoard[r * BoardSize + c].State == CellState.Ship) return true;
        }
        return false;
    }

    private void OnOpponentCellClicked(CellViewModel cell)
    {
        if (IsPlacingShips || !IsMyTurn || GameOver) return;
        _ = _hubService.ShootAsync(_playerId, cell.Row, cell.Col);
    }

    private void RegisterHandlers()
    {
        _hubService.BothShipsPlaced += () =>
            Dispatcher.UIThread.Post(() =>
            {
                StatusMessage = IsMyTurn ? "Ваш ход! Стреляйте по полю противника" : $"Ход {OpponentName}...";
                TurnInfo = IsMyTurn ? "Ваш ход" : $"Ход: {OpponentName}";
            });

        _hubService.OpponentShipsPlaced += () =>
            Dispatcher.UIThread.Post(() => OpponentReady = true);

        _hubService.ShotResult += (row, col, result, isYourShot, gameOver, winnerName) =>
            Dispatcher.UIThread.Post(() => HandleShotResult(row, col, result, isYourShot, gameOver, winnerName));

        _hubService.TurnChanged += (playerName, secondsLeft) =>
            Dispatcher.UIThread.Post(() =>
            {
                IsMyTurn = playerName == PlayerName;
                TurnInfo = IsMyTurn ? "Ваш ход" : $"Ход: {playerName}";
                StatusMessage = IsMyTurn ? "Ваш ход! Выберите клетку" : $"Ход {playerName}...";
                StartTurnTimer(secondsLeft);
            });

        _hubService.ChatMessageReceived += msg =>
            Dispatcher.UIThread.Post(() => ChatMessages.Add(msg));

        _hubService.OpponentDisconnected += () =>
            Dispatcher.UIThread.Post(() =>
            {
                OpponentDisconnected = true;
                StatusMessage = $"{OpponentName} отключился. Ожидаем переподключения...";
            });

        _hubService.OpponentReconnected += () =>
            Dispatcher.UIThread.Post(() =>
            {
                OpponentDisconnected = false;
                StatusMessage = $"{OpponentName} переподключился!";
            });

        _hubService.ShipPlacementError += msg =>
            Dispatcher.UIThread.Post(() => StatusMessage = $"Ошибка: {msg}");

        _hubService.GameTimeout += winnerName =>
            Dispatcher.UIThread.Post(() =>
            {
                _turnTimer?.Stop();
                GameOver = true;
                GameOverMessage = winnerName == PlayerName
                    ? "Вы победили! Противник не успел выстрелить"
                    : $"Время вышло! Победил {winnerName}";
                PlayerIdStorage.Clear();
            });
    }

    private void HandleShotResult(int row, int col, string result, bool isYourShot, bool gameOver, string? winnerName)
    {
        var board = isYourShot ? OpponentBoard : MyBoard;
        var cell = board[row * BoardSize + col];

        cell.State = result switch
        {
            "miss" => CellState.Miss,
            "hit" or "sunk" => CellState.Hit,
            _ => cell.State
        };

        if (gameOver)
        {
            _turnTimer?.Stop();
            GameOver = true;
            GameOverMessage = winnerName == PlayerName ? "Вы победили! 🎉" : $"Победил {winnerName}";
            PlayerIdStorage.Clear();
        }
    }

    public void RestoreBoards(int[][] yourBoard, int[][] opponentBoard, GamePhase phase)
    {
        IsPlacingShips = phase == GamePhase.PlacingShips;

        for (int r = 0; r < BoardSize; r++)
        for (int c = 0; c < BoardSize; c++)
        {
            MyBoard[r * BoardSize + c].State = (CellState)yourBoard[r][c];
            OpponentBoard[r * BoardSize + c].State = (CellState)opponentBoard[r][c];
        }

        StatusMessage = IsMyTurn ? "Ваш ход! Стреляйте по полю противника" : $"Ход {OpponentName}...";
        TurnInfo = IsMyTurn ? "Ваш ход" : $"Ход: {OpponentName}";
    }

    private void StartTurnTimer(int seconds)
    {
        _turnTimer?.Stop();
        TimerSeconds = seconds;

        _turnTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _turnTimer.Tick += (_, _) =>
        {
            TimerSeconds--;
            if (TimerSeconds <= 0)
                _turnTimer.Stop();
        };
        _turnTimer.Start();
    }
}

public partial class CellViewModel(int row, int col, bool isOwn) : ObservableObject
{
    public int Row { get; } = row;
    public int Col { get; } = col;
    public bool IsOwn { get; } = isOwn;

    [ObservableProperty]
    private CellState _state = CellState.Empty;

    partial void OnStateChanged(CellState value) => OnPropertyChanged(nameof(CellColor));

    public IBrush CellColor => (State, IsOwn) switch
    {
        (CellState.Ship, true)  => new SolidColorBrush(Color.FromRgb(44,  62,  80)),
        (CellState.Hit,  _)     => new SolidColorBrush(Color.FromRgb(231, 76,  60)),
        (CellState.Miss, _)     => new SolidColorBrush(Color.FromRgb(149, 165, 166)),
        _                       => new SolidColorBrush(Color.FromRgb(214, 234, 248))
    };

    public event Action<CellViewModel>? Clicked;

    [RelayCommand]
    private void Click() => Clicked?.Invoke(this);
}

public partial class ShipSizeInfo(int size, int count) : ObservableObject
{
    public int Size  { get; } = size;
    public int Total { get; } = count;

    public string Name { get; } = size switch
    {
        4 => "Линкор",
        3 => "Крейсер",
        2 => "Эсминец",
        _ => "Катер"
    };

    public IEnumerable<int> Cells => Enumerable.Range(0, Size);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlacedCount))]
    [NotifyPropertyChangedFor(nameof(CountText))]
    [NotifyPropertyChangedFor(nameof(IsCompleted))]
    [NotifyPropertyChangedFor(nameof(RowBackground))]
    [NotifyPropertyChangedFor(nameof(IndicatorText))]
    [NotifyPropertyChangedFor(nameof(IndicatorForeground))]
    private int _remaining = count;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RowBackground))]
    [NotifyPropertyChangedFor(nameof(IndicatorText))]
    [NotifyPropertyChangedFor(nameof(IndicatorForeground))]
    private bool _isActive;

    public int  PlacedCount => Total - Remaining;
    public bool IsCompleted => Remaining == 0;
    public string CountText => $"{PlacedCount}/{Total}";

    public IBrush RowBackground => IsCompleted
        ? new SolidColorBrush(Color.FromRgb(232, 245, 233))
        : IsActive
            ? new SolidColorBrush(Color.FromRgb(213, 232, 252))
            : new SolidColorBrush(Color.FromRgb(245, 245, 245));

    public string IndicatorText => IsCompleted ? "✓" : IsActive ? "▶" : "";

    public IBrush IndicatorForeground => IsCompleted
        ? new SolidColorBrush(Color.FromRgb(46, 125, 50))
        : new SolidColorBrush(Color.FromRgb(21, 101, 192));
}
