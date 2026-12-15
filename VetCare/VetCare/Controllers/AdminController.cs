using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Models;
using VetCare.Services;

namespace VetCare.Controllers;

[Authorize(Roles = RoleNames.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminController(DashboardService dashboards) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await dashboards.AdminAsync(User, ct));
}
