using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.Formatting;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Pdf;

public sealed class QuestTicketPdfGenerator : ITicketPdfGenerator
{
    // QuestPDF 2026.9 marcó Fonts.Lato como obsoleto (CS0618); su valor es el nombre "Lato" como texto plano.
    private const string LatoFontFamily = "Lato";

    public byte[] GenerateQrSvg(string ticketCode)
    {
        if (string.IsNullOrWhiteSpace(ticketCode)) throw new ArgumentException("Ticket code is required.", nameof(ticketCode));
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(ticketCode, QRCodeGenerator.ECCLevel.Q);
        var svg = new SvgQRCode(data).GetGraphic(5);
        return System.Text.Encoding.UTF8.GetBytes(svg);
    }

    public byte[] Generate(CounterSalePdfData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Tickets.Count == 0)
        {
            throw new ArgumentException("At least one issued ticket is required.", nameof(data));
        }

        return Document.Create(document =>
        {
            foreach (var ticket in data.Tickets)
            {
                var qrCode = CreateQr(ticket.Code);
                document.Page(page =>
                {
                    page.Size(PageSizes.A5);
                    page.Margin(26);
                    page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(10).FontColor(Colors.Grey.Darken4));
                    page.Content().Column(column =>
                    {
                        column.Spacing(12);
                        column.Item().Text(data.CompanyName).FontSize(18).Bold().FontColor(Colors.Green.Darken3);
                        column.Item().Text($"Pasaje {ticket.Code}").FontSize(14).Bold();
                        column.Item().Text($"Venta {data.SaleCode}").FontColor(Colors.Grey.Darken1);
                        column.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                        column.Item().Text($"Ruta: {data.Origin} → {data.Destination}").Bold();
                        column.Item().Text($"Salida: {FormatLima(data.DepartureAtUtc)} (hora de Perú)");
                        column.Item().Text($"Asiento {ticket.SeatNumber} · Piso {ticket.Floor}");
                        column.Item().Text($"Pasajero: {ticket.PassengerFirstNames} {ticket.PassengerLastNames}");
                        if (!string.IsNullOrWhiteSpace(ticket.PassengerDni))
                            column.Item().Text($"DNI: {ticket.PassengerDni}");
                        column.Item().Text($"Importe: S/ {ticket.Amount:0.00} · {MethodLabel(data.PaymentMethod)}").Bold();
                        column.Item().Text($"Agente: {data.AgentName} · Agencia: {data.AgencyName}").FontSize(9);
                        column.Item().AlignCenter().Width(112).Height(112).Image(qrCode).FitArea();
                        column.Item().AlignCenter().Text(ticket.Code).FontSize(9).FontColor(Colors.Grey.Darken1);
                    });
                });
            }
        }).GeneratePdf();
    }

    public byte[] Generate(DigitalSalePdfData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Tickets.Count == 0)
            throw new ArgumentException("At least one issued ticket is required.", nameof(data));

        return Document.Create(document =>
        {
            foreach (var ticket in data.Tickets)
            {
                var qrCode = CreateQr(ticket.Code);
                document.Page(page =>
                {
                    page.Size(PageSizes.A5);
                    page.Margin(26);
                    page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(10).FontColor(Colors.Grey.Darken4));
                    page.Content().Column(column =>
                    {
                        column.Spacing(12);
                        column.Item().Text(data.CompanyName).FontSize(18).Bold().FontColor(Colors.Green.Darken3);
                        column.Item().Text($"Pasaje {ticket.Code}").FontSize(14).Bold();
                        column.Item().Text($"Compra {data.SaleCode}").FontColor(Colors.Grey.Darken1);
                        column.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                        column.Item().Text($"Ruta: {data.Origin} → {data.Destination}").Bold();
                        column.Item().Text($"Vehículo: {VehicleDisplayNameFormatter.Format(data.VehicleName, data.VehicleModelName)}");
                        column.Item().Text($"Salida: {FormatLima(data.DepartureAtUtc)} (hora de Perú)");
                        column.Item().Text($"Terminal de embarque: {data.TerminalName}");
                        column.Item().Text($"Asiento {ticket.SeatNumber} · Piso {ticket.Floor}");
                        column.Item().Text($"Pasajero: {ticket.PassengerFirstNames} {ticket.PassengerLastNames}");
                        if (!string.IsNullOrWhiteSpace(ticket.DocumentNumber))
                            column.Item().Text($"Documento: {MaskDocument(ticket.DocumentNumber)}");
                        column.Item().Text($"Importe: S/ {ticket.Amount:0.00} · Tarjeta").Bold();
                        column.Item().AlignCenter().Width(112).Height(112).Image(qrCode).FitArea();
                        column.Item().AlignCenter().Text(ticket.Code).FontSize(9).FontColor(Colors.Grey.Darken1);
                    });
                });
            }
        }).GeneratePdf();
    }

    public byte[] GenerateGrouped(GroupedDigitalSalePdfData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Passengers.Count == 0 || data.Passengers.Any(passenger => passenger.Tickets.Count == 0))
            throw new ArgumentException("At least one passenger with issued tickets is required.", nameof(data));

        const int columns = 3;
        return Document.Create(document =>
        {
            foreach (var passenger in data.Passengers)
            {
                var qrCodes = passenger.Tickets.Select(ticket => CreateQr(ticket.Code)).ToArray();
                document.Page(page =>
                {
                    page.Size(PageSizes.A5);
                    page.Margin(26);
                    page.DefaultTextStyle(style => style.FontFamily(LatoFontFamily).FontSize(10).FontColor(Colors.Grey.Darken4));
                    page.Content().Column(column =>
                    {
                        column.Spacing(10);
                        column.Item().Text(data.CompanyName).FontSize(18).Bold().FontColor(Colors.Green.Darken3);
                        column.Item().Text($"Compra {data.SaleCode}").FontColor(Colors.Grey.Darken1);
                        column.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                        column.Item().Text($"Ruta: {data.Origin} → {data.Destination}").Bold();
                        column.Item().Text($"Vehículo: {VehicleDisplayNameFormatter.Format(data.VehicleName, data.VehicleModelName)}");
                        column.Item().Text($"Salida: {FormatLima(data.DepartureAtUtc)} (hora de Perú)");
                        column.Item().Text($"Terminal de embarque: {data.TerminalName}");
                        column.Item().Text($"Pasajero: {passenger.FirstNames} {passenger.LastNames}").Bold();
                        if (!string.IsNullOrWhiteSpace(passenger.DocumentNumber))
                            column.Item().Text($"Documento: {MaskDocument(passenger.DocumentNumber)}");
                        column.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);

                        // Una fila por cada tres asientos; cada fila se mueve completa a la página siguiente si no cabe.
                        for (var start = 0; start < passenger.Tickets.Count; start += columns)
                        {
                            var rowStart = start;
                            column.Item().ShowEntire().Row(row =>
                            {
                                row.Spacing(6);
                                for (var offset = 0; offset < columns; offset++)
                                {
                                    var index = rowStart + offset;
                                    if (index >= passenger.Tickets.Count)
                                    {
                                        row.RelativeItem();
                                        continue;
                                    }
                                    var ticket = passenger.Tickets[index];
                                    var qr = qrCodes[index];
                                    var label = data.ShowFloor
                                        ? $"Asiento {ticket.SeatNumber} · Piso {ticket.Floor}"
                                        : $"Asiento {ticket.SeatNumber}";
                                    row.RelativeItem().Column(cell =>
                                    {
                                        cell.Spacing(3);
                                        cell.Item().AlignCenter().Text(label).Bold().FontSize(10);
                                        cell.Item().AlignCenter().Width(92).Height(92).Image(qr).FitArea();
                                        cell.Item().AlignCenter().Text(ticket.Code).FontSize(8).FontColor(Colors.Grey.Darken1);
                                    });
                                }
                            });
                        }
                    });
                });
            }
        }).GeneratePdf();
    }

    private static byte[] CreateQr(string ticketCode)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(ticketCode, QRCodeGenerator.ECCLevel.Q);
        var qr = new PngByteQRCode(data);
        return qr.GetGraphic(8);
    }

    private static string MethodLabel(TransportPlatform.Modules.SalesPayments.Domain.Enums.PaymentMethod method) => method switch
    {
        TransportPlatform.Modules.SalesPayments.Domain.Enums.PaymentMethod.Cash => "Efectivo",
        TransportPlatform.Modules.SalesPayments.Domain.Enums.PaymentMethod.YapePlin => "Yape/Plin",
        TransportPlatform.Modules.SalesPayments.Domain.Enums.PaymentMethod.Pos => "Tarjeta POS",
        TransportPlatform.Modules.SalesPayments.Domain.Enums.PaymentMethod.Card => "Tarjeta",
        _ => method.ToString()
    };

    private static string MaskDocument(string document)
    {
        var normalized = document.Trim();
        if (normalized.Length == 0) return string.Empty;
        var visibleDigits = Math.Min(4, normalized.Length);
        return new string('•', normalized.Length - visibleDigits) + normalized[^visibleDigits..];
    }

    private static string FormatLima(DateTimeOffset instant)
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
        return TimeZoneInfo.ConvertTime(instant, zone).ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.GetCultureInfo("es-PE"));
    }
}
