using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Pdf;

public sealed class QuestTicketPdfGenerator : ITicketPdfGenerator
{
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
                        column.Item().Text($"Salida: {FormatLima(data.DepartureAtUtc)} (hora de Lima)");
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
        _ => method.ToString()
    };

    private static string FormatLima(DateTimeOffset instant)
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
        return TimeZoneInfo.ConvertTime(instant, zone).ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.GetCultureInfo("es-PE"));
    }
}
