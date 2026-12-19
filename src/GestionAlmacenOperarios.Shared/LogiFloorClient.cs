using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace GestionAlmacenOperarios.Shared;

public sealed class LogiFloorClient : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http = new();
    private string _base = "http://127.0.0.1:5088";

    public string AccessToken { get; private set; } = "";
    private string _refresh = "";
    public string Origin => _base;
    public Guid UserId { get; private set; }
    public string UserName { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public IReadOnlyList<string> Roles { get; private set; } = [];
    public IReadOnlyList<string> Permissions { get; private set; } = [];
    public string Department { get; set; } = "";

    public void Use(string host, int port)
    {
        var text = (host ?? string.Empty).Trim();
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            var trimmed = text.TrimEnd('/');
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
                && (uri.Port != 80 && uri.Port != 443 || trimmed.Contains(':', StringComparison.Ordinal)))
            {
                if (!uri.IsDefaultPort || trimmed.Contains($":{uri.Port}", StringComparison.Ordinal))
                {
                    _base = trimmed;
                    return;
                }
            }

            if (Uri.TryCreate(trimmed, UriKind.Absolute, out uri))
            {
                var effective = port is > 0 and < 65536 ? port : (uri.Scheme == "https" ? 443 : 80);
                _base = effective is 80 or 443
                    ? $"{uri.Scheme}://{uri.Host}"
                    : $"{uri.Scheme}://{uri.Host}:{effective}";
                return;
            }
        }

        var hostOnly = text.Trim('/')
            .Replace("http://", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("https://", string.Empty, StringComparison.OrdinalIgnoreCase);
        if (hostOnly.Contains(':', StringComparison.Ordinal)
            && Uri.TryCreate($"http://{hostOnly}", UriKind.Absolute, out var hostWithPort))
        {
            _base = $"{hostWithPort.Scheme}://{hostWithPort.Host}:{hostWithPort.Port}";
            return;
        }

        var p = port is > 0 and < 65536 ? port : 5088;
        _base = $"http://{hostOnly}:{p}";
    }

    public async Task LoginAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        using var response = await _http.PostAsJsonAsync(
            _base + "/api/v1/internal/auth/login",
            new { userName, password },
            Json,
            cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(Extract(body) ?? "No se pudo entrar.");
        }

        using var doc = JsonDocument.Parse(body);
        AccessToken = doc.RootElement.GetProperty("accessToken").GetString() ?? "";
        _refresh = doc.RootElement.TryGetProperty("refreshToken", out var refresh)
            ? refresh.GetString() ?? ""
            : "";
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
        using var me = await _http.GetAsync(_base + "/api/v1/internal/me", cancellationToken);
        var meBody = await me.Content.ReadAsStringAsync(cancellationToken);
        me.EnsureSuccessStatusCode();
        using var meDoc = JsonDocument.Parse(meBody);
        UserId = meDoc.RootElement.GetProperty("id").GetGuid();
        UserName = meDoc.RootElement.GetProperty("userName").GetString() ?? userName;
        EmployeeNumber = Text(meDoc.RootElement, "employeeNumber");
        DisplayName = Text(meDoc.RootElement, "displayName");
        if (DisplayName.Length == 0)
        {
            DisplayName = UserName;
        }

        Department = FloorSession.Normalize(Text(meDoc.RootElement, "department")) ?? "";
        Roles = ReadStrings(meDoc.RootElement, "roles");
        Permissions = ReadStrings(meDoc.RootElement, "permissions");
    }

    public async Task<IReadOnlyList<WarehouseRow>> WarehousesAsync(CancellationToken cancellationToken = default)
    {
        using var doc = await GetAsync("/api/v1/internal/warehouses", cancellationToken);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var rows = new List<WarehouseRow>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("isActive", out var active)
                && active.ValueKind == JsonValueKind.False)
            {
                continue;
            }

            if (item.TryGetProperty("lifecycleStatus", out var life)
                && life.ValueKind == JsonValueKind.String
                && !string.Equals(life.GetString(), "Active", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var row = new WarehouseRow(
                item.GetProperty("id").GetGuid(),
                item.GetProperty("code").GetString() ?? "",
                item.GetProperty("name").GetString() ?? "",
                item.TryGetProperty("siteKind", out var kind) ? kind.GetString() : null,
                item.TryGetProperty("department", out var department) ? department.GetString() : null);
            if (FloorSession.SeesWarehouse(Department, row.SiteKind, row.Department))
            {
                rows.Add(row);
            }
        }

        return rows;
    }

    public async Task HeartbeatAsync(CancellationToken cancellationToken = default)
    {
        await SendAsync(
            HttpMethod.Post,
            "/api/v1/internal/floor/presence",
            new { department = Department, clientApp = "operarios", plantId = (Guid?)null },
            cancellationToken);
    }

    public async Task<string> GetTextAsync(string path, CancellationToken cancellationToken = default)
    {
        using var response = await GetRawAsync(_base + path, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(Extract(body) ?? response.ReasonPhrase ?? "Error");
        }

        return body;
    }

    public async Task<string> SendAsync(
        HttpMethod method,
        string path,
        object? payload,
        CancellationToken cancellationToken = default,
        string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(method, _base + path);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        if (payload is not null)
        {
            request.Content = JsonContent.Create(payload, options: Json);
        }

        using var response = await SendRawAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(Extract(body) ?? response.ReasonPhrase ?? "Error");
        }

        return string.IsNullOrWhiteSpace(body) ? "Hecho." : body;
    }

    public async Task<byte[]> GetBytesAsync(string path, CancellationToken cancellationToken = default)
    {
        using var response = await GetRawAsync(_base + path, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(Extract(body) ?? "No se pudo imprimir la etiqueta.");
        }

        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    public void Dispose() => _http.Dispose();

    private async Task<HttpResponseMessage> GetRawAsync(string url, CancellationToken cancellationToken)
    {
        var response = await _http.GetAsync(url, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized && await TryRefreshAsync(cancellationToken))
        {
            response.Dispose();
            response = await _http.GetAsync(url, cancellationToken);
        }

        return response;
    }

    private async Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var payload = request.Content is null
            ? null
            : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        var media = request.Content?.Headers.ContentType?.MediaType;

        HttpRequestMessage Copy()
        {
            var message = new HttpRequestMessage(request.Method, request.RequestUri);
            if (payload is not null)
            {
                message.Content = new ByteArrayContent(payload);
                if (media is not null)
                {
                    message.Content.Headers.ContentType = new MediaTypeHeaderValue(media);
                }
            }

            return message;
        }

        var response = await _http.SendAsync(Copy(), cancellationToken);
        if (response.StatusCode != System.Net.HttpStatusCode.Unauthorized || !await TryRefreshAsync(cancellationToken))
        {
            return response;
        }

        response.Dispose();
        return await _http.SendAsync(Copy(), cancellationToken);
    }

    private async Task<bool> TryRefreshAsync(CancellationToken cancellationToken)
    {
        if (_refresh.Length == 0)
        {
            return false;
        }

        using var response = await _http.PostAsJsonAsync(
            _base + "/api/v1/internal/auth/refresh",
            new { refreshToken = _refresh },
            Json,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        AccessToken = doc.RootElement.GetProperty("accessToken").GetString() ?? "";
        if (doc.RootElement.TryGetProperty("refreshToken", out var next))
        {
            _refresh = next.GetString() ?? _refresh;
        }

        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
        return AccessToken.Length > 0;
    }

    private async Task<JsonDocument> GetAsync(string path, CancellationToken cancellationToken)
    {
        var body = await GetTextAsync(path, cancellationToken);
        return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "null" : body);
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static IReadOnlyList<string> ReadStrings(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.EnumerateArray().Select(item => item.GetString() ?? "").Where(item => item.Length > 0).ToArray();
    }

    private static string? Extract(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("detail", out var detail))
            {
                return detail.GetString();
            }

            if (doc.RootElement.TryGetProperty("title", out var title))
            {
                return title.GetString();
            }
        }
        catch (JsonException)
        {
            return body.Length > 240 ? body[..240] : body;
        }

        return null;
    }
}

public sealed record WarehouseRow(Guid Id, string Code, string Name, string? SiteKind, string? Department)
{
    public string Label => $"{Code} · {Name}";
}
