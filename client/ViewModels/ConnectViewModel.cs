using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Client.Models;
using Client.Services;
using Avalonia.Threading;

namespace Client.ViewModels;

public partial class ConnectViewModel : ViewModelBase
{
    private readonly GameHubService _hubService;
    private readonly Action<ViewModelBase> _navigate;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    private string _playerName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    private string _serverUrl = "http://localhost:5000/gamehub";

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isConnecting;

    private bool _navigated;
    private readonly List<PlayerInfo> _pendingJoinedPlayers = [];

    public ConnectViewModel(GameHubService hubService, Action<ViewModelBase> navigate)
    {
        _hubService = hubService;
        _navigate = navigate;

        var saved = PlayerIdStorage.Load();
        if (saved is not null)
            PlayerName = saved.PlayerName;
    }

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync()
    {
        ErrorMessage = string.Empty;
        IsConnecting = true;

        try
        {
            await _hubService.ConnectAsync(ServerUrl);
            SubscribeEvents();

            var saved = PlayerIdStorage.Load();
            if (saved is not null)
                await _hubService.ReconnectAsync(saved.PlayerId);
            else
                await _hubService.JoinLobbyAsync(PlayerName);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Ошибка подключения: {ex.Message}";
            IsConnecting = false;
        }
    }

    private bool CanConnect() =>
        !string.IsNullOrWhiteSpace(PlayerName) && !string.IsNullOrWhiteSpace(ServerUrl);

    private void SubscribeEvents()
    {
        _hubService.PlayerJoinedLobby += OnPlayerJoinedLobbyBeforeNav;
        _hubService.LobbyJoined += OnLobbyJoined;
        _hubService.ReconnectResult += OnReconnectResult;
    }

    private void OnPlayerJoinedLobbyBeforeNav(PlayerInfo player)
    {
        lock (_pendingJoinedPlayers)
            _pendingJoinedPlayers.Add(player);
    }

    private void OnLobbyJoined(string playerId, List<PlayerInfo> players)
    {
        if (_navigated) return;
        _navigated = true;

        _hubService.PlayerJoinedLobby -= OnPlayerJoinedLobbyBeforeNav;

        List<PlayerInfo> pending;
        lock (_pendingJoinedPlayers)
            pending = [.. _pendingJoinedPlayers];

        var allPlayers = players
            .Concat(pending.Where(p => players.All(x => x.Id != p.Id)))
            .ToList();

        PlayerIdStorage.Save(playerId, PlayerName);
        Dispatcher.UIThread.Post(() =>
            _navigate(new LobbyViewModel(_hubService, _navigate, playerId, PlayerName, allPlayers)));
    }

    private void OnReconnectResult(
        bool success, string? gameId, string? opponentName,
        bool isYourTurn, int phase, int[][] yourBoard, int[][] opponentBoard)
    {
        if (_navigated) return;

        if (!success)
        {
            PlayerIdStorage.Clear();
            _ = _hubService.JoinLobbyAsync(PlayerName);
            return;
        }

        if (gameId is null || opponentName is null) return;

        _navigated = true;
        _hubService.PlayerJoinedLobby -= OnPlayerJoinedLobbyBeforeNav;

        var saved = PlayerIdStorage.Load();
        var playerId = saved?.PlayerId ?? string.Empty;

        Dispatcher.UIThread.Post(() =>
        {
            var vm = new GameViewModel(
                _hubService, _navigate, gameId, playerId,
                PlayerName, opponentName, isYourTurn);

            vm.RestoreBoards(yourBoard, opponentBoard, (GamePhase)phase);
            _navigate(vm);
        });
    }
}
