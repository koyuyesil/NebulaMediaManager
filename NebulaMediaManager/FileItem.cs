using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using NebulaMediaManager.Core;

namespace NebulaMediaManager;

/// <summary>Listedeki bir dosya: iş ayarları ve satır görünümü.</summary>
internal sealed class FileItem
{
    private readonly TextBlock _name = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _status = new() { Opacity = 0.7, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Ellipse _dot = new() { Width = 12, Height = 12, VerticalAlignment = VerticalAlignment.Center };
    private readonly ProgressBar _progress = new() { Maximum = 1, Visibility = Visibility.Collapsed };

    public FileItem(MediaFile file)
    {
        Load(file);
        var text = new StackPanel { Spacing = 2, Margin = new Thickness(12, 0, 0, 0) };
        text.Children.Add(_name);
        text.Children.Add(_status);
        text.Children.Add(_progress);
        Grid.SetColumn(text, 1);
        View = new Grid { Tag = this, Padding = new Thickness(0, 8, 0, 8) };
        View.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        View.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        View.Children.Add(_dot);
        View.Children.Add(text);
    }

    public Grid View { get; }
    public Job Job { get; private set; } = null!;
    public Compatibility Compatibility { get; private set; } = null!;
    /// <summary>Ses dosyası: hedef seçilmedikçe yalnızca etiketleri yerinde güncellenir.</summary>
    public bool TagsOnly { get; set; }
    public bool Done { get; private set; }
    public bool Edited { get; private set; }
    /// <summary>Kullanıcı bir şey değiştirmediyse yapılacak iş yok.</summary>
    public bool NothingToDo => !Edited && (TagsOnly || Compatibility.Status == CompatibilityStatus.Approved);

    public void Load(MediaFile file)
    {
        Job = new Job(file);
        Compatibility = CompatibilityChecker.Check(file);
        TagsOnly = file.Video is null;
        // Ses etiketleri yerinde değişir; ek alanlar ancak kullanıcı isterse silinir.
        Job.CleanTags = !TagsOnly;
        _name.Text = file.Name;
        ToolTipService.SetToolTip(_name, file.Path);
        _dot.Fill = new SolidColorBrush(Compatibility.Status switch
        {
            CompatibilityStatus.Approved => Colors.LimeGreen,
            CompatibilityStatus.FixWithoutEncoding => Colors.DodgerBlue,
            CompatibilityStatus.Partial => Colors.Orange,
            _ => Colors.OrangeRed,
        });
        MarkChanged();
        Edited = false;
    }

    public string StatusText => Compatibility.Status switch
    {
        CompatibilityStatus.Approved => "Onaylı",
        CompatibilityStatus.FixWithoutEncoding => "Kodlamadan düzeltilebilir",
        CompatibilityStatus.Partial => "Kısmen uyumlu",
        _ => "Encode önerilir",
    };

    public void MarkChanged()
    {
        Done = false;
        Edited = true;
        _status.Text = StatusText + (TagsOnly ? " · yalnızca etiketler" : "");
    }

    public void ShowProgress(double value)
    {
        _progress.Visibility = Visibility.Visible;
        _progress.Value = value;
        _status.Text = $"İşleniyor %{value * 100:0}";
    }

    public void Finish(string text, bool done)
    {
        Done = done;
        _progress.Visibility = Visibility.Collapsed;
        _status.Text = text;
        ToolTipService.SetToolTip(_status, text);
    }
}
