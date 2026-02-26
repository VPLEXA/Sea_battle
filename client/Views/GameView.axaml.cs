using Avalonia.Controls;
using Avalonia.Input;
using Client.ViewModels;

namespace Client.Views;

public partial class GameView : UserControl
{
    public GameView()
    {
        InitializeComponent();
    }

    private void OnCellPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Border { DataContext: CellViewModel cell })
            cell.ClickCommand.Execute(null);
    }
}
