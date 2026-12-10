using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Arcadia.Services;
using Arcadia.ViewModels;
using Microsoft.Win32;

namespace Arcadia.Views;

public partial class PlayerDnaDialog : UserControl
{
    public PlayerDnaDialog() => InitializeComponent();

    /// <summary>The card drawn at twice its size (sharp on any screen and when shared).</summary>
    private BitmapSource RenderCard()
    {
        const double scale = 2;
        var w = Card.ActualWidth;
        var h = Card.ActualHeight;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(new VisualBrush(Card) { Stretch = Stretch.None }, null, new Rect(0, 0, w, h));
        var bitmap = new RenderTargetBitmap((int)(w * scale), (int)(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Enregistrer mon ADN de joueur",
            Filter = "Image PNG|*.png",
            FileName = $"ADN de joueur {DateTime.Today:yyyy-MM-dd}.png",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(RenderCard()));
            using (var stream = File.Create(dialog.FileName)) encoder.Save(stream);
            MainViewModel.Instance?.ShowToast("Image enregistrée", ToastKind.Success, "Ouvrir le dossier",
                () => System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{dialog.FileName}\""));
        }
        catch (Exception ex)
        {
            Log.Warn($"DNA export: {ex.Message}");
            MainViewModel.Instance?.ShowToast($"Impossible d'enregistrer l'image : {ex.Message}", ToastKind.Error);
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetImage(RenderCard());
            MainViewModel.Instance?.ShowToast("Image copiée : colle-la où tu veux (Ctrl+V)", ToastKind.Success);
        }
        catch (Exception ex) { MainViewModel.Instance?.ShowToast($"Impossible de copier l'image : {ex.Message}", ToastKind.Error); }
    }
}
