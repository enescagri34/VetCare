using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using VetCare.Assistant;
using VetCare.DTOs;
using VetCare.Models;

namespace VetCare.Controllers;

[Authorize(Roles = RoleNames.Member), ValidateAntiForgeryToken, Route("assistant")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(8192)]
public sealed class AssistantController(IHttpClientFactory clients, IMemoryCache cache, ChatModel model,
    UserManager<ApplicationUser> users, IOptionsMonitor<BearerTokenOptions> options, TimeProvider clock) : Controller
{
    private DateTimeOffset Now => clock.GetUtcNow();
    private static readonly JsonSerializerOptions JsonOptions = JsonSerializerOptions.Web;

    // Normal form gönderimi. Tarayıcı API biletini almaz, kullanıcı adı formdan okunmaz.
    [HttpPost("connect")]
    public async Task<IActionResult> Connect([FromForm] string? password, CancellationToken ct)
    {
        if (!AssistantAccess.Member(User)) return NotFound();
        var key = AssistantAccess.SessionKey(HttpContext);
        cache.Remove(key);
        var user = await users.GetUserAsync(User);
        if (user?.Email == null || string.IsNullOrEmpty(password) || password.Length > 1024)
            return Redirect("/Dashboard?assistant=denied");
        try
        {
            using var http = clients.CreateClient("ClinicLoopback");
            using var response = await http.PostAsJsonAsync("api/auth/token", new { user.Email, password }, ct);
            if (!response.IsSuccessStatusCode) return Redirect("/Dashboard?assistant=denied");
            var dto = await response.Content.ReadFromJsonAsync<AccessTokenDto>(ct);
            var ticket = options.Get(IdentityConstants.BearerScheme).BearerTokenProtector.Unprotect(dto!.AccessToken);
            if (ticket?.Properties.ExpiresUtc is not { } expiry || expiry <= Now ||
                ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier) != user.Id ||
                !AssistantAccess.Member(ticket.Principal)) return Redirect("/Dashboard?assistant=denied");
            var until = expiry < Now.AddMinutes(15) ? expiry : Now.AddMinutes(15);
            cache.Set(key, new ChatSession(dto.AccessToken, until), until);
            return Redirect("/Dashboard?assistant=open");
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return Redirect("/Dashboard?assistant=offline"); }
    }

    private JsonResult Error(string message) => Json(new { error = message });
    private JsonResult LoginRequired(string key)
    {
        cache.Remove(key);
        return Json(new { login = true, error = "MCP için üye parolanızı yeniden doğrulayın." });
    }

    [HttpPost("talk")]
    public async Task<IActionResult> Talk([FromBody] ChatInput? input, CancellationToken ct)
    {
        if (!AssistantAccess.Member(User)) return NotFound();
        if (input == null || !ModelState.IsValid) return BadRequest();
        var key = AssistantAccess.SessionKey(HttpContext);
        if (!cache.TryGetValue<ChatSession>(key, out var session) || session == null || session.Expires <= Now)
            return LoginRequired(key);
        await session.Gate.WaitAsync(ct);
        try
        {
            if (session.Expires <= Now || !ReferenceEquals(cache.Get(key), session)) return LoginRequired(key);
            if (input.Action == "close") { cache.Remove(key); return Json(new { closed = true }); }
            if (input.Action == "clear")
            {
                session.Approval = null;
                session.Offer = null;
                return Json(new { cleared = true });
            }
            using var clinic = new ClinicClient(clients, session);
            return await ProcessAsync(input, session, clinic, ct);
        }
        catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return LoginRequired(key);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return Json(new { disconnected = true, error = "Klinik bağlantısı kurulamadı. Yazma isteği yaptıysanız randevu listenizi kontrol edin." });
        }
        finally { session.Gate.Release(); }
    }

    private async Task<IActionResult> ProcessAsync(ChatInput input, ChatSession session, ClinicClient clinic, CancellationToken ct)
    {
        BookingApproval? approval = null;
        if (input.Action == "confirm")
        {
            approval = session.Approval;
            if (approval == null || approval.Until <= Now || input.Confirmation != approval.Id)
                return Error("Onay geçersiz veya süresi doldu. Saatleri yeniden sorgulayın.");
            // Tek kullanımlık onayı ilk ağ isteğinden önce, oturum kilidi altında tüket.
            session.Approval = null;
            input = new("confirm", approval.Summary.PetId, approval.Summary.ServiceId, approval.Summary.VeterinarianId);
        }
        else
        {
            session.Approval = null;
            if (input.Action != "select") session.Offer = null;
        }

        var pets = (await clinic.ListAsync<PetDto>("pets", ct)).Select(p => new Choice(p.Id, p.Name)).ToArray();
        var services = await clinic.ListAsync<ServiceDto>("services", ct);
        var choices = services.Select(s => new Choice(s.Id, s.Name)).ToArray();
        if (input.Action == "open")
        {
            var tools = await clinic.DiscoverAsync(ct);
            return Json(new { tools, pets, services = choices, provider = model.Active,
                today = DateTime.Today.ToString("yyyy-MM-dd"), lastDay = DateTime.Today.AddDays(90).ToString("yyyy-MM-dd") });
        }

        if (input.Action == "ask")
        {
            if (string.IsNullOrWhiteSpace(input.Message) || input.Message.Length > 300)
                return Error("En fazla 300 karakterlik bir soru yazın.");
            var all = await clinic.ListAsync<VeterinarianDto>("veterinarians", ct);
            var plan = await model.PlanAsync(input.Message, pets, choices, all.Select(v => new Choice(v.Id, v.FullName)).ToArray(), ct);
            if (plan == null) return model.Failure is { } failure
                ? Json(new { demo = true, failure.Code, failure.HttpStatus, failure.GoogleStatus,
                    error = failure.Message + " MCP Demo Modu’nda hazır seçenekleri kullanabilirsiniz." })
                : Error("Aşı takvimi veya randevu hakkında bir soru sorun. Tıbbi tavsiye veremem.");
            input = plan;
        }
        if (input.Action is not ("vaccines" or "slots" or "vets" or "select" or "confirm"))
            return Error("Bu işlem desteklenmiyor.");
        var pet = pets.SingleOrDefault(p => p.Id == input.PetId);
        if (input.PetId != null && pet == null) return Error("Hayvan bulunamadı veya erişim izniniz yok.");
        if (input.Action == "vaccines")
        {
            if (pet == null) return Json(new { prompt = "vaccines", message = "Hangi hayvanınızın takvimini açayım?" });
            return Result(await clinic.CallAsync(ClinicClient.Vaccines, new() { ["petId"] = pet.Id }, ct), session, pet);
        }
        var service = services.SingleOrDefault(s => s.Id == input.ServiceId);
        if (input.ServiceId != null && service == null) return Error("Lütfen geçerli bir hizmet seçin.");
        var vets = service == null ? [] : (await clinic.ListAsync<VeterinarianDto>($"veterinarians?serviceId={service.Id}", ct))
            .Select(v => new Choice(v.Id, v.FullName)).ToArray();
        if (input.Action == "vets") return Json(new { vets });
        var vet = vets.SingleOrDefault(v => v.Id == input.VeterinarianId);
        if (input.Action == "slots")
        {
            if (service == null || vet == null || pet == null ||
                !DateOnly.TryParseExact(input.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                || day < DateOnly.FromDateTime(DateTime.Today) || day > DateOnly.FromDateTime(DateTime.Today.AddDays(90)))
                return Json(new { prompt = "slots", message = "Hangi hayvan, hizmet, hekim ve gün için saat arayalım?",
                    input.PetId, input.ServiceId, veterinarianId = vet?.Id, input.Date, vets });
            return Result(await clinic.CallAsync(ClinicClient.Slots, new()
            {
                ["serviceId"] = service.Id, ["veterinarianId"] = vet.Id, ["date"] = input.Date
            }, ct), session, pet);
        }

        if (pet == null || vet == null || service == null) return Error("Seçim değişti. Lütfen yeniden başlayın.");
        if (input.Action == "select")
        {
            var offer = session.Offer;
            session.Offer = null;
            if (offer == null || offer.Until <= Now || offer.PetId != pet.Id || offer.ServiceId != service.Id ||
                offer.VeterinarianId != vet.Id || offer.Minutes != service.DurationMinutes || offer.Price != service.Price ||
                !DateTime.TryParseExact(input.StartTime, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
                || !offer.Starts.Contains(start) || start <= DateTime.Now)
                return Error("Saat veya hizmet değişti. Lütfen güncel saatleri sorgulayın.");
            var summary = new BookingSummary(pet.Id, pet.Name, service.Id, service.Name, vet.Id, vet.Name,
                start, service.DurationMinutes, service.Price);
            var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            session.Approval = new(id, summary, Now.AddMinutes(2));
            return Json(new { summary, confirmation = id });
        }

        var saved = approval!.Summary;
        if (saved != new BookingSummary(pet.Id, pet.Name, service.Id, service.Name, vet.Id, vet.Name,
            saved.StartTime, service.DurationMinutes, service.Price) || saved.StartTime <= DateTime.Now || approval.Until <= Now)
            return Error("Onay özeti değişti. Güncel saatleri sorgulayın.");
        return Result(await clinic.CallAsync(ClinicClient.Create, new()
        {
            ["petId"] = saved.PetId, ["serviceId"] = saved.ServiceId, ["veterinarianId"] = saved.VeterinarianId,
            ["startTime"] = saved.StartTime.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)
        }, ct), session, pet);
    }

    private JsonResult Result(ToolTrace trace, ChatSession session, Choice pet)
    {
        if (!trace.Success || trace.Result is not { } body)
        {
            var code = trace.Result is { ValueKind: JsonValueKind.Object } error && error.TryGetProperty("code", out var c)
                ? c.GetString() : null;
            var message = code switch
            {
                "SlotUnavailable" => "Bu saat artık dolu. Uygun saatleri yeniden sorgulayın.",
                "NotFound" => "Kayda erişilemiyor.",
                _ when trace.Tool == ClinicClient.Create => "Randevu doğrulanamadı. Yeniden denemeden önce listenizi kontrol edin.",
                _ => "MCP işlemi tamamlanamadı. Seçimlerinizi ve bağlantınızı kontrol edin."
            };
            return Json(new { trace, error = message });
        }
        string reply;
        if (trace.Tool == ClinicClient.Slots)
        {
            var data = body.Deserialize<SlotResult>(JsonOptions)!;
            if (data.AvailableSlots.Length > 0 && data.Price is { } price && data.DurationMinutes is { } duration)
                session.Offer = new(pet.Id, body.GetProperty("serviceId").GetInt32(), body.GetProperty("veterinarianId").GetInt32(),
                    price, duration, data.AvailableSlots.Select(s => s.StartTime).ToArray(), Now.AddMinutes(5));
            reply = session.Offer == null ? "Bu gün için uygun saat yok. Başka bir tarih seçin." : "Randevu özeti için bir saat seçin.";
        }
        else if (trace.Tool == ClinicClient.Vaccines)
            reply = body.GetProperty("vaccinationHistory").GetArrayLength() == 0 ? "Kayıtlı aşı yok." : "Kayıtlı aşı takviminiz hazır.";
        else reply = "Randevu talebiniz kaydedildi. Hekim onayı bekleniyor.";
        // Gemini yalnız niyeti belirler. Gerçek klinik verisiyle yanıt yerelde hazırlanır.
        if (trace.Tool == ClinicClient.Vaccines && model.NextDose)
        {
            var upcoming = body.GetProperty("upcomingVaccinations");
            reply = upcoming.GetArrayLength() == 0 ? "Bugün veya sonrası için kayıtlı doz tarihi yok."
                : $"Sıradaki kayıtlı doz tarihi {upcoming[0].GetProperty("nextDoseDate").GetDateTime():dd.MM.yyyy}.";
        }
        return Json(new { trace, message = reply, petId = pet.Id, demo = false });
    }
}
