using Microsoft.EntityFrameworkCore;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Persistence.Context;

namespace ORIO.Persistence.Repositories;

public sealed class DeviceRepository : IDeviceRepository
{
    private readonly OrioDbContext _dbContext;

    public DeviceRepository(OrioDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<DeviceConfiguration>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _dbContext.Devices
            .AsNoTracking()
            .OrderBy(d => d.DeviceCode)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<DeviceConfiguration?> GetByIdAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        return await _dbContext.Devices
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DeviceId == deviceId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> ExistsDeviceCodeAsync(
        string deviceCode,
        Guid? excludeDeviceId,
        CancellationToken cancellationToken)
    {
        string normalized = deviceCode.Trim();
        IQueryable<DeviceConfiguration> query = _dbContext.Devices
            .AsNoTracking()
            .Where(d => d.DeviceCode == normalized);

        if (excludeDeviceId.HasValue)
        {
            Guid excluded = excludeDeviceId.Value;
            query = query.Where(d => d.DeviceId != excluded);
        }

        return await query.AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AddAsync(DeviceConfiguration device, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(device);
        await _dbContext.Devices.AddAsync(device, cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(DeviceConfiguration device, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(device);
        DeviceConfiguration? existing = await _dbContext.Devices
            .FirstOrDefaultAsync(d => d.DeviceId == device.DeviceId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            await _dbContext.Devices.AddAsync(device, cancellationToken).ConfigureAwait(false);
            return;
        }

        _dbContext.Entry(existing).CurrentValues.SetValues(device);
    }

    public async Task DeleteAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        DeviceConfiguration? existing = await _dbContext.Devices
            .FirstOrDefaultAsync(d => d.DeviceId == deviceId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            _dbContext.Devices.Remove(existing);
        }
    }
}
