using Microsoft.EntityFrameworkCore;
using ProkatHub.Api.Data;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;

namespace ProkatHub.Api.Repositories;

public sealed class UserRepository(AppDbContext db) : IUserRepository
{
    private static readonly RentalStatus[] ActiveStatuses = [RentalStatus.Booked, RentalStatus.Issued, RentalStatus.Overdue];

    public async Task<(IReadOnlyList<UserListEntry> Users, int TotalCount)> GetPageAsync(
        UserListQuery query, CancellationToken cancellationToken = default)
    {
        var users = db.Users.AsNoTracking();

        if (query.NormalizedSearch() is { } search)
        {
            var pattern = $"%{EscapeLikePattern(search)}%";
            // The columns use a case-insensitive collation (AppDbContext), so LIKE ignores case.
            users = users.Where(u =>
                EF.Functions.Like(u.FullName, pattern, @"\") ||
                EF.Functions.Like(u.Email!, pattern, @"\") ||
                EF.Functions.Like(u.PhoneNumber!, pattern, @"\"));
        }

        if (!string.IsNullOrEmpty(query.Role))
        {
            var role = query.Role;
            users = users.Where(u => db.UserRoles.Any(ur =>
                ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));
        }

        var totalCount = await users.CountAsync(cancellationToken);
        var page = await users
            .OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Email)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var ids = page.Select(u => u.Id).ToList();
        var roles = await RolesOfAsync(ids, cancellationToken);
        var counts = await db.Rentals.AsNoTracking()
            .Where(r => ids.Contains(r.CustomerId))
            .GroupBy(r => r.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                Total = g.Count(),
                Active = g.Count(r => ActiveStatuses.Contains(r.Status)),
            })
            .ToDictionaryAsync(x => x.CustomerId, cancellationToken);

        var entries = page.Select(u => new UserListEntry(
                u,
                roles.GetValueOrDefault(u.Id) ?? [],
                counts.TryGetValue(u.Id, out var c) ? c.Total : 0,
                counts.TryGetValue(u.Id, out var a) ? a.Active : 0))
            .ToList();
        return (entries, totalCount);
    }

    public async Task<(AppUser User, IReadOnlyList<string> Roles)?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var roles = await RolesOfAsync([id], cancellationToken);
        return (user, roles.GetValueOrDefault(id) ?? []);
    }

    private async Task<Dictionary<Guid, IReadOnlyList<string>>> RolesOfAsync(
        List<Guid> userIds, CancellationToken cancellationToken)
    {
        var pairs = await (
                from ur in db.UserRoles
                join r in db.Roles on ur.RoleId equals r.Id
                where userIds.Contains(ur.UserId)
                select new { ur.UserId, r.Name })
            .ToListAsync(cancellationToken);

        return pairs
            .GroupBy(p => p.UserId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)g.Select(p => p.Name!).OrderBy(n => n).ToList());
    }

    private static string EscapeLikePattern(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
