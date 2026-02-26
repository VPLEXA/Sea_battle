using CommunityToolkit.Mvvm.ComponentModel;
using Client.Services;

namespace Client.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly GameHubService _hubService = new();

    [ObservableProperty]
    private ViewModelBase _currentView;

    public MainWindowViewModel()
    {
        _currentView = new ConnectViewModel(_hubService, NavigateTo);
    }

    private void NavigateTo(ViewModelBase viewModel)
    {
        CurrentView = viewModel;
    }
}
