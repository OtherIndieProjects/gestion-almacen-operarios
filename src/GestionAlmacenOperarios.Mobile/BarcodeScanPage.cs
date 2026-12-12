using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace GestionAlmacenOperarios.Mobile;

public sealed class BarcodeScanPage : ContentPage
{
    private readonly TaskCompletionSource<string?> _done = new();
    private bool _closed;

    public BarcodeScanPage()
    {
        Title = "Cámara";
        var reader = new CameraBarcodeReaderView
        {
            Options = new BarcodeReaderOptions
            {
                Formats = BarcodeFormat.Ean13 | BarcodeFormat.Ean8 | BarcodeFormat.UpcA
                    | BarcodeFormat.Code128 | BarcodeFormat.Itf
                    | BarcodeFormat.QrCode | BarcodeFormat.DataMatrix,
                AutoRotate = true,
                Multiple = false,
            },
            HeightRequest = 360,
        };
        reader.BarcodesDetected += OnDetected;
        var cancel = new Button { Text = "Cancelar", HeightRequest = 52, FontSize = 18 };
        cancel.Clicked += async (_, _) => await Close(null);
        Content = new VerticalStackLayout
        {
            Padding = 16,
            Spacing = 12,
            Children =
            {
                new Label { Text = "Apunta al código de barras o al QR.", FontSize = 18 },
                reader,
                cancel,
            },
        };
    }

    public Task<string?> WaitAsync() => _done.Task;

    private async void OnDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        var value = e.Results?.FirstOrDefault()?.Value;
        if (!string.IsNullOrWhiteSpace(value))
        {
            await Close(value.Trim());
        }
    }

    private async Task Close(string? value)
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        _done.TrySetResult(value);
        if (Navigation.NavigationStack.Contains(this))
        {
            await Navigation.PopAsync();
        }
    }
}
