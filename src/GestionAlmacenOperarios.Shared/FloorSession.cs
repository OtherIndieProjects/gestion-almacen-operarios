namespace GestionAlmacenOperarios.Shared;

public static class FloorSession
{
    public static IReadOnlyList<string> MenuFor(IEnumerable<string> roles) =>
        MenuFor(roles, null);

    public static IReadOnlyList<string> MenuFor(IEnumerable<string> roles, IEnumerable<string>? permissions)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            foreach (var item in ItemsFor(role))
            {
                set.Add(item);
            }
        }

        if (permissions is not null)
        {
            var held = new HashSet<string>(permissions, StringComparer.Ordinal);
            set.RemoveWhere(item => !Allows(item, held));
            set.Add("Inicio");
        }

        if (set.Count == 0)
        {
            return ["Inicio"];
        }

        return Order.Where(set.Contains).ToArray();
    }

    private static bool Allows(string item, HashSet<string> permissions) => item switch
    {
        "Inicio" => true,
        "Llegadas" => permissions.Contains("Stock.Read"),
        "Recepción" => permissions.Contains("GoodsReceipt.Post"),
        "Movimientos" => permissions.Contains("Stock.Transfer") || permissions.Contains("Stock.Read"),
        "Preparación" => permissions.Contains("SalesOrder.Prepare"),
        "Compañeros" => permissions.Contains("Chat.Read"),
        "Expedición" => permissions.Contains("Delivery.Post"),
        "CMR" => permissions.Contains("Cmr.Manage"),
        "Albaranes" => permissions.Contains("DeliveryNote.Manage"),
        "Calidad" => permissions.Contains("Stock.Adjust"),
        "Fabricación" => permissions.Contains("Production.Complete"),
        "Devoluciones" => permissions.Contains("Return.Manage"),
        "Inventario" => permissions.Contains("Stock.Count") || permissions.Contains("Stock.Read"),
        "Cierres" => permissions.Contains("SalesOrder.Close"),
        "Transportistas" => permissions.Contains("Carrier.Manage"),
        "Informes" => permissions.Contains("Report.Read"),
        "Aprobaciones" => permissions.Contains("Approval.Decide"),
        "Facturas" => permissions.Contains("Invoice.Issue") || permissions.Contains("Invoice.Print"),
        _ => false,
    };

    public static string TitleFor(IEnumerable<string> roles)
    {
        var list = roles as IReadOnlyCollection<string> ?? roles.ToArray();
        if (list.Any(role => Same(role, "Coordinador")))
        {
            return "Coordinador";
        }

        if (list.Any(role => Same(role, "Almacen") || Same(role, "Admin") || Same(role, "Gerente")))
        {
            return "Almacén";
        }

        if (list.Any(role => Same(role, "Encargado")))
        {
            return "Encargado";
        }

        if (list.Any(role => Same(role, "Administrativo")))
        {
            return "Administrativo";
        }

        if (list.Any(role => Same(role, "Operario")))
        {
            return "Operario";
        }

        return "Sin rango de nave";
    }

    private static bool Same(string role, string expected) =>
        role.Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<string> ItemsFor(string role)
    {
        if (Same(role, "Admin") || Same(role, "Gerente"))
        {
            return Direccion;
        }

        if (Same(role, "Almacen"))
        {
            return Almacen;
        }

        if (Same(role, "Coordinador"))
        {
            return Coordinador;
        }

        if (Same(role, "Encargado"))
        {
            return Encargado;
        }

        if (Same(role, "Administrativo"))
        {
            return Administrativo;
        }

        if (Same(role, "Operario"))
        {
            return Operario;
        }

        return [];
    }

    public static bool SeesWarehouse(string? userDepartment, string? siteKind, string? warehouseDepartment)
    {
        var user = Normalize(userDepartment);
        var marked = Normalize(warehouseDepartment);
        var place = marked ?? siteKind switch
        {
            "Campa" => "vehiculos",
            "Almacen" => "productos",
            _ => null,
        };
        return user is not null && place == user;
    }

    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim().ToLowerInvariant();
        return text is "productos" or "vehiculos" ? text : null;
    }

    private static readonly string[] Order =
    [
        "Inicio", "Llegadas", "Recepción", "Movimientos", "Preparación", "Compañeros",
        "Expedición", "CMR", "Albaranes", "Calidad", "Fabricación", "Devoluciones", "Inventario",
        "Cierres", "Transportistas", "Informes", "Aprobaciones", "Facturas",
    ];

    private static readonly string[] Operario =
    [
        "Inicio", "Recepción", "Movimientos", "Preparación", "Compañeros",
    ];

    private static readonly string[] Encargado =
    [
        ..Operario,
        "Llegadas", "Expedición", "CMR", "Albaranes",
        "Calidad", "Fabricación", "Devoluciones", "Inventario",
    ];

    private static readonly string[] Coordinador =
    [
        ..Encargado,
        "Cierres", "Transportistas", "Informes", "Aprobaciones",
    ];

    private static readonly string[] Direccion =
    [
        ..Coordinador,
        "Facturas",
    ];

    private static readonly string[] Almacen =
    [
        "Inicio",
        "Movimientos", "Preparación", "Compañeros",
        "Expedición", "CMR", "Albaranes", "Calidad", "Inventario",
        "Cierres", "Transportistas", "Informes", "Facturas",
    ];

    private static readonly string[] Administrativo =
    [
        "Inicio", "Llegadas", "Recepción", "Compañeros",
        "Expedición", "CMR", "Albaranes",
        "Transportistas", "Cierres", "Facturas",
    ];
}

public static class FloorDevices
{
    public static event Action<string>? ScanReceived;

    public static void PublishScan(string payload)
    {
        if (!string.IsNullOrWhiteSpace(payload))
        {
            ScanReceived?.Invoke(payload.Trim());
        }
    }

    public static bool TryParseStableKilograms(string? line, out decimal kilograms)
    {
        kilograms = 0;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var text = line.Trim();
        if (text.Contains('?', StringComparison.Ordinal)
            || text.Contains("unstable", StringComparison.OrdinalIgnoreCase)
            || text.Contains("motion", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var sics = System.Text.RegularExpressions.Regex.Match(text, @"^S\s+([SDIL+\-])\s*(.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (sics.Success)
        {
            return sics.Groups[1].Value.Equals("S", StringComparison.OrdinalIgnoreCase)
                && TryMass(sics.Groups[2].Value, out kilograms);
        }

        var and = System.Text.RegularExpressions.Regex.Match(text, @"^(ST|US|OL)\s*,\s*(.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (and.Success)
        {
            return and.Groups[1].Value.Equals("ST", StringComparison.OrdinalIgnoreCase)
                && TryMass(and.Groups[2].Value, out kilograms);
        }

        var nci = System.Text.RegularExpressions.Regex.Match(text, @"^([OU])\s*([+-]?\d.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (nci.Success && TryMass(nci.Groups[2].Value, out _))
        {
            return false;
        }

        return TryMass(text, out kilograms);
    }

    private static bool TryMass(string text, out decimal kilograms)
    {
        kilograms = 0;
        var match = System.Text.RegularExpressions.Regex.Match(text, @"([+-]?\d+(?:[.,]\d+)?)\s*(kg|g|lb|lbs|oz)(?![A-Za-z])", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!match.Success
            || !decimal.TryParse(match.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        kilograms = match.Groups[2].Value.ToLowerInvariant() switch
        {
            "g" => value / 1000m,
            "lb" or "lbs" => value * 0.45359237m,
            "oz" => value * 0.028349523125m,
            _ => value,
        };
        return kilograms > 0;
    }
}
