using Microsoft.EntityFrameworkCore;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Persistence.Context;

namespace ORIO.Persistence.Repositories;

public sealed class ParserProfileRepository : IParserProfileRepository
{
    private readonly OrioDbContext _dbContext;

    public ParserProfileRepository(OrioDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<ParserProfile>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _dbContext.ParserProfiles
            .AsNoTracking()
            .OrderBy(p => p.ProfileName)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<ParserProfile?> GetByIdAsync(Guid profileId, CancellationToken cancellationToken)
    {
        return await _dbContext.ParserProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProfileId == profileId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task UpsertAsync(ParserProfile profile, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ParserProfile? existing = await _dbContext.ParserProfiles
            .FirstOrDefaultAsync(p => p.ProfileId == profile.ProfileId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            await _dbContext.ParserProfiles.AddAsync(profile, cancellationToken).ConfigureAwait(false);
            return;
        }

        _dbContext.Entry(existing).CurrentValues.SetValues(profile);
    }
}
