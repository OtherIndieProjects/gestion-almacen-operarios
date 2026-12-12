using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GestionAlmacenOperarios.Shared;

public sealed record FloorOutcome(
    string Message,
    IReadOnlyDictionary<string, string>? Fill = null,
    string? DownloadPath = null,
    string? DownloadName = null);

public static class FloorDesk
{
    private const string Api = "/api/v1/internal";

    public static bool ShowsList(string name) => name is
        "Inicio" or "Compañeros" or "Transportistas" or "Informes" or "Aprobaciones" or "Facturas"
        or "Recepción" or "Movimientos" or "Preparación" or "Expedición" or "Calidad"
        or "Fabricación" or "Devoluciones" or "Inventario" or "Cierres";

    public static string Hint(string name) => name switch
    {
        "Inicio" => "El departamento sale de tu ficha. Sin departamento no hay naves. Una nave inactiva o sin marca no aparece. Aquí también cambias la contraseña.",
        "Llegadas" => "Aviso de que el transporte llega. No es un patio de camiones. Acción: avisar o llegar.",
        "Recepción" => "Acción: registrar, escanear, pedidos o pdf. Pulsa una línea para rellenar el pedido o la recepción. Más líneas: id;cantidad;lote;caducidad;dueño.",
        "Movimientos" => "Acción: ubicar, poner, reponer, bajos, hueco, lotes, diario o mios. Poner sale de la raíz. Reponer deja el motivo reposición. El hueco solo se consulta.",
        "Preparación" => "Acción: unir, picks, confirmar, preparado, salir, forzar u olas. La lista es la cola y las olas ya liberadas. Pulsa una línea para rellenar el pedido.",
        "Compañeros" => "Acción: presencia, canales, leer o escribir. El canal es el de tu departamento. El privado a otro departamento lo rechaza Logi.",
        "Expedición" => "Acción: entregar, bulto o rutas. La lista trae entregas y paradas, con km y tarifa, sin editarlos. No hay salto de FEFO.",
        "CMR" => "Documento de transporte. No baja stock. Matrícula, transportista y al menos un bulto. Acción pdf descarga el emitido.",
        "Albaranes" => "PDF del albarán de una entrega ya contabilizada, o la lista de empaque. No crea la entrega.",
        "Calidad" => "Acción: estado, inspeccion, hold, soltar, rechazar, listar o certificado. El certificado es un solo texto. El plan de inspección se crea en oficina.",
        "Fabricación" => "Acción: parte u ordenes. Parte de buena y merma. Sin ubicaciones, al cubrir la orden se contabiliza en la raíz. Las órdenes solo se listan.",
        "Devoluciones" => "Acción: recibir, entrada o salida. Recibir marca la RMA que se creó en Studio. Entrada y salida mueven stock con motivo. Aquí no se crea la RMA.",
        "Inventario" => "Acción: ajuste, borrador, contabilizar, descartar, diario, revertir, traspaso, minimo o cuadre. El traspaso exige motivo y el otro almacén de tu departamento. El cuadre no ajusta.",
        "Cierres" => "Acción: venta, compra, anular o departamento. No crea pedidos. Anular exige motivo. El departamento es productos o vehiculos.",
        "Transportistas" => "Listado, o alta con código y nombre. Sin tarifas ni rutas.",
        "Facturas" => "Imprime el PDF de una factura ya emitida. No emite ni rectifica.",
        "Informes" => "Bajo mínimo, solicitudes, antigüedad, OTIF, pedidos por estado y stock valorado. Acción: consultar, bajas, aprobar-baja o rechazar-baja. No se generan solicitudes ni se crean artículos.",
        "Aprobaciones" => "Acción: aprobar o rechazar. No puedes decidir tu propia solicitud.",
        "Puesto" => "Enter en la lectura rellena lote, caducidad y cantidad. La etiqueta sale igual sin báscula. Un peso solo vale si la báscula está estable.",
        _ => "",
    };

    public static (string Key, string Label, string Value)[] Fields(string name) => name switch
    {
        "Inicio" =>
        [
            ("currentPassword", "Contraseña actual", ""),
            ("newPassword", "Contraseña nueva", ""),
        ],
        "Llegadas" =>
        [
            ("action", "Acción: avisar o llegar", "avisar"),
            ("warehouseId", "Almacén", ""),
            ("carrierId", "Transportista", ""),
            ("purchaseOrderId", "Pedido de compra", ""),
            ("expectedDate", "Fecha prevista", Today()),
            ("note", "Nota", ""),
            ("arrivalId", "Aviso, si marcas la llegada", ""),
        ],
        "Recepción" =>
        [
            ("action", "Acción: registrar, escanear, pedidos o pdf", "registrar"),
            ("scan", "Lectura GS1", ""),
            ("purchaseOrderId", "Pedido de compra", ""),
            ("purchaseOrderLineId", "Línea", ""),
            ("documentDate", "Fecha del documento", Today()),
            ("quantity", "Cantidad", ""),
            ("warehouseId", "Almacén, si no es el del pedido", ""),
            ("carrierId", "Transportista", ""),
            ("ownerCustomerId", "Dueño, si no es stock de la casa", ""),
            ("lotCode", "Lote", ""),
            ("lotExpiryDate", "Caducidad", ""),
            ("productionDate", "Fecha de producción", ""),
            ("bestBefore", "Consumir preferente", ""),
            ("supplierItemCode", "Código del proveedor", ""),
            ("supplierLotCode", "Lote del proveedor", ""),
            ("serial", "Serie", ""),
            ("temperatureC", "Temperatura", ""),
            ("gs1Extra", "GS1 AI 91-99", ""),
            ("acceptSupplierMismatch", "El encargado acepta diferencia (si)", ""),
            ("supplierMismatchReason", "Motivo de la diferencia", ""),
            ("extraLines", "Más líneas: id;cantidad;lote;caducidad;dueño", ""),
            ("goodsReceiptId", "Recepción, si reimprimes su PDF", ""),
        ],
        "Movimientos" =>
        [
            ("action", "Acción: ubicar, poner, reponer, bajos, hueco, lotes, diario, mios", "ubicar"),
            ("scan", "Lectura, si consultas el hueco", ""),
            ("materialId", "Artículo", ""),
            ("warehouseId", "Almacén", ""),
            ("sourceLocationId", "Origen", ""),
            ("destinationLocationId", "Destino o hueco consultado", ""),
            ("quantity", "Cantidad", ""),
            ("lotId", "Lote", ""),
            ("reason", "Motivo", "ubicar"),
        ],
        "Preparación" =>
        [
            ("salesOrderId", "Pedido de venta", ""),
            ("action", "Acción: unir, picks, confirmar, preparado, salir, forzar, olas", "unir"),
            ("mode", "Modo Exclusive u Open", "Exclusive"),
            ("pickId", "Línea de picking, si confirmas", ""),
            ("confirmedQuantity", "Cantidad confirmada", ""),
            ("shortReason", "Motivo del faltante", ""),
        ],
        "Compañeros" =>
        [
            ("action", "Acción: presencia, canales, leer o escribir", "presencia"),
            ("channelId", "Canal, si no es el de tu departamento", ""),
            ("body", "Mensaje", ""),
        ],
        "Expedición" =>
        [
            ("action", "Acción: entregar, bulto o rutas", "entregar"),
            ("salesOrderId", "Pedido de venta", ""),
            ("documentDate", "Fecha del documento", Today()),
            ("salesOrderLineId", "Línea del pedido", ""),
            ("quantity", "Cantidad confirmada", ""),
            ("warehouseId", "Almacén", ""),
            ("lotId", "Lote", ""),
            ("deliveryId", "Entrega, si el bulto ya tiene una", ""),
            ("packageCount", "Bultos", "1"),
            ("sscc", "SSCC, si ya existe", ""),
            ("lengthCm", "Largo cm", ""),
            ("widthCm", "Ancho cm", ""),
            ("heightCm", "Alto cm", ""),
            ("grossWeightKg", "Peso bruto kg", ""),
        ],
        "CMR" =>
        [
            ("action", "Acción: emitir o pdf", "emitir"),
            ("salesOrderId", "Pedido de venta", ""),
            ("deliveryId", "Entrega", ""),
            ("carrierId", "Transportista", ""),
            ("vehiclePlate", "Matrícula", ""),
            ("packages", "Bultos", "1"),
            ("remarks", "Observaciones", ""),
            ("cmrId", "CMR, si descargas el PDF", ""),
        ],
        "Albaranes" =>
        [
            ("action", "Acción: albaran o empaque", "albaran"),
            ("deliveryId", "Entrega", ""),
        ],
        "Calidad" =>
        [
            ("action", "Acción: estado, inspeccion, hold, soltar, rechazar, listar, certificado", "estado"),
            ("materialId", "Artículo", ""),
            ("warehouseId", "Almacén", ""),
            ("locationId", "Ubicación", ""),
            ("lotId", "Lote", ""),
            ("status", "Estado: Available, Damaged, Quality", "Damaged"),
            ("reason", "Motivo", ""),
            ("characteristicId", "Característica, si registras inspección", ""),
            ("passed", "Inspección superada (si)", ""),
            ("note", "Nota de inspección", ""),
            ("holdId", "Hold, si lo sueltas o rechazas", ""),
            ("result", "Texto del certificado", ""),
        ],
        "Fabricación" =>
        [
            ("action", "Acción: parte u ordenes", "parte"),
            ("productionOrderId", "Orden de fabricación", ""),
            ("goodQuantity", "Cantidad buena", ""),
            ("scrapQuantity", "Merma", "0"),
            ("lotCode", "Lote", ""),
            ("expiry", "Caducidad", ""),
            ("productionDate", "Fecha de producción", ""),
            ("bestBefore", "Consumir preferente", ""),
            ("outputLocationId", "Ubicación de salida", ""),
            ("componentLocationId", "Ubicación de componentes", ""),
            ("componentLotCode", "Lote de componente", ""),
            ("setupMinutes", "Minutos de preparación", ""),
            ("runMinutes", "Minutos de ejecución", ""),
        ],
        "Devoluciones" =>
        [
            ("action", "Acción: recibir, entrada o salida", "recibir"),
            ("rmaId", "Devolución, si la marcas recibida", ""),
            ("salesOrderId", "Pedido de venta", ""),
            ("documentDate", "Fecha del documento", Today()),
            ("originalDeliveryId", "Entrega original", ""),
            ("materialId", "Artículo", ""),
            ("warehouseId", "Almacén", ""),
            ("locationId", "Ubicación", ""),
            ("quantity", "Cantidad", ""),
            ("lotId", "Lote", ""),
            ("reason", "Motivo", ""),
        ],
        "Inventario" =>
        [
            ("action", "Acción: ajuste, borrador, contabilizar, descartar, diario, revertir, traspaso, minimo, cuadre", "ajuste"),
            ("materialId", "Artículo", ""),
            ("warehouseId", "Almacén", ""),
            ("sourceWarehouseId", "Origen del traspaso, si no es el almacén de arriba", ""),
            ("destinationWarehouseId", "Destino del traspaso", ""),
            ("quantity", "Cantidad del traspaso", ""),
            ("minQuantity", "Mínimo nuevo", ""),
            ("signedQuantity", "Cantidad con signo, si ajustas", ""),
            ("countedQuantity", "Cantidad contada, si es borrador", ""),
            ("reason", "Motivo", ""),
            ("inventoryCountId", "Recuento, si contabilizas o descartas", ""),
            ("movementId", "Movimiento, si reviertes", ""),
        ],
        "Cierres" =>
        [
            ("action", "Acción: venta, compra, anular o departamento", "venta"),
            ("salesOrderId", "Pedido de venta", ""),
            ("purchaseOrderId", "Pedido de compra", ""),
            ("warehouseId", "Nave, si escribes el departamento", ""),
            ("department", "Departamento: productos o vehiculos", ""),
            ("reason", "Motivo, si anulas lo abierto", ""),
        ],
        "Transportistas" =>
        [
            ("action", "Acción: listar o alta", "listar"),
            ("code", "Código", ""),
            ("name", "Nombre", ""),
            ("taxId", "NIF", ""),
            ("phone", "Teléfono", ""),
        ],
        "Facturas" => [("invoiceId", "Factura", "")],
        "Informes" =>
        [
            ("action", "Acción: consultar, bajas, aprobar-baja o rechazar-baja", "consultar"),
            ("requestId", "Solicitud de baja, si decides", ""),
        ],
        "Aprobaciones" =>
        [
            ("action", "Acción: aprobar o rechazar", "aprobar"),
            ("requestId", "Solicitud", ""),
        ],
        "Puesto" =>
        [
            ("scan", "Lectura de pistola o cámara", ""),
            ("scale", "Línea de báscula", ""),
            ("materialId", "Artículo de la etiqueta, si no es la genérica", ""),
        ],
        _ => [],
    };

    public static async Task<string> LoadAsync(
        LogiFloorClient client,
        string name,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken = default)
    {
        return name switch
        {
            "Inicio" => await HomeAsync(client, cancellationToken),
            "Compañeros" => await PresenceAsync(client, cancellationToken),
            "Transportistas" => await client.GetTextAsync(Api + "/carriers", cancellationToken),
            "Informes" => await ReportsAsync(client, cancellationToken),
            "Aprobaciones" => await client.GetTextAsync(Api + "/studio/approval-requests", cancellationToken),
            "Facturas" => await client.GetTextAsync(Api + "/invoices", cancellationToken),
            "Recepción" => await ReceiptQueueAsync(client, cancellationToken),
            "Movimientos" or "Inventario" => await MovementsAsync(client, false, cancellationToken),
            "Preparación" => await PicksOrWavesAsync(client, fields, cancellationToken),
            "Expedición" => await ShipQueueAsync(client, fields, cancellationToken),
            "Calidad" => await client.GetTextAsync(Api + "/studio/quality-holds", cancellationToken),
            "Fabricación" => await ReleasedOrdersAsync(client, cancellationToken),
            "Devoluciones" => await OpenReturnsAsync(client, cancellationToken),
            "Cierres" => await OrdersAsync(client, cancellationToken),
            _ => "",
        };
    }

    public static async Task<FloorOutcome> SubmitAsync(
        LogiFloorClient client,
        string name,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken = default)
    {
        var key = Guid.NewGuid().ToString("N");
        return name switch
        {
            "Inicio" => await PasswordAsync(client, fields, cancellationToken),
            "Recepción" => await ReceiptAsync(client, fields, key, cancellationToken),
            "Movimientos" => await MoveAsync(client, fields, key, cancellationToken),
            "Preparación" => await PrepAsync(client, fields, cancellationToken),
            "Compañeros" => await CompanionsAsync(client, fields, cancellationToken),
            "Llegadas" => await ArriveAsync(client, fields, cancellationToken),
            "Expedición" => await ShipAsync(client, fields, key, cancellationToken),
            "CMR" => await CmrAsync(client, fields, cancellationToken),
            "Albaranes" => DeliveryPaper(fields),
            "Calidad" => await QualityAsync(client, fields, cancellationToken),
            "Fabricación" => await ProductionAsync(client, fields, key, cancellationToken),
            "Devoluciones" => await ReturnsAsync(client, fields, key, cancellationToken),
            "Inventario" => await CountAsync(client, fields, key, cancellationToken),
            "Cierres" => await CloseAsync(client, fields, cancellationToken),
            "Transportistas" => await CarriersAsync(client, fields, cancellationToken),
            "Facturas" => InvoicePdf(fields),
            "Informes" => await ReportsActionAsync(client, fields, cancellationToken),
            "Aprobaciones" => await ApprovalsAsync(client, fields, cancellationToken),
            "Puesto" => await DeviceAsync(client, fields, cancellationToken),
            _ => new FloorOutcome("Nada que registrar en esta pantalla."),
        };
    }

    public static async Task<IReadOnlyDictionary<string, string>> ResolveScanAsync(
        LogiFloorClient client,
        string code,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new InvalidOperationException("No hay lectura.");
        }

        var body = await client.SendAsync(HttpMethod.Post, Api + "/rf/scan", new { code = code.Trim() }, cancellationToken);
        return ReadScan(body);
    }

    private static async Task<FloorOutcome> ReceiptAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        string key,
        CancellationToken cancellationToken)
    {
        var action = Act(fields, "registrar");
        if (action is "escanear")
        {
            var code = First(fields, "scan", "lotCode");
            var fill = await ResolveScanAsync(client, code, cancellationToken);
            var message = fill.TryGetValue("__reading", out var reading) && reading.Length > 0
                ? reading
                : "Lectura aplicada a lote, caducidad y cantidad.";
            return new FloorOutcome(message, fill);
        }

        if (action is "pedidos")
        {
            return new FloorOutcome(await ReceiptQueueAsync(client, cancellationToken));
        }

        if (action is "pdf")
        {
            if (NullableG(fields, "goodsReceiptId") is Guid receipt)
            {
                return new FloorOutcome("PDF de la recepción abierto.", DownloadPath: Api + $"/goods-receipts/{receipt:D}/pdf", DownloadName: "recepcion.pdf");
            }

            return new FloorOutcome(
                "PDF del pedido de compra abierto.",
                DownloadPath: Api + $"/purchase-orders/{G(fields, "purchaseOrderId"):D}/pdf",
                DownloadName: "pedido-compra.pdf");
        }

        var lines = ReceiptLines(fields);
        var body = await client.SendAsync(HttpMethod.Post, Api + "/goods-receipts/post", new
        {
            purchaseOrderId = G(fields, "purchaseOrderId"),
            documentDate = Date(T(fields, "documentDate")),
            carrierId = NullableG(fields, "carrierId"),
            lines,
        }, cancellationToken, key);
        return new FloorOutcome(body);
    }

    private sealed record ReceiptLine(
        Guid PurchaseOrderLineId,
        Guid? WarehouseId,
        decimal Quantity,
        string? LotCode,
        DateOnly? LotExpiryDate,
        Guid OwnerCustomerId,
        DateOnly? ProductionDate,
        DateOnly? BestBefore,
        string? SupplierItemCode,
        string? SupplierLotCode,
        string? Serial,
        decimal? TemperatureC,
        string? Gs1Extra,
        bool AcceptSupplierMismatch,
        string? SupplierMismatchReason);

    private static ReceiptLine[] ReceiptLines(IReadOnlyDictionary<string, string> fields)
    {
        var lines = new List<ReceiptLine>();
        if (NullableG(fields, "purchaseOrderLineId") is Guid lineId)
        {
            lines.Add(new ReceiptLine(
                lineId,
                NullableG(fields, "warehouseId"),
                D(fields, "quantity"),
                T(fields, "lotCode"),
                Day(fields, "lotExpiryDate"),
                NullableG(fields, "ownerCustomerId") ?? Guid.Empty,
                Day(fields, "productionDate"),
                Day(fields, "bestBefore"),
                T(fields, "supplierItemCode"),
                T(fields, "supplierLotCode"),
                T(fields, "serial"),
                NullableD(fields, "temperatureC"),
                T(fields, "gs1Extra"),
                T(fields, "acceptSupplierMismatch").Equals("si", StringComparison.OrdinalIgnoreCase),
                T(fields, "supplierMismatchReason")));
        }

        foreach (var row in T(fields, "extraLines").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = row.Split(';');
            if (parts.Length < 2 || !Guid.TryParse(parts[0].Trim(), out var id) || id == Guid.Empty)
            {
                throw new InvalidOperationException("Cada línea extra es id;cantidad;lote;caducidad;dueño.");
            }

            var qtyText = parts[1].Trim().Replace(',', '.');
            if (!decimal.TryParse(qtyText, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var qty))
            {
                throw new InvalidOperationException("Cantidad no válida en una línea extra.");
            }

            DateOnly? expiry = parts.Length > 3 && DateOnly.TryParse(parts[3].Trim(), out var parsed) ? parsed : null;
            Guid owner = parts.Length > 4 && Guid.TryParse(parts[4].Trim(), out var ownerId) ? ownerId : Guid.Empty;
            lines.Add(new ReceiptLine(
                id,
                NullableG(fields, "warehouseId"),
                qty,
                parts.Length > 2 ? parts[2].Trim() : "",
                expiry,
                owner,
                null,
                null,
                "",
                "",
                "",
                null,
                "",
                false,
                ""));
        }

        if (lines.Count == 0)
        {
            throw new InvalidOperationException("La recepción necesita al menos una línea.");
        }

        return lines.ToArray();
    }

    private static async Task<FloorOutcome> MoveAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        string key,
        CancellationToken cancellationToken)
    {
        var action = Act(fields, "ubicar");
        if (action is "diario")
        {
            return new FloorOutcome(await MovementsAsync(client, false, cancellationToken));
        }

        if (action is "mios" or "míos")
        {
            return new FloorOutcome(await MovementsAsync(client, true, cancellationToken));
        }

        if (action is "bajos")
        {
            return new FloorOutcome(await BelowMinimumAsync(client, cancellationToken));
        }

        if (action is "lotes")
        {
            return new FloorOutcome(FormatLots(await client.GetTextAsync(Api + $"/materials/{G(fields, "materialId"):D}/lots", cancellationToken)));
        }

        if (action is "hueco")
        {
            return new FloorOutcome(await BinAsync(client, fields, cancellationToken));
        }

        if (action is "poner")
        {
            var placed = await client.SendAsync(HttpMethod.Post, Api + "/stock/putaway", new
            {
                materialId = G(fields, "materialId"),
                warehouseId = G(fields, "warehouseId"),
                destinationLocationId = G(fields, "destinationLocationId"),
                quantity = D(fields, "quantity"),
                lotId = NullableG(fields, "lotId") ?? Guid.Empty,
                reason = Blank(fields, "reason"),
            }, cancellationToken, key);
            return new FloorOutcome(placed);
        }

        if (action is "reponer")
        {
            var replenished = await client.SendAsync(HttpMethod.Post, Api + "/stock/location-transfers", new
            {
                materialId = G(fields, "materialId"),
                warehouseId = G(fields, "warehouseId"),
                sourceLocationId = G(fields, "sourceLocationId"),
                destinationLocationId = G(fields, "destinationLocationId"),
                quantity = D(fields, "quantity"),
                reason = "reposición",
                lotId = G(fields, "lotId"),
            }, cancellationToken, key);
            return new FloorOutcome(replenished);
        }

        var body = await client.SendAsync(HttpMethod.Post, Api + "/stock/location-transfers", new
        {
            materialId = G(fields, "materialId"),
            warehouseId = G(fields, "warehouseId"),
            sourceLocationId = G(fields, "sourceLocationId"),
            destinationLocationId = G(fields, "destinationLocationId"),
            quantity = D(fields, "quantity"),
            reason = T(fields, "reason"),
            lotId = G(fields, "lotId"),
        }, cancellationToken, key);
        return new FloorOutcome(body);
    }

    private static async Task<FloorOutcome> PrepAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        var action = Act(fields, "unir");
        if (action is "olas")
        {
            return new FloorOutcome(FormatWaves(await client.GetTextAsync(Api + "/waves", cancellationToken)));
        }

        var order = G(fields, "salesOrderId");
        if (action is "picks")
        {
            return new FloorOutcome(await client.GetTextAsync(Api + $"/sales-orders/{order:D}/prep/picks", cancellationToken));
        }

        if (action is "salir" or "leave")
        {
            return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + $"/sales-orders/{order:D}/prep/leave", null, cancellationToken));
        }

        if (action is "forzar" or "force")
        {
            return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + $"/sales-orders/{order:D}/prep/force-leave", null, cancellationToken));
        }

        if (action is "preparado" or "mark")
        {
            return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + $"/sales-orders/{order:D}/prep/mark-prepared", null, cancellationToken));
        }

        if (action.StartsWith("confirmar", StringComparison.Ordinal))
        {
            return new FloorOutcome(await client.SendAsync(
                HttpMethod.Post,
                Api + $"/sales-orders/{order:D}/prep/picks/{G(fields, "pickId"):D}/confirm",
                new { confirmedQuantity = D(fields, "confirmedQuantity"), shortReason = T(fields, "shortReason") },
                cancellationToken));
        }

        return new FloorOutcome(await client.SendAsync(
            HttpMethod.Post,
            Api + $"/sales-orders/{order:D}/prep/join",
            new { mode = string.IsNullOrWhiteSpace(T(fields, "mode")) ? "Exclusive" : T(fields, "mode") },
            cancellationToken));
    }

    private static async Task<FloorOutcome> CompanionsAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        var action = Act(fields, "presencia");
        if (action is "canales")
        {
            return new FloorOutcome(await client.GetTextAsync(Api + "/chat/channels", cancellationToken));
        }

        if (action is "leer")
        {
            var channel = NullableG(fields, "channelId") ?? await DepartmentChannelAsync(client, cancellationToken);
            var messages = await client.GetTextAsync(Api + $"/chat/channels/{channel:D}/messages", cancellationToken);
            return new FloorOutcome(FormatMessages(messages));
        }

        if (action is "escribir")
        {
            var body = T(fields, "body");
            if (body.Length == 0)
            {
                throw new InvalidOperationException("Escribe el mensaje.");
            }

            var channel = NullableG(fields, "channelId") ?? await DepartmentChannelAsync(client, cancellationToken);
            var posted = await client.SendAsync(
                HttpMethod.Post,
                Api + $"/chat/channels/{channel:D}/messages",
                new { body, clientApp = "operarios" },
                cancellationToken);
            return new FloorOutcome(posted);
        }

        return new FloorOutcome(await PresenceAsync(client, cancellationToken));
    }

    private static async Task<Guid> DepartmentChannelAsync(LogiFloorClient client, CancellationToken cancellationToken)
    {
        var department = FloorSession.Normalize(client.Department);
        if (department is null)
        {
            throw new InvalidOperationException("Indica el canal o entra con departamento productos o vehiculos.");
        }

        var code = "dept:" + department;
        using var doc = JsonDocument.Parse(await client.GetTextAsync(Api + "/chat/channels", cancellationToken));
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var itemCode = item.TryGetProperty("code", out var value) ? value.GetString() : null;
                if (string.Equals(itemCode, code, StringComparison.OrdinalIgnoreCase))
                {
                    return item.GetProperty("id").GetGuid();
                }
            }
        }

        throw new InvalidOperationException("No está el canal de tu departamento.");
    }

    private static async Task<FloorOutcome> ArriveAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        if (Act(fields, "avisar") is "llegar")
        {
            await client.SendAsync(HttpMethod.Post, Api + $"/floor/arrivals/{G(fields, "arrivalId"):D}/arrive", null, cancellationToken);
            return new FloorOutcome("Llegada marcada.");
        }

        var body = await client.SendAsync(HttpMethod.Post, Api + "/floor/arrivals", new
        {
            warehouseId = G(fields, "warehouseId"),
            carrierId = NullableG(fields, "carrierId"),
            purchaseOrderId = NullableG(fields, "purchaseOrderId"),
            expectedDate = Date(T(fields, "expectedDate")),
            note = T(fields, "note"),
        }, cancellationToken);
        return new FloorOutcome(body);
    }

    private static async Task<FloorOutcome> ShipAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        string key,
        CancellationToken cancellationToken)
    {
        var action = Act(fields, "entregar");
        if (action is "rutas")
        {
            return new FloorOutcome(await ShipQueueAsync(client, fields, cancellationToken));
        }

        if (action is "bulto")
        {
            var body = await client.SendAsync(HttpMethod.Post, Api + "/handling-units", new
            {
                salesOrderId = G(fields, "salesOrderId"),
                deliveryId = NullableG(fields, "deliveryId"),
                packageCount = (int)D(fields, "packageCount"),
                sscc = Blank(fields, "sscc"),
                lengthCm = NullableD(fields, "lengthCm"),
                widthCm = NullableD(fields, "widthCm"),
                heightCm = NullableD(fields, "heightCm"),
                grossWeightKg = NullableD(fields, "grossWeightKg"),
            }, cancellationToken);
            return new FloorOutcome(body);
        }

        var posted = await client.SendAsync(HttpMethod.Post, Api + "/deliveries/post", new
        {
            salesOrderId = G(fields, "salesOrderId"),
            documentDate = Date(T(fields, "documentDate")),
            allowFefoOverride = false,
            lines = new[]
            {
                new
                {
                    salesOrderLineId = G(fields, "salesOrderLineId"),
                    warehouseId = NullableG(fields, "warehouseId"),
                    quantity = D(fields, "quantity"),
                    lotId = NullableG(fields, "lotId"),
                },
            },
        }, cancellationToken, key);
        return new FloorOutcome(posted);
    }

    private static async Task<FloorOutcome> CmrAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        if (Act(fields, "emitir") is "pdf")
        {
            return new FloorOutcome(
                "PDF del CMR abierto. El CMR no baja stock.",
                DownloadPath: Api + $"/cmr/{G(fields, "cmrId"):D}/pdf",
                DownloadName: "cmr.pdf");
        }

        var plate = T(fields, "vehiclePlate");
        if (plate.Length is < 1 or > 20)
        {
            throw new InvalidOperationException("La matrícula es obligatoria y tiene como máximo 20 caracteres.");
        }

        var packages = (int)D(fields, "packages");
        if (packages < 1)
        {
            throw new InvalidOperationException("Los bultos del CMR tienen que ser al menos 1.");
        }

        var body = await client.SendAsync(HttpMethod.Post, Api + "/cmr", new
        {
            salesOrderId = G(fields, "salesOrderId"),
            deliveryId = NullableG(fields, "deliveryId"),
            carrierId = G(fields, "carrierId"),
            vehiclePlate = plate,
            packages,
            remarks = T(fields, "remarks"),
        }, cancellationToken);
        return new FloorOutcome(body);
    }

    private static FloorOutcome DeliveryPaper(IReadOnlyDictionary<string, string> fields)
    {
        var id = G(fields, "deliveryId");
        var packing = Act(fields, "albaran") is "empaque";
        return new FloorOutcome(
            packing ? "Lista de empaque abierta." : "Albarán abierto.",
            DownloadPath: packing ? Api + $"/deliveries/{id:D}/packing-list.pdf" : Api + $"/deliveries/{id:D}/pdf",
            DownloadName: packing ? "empaque.pdf" : "albaran.pdf");
    }

    private static async Task<FloorOutcome> QualityAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        switch (Act(fields, "estado"))
        {
            case "listar":
                return new FloorOutcome(await client.GetTextAsync(Api + "/studio/quality-holds", cancellationToken));
            case "certificado":
                return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + "/studio/quality-certificates", new
                {
                    materialId = G(fields, "materialId"),
                    lotId = NullableG(fields, "lotId"),
                    result = T(fields, "result"),
                }, cancellationToken));
            case "inspeccion":
                return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + "/floor/inspection-results", new
                {
                    characteristicId = G(fields, "characteristicId"),
                    lotId = NullableG(fields, "lotId"),
                    passed = T(fields, "passed").Equals("si", StringComparison.OrdinalIgnoreCase),
                    note = T(fields, "note"),
                }, cancellationToken));
            case "hold":
                return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + "/studio/quality-holds", new
                {
                    lotId = G(fields, "lotId"),
                    materialId = NullableG(fields, "materialId"),
                    reason = T(fields, "reason"),
                }, cancellationToken));
            case "soltar":
                return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + $"/studio/quality-holds/{G(fields, "holdId"):D}/release", null, cancellationToken));
            case "rechazar":
                return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + $"/studio/quality-holds/{G(fields, "holdId"):D}/reject", null, cancellationToken));
            default:
                return new FloorOutcome(await client.SendAsync(HttpMethod.Put, Api + "/stock/status", new
                {
                    materialId = G(fields, "materialId"),
                    warehouseId = G(fields, "warehouseId"),
                    locationId = G(fields, "locationId"),
                    lotId = G(fields, "lotId"),
                    status = T(fields, "status"),
                    reason = T(fields, "reason"),
                }, cancellationToken));
        }
    }

    private static async Task<FloorOutcome> ProductionAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        string key,
        CancellationToken cancellationToken)
    {
        if (Act(fields, "parte") is "ordenes")
        {
            return new FloorOutcome(await ReleasedOrdersAsync(client, cancellationToken));
        }

        var body = await client.SendAsync(HttpMethod.Post, Api + "/floor/production-confirmations", new
        {
            idempotencyKey = key,
            productionOrderId = G(fields, "productionOrderId"),
            goodQuantity = D(fields, "goodQuantity"),
            scrapQuantity = D(fields, "scrapQuantity"),
            lotCode = T(fields, "lotCode"),
            expiry = Day(fields, "expiry"),
            productionDate = Day(fields, "productionDate"),
            bestBefore = Day(fields, "bestBefore"),
            outputLocationId = NullableG(fields, "outputLocationId"),
            componentLocationId = NullableG(fields, "componentLocationId"),
            componentLotCode = T(fields, "componentLotCode"),
            setupMinutes = NullableD(fields, "setupMinutes"),
            runMinutes = NullableD(fields, "runMinutes"),
        }, cancellationToken);
        return new FloorOutcome(body);
    }

    private static async Task<FloorOutcome> ReturnsAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        string key,
        CancellationToken cancellationToken)
    {
        var action = Act(fields, "recibir");
        if (action is "entrada" or "salida")
        {
            var body = await client.SendAsync(HttpMethod.Post, Api + "/sales-returns/post", new
            {
                salesOrderId = G(fields, "salesOrderId"),
                originalDeliveryId = NullableG(fields, "originalDeliveryId"),
                type = action is "entrada" ? "ReturnIn" : "ReturnOut",
                documentDate = Date(T(fields, "documentDate")),
                reason = T(fields, "reason"),
                lines = new[]
                {
                    new
                    {
                        materialId = G(fields, "materialId"),
                        warehouseId = G(fields, "warehouseId"),
                        locationId = NullableG(fields, "locationId"),
                        quantity = D(fields, "quantity"),
                        lotId = NullableG(fields, "lotId") ?? Guid.Empty,
                    },
                },
            }, cancellationToken, key);
            return new FloorOutcome(body);
        }

        var received = await client.SendAsync(HttpMethod.Post, Api + $"/studio/rma/{G(fields, "rmaId"):D}/receive", null, cancellationToken);
        return new FloorOutcome(received);
    }

    private static async Task<FloorOutcome> CountAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        string key,
        CancellationToken cancellationToken)
    {
        switch (Act(fields, "ajuste"))
        {
            case "diario":
                return new FloorOutcome(await MovementsAsync(client, false, cancellationToken));
            case "mios":
            case "míos":
                return new FloorOutcome(await MovementsAsync(client, true, cancellationToken));
            case "borrador":
                return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + "/stock/counts", new
                {
                    warehouseId = G(fields, "warehouseId"),
                    lines = new[]
                    {
                        new { materialId = G(fields, "materialId"), countedQuantity = D(fields, "countedQuantity") },
                    },
                }, cancellationToken));
            case "contabilizar":
                return new FloorOutcome(await client.SendAsync(
                    HttpMethod.Post,
                    Api + $"/stock/counts/{G(fields, "inventoryCountId"):D}/post",
                    null,
                    cancellationToken,
                    key));
            case "descartar":
                return new FloorOutcome(await client.SendAsync(
                    HttpMethod.Post,
                    Api + $"/stock/counts/{G(fields, "inventoryCountId"):D}/discard",
                    null,
                    cancellationToken));
            case "revertir":
                return new FloorOutcome(await client.SendAsync(
                    HttpMethod.Post,
                    Api + $"/stock/movements/{G(fields, "movementId"):D}/reverse",
                    new { reason = T(fields, "reason") },
                    cancellationToken,
                    key));
            case "traspaso":
                if (T(fields, "reason").Length == 0)
                {
                    throw new InvalidOperationException("El traspaso entre almacenes exige un motivo.");
                }

                var source = NullableG(fields, "sourceWarehouseId") ?? G(fields, "warehouseId");
                var destination = G(fields, "destinationWarehouseId");
                await EnsureSameDepartmentAsync(client, source, destination, cancellationToken);
                return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + "/stock/transfers/post", new
                {
                    materialId = G(fields, "materialId"),
                    sourceWarehouseId = source,
                    destinationWarehouseId = destination,
                    quantity = D(fields, "quantity"),
                    reason = T(fields, "reason"),
                }, cancellationToken, key));
            case "minimo":
                return new FloorOutcome(await client.SendAsync(HttpMethod.Put, Api + "/stock/min-quantity", new
                {
                    materialId = G(fields, "materialId"),
                    warehouseId = G(fields, "warehouseId"),
                    minQuantity = D(fields, "minQuantity"),
                }, cancellationToken));
            case "cuadre":
                return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + "/stock/reconcile", null, cancellationToken));
            default:
                if (T(fields, "action").Equals("apertura", StringComparison.OrdinalIgnoreCase)
                    || T(fields, "type").Equals("Opening", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("La nave no abre stock. El descuadre es un ajuste.");
                }

                return new FloorOutcome(await client.SendAsync(HttpMethod.Post, Api + "/stock/adjustments/post", new
                {
                    materialId = G(fields, "materialId"),
                    warehouseId = G(fields, "warehouseId"),
                    signedQuantity = D(fields, "signedQuantity"),
                    type = "Adjustment",
                    reason = T(fields, "reason"),
                }, cancellationToken, key));
        }
    }

    private static async Task<FloorOutcome> CloseAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        switch (Act(fields, "venta"))
        {
            case "compra":
                return new FloorOutcome(await client.SendAsync(
                    HttpMethod.Post,
                    Api + $"/purchase-orders/{G(fields, "purchaseOrderId"):D}/close",
                    null,
                    cancellationToken));
            case "anular":
                if (T(fields, "reason").Length == 0)
                {
                    throw new InvalidOperationException("Anular lo abierto exige un motivo.");
                }

                return new FloorOutcome(await client.SendAsync(
                    HttpMethod.Post,
                    Api + $"/purchase-orders/{G(fields, "purchaseOrderId"):D}/cancel-open",
                    new { reason = T(fields, "reason") },
                    cancellationToken));
            case "departamento":
                await client.SendAsync(
                    HttpMethod.Put,
                    Api + $"/warehouses/{G(fields, "warehouseId"):D}/department",
                    new { department = T(fields, "department") },
                    cancellationToken);
                return new FloorOutcome("Departamento de la nave guardado.");
            default:
                return new FloorOutcome(await client.SendAsync(
                    HttpMethod.Post,
                    Api + $"/sales-orders/{G(fields, "salesOrderId"):D}/close",
                    null,
                    cancellationToken));
        }
    }

    private static async Task<FloorOutcome> CarriersAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        if (Act(fields, "listar") is not "alta")
        {
            return new FloorOutcome(await client.GetTextAsync(Api + "/carriers", cancellationToken));
        }

        if (T(fields, "code").Length == 0 || T(fields, "name").Length == 0)
        {
            throw new InvalidOperationException("El transportista necesita código y nombre.");
        }

        var body = await client.SendAsync(HttpMethod.Post, Api + "/carriers", new
        {
            code = T(fields, "code"),
            name = T(fields, "name"),
            taxId = T(fields, "taxId"),
            phone = T(fields, "phone"),
        }, cancellationToken);
        return new FloorOutcome(body);
    }

    private static FloorOutcome InvoicePdf(IReadOnlyDictionary<string, string> fields) =>
        new(
            "PDF de la factura abierto. Esto no emite ni rectifica.",
            DownloadPath: Api + $"/invoices/{G(fields, "invoiceId"):D}/pdf",
            DownloadName: "factura.pdf");

    private static async Task<FloorOutcome> ReportsActionAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        switch (Act(fields, "consultar"))
        {
            case "bajas":
                return new FloorOutcome(await client.GetTextAsync(Api + "/material-deletion-requests", cancellationToken));
            case "aprobar-baja":
                await client.SendAsync(
                    HttpMethod.Post,
                    Api + $"/material-deletion-requests/{G(fields, "requestId"):D}/approve",
                    null,
                    cancellationToken);
                return new FloorOutcome("Baja de material aprobada.");
            case "rechazar-baja":
                await client.SendAsync(
                    HttpMethod.Post,
                    Api + $"/material-deletion-requests/{G(fields, "requestId"):D}/reject",
                    null,
                    cancellationToken);
                return new FloorOutcome("Baja de material rechazada.");
            default:
                return new FloorOutcome(await ReportsAsync(client, cancellationToken));
        }
    }

    private static async Task<FloorOutcome> ApprovalsAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        var id = G(fields, "requestId");
        var path = Act(fields, "aprobar") is "rechazar"
            ? Api + $"/studio/approval-requests/{id:D}/reject"
            : Api + $"/studio/approval-requests/{id:D}/approve";
        return new FloorOutcome(await client.SendAsync(HttpMethod.Post, path, null, cancellationToken));
    }

    private static async Task<FloorOutcome> DeviceAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        var scan = T(fields, "scan");
        var scale = T(fields, "scale");
        if (scan.Length == 0 && scale.Length == 0)
        {
            throw new InvalidOperationException("Indica una lectura o un peso estable.");
        }

        string reading = "";
        IReadOnlyDictionary<string, string>? fill = null;
        if (scan.Length > 0)
        {
            fill = await ResolveScanAsync(client, scan, cancellationToken);
            reading = " Lectura aplicada.";
        }

        var weight = "";
        if (scale.Length > 0)
        {
            if (!FloorDevices.TryParseStableKilograms(scale, out var kilograms))
            {
                throw new InvalidOperationException("La báscula no está estable o no es un peso en kilogramos.");
            }

            weight = $"Peso estable {kilograms} kg. ";
        }

        var material = NullableG(fields, "materialId");
        var path = material is Guid id
            ? Api + $"/materials/{id:D}/label.png"
            : Api + "/labels.png";
        return new FloorOutcome(
            $"{weight}Etiqueta abierta.{reading}",
            fill,
            path,
            "operarios-etiqueta.png");
    }

    private static async Task<string> PresenceAsync(LogiFloorClient client, CancellationToken cancellationToken)
    {
        await client.HeartbeatAsync(cancellationToken);
        return await client.GetTextAsync(Api + "/floor/presence", cancellationToken);
    }

    private static async Task<string> ReportsAsync(LogiFloorClient client, CancellationToken cancellationToken)
    {
        var parts = new List<string>();
        foreach (var (title, path) in new (string, string)[]
        {
            ("Bajo mínimo", Api + "/stock/below-minimum"),
            ("Solicitudes", Api + "/purchase-requisitions"),
            ("Pedidos por estado", Api + "/reports/orders-by-status"),
            ("OTIF", Api + "/reports/otif"),
            ("Antigüedad", Api + "/studio/reports/aging"),
            ("Stock valorado", Api + "/studio/reports/valued-stock"),
        })
        {
            try
            {
                parts.Add(title + Environment.NewLine + await client.GetTextAsync(path, cancellationToken));
            }
            catch (Exception ex)
            {
                parts.Add(title + Environment.NewLine + ex.Message);
            }
        }

        return string.Join(Environment.NewLine + Environment.NewLine, parts);
    }

    private static async Task<string> PicksOrWavesAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        if (NullableG(fields, "salesOrderId") is Guid order)
        {
            return FormatPicks(await client.GetTextAsync(Api + $"/sales-orders/{order:D}/prep/picks", cancellationToken));
        }

        var queue = FormatSalesQueue(await TryGet(client, Api + "/sales-orders", cancellationToken));
        var waves = FormatWaves(await TryGet(client, Api + "/waves", cancellationToken));
        return "Cola" + Environment.NewLine + queue + Environment.NewLine + Environment.NewLine + "Olas liberadas" + Environment.NewLine + waves;
    }

    public static IReadOnlyDictionary<string, string> Pick(string? line)
    {
        var fill = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(line))
        {
            return fill;
        }

        foreach (Match match in Regex.Matches(line, @"\b([A-Za-z][A-Za-z0-9]*)=([0-9a-fA-F-]{36})\b"))
        {
            fill[match.Groups[1].Value] = match.Groups[2].Value;
        }

        return fill;
    }

    private static async Task<FloorOutcome> PasswordAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        var current = T(fields, "currentPassword");
        var next = T(fields, "newPassword");
        if (current.Length == 0 && next.Length == 0)
        {
            return new FloorOutcome("Nada que registrar en esta pantalla.");
        }

        if (current.Length == 0 || next.Length == 0)
        {
            throw new InvalidOperationException("Indica la contraseña actual y la nueva.");
        }

        await client.SendAsync(
            HttpMethod.Post,
            Api + "/auth/change-password",
            new { currentPassword = current, newPassword = next },
            cancellationToken);
        return new FloorOutcome("Contraseña cambiada.");
    }

    private static async Task<string> HomeAsync(LogiFloorClient client, CancellationToken cancellationToken)
    {
        var who = client.Department.Length == 0
            ? "Sin departamento en la ficha. No hay naves."
            : $"{client.EmployeeNumber} {client.DisplayName} · {client.Department}".Trim();
        var warehouses = string.Join(
            Environment.NewLine,
            (await client.WarehousesAsync(cancellationToken)).Select(row => "warehouseId=" + row.Id.ToString("D") + "  " + row.Label));
        var orders = await ReleasedOrdersAsync(client, cancellationToken);
        var returns = await OpenReturnsAsync(client, cancellationToken);
        return who + Environment.NewLine + Environment.NewLine + warehouses
            + Environment.NewLine + Environment.NewLine + "Órdenes liberadas" + Environment.NewLine + orders
            + Environment.NewLine + Environment.NewLine + "Devoluciones abiertas" + Environment.NewLine + returns;
    }

    private static async Task<string> ReceiptQueueAsync(LogiFloorClient client, CancellationToken cancellationToken)
    {
        var orders = FormatPurchaseOrders(await TryGet(client, Api + "/purchase-orders", cancellationToken));
        var receipts = FormatReceipts(await TryGet(client, Api + "/goods-receipts", cancellationToken));
        return "Pedidos" + Environment.NewLine + orders + Environment.NewLine + Environment.NewLine + "Recepciones" + Environment.NewLine + receipts;
    }

    private static async Task<string> ShipQueueAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        var query = NullableG(fields, "salesOrderId") is Guid order
            ? Api + "/deliveries?salesOrderId=" + order.ToString("D")
            : Api + "/deliveries";
        var deliveries = FormatDeliveries(await TryGet(client, query, cancellationToken));
        var routes = FormatRoutes(await TryGet(client, Api + "/transport-routes", cancellationToken));
        return "Entregas" + Environment.NewLine + deliveries + Environment.NewLine + Environment.NewLine + "Rutas" + Environment.NewLine + routes;
    }

    private static async Task<string> ReleasedOrdersAsync(LogiFloorClient client, CancellationToken cancellationToken) =>
        FormatStatus(await TryGet(client, Api + "/studio/production-orders", cancellationToken), "productionOrderId", "Released");

    private static async Task<string> OpenReturnsAsync(LogiFloorClient client, CancellationToken cancellationToken) =>
        FormatStatus(await TryGet(client, Api + "/studio/rma", cancellationToken), "rmaId", "Open");

    private static async Task<string> BelowMinimumAsync(LogiFloorClient client, CancellationToken cancellationToken) =>
        FormatStock(await client.GetTextAsync(Api + "/stock/below-minimum", cancellationToken));

    private static async Task<string> BinAsync(
        LogiFloorClient client,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        Guid? location = NullableG(fields, "destinationLocationId");
        Guid? material = null;
        var scan = T(fields, "scan");
        if (scan.Length > 0)
        {
            var body = await client.SendAsync(HttpMethod.Post, Api + "/rf/scan", new { code = scan }, cancellationToken);
            using var parsed = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            if (parsed.RootElement.TryGetProperty("resolvedId", out var resolved)
                && resolved.ValueKind == JsonValueKind.String
                && Guid.TryParse(resolved.GetString(), out var resolvedId))
            {
                material = resolvedId;
            }
        }

        var warehouse = G(fields, "warehouseId");
        var locations = FormatLocations(await client.GetTextAsync(Api + $"/warehouses/{warehouse:D}/locations", cancellationToken));
        var stock = FormatStock(await client.GetTextAsync(Api + "/stock", cancellationToken), warehouse, location, material);
        return "Huecos" + Environment.NewLine + locations + Environment.NewLine + Environment.NewLine + "Saldo" + Environment.NewLine + stock;
    }

    private static async Task EnsureSameDepartmentAsync(
        LogiFloorClient client,
        Guid source,
        Guid destination,
        CancellationToken cancellationToken)
    {
        var rows = await client.WarehousesAsync(cancellationToken);
        if (rows.All(row => row.Id != source) || rows.All(row => row.Id != destination))
        {
            throw new InvalidOperationException("Los dos almacenes tienen que ser de tu departamento.");
        }
    }

    private static async Task<string> OrdersAsync(LogiFloorClient client, CancellationToken cancellationToken)
    {
        var sales = FormatSalesQueue(await TryGet(client, Api + "/sales-orders", cancellationToken), false);
        var purchases = FormatPurchaseOrders(await TryGet(client, Api + "/purchase-orders", cancellationToken));
        return "Pedidos de venta" + Environment.NewLine + sales + Environment.NewLine + Environment.NewLine + "Pedidos de compra" + Environment.NewLine + purchases;
    }

    private static async Task<string> TryGet(LogiFloorClient client, string path, CancellationToken cancellationToken)
    {
        try
        {
            return await client.GetTextAsync(path, cancellationToken);
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    private static async Task<string> MovementsAsync(LogiFloorClient client, bool mine, CancellationToken cancellationToken)
    {
        var body = await client.GetTextAsync(Api + "/stock/movements?limit=200", cancellationToken);
        if (!mine)
        {
            return body;
        }

        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "[]" : body);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return body;
        }

        var rows = doc.RootElement.EnumerateArray()
            .Where(item => item.TryGetProperty("actorId", out var actor)
                && actor.ValueKind == JsonValueKind.String
                && Guid.TryParse(actor.GetString(), out var id)
                && id == client.UserId)
            .Select(item => item.GetRawText());
        return "[" + string.Join("," + Environment.NewLine, rows) + "]";
    }

    private static Dictionary<string, string> ReadScan(string body)
    {
        var fill = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
        var root = doc.RootElement;
        if (root.TryGetProperty("lot", out var lot) && lot.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(lot.GetString()))
        {
            fill["lotCode"] = lot.GetString()!;
        }

        if (root.TryGetProperty("expiry", out var expiry) && expiry.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(expiry.GetString()))
        {
            fill["lotExpiryDate"] = expiry.GetString()!;
            fill["expiry"] = expiry.GetString()!;
        }

        if (root.TryGetProperty("scannedQuantity", out var qty) && qty.ValueKind == JsonValueKind.Number)
        {
            fill["quantity"] = qty.GetDecimal().ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        if (root.TryGetProperty("serial", out var serial) && serial.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(serial.GetString()))
        {
            fill["serial"] = serial.GetString()!;
        }

        if (root.TryGetProperty("sscc", out var sscc) && sscc.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(sscc.GetString()))
        {
            fill["sscc"] = sscc.GetString()!;
        }

        if (root.TryGetProperty("stable", out var stable) && stable.ValueKind == JsonValueKind.False)
        {
            throw new InvalidOperationException("La báscula no está estable o no es un peso en kilogramos.");
        }

        CopyDecimal(root, fill, "netKilograms", "scale", "grossWeightKg");
        CopyDecimal(root, fill, "lengthCentimetres", "lengthCm");
        CopyDecimal(root, fill, "widthCentimetres", "widthCm");
        CopyDecimal(root, fill, "heightCentimetres", "heightCm");
        CopyDecimal(root, fill, "celsius", "temperatureC");
        if (root.TryGetProperty("resolvedLabel", out var label)
            && label.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(label.GetString()))
        {
            fill["__reading"] = label.GetString()!;
        }

        return fill;
    }

    private static void CopyDecimal(JsonElement root, Dictionary<string, string> fill, string source, params string[] targets)
    {
        if (!root.TryGetProperty(source, out var value) || value.ValueKind != JsonValueKind.Number)
        {
            return;
        }

        var text = value.GetDecimal().ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var target in targets)
        {
            fill[target] = text;
        }
    }

    private static string FormatSalesQueue(string json, bool queueOnly = true) =>
        Each(json, item =>
        {
            var status = Str(item, "status");
            if (queueOnly && status is not ("Confirmed" or "InPreparation" or "PartiallyDelivered"))
            {
                return null;
            }

            var lines = item.TryGetProperty("lines", out var lineArray) && lineArray.ValueKind == JsonValueKind.Array
                ? string.Join(" ", lineArray.EnumerateArray().Select(line => "salesOrderLineId=" + Id(line, "id")))
                : "";
            return $"salesOrderId={Id(item, "id")}  {Str(item, "number")}  {status}  {Str(item, "requestedDeliveryDate")}  {Str(item, "externalId")}  {Str(item, "deliveryAddress")}  {Str(item, "incoterms")}  {Str(item, "customsReference")}  {lines}";
        });

    private static string FormatPurchaseOrders(string json) =>
        Each(json, item =>
        {
            var lines = item.TryGetProperty("lines", out var lineArray) && lineArray.ValueKind == JsonValueKind.Array
                ? string.Join(" ", lineArray.EnumerateArray().Select(line => "purchaseOrderLineId=" + Id(line, "id")))
                : "";
            return $"purchaseOrderId={Id(item, "id")}  {Str(item, "number")}  {Str(item, "status")}  {lines}";
        });

    private static string FormatReceipts(string json) =>
        Each(json, item =>
            $"goodsReceiptId={Id(item, "id")}  {Str(item, "number")}  purchaseOrderId={Id(item, "purchaseOrderId")}  {Str(item, "purchaseOrderNumber")}  {Str(item, "documentDate")}");

    private static string FormatDeliveries(string json) =>
        Each(json, item =>
            $"deliveryId={Id(item, "id")}  {Str(item, "number")}  salesOrderId={Id(item, "salesOrderId")}  {Str(item, "salesOrderNumber")}  {Str(item, "documentDate")}");

    private static string FormatWaves(string json) =>
        Each(json, item =>
        {
            if (!string.Equals(Str(item, "status"), "Released", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var orders = item.TryGetProperty("salesOrderIds", out var ids) && ids.ValueKind == JsonValueKind.Array
                ? string.Join(" ", ids.EnumerateArray().Select(id => "salesOrderId=" + id.GetString()))
                : "";
            return $"waveId={Id(item, "id")}  {Str(item, "number")}  Released  {orders}";
        });

    private static string FormatPicks(string json) =>
        Each(json, item =>
            $"pickId={Id(item, "id")}  salesOrderId={Id(item, "salesOrderId")}  salesOrderLineId={Id(item, "salesOrderLineId")}  materialId={Id(item, "materialId")}  {Str(item, "quantity")}  confirmado {Str(item, "confirmedQuantity")}");

    private static string FormatRoutes(string json) =>
        Each(json, item =>
        {
            var head = $"routeId={Id(item, "id")}  {Str(item, "code")}  {Str(item, "name")}  {Str(item, "distanceKm")} km  tarifa {Str(item, "computedTariff")}";
            if (!item.TryGetProperty("stops", out var stops) || stops.ValueKind != JsonValueKind.Array)
            {
                return head;
            }

            var lines = stops.EnumerateArray().Select(stop =>
                $"  parada {Str(stop, "sequence")}  salesOrderId={Id(stop, "salesOrderId")}  deliveryId={Id(stop, "deliveryId")}  {Str(stop, "addressSnapshot")}");
            return head + Environment.NewLine + string.Join(Environment.NewLine, lines);
        });

    private static string FormatLocations(string json) =>
        Each(json, item =>
        {
            if (item.TryGetProperty("isActive", out var active) && active.ValueKind == JsonValueKind.False)
            {
                return null;
            }

            if (item.TryGetProperty("lifecycleStatus", out var life)
                && life.ValueKind == JsonValueKind.String
                && !string.Equals(life.GetString(), "Active", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return $"locationId={Id(item, "id")}  {Str(item, "code")}  {Str(item, "name")}";
        });

    private static string FormatLots(string json) =>
        Each(json, item => $"lotId={Id(item, "id")}  {Str(item, "code")}  {Str(item, "expiryDate")}");

    private static string FormatStock(string json, Guid? warehouse = null, Guid? location = null, Guid? material = null) =>
        Each(json, item =>
        {
            if (warehouse is Guid warehouseId && Id(item, "warehouseId") != warehouseId.ToString("D"))
            {
                return null;
            }

            if (location is Guid locationId && Id(item, "locationId") != locationId.ToString("D"))
            {
                return null;
            }

            if (material is Guid materialId
                && Id(item, "materialId") != materialId.ToString("D")
                && Id(item, "locationId") != materialId.ToString("D"))
            {
                return null;
            }

            return $"materialId={Id(item, "materialId")}  warehouseId={Id(item, "warehouseId")}  locationId={Id(item, "locationId")}  lotId={Id(item, "lotId")}  {Str(item, "materialCode")}  {Str(item, "locationCode")}  {Str(item, "quantity")}  mínimo {Str(item, "minQuantity")}  {Str(item, "status")}";
        });

    private static string FormatStatus(string json, string idKey, string status) =>
        Each(json, item =>
            string.Equals(Str(item, "status"), status, StringComparison.OrdinalIgnoreCase)
                ? $"{idKey}={Id(item, "id")}  {Str(item, "number")}  {status}  {Str(item, "reason")}"
                : null);

    private static string FormatMessages(string json) =>
        Each(json, item => $"{Str(item, "createdUtc")}  {Str(item, "authorUserName")}: {Str(item, "body")}");

    private static string Each(string json, Func<JsonElement, string?> format)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "[]" : json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return json;
            }

            var lines = doc.RootElement.EnumerateArray().Select(format).Where(line => !string.IsNullOrWhiteSpace(line));
            var text = string.Join(Environment.NewLine, lines);
            return text.Length == 0 ? "Nada en la lista." : text;
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static string Id(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value))
        {
            return "";
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.ToString();
    }

    private static string Str(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return "";
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.ToString();
    }

    private static string Today() => DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd");

    private static string T(IReadOnlyDictionary<string, string> fields, string key) =>
        fields.TryGetValue(key, out var value) ? value.Trim() : "";

    private static string Act(IReadOnlyDictionary<string, string> fields, string fallback)
    {
        var action = T(fields, "action").ToLowerInvariant();
        return action.Length == 0 ? fallback : action;
    }

    private static string First(IReadOnlyDictionary<string, string> fields, string first, string second)
    {
        var value = T(fields, first);
        return value.Length == 0 ? T(fields, second) : value;
    }

    private static string? Blank(IReadOnlyDictionary<string, string> fields, string key)
    {
        var value = T(fields, key);
        return value.Length == 0 ? null : value;
    }

    private static Guid G(IReadOnlyDictionary<string, string> fields, string key)
    {
        if (!Guid.TryParse(T(fields, key), out var id) || id == Guid.Empty)
        {
            throw new InvalidOperationException($"Falta un identificador válido en {key}.");
        }

        return id;
    }

    private static Guid? NullableG(IReadOnlyDictionary<string, string> fields, string key)
    {
        var text = T(fields, key);
        return Guid.TryParse(text, out var id) && id != Guid.Empty ? id : null;
    }

    private static decimal D(IReadOnlyDictionary<string, string> fields, string key)
    {
        var text = T(fields, key).Replace(',', '.');
        if (!decimal.TryParse(text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var value))
        {
            throw new InvalidOperationException($"Cantidad no válida en {key}.");
        }

        return value;
    }

    private static decimal? NullableD(IReadOnlyDictionary<string, string> fields, string key)
    {
        var text = T(fields, key);
        return text.Length == 0 ? null : D(fields, key);
    }

    private static DateOnly Date(string text) =>
        DateOnly.TryParse(text, out var date) ? date : DateOnly.FromDateTime(DateTime.Today);

    private static DateOnly? Day(IReadOnlyDictionary<string, string> fields, string key)
    {
        var text = T(fields, key);
        return DateOnly.TryParse(text, out var date) ? date : null;
    }
}
