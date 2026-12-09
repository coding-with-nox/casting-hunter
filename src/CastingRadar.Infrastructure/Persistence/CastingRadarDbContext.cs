using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CastingRadar.Infrastructure.Persistence;

public class CastingRadarDbContext(DbContextOptions<CastingRadarDbContext> options) : DbContext(options)
{
    public DbSet<Bando> Bandi => Set<Bando>();
    public DbSet<DataSource> DataSources => Set<DataSource>();
    public DbSet<DataSourceRun> DataSourceRuns => Set<DataSourceRun>();
    public DbSet<CallRicorrente> CallRicorrenti => Set<CallRicorrente>();
    public DbSet<PageChangeEvent> PageChangeEvents => Set<PageChangeEvent>();
    public DbSet<BandoKeywordExclusion> BandoKeywordExclusions => Set<BandoKeywordExclusion>();
    public DbSet<TeatroContact> TeatroContacts => Set<TeatroContact>();
    public DbSet<CastingCall> CastingCalls => Set<CastingCall>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    // CRM "Distribuzione" (Fase 1)
    public DbSet<Production> Productions => Set<Production>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<CrmOrganization> CrmOrganizations => Set<CrmOrganization>();
    public DbSet<CrmContact> CrmContacts => Set<CrmContact>();
    public DbSet<OrganizationCampaign> OrganizationCampaigns => Set<OrganizationCampaign>();
    public DbSet<Opportunity> Opportunities => Set<Opportunity>();
    public DbSet<OpportunityContact> OpportunityContacts => Set<OpportunityContact>();
    public DbSet<OpportunityActivity> OpportunityActivities => Set<OpportunityActivity>();
    public DbSet<OpportunityStageChange> OpportunityStageChanges => Set<OpportunityStageChange>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Bando>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ContentHash).IsUnique();
            e.Property(x => x.ConfidenceScore).HasPrecision(5, 2);
            e.Property(x => x.Destinatario).HasConversion<string>();
            e.Property(x => x.VerificationStatus).HasConversion<string>();
            e.HasOne<DataSource>().WithMany().HasForeignKey(x => x.DataSourceId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.DataSourceId, x.ExternalId }).IsUnique().HasFilter("\"ExternalId\" IS NOT NULL");
        });

        ConfigureDataSources(modelBuilder);

        modelBuilder.Entity<BandoKeywordExclusion>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Word).IsUnique();
        });

        modelBuilder.Entity<TeatroContact>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TeatroName).IsUnique();
            e.HasIndex(x => x.Regione);
        });

        modelBuilder.Entity<CastingCall>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ContentHash).IsUnique();
            e.Property(x => x.Type).HasConversion<string>();
            e.Property(x => x.Region).HasConversion<string>();
        });

        ConfigureCrm(modelBuilder);
        UseUtcDates(modelBuilder);

        modelBuilder.Entity<UserProfile>(e =>
        {
            e.HasKey(x => x.Id);
            var typesComparer = new ValueComparer<CastingType[]>(
                (a, b) => a != null && b != null && a.SequenceEqual(b),
                v => v.Aggregate(0, (h, t) => HashCode.Combine(h, t.GetHashCode())),
                v => v.ToArray());

            var regionsComparer = new ValueComparer<SourceRegion[]>(
                (a, b) => a != null && b != null && a.SequenceEqual(b),
                v => v.Aggregate(0, (h, r) => HashCode.Combine(h, r.GetHashCode())),
                v => v.ToArray());

            e.Property(x => x.PreferredTypes)
                .HasConversion(
                    v => string.Join(',', v.Select(t => t.ToString())),
                    v => v.Split(',', StringSplitOptions.RemoveEmptyEntries)
                          .Select(Enum.Parse<CastingType>).ToArray(),
                    typesComparer);
            e.Property(x => x.PreferredRegions)
                .HasConversion(
                    v => string.Join(',', v.Select(r => r.ToString())),
                    v => v.Split(',', StringSplitOptions.RemoveEmptyEntries)
                          .Select(Enum.Parse<SourceRegion>).ToArray(),
                    regionsComparer);
        });
    }

    private static void ConfigureDataSources(ModelBuilder mb)
    {
        mb.Entity<DataSource>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ConnectorType).HasMaxLength(100).IsRequired();
            e.Property(x => x.LastRunError).HasMaxLength(DataSource.MaxErrorLength);
            e.Property(x => x.Kind).HasConversion<string>();
            e.Property(x => x.Region).HasConversion<string>();
            e.Property(x => x.ScheduleMode).HasConversion<string>();
            e.Property(x => x.RobotsPolicy).HasConversion<string>();
            e.Property(x => x.UserAgentPolicy).HasConversion<string>();
            e.Property(x => x.LastRunStatus).HasConversion<string>();
            e.Property(x => x.LastRunTrigger).HasConversion<string>();
            e.HasIndex(x => new { x.Kind, x.Name }).IsUnique();
            e.HasIndex(x => x.NextRunAt);
#pragma warning disable CS0618
            e.Ignore(x => x.Url);
            e.Ignore(x => x.LastScrapedAt);
            e.Ignore(x => x.ErrorCount);
#pragma warning restore CS0618
        });

        mb.Entity<DataSourceRun>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Trigger).HasConversion<string>();
            e.Property(x => x.Status).HasConversion<string>();
            e.HasOne<DataSource>().WithMany().HasForeignKey(x => x.DataSourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.DataSourceId, x.StartedAt });
        });

        mb.Entity<PageChangeEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<DataSource>().WithMany().HasForeignKey(x => x.DataSourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.DataSourceId, x.ReviewedAt });
        });

        mb.Entity<CallRicorrente>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired();
            e.Property(x => x.Recurrence).HasConversion<string>();
            e.Property(x => x.TargetProject).HasConversion<string>();
            e.Property(x => x.Reliability).HasConversion<string>();
            e.HasIndex(x => x.Name).IsUnique();
            e.HasOne<DataSource>().WithMany().HasForeignKey(x => x.DataSourceId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureCrm(ModelBuilder mb)
    {
        mb.Entity<Production>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Title).IsRequired();
            e.Property(x => x.Status).IsRequired();
            e.HasIndex(x => x.OwnerId);
        });

        mb.Entity<Campaign>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).IsRequired();
            e.Property(x => x.Status).IsRequired();
            e.HasOne<Production>().WithMany().HasForeignKey(x => x.ProductionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ProductionId);
            e.HasIndex(x => x.OwnerId);
        });

        mb.Entity<CrmOrganization>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).IsRequired();
            e.Property(x => x.Reliability).HasConversion<string>();
            var listComparer = new ValueComparer<List<string>>(
                (a, b) => a != null && b != null && a.SequenceEqual(b),
                v => v.Aggregate(0, (h, s) => HashCode.Combine(h, s.GetHashCode())),
                v => v.ToList());
            e.Property(x => x.Categories)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>(),
                    listComparer);
            e.HasIndex(x => x.CodiceFiscale).IsUnique().HasFilter("\"CodiceFiscale\" IS NOT NULL");
            e.HasIndex(x => x.Name);
            e.HasIndex(x => x.Region);
            e.HasIndex(x => x.TeatroContactName);
            e.HasIndex(x => x.OwnerId);
            e.HasMany(x => x.CampaignLinks).WithOne().HasForeignKey(l => l.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.CampaignLinks).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        mb.Entity<OrganizationCampaign>(e =>
        {
            e.HasKey(x => new { x.OrganizationId, x.CampaignId });
            e.HasOne<Campaign>().WithMany().HasForeignKey(x => x.CampaignId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<CrmContact>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<CrmOrganization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.OrganizationId);
            e.HasIndex(x => x.OwnerId);
        });

        mb.Entity<Opportunity>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Stage).HasConversion<string>();
            e.Property(x => x.Priority).HasConversion<string>();
            e.Property(x => x.ExpectedValue).HasPrecision(12, 2);
            e.Property(x => x.ExpectedCosts).HasPrecision(12, 2);
            e.Ignore(x => x.ExpectedMargin);
            e.HasOne<Campaign>().WithMany().HasForeignKey(x => x.CampaignId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CrmOrganization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CampaignId, x.Stage });
            e.HasIndex(x => x.OrganizationId);
            e.HasIndex(x => x.OwnerId);
            e.HasMany(x => x.StageChanges).WithOne().HasForeignKey(s => s.OpportunityId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Contacts).WithOne().HasForeignKey(c => c.OpportunityId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Activities).WithOne().HasForeignKey(a => a.OpportunityId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.StageChanges).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.Navigation(x => x.Contacts).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.Navigation(x => x.Activities).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        mb.Entity<OpportunityStageChange>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.FromStage).HasConversion<string>();
            e.Property(x => x.ToStage).HasConversion<string>();
            e.HasIndex(x => x.OpportunityId);
        });

        mb.Entity<OpportunityContact>(e =>
        {
            e.HasKey(x => new { x.OpportunityId, x.ContactId });
            e.HasOne<CrmContact>().WithMany().HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<OpportunityActivity>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasConversion<string>();
            e.Property(x => x.Status).HasConversion<string>();
            e.Property(x => x.Title).IsRequired();
            e.HasIndex(x => x.OpportunityId);
            e.HasIndex(x => x.DueAt);
            e.HasIndex(x => x.OwnerId);
        });
    }

    /// <summary>SQLite restituisce DateTime con Kind Unspecified: nelle tabelle CRM le date sono sempre UTC.</summary>
    private static void UseUtcDates(ModelBuilder mb)
    {
        var utc = new ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        var utcN = new ValueConverter<DateTime?, DateTime?>(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
        Type[] crm = [typeof(Production), typeof(Campaign), typeof(CrmOrganization), typeof(CrmContact),
            typeof(Opportunity), typeof(OpportunityActivity), typeof(OpportunityStageChange),
            typeof(DataSource), typeof(DataSourceRun), typeof(PageChangeEvent), typeof(CallRicorrente)];
        foreach (var et in mb.Model.GetEntityTypes().Where(t => crm.Contains(t.ClrType)))
            foreach (var p in et.GetProperties())
            {
                if (p.ClrType == typeof(DateTime)) p.SetValueConverter(utc);
                else if (p.ClrType == typeof(DateTime?)) p.SetValueConverter(utcN);
            }

        // Solo le nuove colonne di provenienza di Bando (le date storiche restano invariate).
        var bando = mb.Model.FindEntityType(typeof(Bando))!;
        bando.FindProperty(nameof(Bando.FetchedAt))!.SetValueConverter(utcN);
        bando.FindProperty(nameof(Bando.VerifiedAt))!.SetValueConverter(utcN);
    }
}
