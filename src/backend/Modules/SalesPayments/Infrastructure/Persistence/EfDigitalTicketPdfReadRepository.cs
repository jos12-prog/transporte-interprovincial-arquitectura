using Microsoft.EntityFrameworkCore;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;

public sealed class EfDigitalTicketPdfReadRepository(SalesPaymentsDbContext dbContext) : IDigitalTicketPdfReadRepository
{
    public async Task<DigitalTicketSaleInfo?> GetSaleForTicketAsync(Guid passengerUserId, Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        var sale = await dbContext.Sales.AsNoTracking()
            .Where(item => item.PassengerUserId == passengerUserId && item.ReservationId == reservationId &&
                item.Channel == SaleChannel.Digital && item.Status == SaleStatus.Issued)
            .Select(item => new DigitalTicketSaleInfo(item.Code, item.UnitPrice))
            .SingleOrDefaultAsync(cancellationToken);
        return sale;
    }
}
