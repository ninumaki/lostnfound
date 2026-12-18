using Microsoft.EntityFrameworkCore;
using UniversityLostAndFound.Models;

namespace UniversityLostAndFound.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Item> Items => Set<Item>();
    public DbSet<StudentUser> StudentUsers => Set<StudentUser>();
    public DbSet<AuthCode> AuthCodes => Set<AuthCode>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Item>(entity =>
        {
            entity.HasIndex(i => i.Status);
            entity.HasIndex(i => new { i.Type, i.CategoryKey, i.Status });
            entity.HasIndex(i => i.CreatedAt);
            entity.HasIndex(i => i.UserId);
        });

        modelBuilder.Entity<StudentUser>(entity =>
        {
            entity.HasIndex(u => u.Contact).IsUnique();
        });

        modelBuilder.Entity<AuthCode>(entity =>
        {
            entity.HasIndex(c => new { c.Contact, c.Code });
        });
    }
}
