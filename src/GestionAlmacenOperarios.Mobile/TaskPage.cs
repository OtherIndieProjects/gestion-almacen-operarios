using GestionAlmacenOperarios.Shared;

namespace GestionAlmacenOperarios.Mobile;

public sealed class TaskPage : ContentPage
{
    private readonly string _name;
    private readonly Dictionary<string, Func<string>> _get = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Action<string>> _set = new(StringComparer.OrdinalIgnoreCase);
    private readonly Label _status = new() { TextColor = Color.FromArgb("#0F766E") };
    private readonly Editor _list = new() { IsReadOnly = true, AutoSize = EditorAutoSizeOption.TextChanges, HeightRequest = 160 };
    private IAsyncDisposable? _watch;

    public TaskPage(string name)
    {
        _name = name;
        Title = name;
        BackgroundColor = Color.FromArgb("#F4F7FB");
        var stack = new VerticalStackLayout { Padding = 20, Spacing = 8 };
        stack.Add(new Label { Text = name, FontSize = 26, TextColor = Color.FromArgb("#0F2744") });
        stack.Add(new Label { Text = FloorDesk.Hint(name), TextColor = Colors.Gray });
        if (FloorDesk.ShowsList(name))
        {
            stack.Add(_list);
            var refresh = new Button { Text = "Actualizar", HeightRequest = 52, FontSize = 18 };
            refresh.Clicked += async (_, _) => await Refresh();
            stack.Add(refresh);
            var useLine = new Button { Text = "Usar línea", HeightRequest = 52, FontSize = 18 };
            useLine.Clicked += (_, _) => Apply(FloorDesk.Pick(CurrentLine()));
            stack.Add(useLine);
        }

        foreach (var (key, label, value) in FloorDesk.Fields(name))
        {
            stack.Add(new Label { Text = label });
            if (key is "extraLines" or "body")
            {
                var editor = new Editor { Text = value, AutoSize = EditorAutoSizeOption.TextChanges, HeightRequest = 100, FontSize = 18 };
                _get[key] = () => editor.Text?.Trim() ?? "";
                _set[key] = text => editor.Text = text;
                stack.Add(editor);
            }
            else
            {
                var entry = new Entry { Text = value, FontSize = 18, HeightRequest = 48 };
                _get[key] = () => entry.Text?.Trim() ?? "";
                _set[key] = text => entry.Text = text;
                stack.Add(entry);
            }
        }

        if (name is "Recepción" or "Movimientos" or "Puesto" or "Preparación" or "Expedición")
        {
            var camera = new Button { Text = "Cámara", HeightRequest = 52, FontSize = 18 };
            camera.Clicked += async (_, _) =>
            {
                var page = new BarcodeScanPage();
                await Navigation.PushAsync(page);
                var value = await page.WaitAsync();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    await ApplyScan(value);
                }
            };
            stack.Add(camera);
        }

        if (FloorDesk.Fields(name).Length > 0 || name != "Inicio")
        {
            var go = new Button
            {
                Text = "Registrar",
                BackgroundColor = Color.FromArgb("#0F766E"),
                TextColor = Colors.White,
                FontSize = 20,
                HeightRequest = 56,
            };
            go.Clicked += async (_, _) => await Submit();
            stack.Add(go);
        }

        stack.Add(_status);
        Content = new ScrollView { Content = stack };
        FloorDevices.ScanReceived += OnScan;
    }

    protected override void OnDisappearing()
    {
        FloorDevices.ScanReceived -= OnScan;
        _ = DropWatchAsync();
        base.OnDisappearing();
    }

    private void OnScan(string payload)
    {
        MainThread.BeginInvokeOnMainThread(async () => await ApplyScan(payload));
    }

    private async Task ApplyScan(string payload)
    {
        if (_set.TryGetValue("scan", out var scan))
        {
            scan(payload);
        }
        else if (_set.TryGetValue("lotCode", out var lot))
        {
            lot(payload);
        }

        if (_name is not ("Recepción" or "Puesto" or "Expedición"))
        {
            return;
        }

        try
        {
            var fill = await FloorDesk.ResolveScanAsync(App.Client, payload);
            Apply(fill);
            if (fill.TryGetValue("__reading", out var reading))
            {
                _status.TextColor = Color.FromArgb("#0F766E");
                _status.Text = reading;
            }
        }
        catch (Exception ex)
        {
            _status.TextColor = Colors.DarkRed;
            _status.Text = ex.Message;
        }
    }

    private string CurrentLine()
    {
        var text = _list.Text ?? "";
        if (text.Length == 0)
        {
            return "";
        }

        var cursor = Math.Clamp(_list.CursorPosition, 0, text.Length);
        var start = text.LastIndexOf('\n', Math.Max(0, cursor - 1));
        var end = text.IndexOf('\n', cursor);
        if (end < 0)
        {
            end = text.Length;
        }

        return text[(start + 1)..end];
    }

    private async Task DropWatchAsync()
    {
        if (_watch is null)
        {
            return;
        }

        var watch = _watch;
        _watch = null;
        await watch.DisposeAsync();
    }

    private async Task ArmWatchAsync()
    {
        await DropWatchAsync();
        if (_name != "Movimientos" || !Guid.TryParse(Values().GetValueOrDefault("warehouseId"), out var warehouseId))
        {
            return;
        }

        try
        {
            _watch = await FloorWatch.ListenAsync(App.Client, warehouseId, () =>
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    if (_name == "Movimientos")
                    {
                        _list.Text = await FloorDesk.LoadAsync(App.Client, "Movimientos", Values());
                    }
                });
            });
        }
        catch (Exception)
        {
            _watch = null;
        }
    }

    private async Task Refresh()
    {
        try
        {
            _list.Text = await FloorDesk.LoadAsync(App.Client, _name, Values());
            await ArmWatchAsync();
        }
        catch (Exception ex)
        {
            _list.Text = ex.Message;
        }
    }

    private async Task Submit()
    {
        _status.TextColor = Color.FromArgb("#0F766E");
        _status.Text = "Enviando…";
        try
        {
            var outcome = await FloorDesk.SubmitAsync(App.Client, _name, Values());
            Apply(outcome.Fill);
            if (outcome.DownloadPath is not null)
            {
                await OpenFile(outcome.DownloadPath, outcome.DownloadName ?? "documento.bin");
            }

            if (outcome.DownloadPath is null && outcome.Message.Contains('\n') && FloorDesk.ShowsList(_name))
            {
                _list.Text = outcome.Message;
                await ArmWatchAsync();
            }

            _status.Text = outcome.Message.Length > 400 ? "Listo. El detalle está arriba." : outcome.Message;
        }
        catch (Exception ex)
        {
            _status.TextColor = Colors.DarkRed;
            _status.Text = ex.Message;
        }
    }

    private async Task OpenFile(string path, string fileName)
    {
        var bytes = await App.Client.GetBytesAsync(path);
        var file = Path.Combine(FileSystem.CacheDirectory, fileName);
        await File.WriteAllBytesAsync(file, bytes);
        await Launcher.OpenAsync(new OpenFileRequest(fileName, new ReadOnlyFile(file)));
    }

    private void Apply(IReadOnlyDictionary<string, string>? fill)
    {
        if (fill is null)
        {
            return;
        }

        foreach (var (key, value) in fill)
        {
            if (_set.TryGetValue(key, out var set))
            {
                set(value);
            }
        }
    }

    private Dictionary<string, string> Values() =>
        _get.ToDictionary(pair => pair.Key, pair => pair.Value(), StringComparer.OrdinalIgnoreCase);
}
