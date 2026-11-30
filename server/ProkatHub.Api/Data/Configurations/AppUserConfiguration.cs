using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProkatHub.Api.Domain;

namespace ProkatHub.Api.Data.Configurations;

public class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(u => u.FullName).HasMaxLength(120);
        builder.Property(u => u.PhoneNumber).HasMaxLength(30);
        builder.Property(u => u.AddressLine).HasMaxLength(200);
        builder.Property(u => u.City).HasMaxLength(100);
        builder.Property(u => u.PostalCode).HasMaxLength(20);
        builder.Ignore(u => u.HasDetails);
    }
}
