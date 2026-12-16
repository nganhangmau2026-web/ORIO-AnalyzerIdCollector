using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ORIO.Core.Domain.Entities;

namespace ORIO.Persistence.Configurations;

public sealed class DeviceConfigurationMap : IEntityTypeConfiguration<DeviceConfiguration>
{
    public void Configure(EntityTypeBuilder<DeviceConfiguration> builder)
    {
        builder.ToTable("Devices");
        builder.HasKey(x => x.DeviceId);

        builder.Property(x => x.DeviceCode).IsRequired().HasMaxLength(64);
        builder.Property(x => x.DeviceName).IsRequired().HasMaxLength(160);
        builder.Property(x => x.Manufacturer).HasMaxLength(120);
        builder.Property(x => x.Model).HasMaxLength(120);
        builder.Property(x => x.PortName).HasMaxLength(64);
        builder.Property(x => x.HardwareSignature).HasMaxLength(256);
        builder.Property(x => x.Parity).IsRequired().HasMaxLength(32);
        builder.Property(x => x.StopBits).IsRequired().HasMaxLength(32);
        builder.Property(x => x.Handshake).IsRequired().HasMaxLength(32);
        builder.Property(x => x.EncodingName).IsRequired().HasMaxLength(32);
        builder.Property(x => x.TcpHost).HasMaxLength(128);

        builder.HasIndex(x => x.DeviceCode).IsUnique();
        builder.HasIndex(x => x.IsEnabled);

        builder.HasOne<ParserProfile>()
            .WithMany()
            .HasForeignKey(x => x.ParserProfileId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ParserProfileMap : IEntityTypeConfiguration<ParserProfile>
{
    public void Configure(EntityTypeBuilder<ParserProfile> builder)
    {
        builder.ToTable("ParserProfiles");
        builder.HasKey(x => x.ProfileId);

        builder.Property(x => x.ProfileName).IsRequired().HasMaxLength(160);
        builder.Property(x => x.ParserKey).IsRequired().HasMaxLength(64);
        builder.Property(x => x.FrameConfigJson).IsRequired();
        builder.Property(x => x.ExtractionRulesJson).IsRequired();
        builder.Property(x => x.AllowedCharactersPattern).HasMaxLength(256);

        builder.HasIndex(x => x.ProfileName).IsUnique();
    }
}

public sealed class CapturedIdEventMap : IEntityTypeConfiguration<CapturedIdEvent>
{
    public void Configure(EntityTypeBuilder<CapturedIdEvent> builder)
    {
        builder.ToTable("CapturedIdEvents");
        builder.HasKey(x => x.EventId);
        builder.Property(x => x.EventId).ValueGeneratedOnAdd();

        builder.Property(x => x.DeviceCode).IsRequired().HasMaxLength(64);
        builder.Property(x => x.DeviceName).IsRequired().HasMaxLength(160);
        builder.Property(x => x.IdentifierValue).IsRequired().HasMaxLength(128).HasColumnType("TEXT");
        builder.Property(x => x.SourceConnection).IsRequired().HasMaxLength(128);
        builder.Property(x => x.MessageHash).IsRequired().HasMaxLength(64);

        builder.HasIndex(x => new { x.ReceivedAtUtc, x.DeviceId });
        builder.HasIndex(x => new { x.DeviceId, x.IdentifierValue, x.IdentifierType, x.ReceivedAtUtc });

        builder.HasOne<DeviceConfiguration>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DeviceConnectionLogMap : IEntityTypeConfiguration<DeviceConnectionLog>
{
    public void Configure(EntityTypeBuilder<DeviceConnectionLog> builder)
    {
        builder.ToTable("DeviceConnectionLogs");
        builder.HasKey(x => x.LogId);
        builder.Property(x => x.LogId).ValueGeneratedOnAdd();

        builder.Property(x => x.DeviceCode).IsRequired().HasMaxLength(64);
        builder.Property(x => x.ErrorCode).HasMaxLength(64);
        builder.Property(x => x.Details).IsRequired().HasMaxLength(512);

        builder.HasIndex(x => new { x.DeviceId, x.OccurredAtUtc });
    }
}

public sealed class AuditLogEntryMap : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.AuditId);
        builder.Property(x => x.AuditId).ValueGeneratedOnAdd();

        builder.Property(x => x.ActorName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.ActionType).IsRequired().HasMaxLength(64);
        builder.Property(x => x.TargetEntity).IsRequired().HasMaxLength(128);
        builder.Property(x => x.ChangeSummaryJson).IsRequired();

        builder.HasIndex(x => x.OccurredAtUtc);
    }
}

public sealed class ApplicationSettingMap : IEntityTypeConfiguration<ApplicationSetting>
{
    public void Configure(EntityTypeBuilder<ApplicationSetting> builder)
    {
        builder.ToTable("ApplicationSettings");
        builder.HasKey(x => x.Key);

        builder.Property(x => x.Key).IsRequired().HasMaxLength(128);
        builder.Property(x => x.ValueJson).IsRequired();
    }
}
