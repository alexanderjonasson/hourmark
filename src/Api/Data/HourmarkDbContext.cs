using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api.Data;

public class HourmarkDbContext(DbContextOptions<HourmarkDbContext> options)
    : IdentityUserContext<IdentityUser>(options)
{
    public DbSet<Machine> Machines => Set<Machine>();
    public DbSet<MachineReading> Readings => Set<MachineReading>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Machine>(machine =>
        {
            machine.HasOne<IdentityUser>().WithMany().HasForeignKey(m => m.OwnerId);
            machine.Property(m => m.Name).HasMaxLength(100);
            machine.Property(m => m.Model).HasMaxLength(100);
            machine.Property(m => m.SerialNumber).HasMaxLength(100);
        });

        modelBuilder.Entity<MachineReading>(reading =>
        {
            // The key is what makes a second reading on the same day impossible, also when two requests race.
            reading.HasKey(r => new { r.MachineId, r.Date });
            reading.Property(r => r.Hours).HasPrecision(9, 2);
        });
    }
}
