using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuditTrailReview.Database;
using AuditTrailReview.Model;
using AuditTrailReview.WebApp.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AuditTrailReview.WebApp.Pages.AdminPanel.SystemLog
{
    /// <summary>
    /// Read-only viewer for dbo.ApplicationLog (FR-049): the technical Warning-and-above log that
    /// Serilog's SQL Server sink writes for the WebApp, Integration Hub API and Worker Service.
    ///
    /// Deliberately placed in the Admin panel and NOT in the Logs menu: Logs holds the GxP records
    /// (User login log, Audit trail log), while this table is support/troubleshooting data and not a
    /// GxP predicate record (see the remarks on <see cref="ApplicationLog"/>). Keeping them apart
    /// stops an auditor from reading this log as part of the regulated audit trail.
    ///
    /// Admin only, not Super User: Exception and Properties hold full stack traces, file paths and
    /// sometimes user names or record values. There is no edit, delete or export here on purpose;
    /// retention and purging stay a database task described in the Technical Manual.
    ///
    /// Only SQL Server writes this table. With the Sqlite or Postgres flavor (WebApp/Program.cs
    /// forces Serilog to Console there) the table is never written and may not even exist, so the
    /// page does not query it and shows an explanation instead.
    ///
    /// The CorrelationId filter is how an admin finds the rows behind an error page: the
    /// "Reference" shown on Pages/Error is the request's TraceIdentifier, which
    /// RequestCorrelationMiddleware pushes as CorrelationId on every log event of that request.
    /// </summary>
    [Authorize(Roles = "Admin")]
    public class IndexModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;

        public IndexModel(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        /// <summary>Page size for the system log list (NFR-018: never load the whole table).</summary>
        public const int PageSize = 25;

        /// <summary>Messages longer than this are cut in the list; the Details page shows the full text.</summary>
        public const int MessagePreviewLength = 300;

        /// <summary>The levels Serilog writes to this table (the sink's minimum level is Warning).</summary>
        public static readonly IReadOnlyList<string> Levels = new[] { "Warning", "Error", "Fatal" };

        /// <summary>False on the Sqlite/Postgres flavors, where nothing writes dbo.ApplicationLog.</summary>
        public bool IsAvailable { get; private set; } = true;

        public IList<SystemLogRow> Entries { get; private set; } = new List<SystemLogRow>();

        /// <summary>Distinct Application values present in the table, for the filter drop-down.</summary>
        public IList<string> Applications { get; private set; } = new List<string>();

        [BindProperty(SupportsGet = true)]
        public int PageNumber { get; set; } = 1;

        public int TotalCount { get; private set; }
        public int TotalPages { get; private set; }

        /// <summary>Windowed list of page numbers to render (null = ellipsis gap), see <see cref="Pagination"/>.</summary>
        public IList<int?> PageNumbersToDisplay { get; private set; } = new List<int?>();

        [BindProperty(SupportsGet = true)]
        public string? Level { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? Application { get; set; }

        /// <summary>Matches codes starting with the value, so "ATR-4" finds the whole 4xxx group.</summary>
        [BindProperty(SupportsGet = true)]
        public string? ErrorCode { get; set; }

        /// <summary>Exact match; the "Reference" a user quotes from the error page.</summary>
        [BindProperty(SupportsGet = true)]
        public string? CorrelationId { get; set; }

        /// <summary>Inclusive start date (UTC, date part only).</summary>
        [BindProperty(SupportsGet = true)]
        public DateTime? From { get; set; }

        /// <summary>Inclusive end date (UTC, date part only): the whole day is included.</summary>
        [BindProperty(SupportsGet = true)]
        public DateTime? To { get; set; }

        /// <summary>Free text matched against Message and SourceContext.</summary>
        [BindProperty(SupportsGet = true)]
        public string? SearchTerm { get; set; }

        public bool HasFilters =>
            !string.IsNullOrWhiteSpace(Level) || !string.IsNullOrWhiteSpace(Application) ||
            !string.IsNullOrWhiteSpace(ErrorCode) || !string.IsNullOrWhiteSpace(CorrelationId) ||
            From.HasValue || To.HasValue || !string.IsNullOrWhiteSpace(SearchTerm);

        /// <summary>Current filter values as route values, so pagination links keep the filter.</summary>
        public Dictionary<string, string> FilterRouteValues()
        {
            var values = new Dictionary<string, string>();
            void Add(string key, string? value)
            {
                if (!string.IsNullOrWhiteSpace(value)) values[key] = value.Trim();
            }
            Add(nameof(Level), Level);
            Add(nameof(Application), Application);
            Add(nameof(ErrorCode), ErrorCode);
            Add(nameof(CorrelationId), CorrelationId);
            Add(nameof(From), From?.ToString("yyyy-MM-dd"));
            Add(nameof(To), To?.ToString("yyyy-MM-dd"));
            Add(nameof(SearchTerm), SearchTerm);
            return values;
        }

        public async Task OnGetAsync()
        {
            IsAvailable = IsSystemLogAvailable(_configuration);
            if (!IsAvailable)
                return;

            Applications = await _context.ApplicationLog
                .AsNoTracking()
                .Where(x => x.Application != null && x.Application != "")
                .Select(x => x.Application!)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync();

            var query = ApplyFilters(_context.ApplicationLog.AsNoTracking());

            TotalCount = await query.CountAsync();
            TotalPages = TotalCount == 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);

            if (PageNumber < 1)
                PageNumber = 1;
            else if (PageNumber > TotalPages)
                PageNumber = TotalPages;

            PageNumbersToDisplay = Pagination.BuildPageWindow(PageNumber, TotalPages);

            // Projection on purpose: the list never pulls Exception (full stack traces) or the
            // Properties XML, which are by far the largest columns. Details loads them for one row.
            Entries = await query
                .OrderByDescending(x => x.TimeStamp)
                .ThenByDescending(x => x.Id)
                .Skip((PageNumber - 1) * PageSize)
                .Take(PageSize)
                .Select(x => new SystemLogRow(
                    x.Id,
                    x.TimeStamp,
                    x.Level,
                    x.Application,
                    x.ErrorCode,
                    x.CorrelationId,
                    x.SourceContext,
                    x.Message != null && x.Message.Length > MessagePreviewLength
                        ? x.Message.Substring(0, MessagePreviewLength) + "…"
                        : x.Message,
                    x.Exception != null))
                .ToListAsync();
        }

        private IQueryable<ApplicationLog> ApplyFilters(IQueryable<ApplicationLog> query)
        {
            var level = Level?.Trim();
            if (!string.IsNullOrEmpty(level))
                query = query.Where(x => x.Level == level);

            var application = Application?.Trim();
            if (!string.IsNullOrEmpty(application))
                query = query.Where(x => x.Application == application);

            var errorCode = ErrorCode?.Trim();
            if (!string.IsNullOrEmpty(errorCode))
                query = query.Where(x => x.ErrorCode != null && x.ErrorCode.StartsWith(errorCode));

            var correlationId = CorrelationId?.Trim();
            if (!string.IsNullOrEmpty(correlationId))
                query = query.Where(x => x.CorrelationId == correlationId);

            if (From.HasValue)
            {
                var from = From.Value.Date;
                query = query.Where(x => x.TimeStamp >= from);
            }

            if (To.HasValue)
            {
                var toExclusive = To.Value.Date.AddDays(1);
                query = query.Where(x => x.TimeStamp < toExclusive);
            }

            var term = SearchTerm?.Trim();
            if (!string.IsNullOrEmpty(term))
                query = query.Where(x =>
                    (x.Message != null && x.Message.Contains(term)) ||
                    (x.SourceContext != null && x.SourceContext.Contains(term)));

            return query;
        }

        /// <summary>
        /// True when dbo.ApplicationLog is written on this installation, i.e. the database provider
        /// is SQL Server. Reads Database:Provider exactly as WebApp/Program.cs does (default SqlServer).
        /// </summary>
        public static bool IsSystemLogAvailable(IConfiguration configuration)
        {
            var provider = configuration["Database:Provider"] ?? "SqlServer";
            return provider is not ("Sqlite" or "Postgres");
        }
    }

    /// <summary>One row of the system log list: everything except Exception and Properties.</summary>
    public sealed record SystemLogRow(
        int Id,
        DateTime TimeStamp,
        string? Level,
        string? Application,
        string? ErrorCode,
        string? CorrelationId,
        string? SourceContext,
        string? Message,
        bool HasException);
}
