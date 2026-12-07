using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Reflection.Emit;
using UniBoard.Models;


namespace UniBoard.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Report> Reports => Set<Report>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); 

        builder.Entity<Announcement>(e =>
        {
            e.HasOne(a => a.Category)
             .WithMany(c => c.Announcements)
             .HasForeignKey(a => a.CategoryId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(a => a.Author)
             .WithMany(u => u.Announcements)
             .HasForeignKey(a => a.AuthorId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(a => a.CreatedAt);
        });

        builder.Entity<Category>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique(); 
        });

        // Task 23: zgłoszenia ogłoszeń
        builder.Entity<Report>(e =>
        {
            // usunięcie ogłoszenia usuwa też jego zgłoszenia
            e.HasOne(r => r.Announcement)
             .WithMany()
             .HasForeignKey(r => r.AnnouncementId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(r => r.Reporter)
             .WithMany()
             .HasForeignKey(r => r.ReporterId)
             .OnDelete(DeleteBehavior.Cascade);

            // jeden użytkownik może zgłosić dane ogłoszenie tylko raz
            e.HasIndex(r => new { r.AnnouncementId, r.ReporterId }).IsUnique();
            e.HasIndex(r => r.IsResolved);
        });
    }
}