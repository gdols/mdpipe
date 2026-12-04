using System.Globalization;
using System.Windows;
using System.Windows.Input;
using MdPipe.Wpf.Resources;
using MdPipe.Wpf.ViewModels;

namespace MdPipe.Wpf;

public partial class MainWindow : Window
{
    /// <summary>One line of the language list.</summary>
    public sealed record LanguageItem(string Code, string NativeName, System.Windows.Media.ImageSource Flag);

    private bool _languagePending;

    public MainWindow()
    {
        InitializeComponent();

        var items = InterfaceLanguage.Available.Select(l => new LanguageItem(l.Code, l.NativeName, Flags.For(l.Code))).ToList();
        LanguagePicker.ItemsSource = items;
        // Before the handler can see it: showing the current language is not choosing one.
        LanguagePicker.SelectedItem = items.First(i => i.Code == InterfaceLanguage.Current.Code);
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    private void DropZone_DragEnter(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        DropZone.Opacity = 1;
        e.Handled = true;
    }

    private void DropZone_DragLeave(object sender, DragEventArgs e)
    {
        DropZone.Opacity = 0.85;
    }

    private async void DropZone_Drop(object sender, DragEventArgs e)
    {
        DropZone.Opacity = 0.85;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && ViewModel is { } viewModel)
            await viewModel.AddFilesAsync(paths);
    }

    private async void DropZone_Click(object sender, MouseButtonEventArgs e) => await ChooseFilesAsync();

    private async void DropZone_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space)) return;
        e.Handled = true;
        await ChooseFilesAsync();
    }

    private async Task ChooseFilesAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = Strings.ChooseFilesTitle,
            Multiselect = true,
            // Built from what the engine reports rather than typed out: the hand-written version was
            // still offering .doc and .ppt, which stopped converting long ago.
            Filter = BuildFilter()
        };

        if (dialog.ShowDialog() == true && ViewModel is { } viewModel)
            await viewModel.AddFilesAsync(dialog.FileNames);
    }

    private string BuildFilter()
    {
        var extensions = ViewModel?.Formats.Extensions ?? [];
        if (extensions.Count == 0) return $"{Strings.AllFiles}|*.*";

        var patterns = string.Join(";", extensions.Select(e => "*" + e));
        return $"{Strings.SupportedDocuments}|{patterns}|{Strings.AllFiles}|*.*";
    }

    private void FormatsLink_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;
        new FormatsWindow(ViewModel.Formats) { Owner = this }.ShowDialog();
    }

    private void WhatsNewLink_Click(object sender, RoutedEventArgs e)
    {
        new WhatsNewWindow { Owner = this }.ShowDialog();
        ViewModel?.MarkNewsSeen();
    }

    private async void OptionsLink_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel) return;

        var options = viewModel.CreateOptions();
        if (new OptionsWindow(options) { Owner = this }.ShowDialog() == true)
            await viewModel.SaveOptionsAsync(options);
    }

    private void WebAddress_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || ViewModel is not { } viewModel) return;
        e.Handled = true;
        if (viewModel.AddWebAddressCommand.CanExecute(null)) viewModel.AddWebAddressCommand.Execute(null);
    }

    private void HelpButton_Click(object sender, RoutedEventArgs e)
    {
        new AboutWindow { Owner = this }.ShowDialog();
    }

    private void LanguagePicker_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;

        // With the list open this is the mouse passing over a choice, not the choice: wait for it to close.
        if (LanguagePicker.IsDropDownOpen) _languagePending = true;
        else SwitchToPickedLanguage();
    }

    private void LanguagePicker_DropDownClosed(object? sender, EventArgs e)
    {
        if (!_languagePending) return;
        _languagePending = false;
        SwitchToPickedLanguage();
    }

    private void SwitchToPickedLanguage()
    {
        if (ViewModel is not { } viewModel || LanguagePicker.SelectedItem is not LanguageItem picked) return;
        if (picked.Code == InterfaceLanguage.Current.Code) return;

        viewModel.SetLanguage(picked.Code);

        // Labels are read when a window is built, so it is built again, in the same place and with
        // the same list. The view model carries on as it was.
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        var replacement = new MainWindow
        {
            DataContext = viewModel,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = bounds.Left, Top = bounds.Top, Width = bounds.Width, Height = bounds.Height
        };
        replacement.Show();
        replacement.WindowState = WindowState;
        Application.Current.MainWindow = replacement;
        Close();
    }
}
