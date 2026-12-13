using System.Text;
using System.Text.RegularExpressions;
using QuestPDF.Infrastructure;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Pdf;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class GroupedTicketsPdfTests
{
    private static GroupedDigitalSalePdfData Data(params GroupedPdfPassenger[] passengers) => new("RA-V000001", "Andes Express",
        "Ayacucho", "Huanta", "Bus 1", "Modelo", new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.Zero),
        "Terminal Huamanga", true, passengers);

    private static int Pages(byte[] pdf) => Regex.Matches(Encoding.Latin1.GetString(pdf), @"/Type\s*/Page\b").Count;

    [Fact]
    public void GroupedPdfHasOnePagePerPassengerAndPaginatesManySeats()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        ITicketPdfGenerator generator = new QuestTicketPdfGenerator();
        var few = new GroupedPdfPassenger("a", "Ana", "Pérez", "12345678",
            [new GroupedPdfTicket("RA-T000001", 1, 1), new GroupedPdfTicket("RA-T000002", 2, 2)]);
        var many = new GroupedPdfPassenger("b", "Luis", "Díaz", null,
            Enumerable.Range(1, 30).Select(i => new GroupedPdfTicket($"RA-T{i + 100:D6}", i, i % 2 + 1)).ToArray());

        var one = generator.GenerateGrouped(Data(few));
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(one, 0, 4));
        Assert.Equal(1, Pages(one));
        Assert.True(Pages(generator.GenerateGrouped(Data(few, many))) > 2);
        Assert.Throws<ArgumentException>(() => generator.GenerateGrouped(Data()));
    }
}
