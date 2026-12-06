using System;
using System.Collections.Generic;
using Emissions.Infrastructure.Persistence.Scaffolded.Entities;
using Microsoft.EntityFrameworkCore;

namespace Emissions.Infrastructure.Persistence.Scaffolded;

public partial class EmissionsDwContext : DbContext
{
    public EmissionsDwContext(DbContextOptions<EmissionsDwContext> options)
        : base(options)
    {
    }

    public virtual DbSet<AssessmentCase> AssessmentCase { get; set; }

    public virtual DbSet<AssessmentResult> AssessmentResult { get; set; }

    public virtual DbSet<CaseFact> CaseFact { get; set; }

    public virtual DbSet<ClusterProfile> ClusterProfile { get; set; }

    public virtual DbSet<DimActivity> DimActivity { get; set; }

    public virtual DbSet<DimDate> DimDate { get; set; }

    public virtual DbSet<DimEconomicActivity> DimEconomicActivity { get; set; }

    public virtual DbSet<DimFacility> DimFacility { get; set; }

    public virtual DbSet<DimMedium> DimMedium { get; set; }

    public virtual DbSet<DimMethod> DimMethod { get; set; }

    public virtual DbSet<DimPollutant> DimPollutant { get; set; }

    public virtual DbSet<DimSite> DimSite { get; set; }

    public virtual DbSet<FacilityCluster> FacilityCluster { get; set; }

    public virtual DbSet<FactDefinition> FactDefinition { get; set; }

    public virtual DbSet<FactPollutantReleases> FactPollutantReleases { get; set; }

    public virtual DbSet<InferenceRun> InferenceRun { get; set; }

    public virtual DbSet<KpiLevel> KpiLevel { get; set; }

    public virtual DbSet<PriorityLevel> PriorityLevel { get; set; }

    public virtual DbSet<Rule> Rule { get; set; }

    public virtual DbSet<RuleCondition> RuleCondition { get; set; }

    public virtual DbSet<RuleFiring> RuleFiring { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AssessmentCase>(entity =>
        {
            entity.HasKey(e => e.CaseId).HasName("PK__Assessme__D062FC0525B87D04");

            entity.ToTable("Assessment_Case", "es");

            entity.HasIndex(e => new { e.FacilitySk, e.PollutantSk, e.Year }, "UQ_Assessment_Case").IsUnique();

            entity.Property(e => e.CaseId).HasColumnName("Case_ID");
            entity.Property(e => e.AccidentalKg).HasColumnName("Accidental_KG");
            entity.Property(e => e.ActivityCode).HasMaxLength(50);
            entity.Property(e => e.ActivitySk).HasColumnName("Activity_SK");
            entity.Property(e => e.Baseline3YKg).HasColumnName("Baseline3Y_KG");
            entity.Property(e => e.ClusterCode).HasMaxLength(10);
            entity.Property(e => e.CountryCode).HasMaxLength(10);
            entity.Property(e => e.FacilitySk).HasColumnName("Facility_SK");
            entity.Property(e => e.GroupBand).HasMaxLength(10);
            entity.Property(e => e.HistoryBand).HasMaxLength(10);
            entity.Property(e => e.MethodType).HasMaxLength(10);
            entity.Property(e => e.PollutantCode).HasMaxLength(50);
            entity.Property(e => e.PollutantSk).HasColumnName("Pollutant_SK");
            entity.Property(e => e.ReleaseKg).HasColumnName("Release_KG");
            entity.Property(e => e.RunId).HasColumnName("Run_ID");
            entity.Property(e => e.SectorCode).HasMaxLength(10);
            entity.Property(e => e.SizeClass).HasMaxLength(5);
        });

        modelBuilder.Entity<AssessmentResult>(entity =>
        {
            entity.HasKey(e => e.CaseId).HasName("PK__Assessme__D062FC0589B8EEA6");

            entity.ToTable("Assessment_Result", "es");

            entity.Property(e => e.CaseId)
                .ValueGeneratedNever()
                .HasColumnName("Case_ID");
            entity.Property(e => e.BaseRuleId).HasColumnName("BaseRule_ID");
            entity.Property(e => e.ExplanationUa).HasColumnName("Explanation_UA");
            entity.Property(e => e.ForecastClass).HasMaxLength(20);
            entity.Property(e => e.RecommendationUa).HasColumnName("Recommendation_UA");
            entity.Property(e => e.RulesFired).HasMaxLength(200);
        });

        modelBuilder.Entity<CaseFact>(entity =>
        {
            entity.HasKey(e => new { e.CaseId, e.FactCode });

            entity.ToTable("Case_Fact", "es");

            entity.HasIndex(e => new { e.FactCode, e.FactValue }, "IX_Case_Fact_Code");

            entity.Property(e => e.CaseId).HasColumnName("Case_ID");
            entity.Property(e => e.FactCode).HasMaxLength(50);
            entity.Property(e => e.FactValue).HasMaxLength(400);
        });

        modelBuilder.Entity<ClusterProfile>(entity =>
        {
            entity.HasKey(e => e.ClusterCode).HasName("PK__ClusterP__51F970290D9D1435");

            entity.ToTable("ClusterProfile", "dm");

            entity.Property(e => e.ClusterCode).HasMaxLength(10);
            entity.Property(e => e.AutoLabel).HasMaxLength(400);
            entity.Property(e => e.ClusterNameUa)
                .HasMaxLength(200)
                .HasColumnName("ClusterName_UA");
            entity.Property(e => e.TopSectors).HasMaxLength(400);
        });

        modelBuilder.Entity<DimActivity>(entity =>
        {
            entity.HasKey(e => e.ActivitySk).HasName("PK__Dim_Acti__393FE4948A7A1BDA");

            entity.ToTable("Dim_Activity");

            entity.HasIndex(e => new { e.ClassificationScheme, e.ActivityCode }, "UQ_Dim_Activity").IsUnique();

            entity.Property(e => e.ActivitySk).HasColumnName("Activity_SK");
            entity.Property(e => e.ActivityCode).HasMaxLength(50);
            entity.Property(e => e.ClassificationScheme).HasMaxLength(50);
            entity.Property(e => e.SectorCode).HasMaxLength(10);
            entity.Property(e => e.SectorName).HasMaxLength(255);
        });

        modelBuilder.Entity<DimDate>(entity =>
        {
            entity.HasKey(e => e.DateSk).HasName("PK__Dim_Date__1F9B217D260D00A7");

            entity.ToTable("Dim_Date");

            entity.Property(e => e.DateSk)
                .ValueGeneratedNever()
                .HasColumnName("Date_SK");
        });

        modelBuilder.Entity<DimEconomicActivity>(entity =>
        {
            entity.HasKey(e => e.EconomicActivitySk).HasName("PK__Dim_Econ__D909AFB4535B8DEA");

            entity.ToTable("Dim_EconomicActivity");

            entity.HasIndex(e => new { e.ClassificationScheme, e.EconomicActivityCode }, "UQ_Dim_EconomicActivity").IsUnique();

            entity.Property(e => e.EconomicActivitySk).HasColumnName("EconomicActivity_SK");
            entity.Property(e => e.ClassificationScheme).HasMaxLength(50);
            entity.Property(e => e.EconomicActivityCode).HasMaxLength(255);
        });

        modelBuilder.Entity<DimFacility>(entity =>
        {
            entity.HasKey(e => e.FacilitySk).HasName("PK__Dim_Faci__CEAA73182A49F04E");

            entity.ToTable("Dim_Facility");

            entity.HasIndex(e => e.FacilityInspireId, "UQ_Dim_Facility_ID").IsUnique();

            entity.Property(e => e.FacilitySk).HasColumnName("Facility_SK");
            entity.Property(e => e.ActivitySk).HasColumnName("Activity_SK");
            entity.Property(e => e.City).HasMaxLength(100);
            entity.Property(e => e.EconomicActivitySk).HasColumnName("EconomicActivity_SK");
            entity.Property(e => e.FacilityInspireId)
                .HasMaxLength(255)
                .HasColumnName("Facility_INSPIRE_ID");
            entity.Property(e => e.SiteSk).HasColumnName("Site_SK");
            entity.Property(e => e.StreetName).HasMaxLength(255);

            entity.HasOne(d => d.ActivitySkNavigation).WithMany(p => p.DimFacility)
                .HasForeignKey(d => d.ActivitySk)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Dim_Facil__Activ__5772F790");

            entity.HasOne(d => d.EconomicActivitySkNavigation).WithMany(p => p.DimFacility)
                .HasForeignKey(d => d.EconomicActivitySk)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Dim_Facil__Econo__58671BC9");

            entity.HasOne(d => d.SiteSkNavigation).WithMany(p => p.DimFacility)
                .HasForeignKey(d => d.SiteSk)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Dim_Facil__Site___567ED357");
        });

        modelBuilder.Entity<DimMedium>(entity =>
        {
            entity.HasKey(e => e.MediumSk).HasName("PK__Dim_Medi__550097426228C3B3");

            entity.ToTable("Dim_Medium");

            entity.HasIndex(e => e.MediumName, "UQ_Dim_Medium_Name").IsUnique();

            entity.Property(e => e.MediumSk).HasColumnName("Medium_SK");
            entity.Property(e => e.FlowType).HasMaxLength(20);
            entity.Property(e => e.MediumName).HasMaxLength(50);
        });

        modelBuilder.Entity<DimMethod>(entity =>
        {
            entity.HasKey(e => e.MethodSk).HasName("PK__Dim_Meth__FB48E093C52BFDA7");

            entity.ToTable("Dim_Method");

            entity.HasIndex(e => new { e.MethodTypeCode, e.MethodCode }, "UQ_Dim_Method").IsUnique();

            entity.Property(e => e.MethodSk).HasColumnName("Method_SK");
            entity.Property(e => e.MethodCode).HasMaxLength(50);
            entity.Property(e => e.MethodTypeCode).HasMaxLength(50);
            entity.Property(e => e.MethodTypeName).HasMaxLength(255);
        });

        modelBuilder.Entity<DimPollutant>(entity =>
        {
            entity.HasKey(e => e.PollutantSk).HasName("PK__Dim_Poll__686B7D3771B99B85");

            entity.ToTable("Dim_Pollutant");

            entity.HasIndex(e => e.PollutantCode, "UQ_Dim_Pollutant_Code").IsUnique();

            entity.Property(e => e.PollutantSk).HasColumnName("Pollutant_SK");
            entity.Property(e => e.PollutantCode).HasMaxLength(50);
            entity.Property(e => e.PollutantName).HasMaxLength(255);
        });

        modelBuilder.Entity<DimSite>(entity =>
        {
            entity.HasKey(e => e.SiteSk).HasName("PK__Dim_Site__E422520F3A1087E9");

            entity.ToTable("Dim_Site");

            entity.HasIndex(e => e.SiteInspireId, "UQ_Dim_Site_ID").IsUnique();

            entity.Property(e => e.SiteSk).HasColumnName("Site_SK");
            entity.Property(e => e.CoordinatesLat).HasColumnName("Coordinates_Lat");
            entity.Property(e => e.CoordinatesLon).HasColumnName("Coordinates_Lon");
            entity.Property(e => e.CountryCode).HasMaxLength(10);
            entity.Property(e => e.SiteInspireId)
                .HasMaxLength(255)
                .HasColumnName("Site_INSPIRE_ID");
        });

        modelBuilder.Entity<FacilityCluster>(entity =>
        {
            entity.HasKey(e => e.FacilitySk).HasName("PK__Facility__CEAA7318E46208E4");

            entity.ToTable("FacilityCluster", "dm");

            entity.Property(e => e.FacilitySk)
                .ValueGeneratedNever()
                .HasColumnName("Facility_SK");
            entity.Property(e => e.ClusterCode).HasMaxLength(10);
        });

        modelBuilder.Entity<FactDefinition>(entity =>
        {
            entity.HasKey(e => e.FactCode).HasName("PK__Fact_Def__2CCC5040A9E4E7EC");

            entity.ToTable("Fact_Definition", "es");

            entity.Property(e => e.FactCode).HasMaxLength(50);
            entity.Property(e => e.DescriptionUa)
                .HasMaxLength(1000)
                .HasColumnName("Description_UA");
            entity.Property(e => e.FactNameUa)
                .HasMaxLength(200)
                .HasColumnName("FactName_UA");
            entity.Property(e => e.FactType).HasMaxLength(20);
        });

        modelBuilder.Entity<FactPollutantReleases>(entity =>
        {
            entity.HasKey(e => new { e.FacilitySk, e.DateSk, e.PollutantSk, e.MediumSk, e.MethodSk });

            entity.ToTable("Fact_Pollutant_Releases");

            entity.Property(e => e.FacilitySk).HasColumnName("Facility_SK");
            entity.Property(e => e.DateSk).HasColumnName("Date_SK");
            entity.Property(e => e.PollutantSk).HasColumnName("Pollutant_SK");
            entity.Property(e => e.MediumSk).HasColumnName("Medium_SK");
            entity.Property(e => e.MethodSk).HasColumnName("Method_SK");
            entity.Property(e => e.AccidentalQuantityKg).HasColumnName("AccidentalQuantity_KG");
            entity.Property(e => e.QuantityKg).HasColumnName("Quantity_KG");

            entity.HasOne(d => d.DateSkNavigation).WithMany(p => p.FactPollutantReleases)
                .HasForeignKey(d => d.DateSk)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Fact_Poll__Date___5C37ACAD");

            entity.HasOne(d => d.FacilitySkNavigation).WithMany(p => p.FactPollutantReleases)
                .HasForeignKey(d => d.FacilitySk)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Fact_Poll__Facil__5B438874");

            entity.HasOne(d => d.MediumSkNavigation).WithMany(p => p.FactPollutantReleases)
                .HasForeignKey(d => d.MediumSk)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Fact_Poll__Mediu__5E1FF51F");

            entity.HasOne(d => d.MethodSkNavigation).WithMany(p => p.FactPollutantReleases)
                .HasForeignKey(d => d.MethodSk)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Fact_Poll__Metho__5F141958");

            entity.HasOne(d => d.PollutantSkNavigation).WithMany(p => p.FactPollutantReleases)
                .HasForeignKey(d => d.PollutantSk)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Fact_Poll__Pollu__5D2BD0E6");
        });

        modelBuilder.Entity<InferenceRun>(entity =>
        {
            entity.HasKey(e => e.RunId).HasName("PK__Inferenc__E25F2895EB6CAACB");

            entity.ToTable("Inference_Run", "es");

            entity.Property(e => e.RunId).HasColumnName("Run_ID");
            entity.Property(e => e.FinishedAt).HasPrecision(0);
            entity.Property(e => e.StartedAt).HasPrecision(0);
        });

        modelBuilder.Entity<KpiLevel>(entity =>
        {
            entity.HasKey(e => e.KpiLevelId).HasName("PK__KPI_Leve__F6190F64CCDEEC3E");

            entity.ToTable("KPI_Level", "es");

            entity.HasIndex(e => new { e.FactCode, e.LevelCode }, "UQ_KPI_Level").IsUnique();

            entity.Property(e => e.KpiLevelId).HasColumnName("KPI_Level_ID");
            entity.Property(e => e.FactCode).HasMaxLength(50);
            entity.Property(e => e.JustificationUa)
                .HasMaxLength(1000)
                .HasColumnName("Justification_UA");
            entity.Property(e => e.LevelCode).HasMaxLength(30);
            entity.Property(e => e.LevelNameUa)
                .HasMaxLength(100)
                .HasColumnName("LevelName_UA");
            entity.Property(e => e.MaxInclusive).HasColumnType("decimal(18, 6)");
            entity.Property(e => e.MinExclusive).HasColumnType("decimal(18, 6)");
            entity.Property(e => e.SourceFactCode).HasMaxLength(50);

            entity.HasOne(d => d.FactCodeNavigation).WithMany(p => p.KpiLevelFactCodeNavigation)
                .HasForeignKey(d => d.FactCode)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__KPI_Level__FactC__23893F36");

            entity.HasOne(d => d.SourceFactCodeNavigation).WithMany(p => p.KpiLevelSourceFactCodeNavigation)
                .HasForeignKey(d => d.SourceFactCode)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__KPI_Level__Sourc__247D636F");
        });

        modelBuilder.Entity<PriorityLevel>(entity =>
        {
            entity.HasKey(e => e.PriorityRank).HasName("PK__Priority__5E47E87ABE4BEE03");

            entity.ToTable("Priority_Level", "es");

            entity.HasIndex(e => e.PriorityCode, "UQ__Priority__3E2A44742387D68F").IsUnique();

            entity.Property(e => e.PriorityRank).ValueGeneratedNever();
            entity.Property(e => e.Color).HasMaxLength(10);
            entity.Property(e => e.PriorityCode).HasMaxLength(20);
            entity.Property(e => e.PriorityNameUa)
                .HasMaxLength(100)
                .HasColumnName("PriorityName_UA");
        });

        modelBuilder.Entity<Rule>(entity =>
        {
            entity.HasKey(e => e.RuleId).HasName("PK__Rule__70B7097ED57375D6");

            entity.ToTable("Rule", "es");

            entity.HasIndex(e => e.RuleCode, "UQ__Rule__D618C1EEF1899D34").IsUnique();

            entity.Property(e => e.RuleId).HasColumnName("Rule_ID");
            entity.Property(e => e.Category)
                .HasMaxLength(20)
                .HasDefaultValue("PRIORITY");
            entity.Property(e => e.Confidence)
                .HasDefaultValue(1.0m)
                .HasColumnType("decimal(5, 4)");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysdatetime())");
            entity.Property(e => e.DescriptionUa)
                .HasMaxLength(500)
                .HasColumnName("Description_UA");
            entity.Property(e => e.ExplanationUa)
                .HasMaxLength(1000)
                .HasColumnName("Explanation_UA");
            entity.Property(e => e.ForecastClass).HasMaxLength(20);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.KnowledgeSource).HasMaxLength(20);
            entity.Property(e => e.RecommendationUa)
                .HasMaxLength(1000)
                .HasColumnName("Recommendation_UA");
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.RuleCode).HasMaxLength(20);
            entity.Property(e => e.RuleType).HasMaxLength(20);
            entity.Property(e => e.SourceReference).HasMaxLength(500);

            entity.HasOne(d => d.PriorityRankNavigation).WithMany(p => p.Rule)
                .HasForeignKey(d => d.PriorityRank)
                .HasConstraintName("FK__Rule__PriorityRa__2B2A60FE");
        });

        modelBuilder.Entity<RuleCondition>(entity =>
        {
            entity.HasKey(e => new { e.RuleId, e.ConditionNo });

            entity.ToTable("Rule_Condition", "es");

            entity.Property(e => e.RuleId).HasColumnName("Rule_ID");
            entity.Property(e => e.FactCode).HasMaxLength(50);
            entity.Property(e => e.Operator).HasMaxLength(5);
            entity.Property(e => e.Value).HasMaxLength(400);

            entity.HasOne(d => d.FactCodeNavigation).WithMany(p => p.RuleCondition)
                .HasForeignKey(d => d.FactCode)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Rule_Cond__FactC__33BFA6FF");

            entity.HasOne(d => d.Rule).WithMany(p => p.RuleCondition)
                .HasForeignKey(d => d.RuleId)
                .HasConstraintName("FK__Rule_Cond__Rule___32CB82C6");
        });

        modelBuilder.Entity<RuleFiring>(entity =>
        {
            entity.HasKey(e => new { e.CaseId, e.RuleId });

            entity.ToTable("Rule_Firing", "es");

            entity.Property(e => e.CaseId).HasColumnName("Case_ID");
            entity.Property(e => e.RuleId).HasColumnName("Rule_ID");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
