using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api.Data;

public class HourmarkDbContext(DbContextOptions<HourmarkDbContext> options)
    : IdentityUserContext<IdentityUser>(options)
{
    public DbSet<Machine> Machines => Set<Machine>();
    public DbSet<MachineReading> Readings => Set<MachineReading>();
    public DbSet<MachinePlan> Plans => Set<MachinePlan>();
    public DbSet<Driver> Drivers => Set<Driver>();
    public DbSet<DriverInvite> DriverInvites => Set<DriverInvite>();
    public DbSet<TestAccount> TestAccounts => Set<TestAccount>();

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
            // SQL Server allows only one way for a delete to spread, and that is through the machine.
            reading.HasOne<IdentityUser>().WithMany().HasForeignKey(r => r.EnteredById).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Driver>(driver =>
        {
            driver.HasKey(d => new { d.OwnerId, d.DriverId });
            driver.HasOne<IdentityUser>().WithMany().HasForeignKey(d => d.OwnerId);
            driver.HasOne<IdentityUser>().WithMany().HasForeignKey(d => d.DriverId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<DriverInvite>(invite =>
        {
            invite.HasKey(i => i.TokenHash);
            invite.Property(i => i.TokenHash).HasMaxLength(32).IsFixedLength();
            invite.HasOne<IdentityUser>().WithMany().HasForeignKey(i => i.OwnerId);
        });

        modelBuilder.Entity<TestAccount>(account =>
        {
            account.HasKey(a => a.UserId);
            account.HasOne<IdentityUser>().WithOne().HasForeignKey<TestAccount>(a => a.UserId);
        });

        modelBuilder.Entity<MachinePlan>(plan =>
        {
            plan.Property(p => p.Name).HasMaxLength(100);
            plan.HasIndex(p => new { p.MachineId, p.Name }).IsUnique();
            plan.HasMany(p => p.Done).WithOne().HasForeignKey(done => done.PlanId);
            plan.ToTable(table => table.HasCheckConstraint(
                "CK_Plans_Interval", "[IntervalHours] IS NOT NULL OR [IntervalMonths] IS NOT NULL"));
        });

        modelBuilder.Entity<PlanDone>(done =>
        {
            // Two services on the same day are both kept, but a double click is not a second service.
            done.HasKey(d => new { d.PlanId, d.Date, d.Hours });
            done.Property(d => d.Hours).HasPrecision(9, 2);
        });
    }
}
