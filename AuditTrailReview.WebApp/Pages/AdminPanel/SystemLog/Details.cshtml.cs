using System.Threading.Tasks;
using AuditTrailReview.Database;
using AuditTrailReview.Model;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AuditTrailReview.WebApp.Pages.AdminPanel.SystemLog
{
    /// <summary>
    /// One dbo.ApplicationLog row in full, including Exception and the Properties XML that the
    /// list leaves out (FR-049). Same Admin-only, read-only rules as <see cref="IndexModel"/>.
    /// All text is rendered through Razor's normal HTML encoding; never Html.Raw, since exception
    /// messages can contain user-supplied input such as file names or header values.
    /// </summary>
    [Authorize(Roles = "Admin")]
    public class DetailsModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;

        public DetailsModel(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        public ApplicationLog Entry { get; private set; } = default!;

        public async Task<IActionResult> OnGetAsync(int? id)
        {
            if (id is null || !IndexModel.IsSystemLogAvailable(_configuration))
                return NotFound();

            var entry = await _context.ApplicationLog
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id.Value);

            if (entry is null)
                return NotFound();

            Entry = entry;
            return Page();
        }
    }
}
