namespace GestionAlmacenOperarios.Mobile.Services;

public sealed class PuestoAppSettings
{
    private const string KeyHost = "server_host";
    private const string KeyPort = "server_port";

    public string ServerHost
    {
        get => Preferences.Default.Get(KeyHost, "127.0.0.1");
        set => Preferences.Default.Set(KeyHost, (value ?? string.Empty).Trim());
    }

    public int ServerPort
    {
        get => Preferences.Default.Get(KeyPort, 5088);
        set => Preferences.Default.Set(KeyPort, value is > 0 and < 65536 ? value : 5088);
    }
}