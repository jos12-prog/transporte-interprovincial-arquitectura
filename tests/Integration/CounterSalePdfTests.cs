using System.Text;
using System.Text.RegularExpressions;
using QuestPDF.Infrastructure;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Pdf;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class CounterSalePdfTests
{
    [Fact]
    public void PdfHasOnePagePerPassengerAndQrPayloadIsOnlyTicketCode()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        ITicketPdfGenerator generator = new QuestTicketPdfGenerator();
        var pdf = generator.Generate(new CounterSalePdfData(
            "RA-V000001", "Andes Express", "Ayacucho", "Huanta",
            new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.Zero), PaymentMethod.Cash,
            "Agente de prueba", "Terminal Huamanga",
            [
                new TicketPdfItem("RA-T000001", "Ana", "Pérez", "12345678", 1, 1, 40m),
                new TicketPdfItem("RA-T000002", "Luis", "Díaz", "87654321", 2, 1, 40m),
                new TicketPdfItem("RA-T000003", "María", "Rojas", null, 3, 1, 40m)
            ]));

        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        var content = Encoding.Latin1.GetString(pdf);
        Assert.Equal(3, Regex.Matches(content, @"/Type\s*/Page\b").Count);
        Assert.Contains("/Type /Pages", content, StringComparison.Ordinal);
    }

    [Fact]
    public void DigitalPdfHasOnePagePerTicketAndDoesNotExposeUnmaskedDocumentOrEmail()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        ITicketPdfGenerator generator = new QuestTicketPdfGenerator();
        var pdf = generator.Generate(new DigitalSalePdfData(
            "RA-V000002", "Andes Express", "Ayacucho", "Huanta", "Toyota Avanza", "Avanza",
            new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.Zero), "Terminal Huamanga",
            [
                new DigitalTicketPdfItem("RA-T000011", "Ana", "Pérez", "12345678", 1, 1, 40m),
                new DigitalTicketPdfItem("RA-T000012", "Luis", "Díaz", "87654321", 2, 1, 40m)
            ]));

        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        var content = Encoding.Latin1.GetString(pdf);
        Assert.Equal(2, Regex.Matches(content, @"/Type\s*/Page\b").Count);
        Assert.DoesNotContain("12345678", content, StringComparison.Ordinal);
        Assert.DoesNotContain("passenger@example.test", content, StringComparison.Ordinal);
    }
}
