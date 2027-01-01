using System;
using System.IO;
using AudioSwitcher.Presentation;
using FortyOne.AudioSwitcher;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace AudioSwitcher.WinUI.Controls;

public sealed class DeviceArtworkIcon : Grid
{
    private readonly Image image = new() { Width = 24, Height = 24, Stretch = Stretch.Uniform };
    private readonly FontIcon fallback = new() { FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 18, VerticalAlignment = VerticalAlignment.Center };
    private int generation;

    private void FitArtwork()
    {
        var side = Math.Max(12, Math.Min(ActualWidth > 0 ? ActualWidth : Width, ActualHeight > 0 ? ActualHeight : Height) - 4);
        if (double.IsNaN(side) || side <= 0) side = 24;
        image.Width = side;
        image.Height = side;
    }

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(DeviceArtworkIcon), new PropertyMetadata("", OnChanged));
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(string), typeof(DeviceArtworkIcon), new PropertyMetadata("", OnChanged));
    public static readonly DependencyProperty CaptureProperty = DependencyProperty.Register(nameof(Capture), typeof(bool), typeof(DeviceArtworkIcon), new PropertyMetadata(false, OnChanged));
    public static readonly DependencyProperty BadgesProperty = DependencyProperty.Register(nameof(Badges), typeof(string), typeof(DeviceArtworkIcon), new PropertyMetadata("", OnChanged));

    public DeviceArtworkIcon()
    {
        Width = 28;
        Height = 28;
        VerticalAlignment = VerticalAlignment.Center;
        Children.Add(image);
        Children.Add(fallback);
        Loaded += (_, _) => Refresh();
        SizeChanged += (_, _) => FitArtwork();
    }

    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public bool Capture { get => (bool)GetValue(CaptureProperty); set => SetValue(CaptureProperty, value); }
    public string Badges { get => (string)GetValue(BadgesProperty); set => SetValue(BadgesProperty, value); }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((DeviceArtworkIcon)d).Refresh();

    private async void Refresh()
    {
        var token = ++generation;
        var kind = string.IsNullOrWhiteSpace(Kind)
            ? DeviceArtworkRenderer.Kind(Label ?? "", "", "", Capture)
            : Kind;
        fallback.Glyph = DeviceGlyphs.ForKind(kind);
        if (string.IsNullOrWhiteSpace(Label) && string.IsNullOrWhiteSpace(Kind))
        {
            image.Visibility = Visibility.Collapsed;
            fallback.Visibility = Visibility.Collapsed;
            return;
        }
        if (Label is "—" or "Checking…" or "Unavailable" or "No override active")
        {
            image.Visibility = Visibility.Collapsed;
            fallback.Visibility = Visibility.Collapsed;
            return;
        }
        try
        {
            var png = DeviceArtworkRenderer.Png(kind, 32, Capture, Badges ?? "");
            var bitmap = new BitmapImage();
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(png);
                await writer.StoreAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            await bitmap.SetSourceAsync(stream);
            if (token != generation) return;
            image.Source = bitmap;
            image.Visibility = Visibility.Visible;
            fallback.Visibility = Visibility.Collapsed;
        }
        catch
        {
            if (token != generation) return;
            image.Visibility = Visibility.Collapsed;
            fallback.Visibility = Visibility.Visible;
        }
    }
}
