using System.Windows;
using System.Windows.Controls;
using Hotel.Core.Services;

namespace Hotel.Admin.Controls;

/// <summary>
///     Reusable pager for any list screen. Usage:
///     &lt;controls:PaginationBar x:Name="Pager" PageChanged="Pager_PageChanged"/&gt;
///     load:   var result = await service.SearchAsync(..., Pager.Page, Pager.PageSize);
///     Pager.Update(result);
///     search: Pager.Reset(); then reload.
/// </summary>
public partial class PaginationBar : UserControl
{
    private static readonly int[] PageSizes = [10, 20, 50];
    private readonly bool _ready;
    private int _totalPages = 1;

    public PaginationBar()
    {
        InitializeComponent();
        foreach (var size in PageSizes) PageSizeBox.Items.Add(size);
        PageSizeBox.SelectedItem = PageSize;
        Update(1, 1, 0);
        _ready = true;
    }

    public int Page { get; private set; } = 1;
    public int PageSize { get; private set; } = PageSizes[0];

    /// <summary>Raised when the user changes page or page size. Reload with Page / PageSize.</summary>
    public event EventHandler? PageChanged;

    /// <summary>Go back to page 1 (call before reloading after a search or filter change).</summary>
    public void Reset()
    {
        Page = 1;
    }

    public void Update<T>(PagedResult<T> result)
    {
        Update(result.Page, result.TotalPages, result.TotalCount);
    }

    public void Update(int page, int totalPages, int totalCount)
    {
        Page = page;
        _totalPages = Math.Max(1, totalPages);
        PageText.Text = $"Page {Page} / {_totalPages}";
        InfoText.Text = totalCount == 1 ? "1 item" : $"{totalCount} items";
        FirstButton.IsEnabled = PrevButton.IsEnabled = Page > 1;
        NextButton.IsEnabled = LastButton.IsEnabled = Page < _totalPages;
    }

    private void GoTo(int page)
    {
        page = Math.Clamp(page, 1, _totalPages);
        if (page == Page) return;
        Page = page;
        PageChanged?.Invoke(this, EventArgs.Empty);
    }

    private void First_Click(object sender, RoutedEventArgs e)
    {
        GoTo(1);
    }

    private void Prev_Click(object sender, RoutedEventArgs e)
    {
        GoTo(Page - 1);
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        GoTo(Page + 1);
    }

    private void Last_Click(object sender, RoutedEventArgs e)
    {
        GoTo(_totalPages);
    }

    private void PageSizeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || PageSizeBox.SelectedItem is not int size || size == PageSize) return;
        PageSize = size;
        Page = 1;
        PageChanged?.Invoke(this, EventArgs.Empty);
    }
}