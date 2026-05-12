using ASVSSecurityAuditor.Core.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ASVSSecurityAuditor.Web.Data;

public class ApplicationDbContext : IdentityDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Chapter> Chapters => Set<Chapter>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<ASVSRequirement> Requirements => Set<ASVSRequirement>();
    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<AssessmentResult> AssessmentResults => Set<AssessmentResult>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Chapter>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.ChapterId).IsRequired().HasMaxLength(10);
            e.Property(c => c.Name).IsRequired().HasMaxLength(200);
            e.HasIndex(c => c.ChapterId).IsUnique();
            e.HasMany(c => c.Sections).WithOne(s => s.Chapter).HasForeignKey(s => s.ChapterId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Section>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.SectionId).IsRequired().HasMaxLength(20);
            e.Property(s => s.Name).IsRequired().HasMaxLength(300);
            e.HasIndex(s => new { s.ChapterId, s.SectionId });
            e.HasMany(s => s.Requirements).WithOne(r => r.Section).HasForeignKey(r => r.SectionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ASVSRequirement>(e =>
        {
            e.HasKey(r => r.Id);
            e.Property(r => r.ItemCode).IsRequired().HasMaxLength(20);
            e.Property(r => r.Description).IsRequired();
            e.HasIndex(r => r.ItemCode);
            e.HasMany(r => r.AssessmentResults).WithOne(ar => ar.Requirement).HasForeignKey(ar => ar.ASVSRequirementId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Assessment>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.Name).IsRequired().HasMaxLength(200);
            e.HasMany(a => a.Results).WithOne(r => r.Assessment).HasForeignKey(r => r.AssessmentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AssessmentResult>(e =>
        {
            e.HasKey(ar => ar.Id);
            e.HasIndex(ar => new { ar.AssessmentId, ar.ASVSRequirementId }).IsUnique();
        });
    }
}
