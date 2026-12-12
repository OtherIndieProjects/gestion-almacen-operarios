using Microsoft.AspNetCore.SignalR.Client;

namespace GestionAlmacenOperarios.Shared;

public sealed class FloorWatch : IAsyncDisposable
{
    private readonly HubConnection _connection;

    private FloorWatch(HubConnection connection) => _connection = connection;

    public static async Task<FloorWatch?> ListenAsync(
        LogiFloorClient client,
        Guid warehouseId,
        Action changed,
        CancellationToken cancellationToken = default)
    {
        if (warehouseId == Guid.Empty || string.IsNullOrWhiteSpace(client.AccessToken))
        {
            return null;
        }

        var connection = new HubConnectionBuilder()
            .WithUrl(client.Origin + "/hubs/operations", options =>
            {
                options.AccessTokenProvider = () => Task.FromResult<string?>(client.AccessToken);
            })
            .WithAutomaticReconnect()
            .Build();
        connection.On<string>("stockChanged", _ => changed());
        await connection.StartAsync(cancellationToken);
        await connection.InvokeAsync("SubscribeWarehouse", warehouseId.ToString("D"), cancellationToken);
        return new FloorWatch(connection);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _connection.DisposeAsync();
        }
        catch (Exception)
        {
            // The warehouse list still works if the live channel drops.
        }
    }
}
