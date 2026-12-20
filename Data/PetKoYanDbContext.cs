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
    public DbSet<PlaydateSwipe> PlaydateSwipes => Set<PlaydateSwipe>();
    public DbSet<ForumSubForum> ForumSubForums => Set<ForumSubForum>();
    public DbSet<ForumMembership> ForumMemberships => Set<ForumMembership>();
    public DbSet<ForumPost> ForumPosts => Set<ForumPost>();
    public DbSet<ForumComment> ForumComments => Set<ForumComment>();
    public DbSet<ForumVote> ForumVotes => Set<ForumVote>();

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
            entity.Property(p => p.EnergyLevel).HasConversion<string>();
            entity.Property(p => p.Size).HasConversion<string>();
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

        modelBuilder.Entity<PlaydateSwipe>(entity =>
        {
            entity.ToTable("PlaydateSwipes");
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => new { s.FromPetId, s.ToPetId }).IsUnique();
            entity.HasOne(s => s.FromPet)
                  .WithMany()
                  .HasForeignKey(s => s.FromPetId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(s => s.ToPet)
                  .WithMany()
                  .HasForeignKey(s => s.ToPetId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ForumSubForum>(entity =>
        {
            entity.ToTable("ForumSubForums");
            entity.HasKey(sf => sf.Id);
            entity.HasIndex(sf => sf.Slug).IsUnique();
        });

        modelBuilder.Entity<ForumMembership>(entity =>
        {
            entity.ToTable("ForumMemberships");
            entity.HasKey(m => m.Id);
            entity.HasIndex(m => new { m.SubForumId, m.UserId }).IsUnique();
            entity.HasOne(m => m.SubForum)
                  .WithMany(sf => sf.Memberships)
                  .HasForeignKey(m => m.SubForumId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(m => m.User)
                  .WithMany()
                  .HasForeignKey(m => m.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ForumPost>(entity =>
        {
            entity.ToTable("ForumPosts");
            entity.HasKey(p => p.Id);
            entity.HasOne(p => p.SubForum)
                  .WithMany(sf => sf.Posts)
                  .HasForeignKey(p => p.SubForumId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(p => p.User)
                  .WithMany()
                  .HasForeignKey(p => p.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ForumComment>(entity =>
        {
            entity.ToTable("ForumComments");
            entity.HasKey(c => c.Id);
            entity.HasOne(c => c.Post)
                  .WithMany(p => p.Comments)
                  .HasForeignKey(c => c.PostId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(c => c.User)
                  .WithMany()
                  .HasForeignKey(c => c.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ForumVote>(entity =>
        {
            entity.ToTable("ForumVotes");
            entity.HasKey(v => v.Id);
            entity.HasIndex(v => new { v.PostId, v.UserId }).IsUnique();
            entity.HasOne(v => v.Post)
                  .WithMany(p => p.Votes)
                  .HasForeignKey(v => v.PostId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(v => v.User)
                  .WithMany()
                  .HasForeignKey(v => v.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
