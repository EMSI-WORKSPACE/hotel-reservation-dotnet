using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Hotel.Core.Models;
using Hotel.Core.Services;
using Microsoft.Win32;

namespace Hotel.Admin.Dialogs;

// Manages the images of one room type (ImageChambre belongs to TypeChambre).
public partial class ImagesChambreDialog : Window
{
    private readonly IImageChambreService _images;
    private bool _busy;
    private bool _storageOk;
    private TypeChambre _type = null!;

    public ImagesChambreDialog(IImageChambreService images)
    {
        InitializeComponent();
        _images = images;
    }

    private ImageItem? Selected => ImageList.SelectedItem as ImageItem;

    // Call before ShowDialog.
    public void Init(TypeChambre type)
    {
        _type = type;
        TitleText.Text = $"Images - {type.Nom}";
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            ImageStorage.GetRootFolder(); // IMAGES_DIR missing or wrong -> clear message, no crash
            _storageOk = true;
        }
        catch (InvalidOperationException ex)
        {
            ErrorText.Text = ex.Message;
        }

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        SetBusy(true);
        try
        {
            var images = await _images.GetByTypeAsync(_type.Id);
            // Decode thumbnails off the UI thread
            var items = await Task.Run(() => images
                .Select(i => new ImageItem(i.Id, i.EstPrincipale, LoadThumbnail(i.Chemin)))
                .ToList());
            ImageList.ItemsSource = items;
            EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Could not load images: " + ex.Message;
        }
        finally
        {
            SetBusy(false);
        }
    }

    // OnLoad cache + Freeze: the file is not locked (it can be deleted) and the image can cross threads
    private static BitmapImage? LoadThumbnail(string chemin)
    {
        var path = ImageStorage.TryGetFullPath(chemin);
        if (path is null || !File.Exists(path)) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 440;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null; // corrupted file: shown as "File not found"
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        AddButton.IsEnabled = !busy && _storageOk;
        MainButton.IsEnabled = !busy && Selected is { IsMain: false };
        DeleteButton.IsEnabled = !busy && Selected is not null;
    }

    private void ImageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SetBusy(_busy);
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Choose room images",
            Filter = "Images (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp",
            Multiselect = true
        };
        if (picker.ShowDialog(this) != true) return;

        ErrorText.Text = "";
        var errors = new List<string>();
        SetBusy(true);
        foreach (var file in picker.FileNames)
            try
            {
                await _images.AddImageAsync(_type.Id, file);
            }
            catch (Exception ex)
            {
                errors.Add($"{Path.GetFileName(file)}: {ex.Message}");
            }

        await LoadAsync();
        if (errors.Count > 0) ErrorText.Text = string.Join("\n", errors);
    }

    private async void SetMain_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        ErrorText.Text = "";
        SetBusy(true);
        try
        {
            await _images.SetPrincipaleAsync(item.Id);
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Could not set the main image: " + ex.Message;
        }

        await LoadAsync();
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        var note = item.IsMain ? "\nIt is the main image: another image will become the main one." : "";
        if (MessageBox.Show(this, "Delete this image?" + note, "Confirm delete",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        ErrorText.Text = "";
        SetBusy(true);
        try
        {
            await _images.DeleteImageAsync(item.Id);
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Delete failed: " + ex.Message;
        }

        await LoadAsync();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    public sealed record ImageItem(int Id, bool IsMain, BitmapImage? Thumbnail)
    {
        public bool IsMissing => Thumbnail is null;
    }
}