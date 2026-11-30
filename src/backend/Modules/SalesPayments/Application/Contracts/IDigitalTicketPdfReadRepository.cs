namespace TransportPlatform.Modules.SalesPayments.Application.Contracts;

public sealed record DigitalTicketSaleInfo(string SaleCode, decimal UnitPrice);

public interface IDigitalTicketPdfReadRepository
{
    Task<DigitalTicketSaleInfo?> GetSaleForTicketAsync(Guid passengerUserId, Guid reservationId,
        CancellationToken cancellationToken = default);
}
