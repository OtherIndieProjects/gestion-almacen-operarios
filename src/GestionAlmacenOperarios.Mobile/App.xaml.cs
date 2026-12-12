using GestionAlmacenOperarios.Shared;

namespace GestionAlmacenOperarios.Mobile;

public partial class App : Microsoft.Maui.Controls.Application
{
    public static LogiFloorClient Client { get; } = new();

    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new NavigationPage(new LoginPage()));
    }
}
