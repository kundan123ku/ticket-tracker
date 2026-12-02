using TicketTracker.Api.Dtos;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.Services;

public interface ITicketService
{
    Task<PagedResponse<TicketResponse>> ListAsync(
        TicketStatus? status, string? search, int page, int pageSize, CancellationToken ct);

    Task<TicketSummaryResponse> GetSummaryAsync(CancellationToken ct);
    Task<TicketResponse?> GetAsync(int id, CancellationToken ct);
    Task<TicketResponse> CreateAsync(CreateTicketRequest request, CancellationToken ct);
    Task<TicketResponse?> UpdateAsync(int id, UpdateTicketRequest request, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);
}
