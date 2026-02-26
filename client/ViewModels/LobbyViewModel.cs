using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Client.Models;
using Client.Services;
using Avalonia.Threading;

namespace Client.ViewModels;

public partial class LobbyViewModel : ViewModelBase
{
    private readonly GameHubService _hubService;
    private readonly Action<ViewModelBase> _navigate;
    private readonly string _playerId;
    private readonly string _playerName;

    [ObservableProperty]
    private ObservableCollection<PlayerInfo> _players = [];

    [ObservableProperty]
    private PlayerInfo? _selectedPlayer;

    [ObservableProperty]
    private string _statusMessage = "Ожидание противника...";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChallengeCommand))]
    private bool _challengePending;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AcceptChallengeCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeclineChallengeCommand))]
    private bool _hasPendingChallenge;

    [ObservableProperty]
    private string _pendingChallengerId = string.Empty;

    [ObservableProperty]
    private string _pendingChallengerName = string.Empty;

    public LobbyViewModel(
        GameHubService hubService,
        Action<ViewModelBase> navigate,
        string playerId,
        string playerName,
        List<PlayerInfo> initialPlayers)
    {
        _hubService = hubService;
        _navigate = navigate;
        _playerId = playerId;
        _playerName = playerName;

        foreach (var p in initialPlayers)
            _players.Add(p);

        RegisterHandlers();
    }

    [RelayCommand(CanExecute = nameof(CanChallenge))]
    private async Task ChallengeAsync()
    {
        if (SelectedPlayer is null) return;
        StatusMessage = $"Вызов отправлен игроку {SelectedPlayer.Name}...";
        ChallengePending = true;
        await _hubService.ChallengePlayerAsync(SelectedPlayer.Id);
    }

    private bool CanChallenge() => SelectedPlayer is not null && !ChallengePending && !HasPendingChallenge;

    partial void OnSelectedPlayerChanged(PlayerInfo? value) => ChallengeCommand.NotifyCanExecuteChanged();

    [RelayCommand(CanExecute = nameof(CanRespondToChallenge))]
    private async Task AcceptChallengeAsync()
    {
        var id = PendingChallengerId;
        HasPendingChallenge = false;
        PendingChallengerId = string.Empty;
        PendingChallengerName = string.Empty;
        await _hubService.AcceptChallengeAsync(id);
    }

    [RelayCommand(CanExecute = nameof(CanRespondToChallenge))]
    private async Task DeclineChallengeAsync()
    {
        var id = PendingChallengerId;
        HasPendingChallenge = false;
        PendingChallengerId = string.Empty;
        PendingChallengerName = string.Empty;
        StatusMessage = "Вы отклонили вызов.";
        await _hubService.DeclineChallengeAsync(id);
    }

    private bool CanRespondToChallenge() => HasPendingChallenge;

    private void RegisterHandlers()
    {
        _hubService.PlayerJoinedLobby += player =>
            Dispatcher.UIThread.Post(() => Players.Add(player));

        _hubService.PlayerLeftLobby += id =>
            Dispatcher.UIThread.Post(() =>
            {
                var p = Players.FirstOrDefault(x => x.Id == id);
                if (p is not null) Players.Remove(p);
            });

        _hubService.ChallengeReceived += (challengerId, challengerName) =>
            Dispatcher.UIThread.Post(() =>
            {
                PendingChallengerId = challengerId;
                PendingChallengerName = challengerName;
                HasPendingChallenge = true;
                StatusMessage = $"{challengerName} вызывает вас на бой!";
            });

        _hubService.ChallengeDeclined += () =>
            Dispatcher.UIThread.Post(() =>
            {
                StatusMessage = "Игрок отклонил ваш вызов.";
                ChallengePending = false;
            });

        _hubService.GameStarted += (gameId, playerId, opponentName, isYourTurn) =>
            Dispatcher.UIThread.Post(() =>
                _navigate(new GameViewModel(_hubService, _navigate, gameId, playerId, _playerName, opponentName, isYourTurn)));
    }
}
