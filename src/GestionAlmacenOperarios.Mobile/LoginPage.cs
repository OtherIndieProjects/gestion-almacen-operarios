using GestionAlmacenOperarios.Mobile.Services;
using GestionAlmacenOperarios.Shared;

namespace GestionAlmacenOperarios.Mobile;

public sealed class LoginPage : ContentPage
{
    private readonly PuestoAppSettings _settings = new();
    private readonly Entry _host = new();
    private readonly Entry _port = new() { Keyboard = Keyboard.Numeric };
    private readonly Entry _user = new();
    private readonly Entry _password = new() { IsPassword = true };
    private readonly Label _error = new() { TextColor = Colors.DarkRed };

    public LoginPage()
    {
        _host.Text = _settings.ServerHost;
        _port.Text = _settings.ServerPort.ToString();
        Title = "Operarios";
        BackgroundColor = Color.FromArgb("#F4F7FB");
        var enter = new Button
        {
            Text = "Entrar",
            BackgroundColor = Color.FromArgb("#0F766E"),
            TextColor = Colors.White,
            FontSize = 20,
            HeightRequest = 56,
            CornerRadius = 12,
        };
        enter.Clicked += OnEnter;
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 24,
                Spacing = 8,
                Children =
                {
                    new Label { Text = "Operarios de nave", FontSize = 28, TextColor = Color.FromArgb("#0F2744") },
                    new Label { Text = "Una tarea por pantalla. Los datos van a Logi Compass.", TextColor = Colors.Gray },
                    LabelOf("Servidor"), _host,
                    LabelOf("Puerto"), _port,
                    new Label { Text = "El departamento lo pone tu ficha al entrar.", TextColor = Colors.Gray },
                    LabelOf("Usuario"), _user,
                    LabelOf("Contraseña"), _password,
                    enter,
                    _error,
                },
            },
        };
    }

    private async void OnEnter(object? sender, EventArgs e)
    {
        _error.Text = "";
        try
        {
            if (!int.TryParse(_port.Text, out var port))
            {
                port = 5088;
            }

            _settings.ServerHost = _host.Text ?? "127.0.0.1";
            _settings.ServerPort = port;
            App.Client.Use(_settings.ServerHost, port);
            await App.Client.LoginAsync(_user.Text?.Trim() ?? "", _password.Text ?? "");
            await Navigation.PushAsync(new MenuPage());
        }
        catch (Exception ex)
        {
            _error.Text = ex.Message;
        }
    }

    private static Label LabelOf(string text) => new() { Text = text, Margin = new Thickness(0, 8, 0, 0) };
}

public sealed class MenuPage : ContentPage
{
    public MenuPage()
    {
        Title = FloorSession.TitleFor(App.Client.Roles);
        BackgroundColor = Color.FromArgb("#F4F7FB");
        var stack = new VerticalStackLayout { Padding = 20, Spacing = 10 };
        stack.Add(new Label
        {
            Text = App.Client.DisplayName + " · " + (App.Client.Department.Length == 0 ? "sin departamento en la ficha" : App.Client.Department),
            TextColor = Colors.Gray,
        });
        foreach (var name in FloorSession.MenuFor(App.Client.Roles, App.Client.Permissions))
        {
            stack.Add(Big(name));
        }

        stack.Add(Big("Puesto"));
        Content = new ScrollView { Content = stack };
    }

    private Button Big(string name)
    {
        var button = new Button
        {
            Text = name,
            FontSize = 20,
            HeightRequest = 64,
            BackgroundColor = name == "Puesto" ? Color.FromArgb("#134E4A") : Color.FromArgb("#0F2744"),
            TextColor = Colors.White,
            CornerRadius = 12,
        };
        button.Clicked += async (_, _) => await Navigation.PushAsync(new TaskPage(name));
        return button;
    }
}
