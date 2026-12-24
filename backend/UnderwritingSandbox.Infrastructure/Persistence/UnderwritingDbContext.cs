using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Domain.PostBind;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Infrastructure.Audit;
using UnderwritingSandbox.Infrastructure.Messaging;
using UnderwritingSandbox.Infrastructure.PostBind;
using UnderwritingSandbox.Infrastructure.Quotes;

namespace UnderwritingSandbox.Infrastructure.Persistence;

public sealed class UnderwritingDbContext : DbContext
{
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<BindRequest> BindRequests => Set<BindRequest>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<PostBindTask> PostBindTasks => Set<PostBindTask>();
    public DbSet<PostBindReminder> PostBindReminders => Set<PostBindReminder>();
    public DbSet<PostBindTaskDocument> PostBindTaskDocuments => Set<PostBindTaskDocument>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<BindOutboxMessage> OutboxMessages => Set<BindOutboxMessage>();
    public DbSet<UnderwritingOutboxMessage> UnderwritingOutboxMessages => Set<UnderwritingOutboxMessage>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<AuthorityReferral> AuthorityReferrals => Set<AuthorityReferral>();
    public DbSet<Broker> Brokers => Set<Broker>();
    public DbSet<Insured> Insureds => Set<Insured>();
    public DbSet<BrokerRegionApproval> BrokerRegionApprovals => Set<BrokerRegionApproval>();

    public UnderwritingDbContext(DbContextOptions<UnderwritingDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<BrokerRegionApproval>(entity =>
        {
            entity.ToTable("BrokerRegionApprovals");
            entity.HasKey(approval => new { approval.BrokerId, approval.Region });
            entity.Property(approval => approval.Region).IsRequired();
            entity.Property(approval => approval.IsApproved).IsRequired();
            entity.HasOne(approval => approval.Broker).WithMany()
                .HasForeignKey(approval => approval.BrokerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Submission>(entity =>
        {
            entity.ToTable("Submissions");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).ValueGeneratedOnAdd();
            entity.Property(s => s.ClassOfBusiness).IsRequired();
            entity.Property(s => s.Status).IsRequired();
            entity.Property(s => s.Version).HasDefaultValue(1).IsConcurrencyToken();
            entity.Property(s => s.Limit).HasPrecision(18, 2);
            entity.HasOne(s => s.Broker).WithMany().HasForeignKey(s => s.BrokerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(s => s.Insured).WithMany().HasForeignKey(s => s.InsuredId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(s => s.RiskLocations).WithOne().HasForeignKey(location => location.SubmissionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(s => s.RiskLocations).HasField("_riskLocations")
                .UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.HasMany(s => s.AdditionalParties).WithOne().HasForeignKey(party => party.SubmissionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(s => s.AdditionalParties).HasField("_additionalParties")
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });
        modelBuilder.Entity<Quote>(entity =>
        {
            entity.ToTable("Quotes");
            entity.HasKey(quote => quote.Id);
            entity.Property(quote => quote.Id).ValueGeneratedOnAdd();
            entity.Property(quote => quote.TechnicalPrice).HasPrecision(18, 2);
            entity.Property(quote => quote.BenchmarkPrice).HasPrecision(18, 2);
            entity.Property(quote => quote.ExpiringPremium).HasPrecision(18, 2);
            entity.Property(quote => quote.RateChangePercent).HasPrecision(22, 2);
            entity.Property(quote => quote.RateChangeOverridePercent).HasPrecision(22, 2).IsConcurrencyToken();
            entity.Property(quote => quote.RateChangeOverrideComment)
                .HasMaxLength(Quote.RateChangeOverrideCommentMaxLength).IsConcurrencyToken();
            entity.Ignore(quote => quote.EffectiveRateChangePercent);
            entity.HasOne<Submission>().WithMany().HasForeignKey(quote => quote.SubmissionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(quote => quote.Options).WithOne().HasForeignKey(option => option.QuoteId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(quote => quote.Options).HasField("_options")
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<QuoteOption>(entity =>
        {
            entity.ToTable("QuoteOptions");
            entity.HasKey(option => option.Id);
            entity.Property(option => option.Id).ValueGeneratedOnAdd();
            entity.Property(option => option.Premium).HasPrecision(18, 2);
            entity.Property(option => option.Limit).HasPrecision(18, 2);
            entity.Property(option => option.Deductible).HasPrecision(18, 2);
        });

        modelBuilder.Entity<BindRequest>(entity =>
        {
            entity.ToTable("BindRequests");
            entity.HasKey(request => request.Id);
            entity.Property(request => request.Id).ValueGeneratedOnAdd();
            entity.Property(request => request.Status).HasConversion<string>().IsConcurrencyToken();
            entity.HasOne<QuoteOption>().WithMany().HasForeignKey(request => request.QuoteOptionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Policy>(entity =>
        {
            entity.ToTable("Policies");
            entity.HasKey(policy => policy.Id);
            entity.Property(policy => policy.Id).ValueGeneratedOnAdd();
            entity.Property(policy => policy.FileClosedAt).HasField("_fileClosedAt");
            entity.HasOne<BindRequest>().WithOne().HasForeignKey<Policy>(policy => policy.BindRequestId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PostBindTask>(entity =>
        {
            entity.ToTable("PostBindTasks");
            entity.HasKey(task => task.Id);
            entity.Property(task => task.Id).ValueGeneratedOnAdd();
            entity.Property(task => task.Type).HasConversion<string>();
            entity.Property(task => task.CompletedAt).HasField("_completedAt");
            entity.Property(task => task.Rationale).HasField("_rationale");
            entity.Property(task => task.DocumentFileName).HasField("_documentFileName");
            entity.HasOne<Policy>().WithMany().HasForeignKey(task => task.PolicyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(task => new { task.PolicyId, task.Type }).IsUnique();
            entity.HasIndex(task => new { task.DueAt, task.Id })
                .HasFilter("\"CompletedAt\" IS NULL");
        });

        modelBuilder.Entity<PostBindReminder>(entity =>
        {
            entity.ToTable("PostBindReminders", table => table.HasCheckConstraint(
                "CK_PostBindReminders_ReminderDay",
                $"\"ReminderDay\" IN ({PostBindReminder.FirstReminderDay}, {PostBindReminder.DueDateReminderDay})"));
            entity.HasKey(reminder => reminder.Id);
            entity.Property(reminder => reminder.Id).ValueGeneratedOnAdd();
            entity.HasOne<PostBindTask>().WithMany().HasForeignKey(reminder => reminder.PostBindTaskId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(reminder => new { reminder.PostBindTaskId, reminder.ReminderDay }).IsUnique();
        });

        modelBuilder.Entity<PostBindTaskDocument>(entity =>
        {
            entity.ToTable("PostBindTaskDocuments");
            entity.HasKey(document => document.TaskId);
            entity.Property(document => document.TaskId).ValueGeneratedNever();
            entity.Property(document => document.Content).HasColumnType("bytea").IsRequired();
            entity.HasOne<PostBindTask>().WithOne()
                .HasForeignKey<PostBindTaskDocument>(document => document.TaskId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InboxMessage>(entity =>
        {
            entity.ToTable("InboxMessages");
            entity.HasKey(message => message.MessageId);
            entity.Property(message => message.MessageId).HasMaxLength(InboxMessage.MaxMessageIdLength);
            entity.HasOne<BindRequest>().WithMany().HasForeignKey(message => message.BindRequestId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BindOutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages");
            entity.HasKey(message => message.MessageId);
            entity.Property(message => message.MessageId).HasMaxLength(BindOutboxMessage.MaxMessageIdLength);
            entity.Property(message => message.Payload).HasColumnType("jsonb");
            entity.HasOne<BindRequest>().WithOne().HasForeignKey<BindOutboxMessage>(message => message.BindRequestId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(message => new { message.CreatedAt, message.MessageId })
                .HasFilter("\"PublishedAt\" IS NULL");
        });

        modelBuilder.Entity<UnderwritingOutboxMessage>(entity =>
        {
            entity.ToTable("UnderwritingOutboxMessages");
            entity.HasKey(message => message.Id);
            entity.Property(message => message.Id).ValueGeneratedOnAdd();
            entity.Property(message => message.PartitionKey).HasMaxLength(11);
            entity.Property(message => message.Payload).HasColumnType("jsonb");
            entity.HasIndex(message => message.EventId).IsUnique();
            entity.HasIndex(message => message.Id).HasFilter("\"PublishedAt\" IS NULL");
        });

        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.ToTable("AuditEntries");
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Id).ValueGeneratedOnAdd();
            entity.Property(entry => entry.Payload).HasColumnType("jsonb");
            entity.HasIndex(entry => entry.EventId).IsUnique();
            entity.HasIndex(entry => new { entry.SubmissionId, entry.OccurredAt, entry.Id });
        });

        modelBuilder.Entity<AuthorityReferral>(entity =>
        {
            entity.ToTable("AuthorityReferrals");
            entity.HasKey(referral => referral.Id);
            entity.Property(referral => referral.RequestedLimit).HasPrecision(18, 2);
            entity.Property(referral => referral.ApprovedLimit).HasPrecision(18, 2);
            entity.Property(referral => referral.ApprovedAt).IsConcurrencyToken();
            entity.HasOne<QuoteOption>().WithMany().HasForeignKey(referral => referral.QuoteOptionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(referral => new { referral.QuoteOptionId, referral.UnderwriterId })
                .IsUnique().HasFilter("\"ApprovedAt\" IS NULL").HasDatabaseName(EfAuthorityReferralStore.PendingIndex);
        });

        modelBuilder.Entity<SanctionsFalsePositive>(entity =>
        {
            entity.ToTable("SanctionsFalsePositives");
            entity.HasKey(review => new { review.SubmissionId, review.PartyKind, review.PartyId, review.EntryId });
            entity.Property(review => review.Reason).HasMaxLength(SanctionsFalsePositive.MaxReasonLength);
            entity.HasOne<Submission>().WithMany().HasForeignKey(review => review.SubmissionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SanctionsAttestation>(entity =>
        {
            entity.ToTable("SanctionsAttestations");
            entity.HasKey(attestation => new { attestation.SubmissionId, attestation.Snapshot });
            entity.Property(attestation => attestation.Snapshot).HasMaxLength(SanctionsAttestation.SnapshotLength);
            entity.Property(attestation => attestation.AttestedAt);
            entity.HasOne<Submission>().WithMany().HasForeignKey(attestation => attestation.SubmissionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AdditionalParty>(entity =>
        {
            entity.ToTable("AdditionalParties");
            entity.HasKey(party => party.Id);
            entity.Property(party => party.Id).ValueGeneratedOnAdd();
            entity.Property(party => party.Name).IsRequired();
        });
        modelBuilder.Entity<RiskLocation>(entity =>
        {
            entity.ToTable("RiskLocations");
            entity.HasKey(location => location.Id);
            entity.Property(location => location.Id).ValueGeneratedOnAdd();
            entity.Property(location => location.Name).IsRequired();
            entity.Property(location => location.CountryCode).HasMaxLength(2).IsRequired();
        });

        modelBuilder.Entity<Broker>(entity =>
        {
            entity.ToTable("Brokers");
            entity.HasKey(broker => broker.Id);
            entity.Property(broker => broker.Id).ValueGeneratedOnAdd();
            entity.Property(broker => broker.Name).IsRequired();
        });

        modelBuilder.Entity<Insured>(entity =>
        {
            entity.ToTable("Insureds");
            entity.HasKey(insured => insured.Id);
            entity.Property(insured => insured.Id).ValueGeneratedOnAdd();
            entity.Property(insured => insured.Name).IsRequired();
            entity.Property(insured => insured.VerificationStatus).HasConversion<string>();
        });
    }
}
