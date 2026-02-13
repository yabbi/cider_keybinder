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
