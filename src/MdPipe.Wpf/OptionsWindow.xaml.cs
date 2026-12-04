using System.Windows;
using MdPipe.Wpf.ViewModels;

namespace MdPipe.Wpf;

public partial class OptionsWindow : Window
{
    private readonly OptionsViewModel _options;

    public OptionsWindow(OptionsViewModel options)
    {
        InitializeComponent();
        DataContext = _options = options;
    }

    // A password box can't be bound, on purpose, so the keys are handed over here.
    private void OpenAiKey_Changed(object sender, RoutedEventArgs e) => _options.NewOpenAiKey = OpenAiKeyBox.Password;

    private void AzureKey_Changed(object sender, RoutedEventArgs e) => _options.NewAzureKey = AzureKeyBox.Password;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_options.CheckBeforeSaving()) DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
