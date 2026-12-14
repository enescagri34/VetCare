using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Models;
using VetCare.Services;
using VetCare.ViewModels;

namespace VetCare.Controllers;

[Authorize(Roles = RoleNames.Admin + "," + RoleNames.Veterinarian + "," + RoleNames.Member)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ExaminationsController(ExaminationService examinations) : Controller
{
    private const string Staff = RoleNames.Admin + "," + RoleNames.Veterinarian;

    [HttpGet]
    public async Task<IActionResult> Index(int? petId)
    {
        if (!ModelState.IsValid || petId <= 0)
            return BadRequest();
        ViewData["PetId"] = petId;
        return View(await examinations.ListAsync(User, petId));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var visit = await examinations.GetVisitAsync(User, id);
        return visit?.Record == null ? NotFound() : View(visit);
    }

    [HttpGet, Authorize(Roles = Staff)]
    public Task<IActionResult> Create(int id) => FormAsync(id, false);

    [HttpGet, Authorize(Roles = Staff)]
    public Task<IActionResult> Edit(int id) => FormAsync(id, true);

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Staff)]
    public Task<IActionResult> Create([FromRoute] int id, ExaminationFormViewModel model) =>
        FormAsync(id, false, model);

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Staff)]
    public Task<IActionResult> Edit([FromRoute] int id, ExaminationFormViewModel model) =>
        FormAsync(id, true, model);

    private async Task<IActionResult> FormAsync(int id, bool edit, ExaminationFormViewModel? model = null)
    {
        var visit = await examinations.GetVisitAsync(User, id);
        if (visit == null || (edit && visit.Record == null))
            return NotFound();

        if (!edit && visit.Record != null)
            return model == null ? RedirectToAction(nameof(Details), new { id })
                : Conflict("Bu randevunun muayene kaydı zaten var.");

        if (model == null)
        {
            return View("Form", new ExaminationFormViewModel
            {
                Visit = visit,
                Findings = visit.Record?.Findings ?? string.Empty,
                Diagnosis = visit.Record?.Diagnosis,
                Treatment = visit.Record?.Treatment,
                Recommendations = visit.Record?.Recommendations,
                FollowUpDate = visit.Record?.FollowUpDate
            });
        }

        model.Visit = visit;
        if (!ModelState.IsValid)
            return View("Form", model);

        var result = await examinations.SaveAsync(User, id, model, edit);
        if (result.Conflict)
            return Conflict(result.Error);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("Form", model);
        }

        TempData["SuccessMessage"] = edit ? "Muayene kaydı güncellendi." : "Muayene kaydı oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
