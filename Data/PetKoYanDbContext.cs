using Microsoft.EntityFrameworkCore;
using PetKoYan.Models;

namespace PetKoYan.Data;

public class PetKoYanDbContext : DbContext
{
    public PetKoYanDbContext(DbContextOptions<PetKoYanDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<PetPassport> Pets => Set<PetPassport>();
    public DbSet<HealthRecord> HealthRecords => Set<HealthRecord>();
    public DbSet<SupplyItem> SupplyItems => Set<SupplyItem>();
    public DbSet<PlaceVenue> Places => Set<PlaceVenue>();
    public DbSet<PlaceReview> PlaceReviews => Set<PlaceReview>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.Username).IsUnique();
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Role).HasConversion<string>();
        });

        modelBuilder.Entity<PetPassport>(entity =>
        {
            entity.ToTable("Pets");
            entity.HasKey(p => p.Id);
            entity.HasOne(p => p.User)
                  .WithMany(u => u.Pets)
                  .HasForeignKey(p => p.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HealthRecord>(entity =>
        {
            entity.ToTable("HealthRecords");
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Status).HasConversion<string>();
            entity.HasOne(r => r.Pet)
                  .WithMany(p => p.HealthRecords)
                  .HasForeignKey(r => r.PetId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SupplyItem>(entity =>
        {
            entity.ToTable("SupplyItems");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Status).HasConversion<string>();
            entity.HasOne(s => s.User)
                  .WithMany(u => u.Supplies)
                  .HasForeignKey(s => s.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlaceVenue>(entity =>
        {
            entity.ToTable("Places");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Type).HasConversion<string>();
        });

        modelBuilder.Entity<PlaceReview>(entity =>
        {
            entity.ToTable("PlaceReviews");
            entity.HasKey(r => r.Id);
            entity.HasOne(r => r.Place)
                  .WithMany(p => p.Reviews)
                  .HasForeignKey(r => r.PlaceId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(r => r.User)
                  .WithMany(u => u.Reviews)
                  .HasForeignKey(r => r.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
