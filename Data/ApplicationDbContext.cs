using Microsoft.EntityFrameworkCore;
using StudyForgeAI.Models;

namespace StudyForgeAI.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> AppUsers => Set<AppUser>();

    public DbSet<QuizDocument> QuizDocuments => Set<QuizDocument>();

    public DbSet<QuizSet> QuizSets => Set<QuizSet>();

    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FullName).HasMaxLength(160);
            entity.Property(x => x.Email).HasMaxLength(256);
            entity.Property(x => x.PasswordHash).HasMaxLength(512);
            entity.Property(x => x.PasswordResetTokenHash).HasMaxLength(128);
            entity.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<QuizDocument>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FileName).HasMaxLength(260);
            entity.Property(x => x.StoredFilePath).HasMaxLength(512);
            entity.Property(x => x.ExtractedText).HasColumnType("TEXT");

            entity.HasOne(x => x.User)
                .WithMany(x => x.QuizDocuments)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<QuizSet>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(160);
            entity.Property(x => x.Difficulty).HasMaxLength(32);
            entity.Property(x => x.QuestionType).HasMaxLength(32);

            entity.HasOne(x => x.Document)
                .WithMany(x => x.QuizSets)
                .HasForeignKey(x => x.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<QuizQuestion>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type).HasMaxLength(32);
            entity.Property(x => x.Difficulty).HasMaxLength(32);
            entity.Property(x => x.OptionA).HasMaxLength(400);
            entity.Property(x => x.OptionB).HasMaxLength(400);
            entity.Property(x => x.OptionC).HasMaxLength(400);
            entity.Property(x => x.OptionD).HasMaxLength(400);
            entity.Property(x => x.CorrectAnswer).HasMaxLength(128);

            entity.HasOne(x => x.QuizSet)
                .WithMany(x => x.Questions)
                .HasForeignKey(x => x.QuizSetId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
