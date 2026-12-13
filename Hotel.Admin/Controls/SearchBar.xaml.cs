using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Hotel.Admin.Controls;

/// <summary>
///     Reusable search box. Raises SearchChanged 300 ms after the user stops typing
///     (or immediately on Enter / clear). Usage:
///     &lt;controls:SearchBar x:Name="Search" Placeholder="Search by name..." SearchChanged="Search_SearchChanged"/&gt;
///     then read Search.Text in the handler.
/// </summary>
public partial class SearchBar : UserControl
{
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(SearchBar),
        new PropertyMetadata("Search...", (d, e) => ((SearchBar)d).PlaceholderText.Text = e.NewValue as string ?? ""));

    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(300) };

    public SearchBar()
    {
        InitializeComponent();
        PlaceholderText.Text = Placeholder;
        _debounce.Tick += (_, _) => Raise();
    }

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>Current search text, trimmed ("" when empty).</summary>
    public string Text
    {
        get => SearchBox.Text.Trim();
        set => SearchBox.Text = value;
    }

    public event EventHandler? SearchChanged;

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var empty = SearchBox.Text.Length == 0;
        PlaceholderText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ClearButton.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        _debounce.Stop();
        _debounce.Start();
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Raise();
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        Raise();
        SearchBox.Focus();
    }

    private void Raise()
    {
        _debounce.Stop();
        SearchChanged?.Invoke(this, EventArgs.Empty);
    }
}