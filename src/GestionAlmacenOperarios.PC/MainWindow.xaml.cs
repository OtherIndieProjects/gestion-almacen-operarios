using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GestionAlmacenOperarios.Shared;

namespace GestionAlmacenOperarios.PC;

public partial class MainWindow : Window
{
    private readonly LogiFloorClient _client = new();
    private readonly Dictionary<string, TextBox> _fields = new(StringComparer.OrdinalIgnoreCase);
    private PuestoSettings _puesto = PuestoSettings.Load();
    private IAsyncDisposable? _watch;
    private string _screen = "Inicio";

    public MainWindow()
    {
        InitializeComponent();
        HostBox.Text = _puesto.ServerHost;
        PortBox.Text = _puesto.ServerPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        FloorDevices.ScanReceived += OnScan;
    }

    private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        ReadPuesto();
        _puesto.Save();
    }

    private void ReadPuesto()
    {
        _puesto.ServerHost = (HostBox.Text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(_puesto.ServerHost))
        {
            _puesto.ServerHost = "127.0.0.1";
        }

        _puesto.ServerPort = int.TryParse(PortBox.Text, out var port) ? port : 5088;
    }

    private async void OnLogin(object sender, RoutedEventArgs e)
    {
        LoginError.Text = "";
        try
        {
            if (!int.TryParse(PortBox.Text, out var port))
            {
                port = 5088;
            }

            ReadPuesto();
            _puesto.Save();
            _client.Use(HostBox.Text, port);
            await _client.LoginAsync(UserBox.Text.Trim(), PasswordBox.Password);
            RoleText.Text = FloorSession.TitleFor(_client.Roles);
            var departmentText = _client.Department.Length == 0 ? "sin departamento en la ficha" : _client.Department;
            WhoText.Text = $"{_client.DisplayName} · {departmentText}";
            MenuHost.Children.Clear();
            foreach (var name in FloorSession.MenuFor(_client.Roles, _client.Permissions))
            {
                var button = MenuButton(name);
                var captured = name;
                button.Click += (_, _) => Show(captured);
                MenuHost.Children.Add(button);
            }

            LoginView.Visibility = Visibility.Collapsed;
            ShellView.Visibility = Visibility.Visible;
            Show("Inicio");
        }
        catch (Exception ex)
        {
            LoginError.Text = ex.Message;
        }
    }

    private void OnDevices(object sender, RoutedEventArgs e) => Show("Puesto");

    private static Button MenuButton(string caption) => new()
    {
        Content = caption,
        Margin = new Thickness(0, 0, 0, 6),
        Padding = new Thickness(12, 10, 12, 10),
        HorizontalContentAlignment = HorizontalAlignment.Left,
        Background = Brushes.Transparent,
        Foreground = Brushes.White,
        BorderThickness = new Thickness(0),
        FontSize = 15,
        Cursor = System.Windows.Input.Cursors.Hand,
    };

    private void Show(string name)
    {
        _ = DropWatchAsync();
        _screen = name;
        _fields.Clear();
        WorkHost.Children.Clear();
        WorkHost.Children.Add(Heading(name, FloorDesk.Hint(name)));
        if (FloorDesk.ShowsList(name))
        {
            var list = new TextBox
            {
                IsReadOnly = true,
                IsReadOnlyCaretVisible = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 180,
                AcceptsReturn = true,
                Margin = new Thickness(0, 0, 0, 12),
                Padding = new Thickness(8),
            };
            _fields["__list"] = list;
            WorkHost.Children.Add(list);
            WorkHost.Children.Add(Action("Actualizar", () => RefreshList(name, list)));
            WorkHost.Children.Add(Action("Usar línea", () =>
            {
                var index = list.GetLineIndexFromCharacterIndex(list.CaretIndex);
                Apply(FloorDesk.Pick(list.GetLineText(index)));
                return Task.CompletedTask;
            }));
            list.MouseDoubleClick += (_, _) =>
            {
                var index = list.GetLineIndexFromCharacterIndex(list.CaretIndex);
                Apply(FloorDesk.Pick(list.GetLineText(index)));
            };
        }

        foreach (var field in FloorDesk.Fields(name))
        {
            WorkHost.Children.Add(new TextBlock { Text = field.Label, Margin = new Thickness(0, 8, 0, 4) });
            var box = new TextBox { Text = field.Value, Padding = new Thickness(8), FontSize = 15 };
            if (field.Key.Equals("scan", StringComparison.OrdinalIgnoreCase))
            {
                box.KeyDown += async (_, key) =>
                {
                    if (key.Key != System.Windows.Input.Key.Enter)
                    {
                        return;
                    }

                    key.Handled = true;
                    var payload = box.Text.Trim();
                    if (payload.Length == 0)
                    {
                        return;
                    }

                    try
                    {
                        var fill = await FloorDesk.ResolveScanAsync(_client, payload);
                        Apply(fill);
                        if (fill.TryGetValue("__reading", out var reading))
                        {
                            var status = WorkHost.Children.OfType<TextBlock>().LastOrDefault();
                            if (status is not null)
                            {
                                status.Text = reading;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        var status = WorkHost.Children.OfType<TextBlock>().LastOrDefault();
                        if (status is not null)
                        {
                            status.Text = ex.Message;
                        }
                    }
                };
            }
            if (field.Key is "extraLines" or "body")
            {
                box.AcceptsReturn = true;
                box.TextWrapping = TextWrapping.Wrap;
                box.MinHeight = 80;
            }

            _fields[field.Key] = box;
            WorkHost.Children.Add(box);
        }

        if (FloorDesk.Fields(name).Length > 0 || name != "Inicio")
        {
            WorkHost.Children.Add(Action("Registrar", () => Submit(name)));
        }

        var status = new TextBlock { Margin = new Thickness(0, 14, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(15, 118, 110)) };
        WorkHost.Children.Add(status);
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

    private async Task ArmWatchAsync(string name)
    {
        await DropWatchAsync();
        if (name != "Movimientos" || !Guid.TryParse(Values().GetValueOrDefault("warehouseId"), out var warehouseId))
        {
            return;
        }

        try
        {
            _watch = await FloorWatch.ListenAsync(_client, warehouseId, () =>
            {
                Dispatcher.InvokeAsync(async () =>
                {
                    if (_screen == "Movimientos" && _fields.TryGetValue("__list", out var list))
                    {
                        list.Text = await FloorDesk.LoadAsync(_client, "Movimientos", Values());
                    }
                });
            });
        }
        catch (Exception)
        {
            _watch = null;
        }
    }

    private async Task RefreshList(string name, TextBox list)
    {
        try
        {
            list.Text = await FloorDesk.LoadAsync(_client, name, Values());
            await ArmWatchAsync(name);
        }
        catch (Exception ex)
        {
            list.Text = ex.Message;
        }
    }

    private async Task Submit(string name)
    {
        var status = WorkHost.Children.OfType<TextBlock>().Last();
        status.Text = "Enviando…";
        try
        {
            var outcome = await FloorDesk.SubmitAsync(_client, name, Values());
            Apply(outcome.Fill);
            if (outcome.DownloadPath is not null)
            {
                await OpenFile(outcome.DownloadPath, outcome.DownloadName ?? "documento.bin");
            }

            if (outcome.DownloadPath is null
                && outcome.Message.Contains('\n')
                && _fields.TryGetValue("__list", out var list))
            {
                list.Text = outcome.Message;
                await ArmWatchAsync(name);
            }

            status.Foreground = new SolidColorBrush(Color.FromRgb(15, 118, 110));
            status.Text = outcome.Message.Length > 400 && _fields.ContainsKey("__list") ? "Listo. El detalle está arriba." : outcome.Message;
        }
        catch (Exception ex)
        {
            status.Foreground = Brushes.Firebrick;
            status.Text = ex.Message;
        }
    }

    private async Task QueueLabelAsync(string zpl)
    {
        var owner = _client.Department == "vehiculos" ? "vehiculos" : "productos";
        using var doc = JsonDocument.Parse(await _client.GetTextAsync($"/api/v1/internal/devices?ownerApp={owner}"));
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        Guid? printer = null;
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("kind", out var kind)
                && string.Equals(kind.GetString(), "printer", StringComparison.OrdinalIgnoreCase))
            {
                printer = item.GetProperty("id").GetGuid();
                break;
            }
        }

        if (printer is not Guid id)
        {
            return;
        }

        await _client.SendAsync(
            HttpMethod.Post,
            $"/api/v1/internal/devices/{id:D}/print-jobs",
            new { payload = zpl });
    }

    private async Task OpenFile(string path, string fileName)
    {
        if (!string.IsNullOrWhiteSpace(_puesto.LabelPrinter)
            && path.Contains("/label.png", StringComparison.OrdinalIgnoreCase))
        {
            var zpl = await _client.GetTextAsync(path.Replace("/label.png", "/label.zpl", StringComparison.OrdinalIgnoreCase));
            await QueueLabelAsync(zpl);
        }

        var bytes = await _client.GetBytesAsync(path);
        var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), fileName);
        await System.IO.File.WriteAllBytesAsync(file, bytes);
        Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
    }

    private async void OnScan(string payload)
    {
        await Dispatcher.InvokeAsync(async () =>
        {
            if (_fields.TryGetValue("scan", out var box))
            {
                box.Text = payload;
            }
            else if (_fields.TryGetValue("lotCode", out var lot))
            {
                lot.Text = payload;
            }

            if (_screen is not ("Recepción" or "Puesto" or "Expedición"))
            {
                return;
            }

            try
            {
                var fill = await FloorDesk.ResolveScanAsync(_client, payload);
                Apply(fill);
                if (fill.TryGetValue("__reading", out var reading))
                {
                    var status = WorkHost.Children.OfType<TextBlock>().LastOrDefault();
                    if (status is not null)
                    {
                        status.Text = reading;
                    }
                }
            }
            catch (Exception ex)
            {
                var status = WorkHost.Children.OfType<TextBlock>().LastOrDefault();
                if (status is not null)
                {
                    status.Text = ex.Message;
                }
            }
        });
    }

    private void Apply(IReadOnlyDictionary<string, string>? fill)
    {
        if (fill is null)
        {
            return;
        }

        foreach (var (key, value) in fill)
        {
            if (_fields.TryGetValue(key, out var box))
            {
                box.Text = value;
            }
        }
    }

    private Dictionary<string, string> Values() =>
        _fields
            .Where(pair => !pair.Key.StartsWith("__", StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key, pair => pair.Value.Text.Trim(), StringComparer.OrdinalIgnoreCase);

    private static UIElement Heading(string title, string hint)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 28, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(15, 39, 68)) });
        panel.Children.Add(new TextBlock { Text = hint, Margin = new Thickness(0, 6, 0, 12), Foreground = new SolidColorBrush(Color.FromRgb(92, 107, 122)), TextWrapping = TextWrapping.Wrap });
        return panel;
    }

    private Button Action(string caption, Func<Task> work)
    {
        var button = new Button
        {
            Content = caption,
            Margin = new Thickness(0, 16, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = new SolidColorBrush(Color.FromRgb(15, 118, 110)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontSize = 16,
        };
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try
            {
                await work();
            }
            finally
            {
                button.IsEnabled = true;
            }
        };
        return button;
    }
}
