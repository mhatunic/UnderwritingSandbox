using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Submissions;

public sealed class EfSubmissionRepository : ISubmissionRepository
{
    private readonly UnderwritingDbContext _context;

    public EfSubmissionRepository(UnderwritingDbContext context)
    {
        _context = context;
    }

    public async Task<Submission> AddAsync(Submission submission)
    {
        _context.Submissions.Add(submission);
        await _context.SaveChangesAsync();
        return submission;
    }

    public async Task<IReadOnlyList<Submission>> GetAllAsync()
    {
        return await ReadSubmissions()
            .OrderBy(s => s.Id)
            .ToListAsync();
    }

    public Task<Submission?> FindAsync(int id) =>
        ReadSubmissions().SingleOrDefaultAsync(s => s.Id == id);

    private IQueryable<Submission> ReadSubmissions() => _context.Submissions
        .AsNoTracking()
        .Include(s => s.Broker)
        .Include(s => s.Insured)
        .AsSingleQuery();
}
