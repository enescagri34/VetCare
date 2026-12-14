using System.Net;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VetCare.Models;
using VetCare.Services;
using VetCare.ViewModels;
using Xunit;
using static VetCare.Tests.AppointmentFixture;

namespace VetCare.Tests;

public class ExaminationTests(AppointmentFixture fixture) : IClassFixture<AppointmentFixture>
{
    private async Task<ExaminationResult> Save(int id, ClaimsPrincipal user, bool edit = false,
        string findings = "Bulgular")
    {
        await using var db = fixture.Open();
        var service = new ExaminationService(db, new AppointmentService(db));
        return await service.SaveAsync(user, id, new ExaminationFormViewModel { Findings = findings }, edit);
    }

    private async Task<ExaminationRecord> Read(int id)
    {
        await using var db = fixture.Open();
        return await db.ExaminationRecords.SingleAsync(e => e.AppointmentId == id);
    }

    [Theory]
    [InlineData(AppointmentStatus.Pending)]
    [InlineData(AppointmentStatus.Approved)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Rejected)]
    public async Task OnlyCompletedAppointmentsAcceptRecords(AppointmentStatus status)
    {
        var id = await fixture.AddAppointmentAsync(status);
        Assert.False((await Save(id, fixture.Admin)).Success);
        await using var db = fixture.Open();
        Assert.False(await db.ExaminationRecords.AnyAsync(e => e.AppointmentId == id));
    }

    [Fact]
    public async Task VetCreatesAndAdminEditsWithoutReassigningRecord()
    {
        var id = await fixture.AddAppointmentAsync();
        var other = await fixture.AddAppointmentAsync(vetId: fixture.OtherVetId);
        using var vet = await fixture.ClientAsync(fixture.Vet);
        var create = $"/Examinations/Create/{id}";
        var edit = $"/Examinations/Edit/{id}";
        var details = $"/Examinations/Details/{id}";
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(10));
        Assert.Contains(create, await vet.GetStringAsync($"/Appointments/Details/{id}"));
        Assert.Contains("Findings", await vet.GetStringAsync(create));
        var fields = new Dictionary<string, string>
        {
            ["Findings"] = "  <b>Test</b>  ", ["Diagnosis"] = "Tanı", ["Treatment"] = "Tedavi",
            ["Recommendations"] = "Kontrol", ["FollowUpDate"] = date.ToString("yyyy-MM-dd"),
            ["Id"] = other.ToString(), ["AppointmentId"] = other.ToString(),
            ["VeterinarianId"] = fixture.OtherVetId.ToString(), ["CreatedAt"] = "2000-01-01",
            ["UpdatedAt"] = "2000-01-02"
        };

        var response = await PostAsync(vet, create, fields, create);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(details, response.Headers.Location!.OriginalString);
        var record = await Read(id);
        Assert.Equal("<b>Test</b>", record.Findings);
        Assert.Equal("Tanı", record.Diagnosis);
        Assert.Equal("Tedavi", record.Treatment);
        Assert.Equal("Kontrol", record.Recommendations);
        Assert.Equal(date, record.FollowUpDate);
        Assert.True(record.CreatedAt > DateTime.UtcNow.AddMinutes(-2));
        Assert.Null(record.UpdatedAt);
        Assert.Contains("&lt;b&gt;Test&lt;/b&gt;", await vet.GetStringAsync(details));
        Assert.Contains(edit, await vet.GetStringAsync($"/Appointments/Details/{id}"));
        Assert.Contains("Findings", await vet.GetStringAsync(edit));

        using var admin = await fixture.ClientAsync(fixture.Admin);
        Assert.Contains(details, await admin.GetStringAsync("/Examinations"));
        Assert.Contains(edit, await admin.GetStringAsync(details));
        fields["Findings"] = "Güncellendi";
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(admin, edit, fields, edit)).StatusCode);
        var updated = await Read(id);
        Assert.Equal(record.CreatedAt, updated.CreatedAt);
        Assert.True(updated.UpdatedAt > updated.CreatedAt);
        Assert.Equal("Güncellendi", updated.Findings);
        Assert.Equal(record.Id, updated.Id);
        Assert.True((await Save(id, fixture.Vet, edit: true)).Success);
        Assert.True((await Save(other, fixture.Admin)).Success);
    }

    [Fact]
    public async Task DuplicatesCannotReplaceAnExistingRecord()
    {
        var id = await fixture.AddAppointmentAsync();
        Assert.True((await Save(id, fixture.Admin)).Success);
        Assert.True((await Save(id, fixture.Vet, findings: "Duplicate")).Conflict);
        using var vet = await fixture.ClientAsync(fixture.Vet);
        var response = await PostAsync(vet, $"/Examinations/Create/{id}", new() { ["Findings"] = "Duplicate" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Bulgular", (await Read(id)).Findings);
    }

    [Fact]
    public async Task ConcurrentRequestsPersistOneRecord()
    {
        var id = await fixture.AddAppointmentAsync();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<ExaminationResult> Create(ClaimsPrincipal user, string text)
        {
            await start.Task;
            return await Save(id, user, findings: text);
        }
        var requests = new[] { Create(fixture.Admin, "Admin"), Create(fixture.Vet, "Vet") };
        start.SetResult();
        var results = await Task.WhenAll(requests);
        Assert.Single(results, r => r.Success);
        Assert.Single(results, r => r.Conflict);
        Assert.Equal(results[0].Success ? "Admin" : "Vet", (await Read(id)).Findings);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WrongOrInactiveVetCannotReadOrWrite(bool inactive)
    {
        var id = await fixture.AddAppointmentAsync(vetId: inactive ? fixture.InactiveVetId : fixture.VetId);
        var user = inactive ? fixture.InactiveVet : fixture.OtherVet;
        using var client = await fixture.ClientAsync(user);
        Assert.False((await Save(id, user)).Success);
        Assert.Equal(HttpStatusCode.NotFound,
            (await PostAsync(client, $"/Examinations/Create/{id}", new() { ["Findings"] = "X" })).StatusCode);
        Assert.True((await Save(id, fixture.Admin)).Success);
        Assert.False((await Save(id, user, edit: true)).Success);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Examinations/Details/{id}")).StatusCode);
        Assert.DoesNotContain($"/Examinations/Details/{id}\"", await client.GetStringAsync("/Examinations"));
        Assert.Equal(HttpStatusCode.NotFound,
            (await PostAsync(client, $"/Examinations/Edit/{id}", new() { ["Findings"] = "X" })).StatusCode);
    }

    [Fact]
    public async Task MembersHaveReadOnlyAccessToTheirPets()
    {
        var id = await fixture.AddAppointmentAsync();
        using var owner = await fixture.ClientAsync(fixture.Member);
        using var other = await fixture.ClientAsync(fixture.Other);
        var details = $"/Examinations/Details/{id}";
        var create = $"/Examinations/Create/{id}";
        var edit = $"/Examinations/Edit/{id}";
        Assert.False((await Save(id, fixture.Member)).Success);
        Assert.DoesNotContain(create, await owner.GetStringAsync($"/Appointments/Details/{id}"));
        var denied = await PostAsync(owner, create, new() { ["Findings"] = "X", ["IsAdmin"] = "true" });
        Assert.Contains("AccessDenied", denied.Headers.Location!.OriginalString);

        Assert.True((await Save(id, fixture.Vet)).Success);
        Assert.Contains("Bulgular", await owner.GetStringAsync(details));
        Assert.DoesNotContain(edit, await owner.GetStringAsync(details));
        Assert.DoesNotContain(edit, await owner.GetStringAsync($"/Appointments/Details/{id}"));
        Assert.Contains(details, await owner.GetStringAsync($"/Examinations?petId={fixture.PetId}"));
        Assert.DoesNotContain(details, await other.GetStringAsync($"/Examinations?petId={fixture.PetId}"));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(details)).StatusCode);
        denied = await PostAsync(owner, edit, new() { ["Findings"] = "X" });
        Assert.Contains("AccessDenied", denied.Headers.Location!.OriginalString);
        Assert.Equal("Bulgular", (await Read(id)).Findings);
    }

    [Theory]
    [InlineData("Findings", 0)]
    [InlineData("Findings", 2001)]
    [InlineData("Diagnosis", 1001)]
    [InlineData("Treatment", 2001)]
    [InlineData("Recommendations", 1001)]
    [InlineData("FollowUpDate", 0)]
    [InlineData("FollowUpDate", 1)]
    public async Task InvalidFieldsNeverPersist(string field, int length)
    {
        var id = await fixture.AddAppointmentAsync();
        using var vet = await fixture.ClientAsync(fixture.Vet);
        var fields = new Dictionary<string, string> { ["Findings"] = "Test" };
        fields[field] = field == "FollowUpDate"
            ? (length == 0 ? DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd") : "bad-date")
            : length == 0 ? "  " : new string('x', length);
        var response = await PostAsync(vet, $"/Examinations/Create/{id}", fields);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = fixture.Open();
        Assert.False(await db.ExaminationRecords.AnyAsync(e => e.AppointmentId == id));
    }

    [Fact]
    public async Task WriteActionsRequireAntiforgeryToken()
    {
        var id = await fixture.AddAppointmentAsync();
        using var admin = await fixture.ClientAsync(fixture.Admin);
        foreach (var action in new[] { "Create", "Edit" })
        {
            var response = await admin.PostAsync($"/Examinations/{action}/{id}",
                new FormUrlEncodedContent(new Dictionary<string, string> { ["Findings"] = "X" }));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }
}
