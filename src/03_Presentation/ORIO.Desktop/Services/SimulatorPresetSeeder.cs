using Microsoft.Extensions.DependencyInjection;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Protocols.Parsers;

namespace ORIO.Desktop.Services;

/// <summary>
/// Hỗ trợ tạo nhanh 3 cấu hình thiết bị kết nối tới ORIO.Simulator (127.0.0.1:9101-9103)
/// phục vụ kiểm thử toàn trình. Tuyệt đối không tạo dữ liệu ID giả trên Dashboard.
/// </summary>
public sealed class SimulatorPresetSeeder
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;

    public SimulatorPresetSeeder(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<int> SeedSimulatorPresetsAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IDeviceRepository deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
        IParserProfileRepository profileRepo = scope.ServiceProvider.GetRequiredService<IParserProfileRepository>();
        IAuditLogRepository auditRepo = scope.ServiceProvider.GetRequiredService<IAuditLogRepository>();
        IUnitOfWork uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        DateTimeOffset now = _timeProvider.GetUtcNow();
        IReadOnlyList<ParserProfile> existingProfiles = await profileRepo.GetAllAsync(cancellationToken).ConfigureAwait(false);

        ParserProfile astmProfile = existingProfiles.FirstOrDefault(p => p.ProfileName == "SIM - ASTM E1394 (STX/ETX)")
            ?? new ParserProfile
            {
                ProfileName = "SIM - ASTM E1394 (STX/ETX)",
                ParserKey = AstmE1394Parser.Key,
                FramingMode = FramingMode.StxEtx,
                FrameConfigJson = "{\"MaxBufferBytes\":65536}",
                ExtractionRulesJson = "{\"FieldDelimiter\":\"|\",\"ComponentDelimiter\":\"^\",\"PatientIdFieldIndex\":3,\"OrderSampleIdFieldIndex\":2}",
                MinIdLength = 4,
                MaxIdLength = 24,
                AllowedCharactersPattern = "^[A-Za-z0-9\\-_]+$",
                IsVerifiedForProduction = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

        ParserProfile hl7Profile = existingProfiles.FirstOrDefault(p => p.ProfileName == "SIM - HL7 v2.x (CRLF)")
            ?? new ParserProfile
            {
                ProfileName = "SIM - HL7 v2.x (CRLF)",
                ParserKey = Hl7V2Parser.Key,
                FramingMode = FramingMode.CrLf,
                FrameConfigJson = "{\"MaxBufferBytes\":65536}",
                ExtractionRulesJson = "{\"FieldDelimiter\":\"|\",\"ComponentDelimiter\":\"^\",\"PidPatientFieldIndex\":3,\"ObrSampleFieldIndex\":3}",
                MinIdLength = 4,
                MaxIdLength = 24,
                AllowedCharactersPattern = "^[A-Za-z0-9\\-_]+$",
                IsVerifiedForProduction = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

        ParserProfile textProfile = existingProfiles.FirstOrDefault(p => p.ProfileName == "SIM - Custom Text SID (CRLF)")
            ?? new ParserProfile
            {
                ProfileName = "SIM - Custom Text SID (CRLF)",
                ParserKey = RegexTextParser.Key,
                FramingMode = FramingMode.CrLf,
                FrameConfigJson = "{\"MaxBufferBytes\":65536}",
                ExtractionRulesJson = "{\"Pattern\":\"SID=(?<id>[0-9A-Za-z\\\\-]+)\",\"GroupName\":\"id\"}",
                MinIdLength = 4,
                MaxIdLength = 24,
                AllowedCharactersPattern = "^[A-Za-z0-9\\-_]+$",
                IsVerifiedForProduction = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

        await profileRepo.UpsertAsync(astmProfile, cancellationToken).ConfigureAwait(false);
        await profileRepo.UpsertAsync(hl7Profile, cancellationToken).ConfigureAwait(false);
        await profileRepo.UpsertAsync(textProfile, cancellationToken).ConfigureAwait(false);
        await uow.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        int addedCount = 0;
        var presets = new[]
        {
            new DeviceConfiguration
            {
                DeviceCode = "SIM-ASTM-01",
                DeviceName = "Máy Miễn Dịch 01 (Simulator ASTM)",
                Manufacturer = "ORIO Sim",
                Model = "Cobas-Sim",
                ConnectionType = ConnectionType.SerialToTcpClient,
                PortName = "TCP",
                TcpHost = "127.0.0.1",
                TcpPort = 9101,
                ParserProfileId = astmProfile.ProfileId,
                TargetIdentifierType = IdentifierType.SampleId,
                DuplicateWindowSeconds = 300,
                IsEnabled = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new DeviceConfiguration
            {
                DeviceCode = "SIM-HL7-02",
                DeviceName = "Máy Huyết Học 02 (Simulator HL7)",
                Manufacturer = "ORIO Sim",
                Model = "Sysmex-Sim",
                ConnectionType = ConnectionType.SerialToTcpClient,
                PortName = "TCP",
                TcpHost = "127.0.0.1",
                TcpPort = 9102,
                ParserProfileId = hl7Profile.ProfileId,
                TargetIdentifierType = IdentifierType.SampleId,
                DuplicateWindowSeconds = 300,
                IsEnabled = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new DeviceConfiguration
            {
                DeviceCode = "SIM-TXT-03",
                DeviceName = "Máy Nước Tiểu 03 (Simulator Text)",
                Manufacturer = "ORIO Sim",
                Model = "Uri-Sim",
                ConnectionType = ConnectionType.SerialToTcpClient,
                PortName = "TCP",
                TcpHost = "127.0.0.1",
                TcpPort = 9103,
                ParserProfileId = textProfile.ProfileId,
                TargetIdentifierType = IdentifierType.SampleId,
                DuplicateWindowSeconds = 300,
                IsEnabled = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            }
        };

        foreach (DeviceConfiguration preset in presets)
        {
            bool exists = await deviceRepo.ExistsDeviceCodeAsync(preset.DeviceCode, null, cancellationToken).ConfigureAwait(false);
            if (!exists)
            {
                await deviceRepo.AddAsync(preset, cancellationToken).ConfigureAwait(false);
                addedCount++;
            }
        }

        if (addedCount > 0)
        {
            await auditRepo.AddAsync(new AuditLogEntry
            {
                ActorName = Environment.UserName,
                ActionType = "SIMULATOR_PRESETS_SEEDED",
                TargetEntity = "Devices",
                ChangeSummaryJson = $"{{\"AddedDevices\":{addedCount}}}",
                OccurredAtUtc = now
            }, cancellationToken).ConfigureAwait(false);

            await uow.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return addedCount;
    }
}
