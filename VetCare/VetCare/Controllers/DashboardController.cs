using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Models;
using VetCare.Services;

namespace VetCare.Controllers;

[Authorize(Roles = RoleNames.Member + "," + RoleNames.Veterinarian)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class DashboardController(DashboardService dashboards) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await dashboards.PersonalAsync(User, ct);
        return model == null ? Forbid() : View(model);
    }
}
