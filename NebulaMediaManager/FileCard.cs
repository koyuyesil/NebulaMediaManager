using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace NebulaMediaManager;

/// <summary>Dosya listesindeki satır: küçük resim, özet, durum ve ilerleme.</summary>
internal sealed partial class FileCard : Grid
{
    private readonly Image _image = new() { Stretch = Stretch.UniformToFill };
    private readonly TextBlock _name = Ui.Text("", "BodyStrong");
    private readonly TextBlock _status = Ui.Secondary();
    private readonly StackPanel _badges = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    private readonly ProgressBar _progress = new() { Maximum = 1, Margin = new Thickness(0, 4, 0, 0) };
    private bool _hasImage;

    public FileCard(FileItem item)
    {
        Item = item;
        Padding = new Thickness(0, 8, 0, 8);
        ColumnSpacing = 12;
        ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });

        var picture = new Grid { Width = 96, Height = 56 };
        picture.Children.Add(Ui.Icon(item.Job.File.Video is null ? "\uE8D6" : "\uE714", 20));
        picture.Children.Add(_image);
        Children.Add(new Border
        {
            Style = Ui.Themed("Border", "Background=@ControlFillColorSecondaryBrush", "CornerRadius=6"),
            VerticalAlignment = VerticalAlignment.Top, Child = picture,
        });

        _name.TextWrapping = TextWrapping.NoWrap;
        _name.TextTrimming = TextTrimming.CharacterEllipsis;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        _status.TextWrapping = TextWrapping.NoWrap;
        _status.VerticalAlignment = VerticalAlignment.Center;
        var text = Ui.Column(4, _name, Ui.Secondary(Describe.File(item.Job.File)), _badges, _progress);
        SetColumn(text, 1);
        Children.Add(text);
        Refresh();
    }

    public FileItem Item { get; }

    public void Refresh()
    {
        _name.Text = Item.Job.File.Name; // yeniden adlandırılmış olabilir
        ToolTipService.SetToolTip(_name, Item.Job.File.Path);
        _badges.Children.Clear();
        _badges.Children.Add(Item.Done ? Ui.Chip("Tamamlandı", Tone.Success) : Item.Failed ? Ui.Chip("Hata", Tone.Critical)
            : Item.Progress is not null ? Ui.Chip("İşleniyor", Tone.Info) : Ui.Chip(Item.StatusText, Ui.ToneOf(Item.Compatibility.Status)));
        _status.Text = Item.Status != "" ? Item.Status : Item.GoalText != "" && !Item.NothingToDo ? "→ " + Item.GoalText : "";
        ToolTipService.SetToolTip(_status, _status.Text == "" ? null : _status.Text);
        _badges.Children.Add(_status);
        _progress.Visibility = Item.Progress is null ? Visibility.Collapsed : Visibility.Visible;
        _progress.Value = Item.Progress ?? 0;
        AutomationProperties.SetName(this, $"{Item.Job.File.Name}, {Item.StatusText}, {_status.Text}");
        if (!_hasImage && Item.Thumbnail is { } bytes) { _hasImage = true; _ = LoadImageAsync(bytes); }
    }

    private async Task LoadImageAsync(byte[] bytes)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer());
            stream.Seek(0);
            var bitmap = new BitmapImage { DecodePixelWidth = 192 };
            await bitmap.SetSourceAsync(stream);
            _image.Source = bitmap;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException) { /* simge görünür kalır */ }
    }
}
