using GameApi.Data;
using GameApi.DTOs;
using GameApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GameApi.Services;

public sealed class AdminService(AppDbContext db)
{
    public async Task<IReadOnlyList<AdminTopupResponse>> GetOrdersAsync(TopupStatus? status)
    {
        IQueryable<TopupOrder> query = db.TopupOrders
            .Include(o => o.Account)
            .Include(o => o.Package);

        if (status.HasValue)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        query = status == TopupStatus.Pending
            ? query.OrderBy(o => o.CreatedAt)
            : query.OrderByDescending(o => o.CreatedAt);

        return await query
            .Select(o => ToAdminResponse(o))
            .ToListAsync();
    }

    public async Task<(int StatusCode, string? ErrorMessage, AdminTopupResponse? Order)> ApproveOrderAsync(int adminId, int orderId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var order = await db.TopupOrders
            .AsNoTracking()
            .SingleOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
            return (404, "Không tìm thấy đơn nạp", null);

        var now = DateTime.UtcNow;
        var affectedRows = await db.TopupOrders
            .Where(o => o.Id == orderId && o.Status == TopupStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, TopupStatus.Approved)
                .SetProperty(o => o.ProcessedAt, now)
                .SetProperty(o => o.ProcessedById, adminId));

        if (affectedRows == 0)
            return (409, "Đơn đã được xử lý trước đó", null);

        await db.Accounts
            .Where(a => a.Id == order.AccountId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance + order.TotalXu));

        await transaction.CommitAsync();

        var updatedOrder = await db.TopupOrders
            .Include(o => o.Account)
            .Include(o => o.Package)
            .SingleAsync(o => o.Id == orderId);

        return (200, null, ToAdminResponse(updatedOrder));
    }

    public async Task<(int StatusCode, string? ErrorMessage, AdminTopupResponse? Order)> RejectOrderAsync(int adminId, int orderId, RejectTopupRequest request)
    {
        var order = await db.TopupOrders
            .AsNoTracking()
            .SingleOrDefaultAsync(o => o.Id == orderId);

        if (order is null)
            return (404, "Không tìm thấy đơn nạp", null);

        var now = DateTime.UtcNow;
        var affectedRows = await db.TopupOrders
            .Where(o => o.Id == orderId && o.Status == TopupStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, TopupStatus.Rejected)
                .SetProperty(o => o.Note, request.Note.Trim())
                .SetProperty(o => o.ProcessedAt, now)
                .SetProperty(o => o.ProcessedById, adminId));

        if (affectedRows == 0)
            return (409, "Đơn đã được xử lý trước đó", null);

        var updatedOrder = await db.TopupOrders
            .Include(o => o.Account)
            .Include(o => o.Package)
            .SingleAsync(o => o.Id == orderId);

        return (200, null, ToAdminResponse(updatedOrder));
    }

    public async Task<IReadOnlyList<AdminAccountResponse>> GetAccountsAsync() =>
        await db.Accounts
            .Include(a => a.Role)
            .Include(a => a.Characters)
            .OrderBy(a => a.Id)
            .Select(a => new AdminAccountResponse(
                a.Id,
                a.Username,
                a.Role != null ? a.Role.Name : "Player",
                a.AccountCode,
                a.Balance,
                a.Characters.Count,
                a.CreatedAt
            ))
            .ToListAsync();

    public async Task<IReadOnlyList<AdminCharacterResponse>> GetCharactersAsync() =>
        await db.Characters
            .Include(c => c.CharacterClass)
            .Include(c => c.Account)
            .OrderBy(c => c.Id)
            .Select(c => new AdminCharacterResponse(
                c.Id,
                c.Name,
                c.ClassId,
                c.CharacterClass != null ? c.CharacterClass.Name : string.Empty,
                c.Level,
                c.Hp,
                c.Attack,
                c.Defense,
                c.AccountId,
                c.Account != null ? c.Account.Username : string.Empty,
                c.CreatedAt
            ))
            .ToListAsync();

    public async Task<(bool Success, string? ErrorMessage)> DeleteCharacterAsync(int characterId)
    {
        var character = await db.Characters.FindAsync(characterId);
        if (character is null)
            return (false, "Không tìm thấy nhân vật");

        db.Characters.Remove(character);
        await db.SaveChangesAsync();
        return (true, null);
    }

    private static AdminTopupResponse ToAdminResponse(TopupOrder o) =>
        new(
            o.Id,
            o.OrderCode,
            o.AccountId,
            o.Account?.Username ?? string.Empty,
            o.Account?.AccountCode ?? string.Empty,
            o.PackageId,
            o.Package?.Name ?? string.Empty,
            o.AmountVnd,
            o.TotalXu,
            o.Account?.AccountCode ?? string.Empty,
            o.Status.ToString(),
            o.Note,
            o.CreatedAt,
            o.ProcessedAt,
            o.ProcessedById
        );
}
