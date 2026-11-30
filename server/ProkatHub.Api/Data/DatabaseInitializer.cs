using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Services;

namespace ProkatHub.Api.Data;

/// <summary>Applies migrations and seeds roles, role accounts, discount tiers and demo data.</summary>
public sealed class DatabaseInitializer(
    AppDbContext db,
    RoleManager<IdentityRole<Guid>> roleManager,
    UserManager<AppUser> userManager,
    IPricingService pricingService,
    IOptions<SeedOptions> seedOptions,
    TimeProvider timeProvider,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(bool applyMigrations, CancellationToken cancellationToken = default)
    {
        if (applyMigrations)
        {
            logger.LogInformation("Applying database migrations");
            await db.Database.MigrateAsync(cancellationToken);
        }

        await EnsureRolesAsync();
        await EnsureAccountsAsync();
        await EnsureDiscountTiersAsync(cancellationToken);

        if (seedOptions.Value.DemoData)
        {
            await SeedDemoCatalogueAsync(cancellationToken);
            await SeedDemoRentalsAsync(cancellationToken);
            await SeedDemoCustomerDetailsAsync();
            await SeedDemoReviewsAsync(cancellationToken);
        }
    }

    private async Task EnsureRolesAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                ThrowIfFailed(await roleManager.CreateAsync(new IdentityRole<Guid>(role)), $"create role {role}");
                logger.LogInformation("Created role {Role}", role);
            }
        }
    }

    private async Task EnsureAccountsAsync()
    {
        foreach (var (role, account) in seedOptions.Value.Accounts)
        {
            if (!Roles.All.Contains(role))
            {
                logger.LogWarning("Skipping seed account for unknown role {Role}", role);
                continue;
            }

            if (string.IsNullOrWhiteSpace(account.Password))
            {
                logger.LogWarning("No password configured for the {Role} account (Seed:Accounts:{Role}:Password); skipping it", role, role);
                continue;
            }

            if (await userManager.FindByEmailAsync(account.Email) is { } existing)
            {
                await SyncPasswordAsync(existing, role, account.Password);
                continue;
            }

            var user = new AppUser
            {
                UserName = account.Email,
                Email = account.Email,
                EmailConfirmed = true,
                FullName = account.FullName,
                CreatedAt = timeProvider.GetUtcNow(),
            };
            ThrowIfFailed(await userManager.CreateAsync(user, account.Password), $"create {role} account");
            ThrowIfFailed(await userManager.AddToRoleAsync(user, role), $"add {role} role");
            logger.LogInformation("Created {Role} account {Email}", role, account.Email);
        }
    }

    /// <summary>
    /// The configured password is the seed account's password: after it is changed in config, the account gets
    /// it on the next start. A password that breaks the password rules is logged and the old one is kept.
    /// </summary>
    private async Task SyncPasswordAsync(AppUser user, string role, string password)
    {
        if (await userManager.CheckPasswordAsync(user, password))
        {
            return;
        }

        foreach (var validator in userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(userManager, user, password);
            if (!result.Succeeded)
            {
                logger.LogError("The configured {Role} password breaks the password rules ({Errors}); the {Role} account keeps its old password",
                    role, string.Join(" ", result.Errors.Select(e => e.Description)), role);
                return;
            }
        }

        user.PasswordHash = userManager.PasswordHasher.HashPassword(user, password);
        // A new security stamp also saves the user.
        ThrowIfFailed(await userManager.UpdateSecurityStampAsync(user), $"update {role} password");
        logger.LogInformation("Updated the {Role} account's password from config", role);
    }

    private async Task EnsureDiscountTiersAsync(CancellationToken cancellationToken)
    {
        if (await db.DiscountTiers.AnyAsync(cancellationToken))
        {
            return;
        }

        db.DiscountTiers.AddRange(DemoCatalogue.DiscountTiers.Select(t => new DiscountTier
        {
            Name = t.Name,
            MinDays = t.MinDays,
            Percent = t.Percent,
        }));
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded discount tiers");
    }

    private async Task SeedDemoCatalogueAsync(CancellationToken cancellationToken)
    {
        if (await db.Categories.AnyAsync(cancellationToken))
        {
            await BackfillDemoDetailsAsync(cancellationToken);
            return;
        }

        var categories = DemoCatalogue.Categories(timeProvider.GetUtcNow());
        db.Categories.AddRange(categories);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Categories} categories and {Items} items",
            categories.Count, categories.Sum(c => c.Items.Count));
    }

    /// <summary>
    /// Gives demo items seeded by an older version what they lack: specifications, and the photo set
    /// in place of the single placeholder. Photos an admin chose are left alone.
    /// </summary>
    private async Task BackfillDemoDetailsAsync(CancellationToken cancellationToken)
    {
        var items = await db.Items.ToListAsync(cancellationToken);
        var specified = 0;
        var photographed = 0;
        foreach (var item in items)
        {
            if (item.Specifications.Count == 0)
            {
                item.Specifications = DemoCatalogue.SpecificationsFor(item.Name);
                if (item.Specifications.Count > 0) specified++;
            }

            if (DemoCatalogue.IsDemoItem(item.Name)
                && item.ImageUrls is [var only] && only == DemoCatalogue.LegacyImageFor(item.Name))
            {
                item.ImageUrls = DemoCatalogue.ImagesFor(item.Name);
                photographed++;
            }
        }

        if (specified == 0 && photographed == 0) return;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Backfilled demo items: {Specified} with specifications, {Photographed} with photos",
            specified, photographed);
    }

    private async Task SeedDemoRentalsAsync(CancellationToken cancellationToken)
    {
        if (await db.Rentals.AnyAsync(cancellationToken))
        {
            return;
        }

        var customer = await FindSeedUserAsync(Roles.Customer);
        if (customer is null)
        {
            logger.LogWarning("Demo rentals need the Customer seed account; skipping them");
            return;
        }

        var staffId = (await FindSeedUserAsync(Roles.Staff))?.Id;
        var serviceId = (await FindSeedUserAsync(Roles.Service))?.Id;

        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var tiers = await db.DiscountTiers.AsNoTracking().ToListAsync(cancellationToken);
        var items = await db.Items.ToDictionaryAsync(i => i.Name, cancellationToken);

        Rental Book(string itemName, int startOffset, int endOffset)
        {
            var item = items[itemName];
            var start = today.AddDays(startOffset);
            var end = today.AddDays(endOffset);
            var quote = pricingService.Calculate(item.DailyPrice, item.Deposit, start, end, tiers);
            var bookedAt = now.AddDays(Math.Min(startOffset, 0) - 3);

            var rental = new Rental
            {
                Item = item,
                CustomerId = customer.Id,
                StartDate = start,
                EndDate = end,
                Status = RentalStatus.Booked,
                DailyPrice = item.DailyPrice,
                DiscountPercent = quote.DiscountPercent,
                TotalPrice = quote.TotalPrice,
                Deposit = item.Deposit,
                LateFeePerDay = item.LateFeePerDay,
                CreatedAt = bookedAt,
            };
            rental.StatusHistory.Add(new RentalStatusHistory
            {
                ToStatus = RentalStatus.Booked,
                ChangedAt = bookedAt,
                ChangedById = customer.Id,
            });
            return rental;
        }

        void Move(Rental rental, RentalStatus to, DateTimeOffset at, Guid? byUserId, string? note = null)
        {
            rental.StatusHistory.Add(new RentalStatusHistory
            {
                FromStatus = rental.Status,
                ToStatus = to,
                ChangedAt = at,
                ChangedById = byUserId,
                Note = note,
            });
            rental.Status = to;
            if (to == RentalStatus.Issued) rental.IssuedAt = at;
            if (to == RentalStatus.Returned) rental.ReturnedAt = at;
        }

        DateTimeOffset At(DateOnly date, int hour) => new(date.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero);

        var upcoming = Book("Sony Alpha 7 IV", 3, 6);

        var issued = Book("DJI Mini 4 Pro", -2, 2);
        Move(issued, RentalStatus.Issued, At(issued.StartDate, 10), staffId);

        var returned = Book("Apple MacBook Pro 14\" M4 Pro", -20, -13);
        Move(returned, RentalStatus.Issued, At(returned.StartDate, 9), staffId);
        Move(returned, RentalStatus.Returned, At(returned.EndDate, 17), staffId);

        var longReturned = Book("Rode Wireless PRO", -40, -25);
        Move(longReturned, RentalStatus.Issued, At(longReturned.StartDate, 11), staffId);
        Move(longReturned, RentalStatus.Returned, At(longReturned.EndDate, 16), staffId);

        var overdue = Book("Sony PlayStation 5 Pro", -8, -3);
        Move(overdue, RentalStatus.Issued, At(overdue.StartDate, 12), staffId);
        Move(overdue, RentalStatus.Overdue, At(overdue.EndDate.AddDays(1), 0), serviceId, "Not returned by the end date");
        for (var day = overdue.EndDate.AddDays(1); day <= today; day = day.AddDays(1))
        {
            overdue.LateFees.Add(new LateFee { ChargeDate = day, Amount = overdue.LateFeePerDay, CreatedAt = At(day, 0) });
        }

        var cancelled = Book("Epson EH-TW7100", 10, 12);
        Move(cancelled, RentalStatus.Cancelled, now.AddHours(-5), customer.Id, "Plans changed");

        db.Rentals.AddRange(upcoming, issued, returned, longReturned, overdue, cancelled);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded demo rentals");
    }

    /// <summary>The demo customer gets personal details, so it can book right away.</summary>
    private async Task SeedDemoCustomerDetailsAsync()
    {
        var customer = await FindSeedUserAsync(Roles.Customer);
        if (customer is null || customer.HasDetails)
        {
            return;
        }

        customer.PhoneNumber ??= "+372 5123 4567";
        customer.DateOfBirth ??= new DateOnly(1995, 4, 12);
        customer.AddressLine ??= "Narva mnt 7";
        customer.City ??= "Tallinn";
        customer.PostalCode ??= "10117";
        ThrowIfFailed(await userManager.UpdateAsync(customer), "add demo customer details");
        logger.LogInformation("Added personal details to the demo customer");
    }

    /// <summary>
    /// One review from the demo customer for an item they returned. The other returned item is left
    /// without a review, so writing one can be tried out.
    /// </summary>
    private async Task SeedDemoReviewsAsync(CancellationToken cancellationToken)
    {
        if (await db.Reviews.AnyAsync(cancellationToken))
        {
            return;
        }

        var customer = await FindSeedUserAsync(Roles.Customer);
        if (customer is null)
        {
            return;
        }

        var returned = await db.Rentals.AsNoTracking()
            .Where(r => r.CustomerId == customer.Id && r.Status == RentalStatus.Returned && r.Item.Name == "Rode Wireless PRO")
            .Select(r => new { r.ItemId, r.ReturnedAt })
            .FirstOrDefaultAsync(cancellationToken);
        if (returned is null)
        {
            return;
        }

        db.Reviews.Add(new Review
        {
            ItemId = returned.ItemId,
            CustomerId = customer.Id,
            Rating = 5,
            Comment = "Clear sound and easy to pair. Both transmitters lasted a full day of filming.",
            CreatedAt = (returned.ReturnedAt ?? timeProvider.GetUtcNow()).AddDays(1),
        });
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded demo reviews");
    }

    private async Task<AppUser?> FindSeedUserAsync(string role) =>
        seedOptions.Value.Accounts.TryGetValue(role, out var account)
            ? await userManager.FindByEmailAsync(account.Email)
            : null;

    private static void ThrowIfFailed(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not {action}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }
    }
}
