using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using CiderKeybinder.ViewModels;

namespace CiderKeybinder.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        LogTextBox.TextChanged += (_, _) =>
        {
            LogTextBox.ScrollToEnd();
        };
        StateChanged += OnStateChanged;
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized &&
            DataContext is MainViewModel vm && vm.MinimizeToTray)
        {
            Hide();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (DataContext is MainViewModel vm && vm.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
        }
    }
}
