using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using MdPipe.Core.Models;
using MdPipe.Wpf.Resources;

namespace MdPipe.Wpf;

/// <summary>
/// Every release and what it changed, read from the CHANGELOG built into the executable, so it
/// works offline and always matches the version that is running.
/// </summary>
public partial class WhatsNewWindow : Window
{
    public WhatsNewWindow()
    {
        InitializeComponent();

        var culture = Strings.Culture ?? CultureInfo.CurrentUICulture;
        foreach (var release in Load(culture))
            Releases.Children.Add(Build(release, culture));
    }

    /// <summary>
    /// The changelog is kept in English and Spanish only. Spanish for Spanish, and for Catalan,
    /// Galician and Basque, whose readers are far likelier to read it than English.
    /// </summary>
    public static IReadOnlyList<Release> Load(CultureInfo culture)
    {
        var name = culture.TwoLetterISOLanguageName is "es" or "ca" or "gl" or "eu"
            ? "MdPipe.Wpf.CHANGELOG.es.md" : "MdPipe.Wpf.CHANGELOG.md";
        using var stream = typeof(WhatsNewWindow).Assembly.GetManifestResourceStream(name);
        if (stream is null) return [];

        using var reader = new StreamReader(stream);
        return ReleaseNotes.Parse(reader.ReadToEnd());
    }

    private UIElement Build(Release release, CultureInfo culture)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };

        var heading = new TextBlock { Margin = new Thickness(0, 0, 0, 6) };
        heading.Inlines.Add(new Run(release.Version)
        {
            FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Brush("TextPrimary")
        });
        if (release.Date is { } date)
            heading.Inlines.Add(new Run("   " + date.ToString(Strings.ReleaseDateFormat, culture))
            {
                FontSize = 12, Foreground = Brush("TextMuted")
            });
        panel.Children.Add(heading);

        foreach (var note in release.Notes)
        {
            var text = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12.5,
                Foreground = Brush("TextPrimary")
            };

            foreach (var span in note.Spans)
            {
                var run = new Run(span.Text);
                if (span.Bold) run.FontWeight = FontWeights.SemiBold;
                if (span.Code) run.FontFamily = new FontFamily("Consolas");
                text.Inlines.Add(run);
            }

            if (!note.IsBullet)
            {
                text.Margin = new Thickness(0, 0, 0, 5);
                panel.Children.Add(text);
                continue;
            }

            // The dot in its own column, so wrapped lines line up with the text and not under it.
            var row = new Grid { Margin = new Thickness(2, 0, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new TextBlock { Text = "•", FontSize = 12.5, Foreground = Brush("TextMuted") });
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            panel.Children.Add(row);
        }

        return panel;
    }

    private Brush Brush(string key) => (Brush)FindResource(key);

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
