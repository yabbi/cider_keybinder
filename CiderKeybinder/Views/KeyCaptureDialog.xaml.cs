using System.Windows;
using System.Windows.Input;
using CiderKeybinder.Models;
using CiderKeybinder.ViewModels;
using KeyBinding = CiderKeybinder.Models.KeyBinding;

namespace CiderKeybinder.Views;

public partial class KeyCaptureDialog : Window
{
    public KeyCaptureDialog()
    {
        InitializeComponent();
    }

    public KeyCaptureDialog(KeyBinding existing) : this()
    {
        DataContext = new KeyCaptureViewModel(existing);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var vm = (KeyCaptureViewModel)DataContext;
        if (!vm.IsCapturing) return;

        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        vm.HandleKeyDown(key, Keyboard.Modifiers);
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        var vm = (KeyCaptureViewModel)DataContext;
        if (vm.Chords.Count == 0)
        {
            MessageBox.Show("Please capture at least one key chord.", "Cider Keybinder",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
