using System.Security.Cryptography;
using GameApi.Data;
using GameApi.DTOs;
using GameApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GameApi.Services;

public sealed class TopupService(AppDbContext db)
{
    public async Task<IReadOnlyList<TopupPackageResponse>> GetPackagesAsync() =>
        await db.TopupPackages
            .Where(p => p.IsActive)
            .OrderBy(p => p.PriceVnd)
            .Select(p => new TopupPackageResponse(p.Id, p.Name, p.PriceVnd, p.BaseXu, p.BonusXu, p.BaseXu + p.BonusXu))
            .ToListAsync();

    public async Task<(int StatusCode, string? ErrorMessage, TopupOrderResponse? Order)> CreateOrderAsync(int accountId, CreateTopupRequest request)
    {
        var package = await db.TopupPackages.FindAsync(request.PackageId);
        if (package is null || !package.IsActive)
            return (400, "Gói nạp không tồn tại hoặc đã ngừng bán", null);

        var hasPending = await db.TopupOrders.AnyAsync(o => o.AccountId == accountId && o.Status == TopupStatus.Pending);
        if (hasPending)
            return (409, "Bạn đang có đơn nạp chờ duyệt. Hãy chờ admin xử lý hoặc hủy đơn đó.", null);

        var account = await db.Accounts.FindAsync(accountId);
        if (account is null)
            return (404, "Tài khoản không tồn tại", null);

        var orderCode = $"T{DateTime.UtcNow:yyMMddHHmmss}{RandomNumberGenerator.GetInt32(100, 999)}";
        var totalXu = package.BaseXu + package.BonusXu;

        var order = new TopupOrder
        {
            OrderCode = orderCode,
            AccountId = accountId,
            Account = account,
            PackageId = package.Id,
            Package = package,
            AmountVnd = package.PriceVnd,
            TotalXu = totalXu,
            Status = TopupStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        db.TopupOrders.Add(order);
        await db.SaveChangesAsync();

        return (201, null, ToResponse(order, account.AccountCode));
    }

    public async Task<IReadOnlyList<TopupOrderResponse>> GetHistoryAsync(int accountId)
    {
        var account = await db.Accounts.FindAsync(accountId);
        var accountCode = account?.AccountCode ?? string.Empty;

        return await db.TopupOrders
            .Include(o => o.Package)
            .Where(o => o.AccountId == accountId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => ToResponse(o, accountCode))
            .ToListAsync();
    }

    public async Task<(int StatusCode, string? ErrorMessage, TopupOrderResponse? Order)> CancelOrderAsync(int accountId, int orderId)
    {
        var order = await db.TopupOrders
            .Include(o => o.Package)
            .Include(o => o.Account)
            .SingleOrDefaultAsync(o => o.Id == orderId && o.AccountId == accountId);

        if (order is null)
            return (404, "Không tìm thấy đơn nạp của bạn", null);

        if (order.Status != TopupStatus.Pending)
            return (409, "Đơn này đã được xử lý, không hủy được", null);

        order.Status = TopupStatus.Cancelled;
        order.ProcessedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return (200, null, ToResponse(order, order.Account?.AccountCode ?? string.Empty));
    }

    public static TopupOrderResponse ToResponse(TopupOrder o, string transferContent) =>
        new(
            o.Id,
            o.OrderCode,
            o.PackageId,
            o.Package?.Name ?? string.Empty,
            o.AmountVnd,
            o.TotalXu,
            transferContent,
            o.Status.ToString(),
            o.Note,
            o.CreatedAt,
            o.ProcessedAt
        );
}
