using System.Net;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VetCare.Models;
using VetCare.Services;
using Xunit;
using static VetCare.Models.AppointmentStatus;

namespace VetCare.Tests;

public class AppointmentTests(AppointmentFixture fixture) : IClassFixture<AppointmentFixture>
{
    private async Task<AppointmentResult> Book(DateTime time, int? vet = null,
        int? pet = null, ClaimsPrincipal? user = null, int? service = null)
    {
        await using var db = fixture.Open();
        return await new AppointmentService(db).CreateAsync(user ?? fixture.Member,
            pet ?? fixture.PetId, vet ?? fixture.VetId, service ?? fixture.ServiceId, time, null);
    }

    private async Task<AppointmentResult> Change(ClaimsPrincipal user, int id,
        AppointmentStatus expected, AppointmentStatus target, string? reason = null)
    {
        await using var db = fixture.Open();
        return await new AppointmentService(db).ChangeStatusAsync(user, id, expected, target, reason);
    }

    private async Task<Appointment> Read(int id)
    {
        await using var db = fixture.Open();
        return await db.Appointments.SingleAsync(a => a.Id == id);
    }

    private async Task<int> PendingId(DateTime time)
    {
        var result = await Book(time);
        Assert.True(result.Success, result.Error);
        return result.AppointmentId!.Value;
    }

    [Fact]
    public async Task BookingChecksBothCalendarsAndAllowsAdjacentTimes()
    {
        var time = await fixture.NewSlotAsync();
        var appointment = await Read(await PendingId(time));
        Assert.Equal(Pending, appointment.Status);
        Assert.Equal(time.AddMinutes(30), appointment.EndTime);
        Assert.Equal(200m, appointment.Price);
        Assert.False((await Book(time.AddMinutes(15), pet: fixture.OtherPetId, user: fixture.Other)).Success);
        Assert.False((await Book(time.AddMinutes(15), fixture.OtherVetId)).Success);
        Assert.True((await Book(time.AddMinutes(30))).Success);
    }

    [Fact]
    public async Task BookingValidatesIdentityScheduleAndAssignment()
    {
        var time = await fixture.NewSlotAsync();
        Assert.False((await Book(time, user: fixture.Other)).Success);
        Assert.False((await Book(time, user: fixture.Vet)).Success);
        Assert.False((await Book(time, fixture.InactiveVetId)).Success);
        Assert.False((await Book(time, service: fixture.UnassignedId)).Success);
        Assert.False((await Book(time.AddHours(-2))).Success);
        Assert.False((await Book(time.AddMinutes(105))).Success);
        Assert.False((await Book(time.AddMinutes(5))).Success);
        Assert.False((await Book(DateTime.Today.AddDays(91))).Success);
        Assert.False((await Book(DateTime.Today.AddDays(-1))).Success);
        Assert.True((await Book(time, user: fixture.Admin)).Success);
    }

    [Fact]
    public async Task ApprovalUsesAssignedVetAndDoesNotBlockItself()
    {
        var time = await fixture.NewSlotAsync();
        var id = await PendingId(time);
        Assert.False((await Change(fixture.OtherVet, id, Pending, Approved)).Success);
        Assert.False((await Change(fixture.Member, id, Pending, Approved)).Success);
        Assert.False((await Change(fixture.Other, id, Pending, Cancelled)).Success);
        Assert.False((await Change(fixture.Admin, id, Pending, Completed)).Success);
        Assert.True((await Change(fixture.Vet, id, Pending, Approved)).Success);
        Assert.NotNull((await Read(id)).UpdatedAt);
        Assert.False((await Change(fixture.Admin, id, Approved, Completed)).Success);
        Assert.False((await Change(fixture.Vet, id, Approved, Rejected, "Dolu")).Success);
        Assert.False((await Change(fixture.Member, id, Pending, Cancelled)).Success);
        Assert.False((await Book(time)).Success);
        Assert.True((await Change(fixture.Member, id, Approved, Cancelled)).Success);
        Assert.Equal(Cancelled, (await Read(id)).Status);
        Assert.True((await Book(time)).Success);
    }

    [Fact]
    public async Task RejectionRequiresReasonAndReleasesSlot()
    {
        var time = await fixture.NewSlotAsync();
        var id = await PendingId(time);
        foreach (var invalid in new[] { null, "  ", new string('x', 501) })
            Assert.False((await Change(fixture.Vet, id, Pending, Rejected, invalid)).Success);

        Assert.Null((await Read(id)).UpdatedAt);
        Assert.True((await Change(fixture.Admin, id, Pending, Rejected, "  Takvim  ")).Success);
        var rejected = await Read(id);
        Assert.Equal("Takvim", rejected.RejectionReason);
        Assert.NotNull(rejected.UpdatedAt);
        Assert.False((await Change(fixture.Vet, id, Rejected, Approved)).Success);
        Assert.True((await Book(time)).Success);
    }

    [Fact]
    public async Task ApprovalRechecksAvailabilityAndServiceDuration()
    {
        var time = await fixture.NewSlotAsync();
        var id = await PendingId(time);
        await using var db = fixture.Open();
        var row = await db.Appointments.SingleAsync(a => a.Id == id);
        row.DurationMinutes = 15;
        row.EndTime = time.AddMinutes(15);
        await db.SaveChangesAsync();
        Assert.False((await Change(fixture.Admin, id, Pending, Approved)).Success);

        row.DurationMinutes = 30;
        row.EndTime = time.AddMinutes(30);
        var date = DateOnly.FromDateTime(time);
        var slot = await db.VeterinarianAvailabilities.SingleAsync(a =>
            a.VeterinarianId == fixture.VetId && a.Date == date && a.StartTime.Hour == 9);
        slot.IsAvailable = false;
        await db.SaveChangesAsync();
        Assert.False((await Change(fixture.Admin, id, Pending, Approved)).Success);
        Assert.Equal(Pending, (await Read(id)).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ApprovalRechecksPetAndVetConflicts(bool samePet)
    {
        var time = await fixture.NewSlotAsync();
        var id = await PendingId(time);
        await using var db = fixture.Open();
        var conflicting = await Read(id);
        conflicting.Id = 0;
        conflicting.Status = Approved;
        if (samePet)
            conflicting.VeterinarianId = fixture.OtherVetId;
        else
            conflicting.PetId = fixture.OtherPetId;
        db.Appointments.Add(conflicting);
        await db.SaveChangesAsync();
        Assert.False((await Change(fixture.Vet, id, Pending, Approved)).Success);
        Assert.Equal(Pending, (await Read(id)).Status);
    }

    [Fact]
    public async Task OnlyStaffCanFinishStartedApprovedAppointment()
    {
        var id = await PendingId(await fixture.NewSlotAsync());
        await using var db = fixture.Open();
        var row = await db.Appointments.SingleAsync(a => a.Id == id);
        row.StartTime = DateTime.Now.AddMinutes(-5);
        row.EndTime = row.StartTime.AddMinutes(30);
        await db.SaveChangesAsync();
        Assert.False((await Change(fixture.Vet, id, Pending, Approved)).Success);
        Assert.False((await Change(fixture.Member, id, Pending, Cancelled)).Success);
        row.Status = Approved;
        await db.SaveChangesAsync();
        Assert.False((await Change(fixture.Member, id, Approved, Cancelled)).Success);
        Assert.False((await Change(fixture.Member, id, Approved, Completed)).Success);
        Assert.True((await Change(fixture.Vet, id, Approved, Completed)).Success);
        Assert.False((await Change(fixture.Admin, id, Completed, Cancelled)).Success);
        Assert.Equal(Completed, (await Read(id)).Status);
    }

    [Fact]
    public async Task InactiveVetCannotManageAssignedAppointment()
    {
        var id = await PendingId(await fixture.NewSlotAsync());
        await using var db = fixture.Open();
        var row = await db.Appointments.SingleAsync(a => a.Id == id);
        row.VeterinarianId = fixture.InactiveVetId;
        await db.SaveChangesAsync();
        Assert.False((await Change(fixture.InactiveVet, id, Pending, Rejected, "Sebep")).Success);
        Assert.False((await Change(fixture.InactiveVet, id, Pending, Cancelled)).Success);
        Assert.False((await Change(fixture.Admin, id, Pending, Approved)).Success);
        Assert.True((await Change(fixture.Admin, id, Pending, Cancelled)).Success);
    }

    private static async Task<AppointmentResult[]> Race(params Func<Task<AppointmentResult>>[] operations)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = operations.Select(async operation =>
        {
            await start.Task;
            return await operation();
        }).ToArray();
        start.SetResult();
        return await Task.WhenAll(tasks);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SimultaneousBookingsReserveExactlyOneSlot(bool samePet)
    {
        var time = await fixture.NewSlotAsync();
        var results = await Race(
            () => Book(time),
            () => samePet ? Book(time, fixture.OtherVetId)
                          : Book(time, pet: fixture.OtherPetId, user: fixture.Other));
        Assert.Single(results, r => r.Success);
        await using var db = fixture.Open();
        Assert.Equal(1, await db.Appointments.CountAsync(a => a.StartTime == time));
    }

    [Fact]
    public async Task SimultaneousDecisionsHaveExactlyOneWinner()
    {
        var id = await PendingId(await fixture.NewSlotAsync());
        var results = await Race(
            () => Change(fixture.Admin, id, Pending, Approved),
            () => Change(fixture.Vet, id, Pending, Rejected, "Dolu"),
            () => Change(fixture.Member, id, Pending, Cancelled));

        Assert.Single(results, r => r.Success);
        var saved = await Read(id);
        Assert.Equal(results[0].Success ? Approved : results[1].Success ? Rejected : Cancelled, saved.Status);
        Assert.Equal(results[1].Success ? "Dolu" : null, saved.RejectionReason);
        Assert.NotNull(saved.UpdatedAt);
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string path,
        Dictionary<string, string>? fields = null)
    {
        fields ??= [];
        fields["__RequestVerificationToken"] = await AppointmentFixture.TokenAsync(client);
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    [Fact]
    public async Task MvcEnforcesAccessAndAntiforgery()
    {
        var id = await PendingId(await fixture.NewSlotAsync());
        var details = $"/Appointments/Details/{id}";
        var approve = $"/Appointments/Approve/{id}";
        using var anonymous = await fixture.ClientAsync();
        var login = await anonymous.GetAsync(details);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Contains("/Identity/Account/Login", login.Headers.Location!.ToString());

        using var other = await fixture.ClientAsync(fixture.Other);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(details)).StatusCode);
        await Post(other, $"/Appointments/Cancel/{id}", new() { ["expectedStatus"] = "Pending" });
        using var member = await fixture.ClientAsync(fixture.Member);
        var html = await member.GetStringAsync(details);
        Assert.DoesNotContain(approve, html);
        Assert.Contains($"/Appointments/Cancel/{id}", html);
        var denied = await Post(member, approve, new() { ["isAdmin"] = "true" });
        Assert.Contains("AccessDenied", denied.Headers.Location!.ToString());

        using var vet = await fixture.ClientAsync(fixture.Vet);
        Assert.Contains(approve, await vet.GetStringAsync(details));
        Assert.Contains((await vet.GetAsync(approve)).StatusCode,
            new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.Equal(HttpStatusCode.BadRequest, (await vet.PostAsync(approve, null)).StatusCode);
        Assert.Equal(Pending, (await Read(id)).Status);

        Assert.Equal(HttpStatusCode.Redirect, (await Post(vet, approve)).StatusCode);
        Assert.Equal(Approved, (await Read(id)).Status);
        await Post(member, $"/Appointments/Cancel/{id}", new() { ["expectedStatus"] = "Approved" });
        Assert.Equal(Cancelled, (await Read(id)).Status);
    }

    [Fact]
    public async Task MvcDisplaysEncodedReasonAndReopensSlot()
    {
        var time = await fixture.NewSlotAsync();
        var id = await PendingId(time);
        using var admin = await fixture.ClientAsync(fixture.Admin);
        using var owner = await fixture.ClientAsync(fixture.Member);
        var slots = $"/Appointments/Slots?serviceId={fixture.ServiceId}&veterinarianId={fixture.VetId}&date={time:yyyy-MM-dd}";
        Assert.DoesNotContain("10:00", await owner.GetStringAsync(slots));
        var reject = $"/Appointments/Reject/{id}";
        await Post(admin, reject, new() { ["rejectionReason"] = " " });
        Assert.Equal(Pending, (await Read(id)).Status);
        await Post(admin, reject, new() { ["rejectionReason"] = "<b>Test</b>" });
        Assert.Equal(Rejected, (await Read(id)).Status);
        foreach (var path in new[] { "/Appointments", $"/Appointments/Details/{id}" })
        {
            var html = await owner.GetStringAsync(path);
            Assert.Contains("&lt;b&gt;Test&lt;/b&gt;", html);
            Assert.DoesNotContain("<b>Test</b>", html);
        }
        Assert.Contains("10:00", await owner.GetStringAsync(slots));
    }

    [Fact]
    public async Task MvcCreatesPendingBookingWithoutTrustingPostedRoleOrStatus()
    {
        var time = await fixture.NewSlotAsync();
        using var owner = await fixture.ClientAsync(fixture.Member);
        var fields = new Dictionary<string, string>
        {
            ["PetId"] = fixture.OtherPetId.ToString(),
            ["ServiceId"] = fixture.ServiceId.ToString(),
            ["VeterinarianId"] = fixture.VetId.ToString(),
            ["Date"] = time.ToString("yyyy-MM-dd"),
            ["StartTime"] = time.ToString("yyyy-MM-ddTHH:mm:ss"),
            ["IsAdmin"] = "true", ["Status"] = "Approved"
        };
        Assert.Equal(HttpStatusCode.OK, (await Post(owner, "/Appointments/Create", fields)).StatusCode);
        fields["PetId"] = fixture.PetId.ToString();
        Assert.Equal(HttpStatusCode.Redirect, (await Post(owner, "/Appointments/Create", fields)).StatusCode);
        await using var db = fixture.Open();
        var saved = await db.Appointments.SingleAsync(a => a.StartTime == time);
        Assert.Equal(fixture.PetId, saved.PetId);
        Assert.Equal(Pending, saved.Status);
    }

    [Fact]
    public async Task MvcShowsExistingRecordOnlyToAuthorizedViewers()
    {
        var id = await PendingId(await fixture.NewSlotAsync());
        await using var db = fixture.Open();
        var row = await db.Appointments.SingleAsync(a => a.Id == id);
        row.Status = Approved;
        row.StartTime = DateTime.Now.AddHours(-1);
        row.EndTime = row.StartTime.AddMinutes(30);
        await db.SaveChangesAsync();
        using var vet = await fixture.ClientAsync(fixture.Vet);
        await Post(vet, $"/Appointments/Complete/{id}");
        Assert.Equal(Completed, (await Read(id)).Status);
        db.ExaminationRecords.Add(new ExaminationRecord { AppointmentId = id, Findings = "Test bulgusu" });
        await db.SaveChangesAsync();

        var details = $"/Appointments/Details/{id}";
        using var owner = await fixture.ClientAsync(fixture.Member);
        Assert.Contains(details + "#examination", await owner.GetStringAsync("/Appointments"));
        Assert.Contains("Test bulgusu", await owner.GetStringAsync(details));
        using var other = await fixture.ClientAsync(fixture.Other);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(details)).StatusCode);
        using var unrelatedVet = await fixture.ClientAsync(fixture.OtherVet);
        Assert.Equal(HttpStatusCode.NotFound, (await unrelatedVet.GetAsync(details)).StatusCode);
    }

    [Theory]
    [InlineData("clinic")]
    [InlineData("hours")]
    [InlineData("service")]
    [InlineData("assignment")]
    public async Task ApprovalRejectsObsoleteSchedule(string change)
    {
        var time = await fixture.NewSlotAsync();
        var id = await PendingId(time);
        await using var db = fixture.Open();
        var row = await db.Appointments.SingleAsync(a => a.Id == id);
        var clinic = new Clinic { Name = "Takvim", Address = "Sakarya", IsActive = change != "clinic" };
        var service = new Service
        {
            Clinic = clinic, Name = "Kontrol", DurationMinutes = 30, IsActive = change != "service"
        };
        var vet = new Veterinarian
        {
            Clinic = clinic, User = new ApplicationUser { FirstName = "Test", LastName = "Hekim" }
        };
        row.Service = service;
        row.Veterinarian = vet;
        db.ClinicWorkingHours.Add(new ClinicWorkingHour
        {
            Clinic = clinic, DayOfWeek = time.DayOfWeek, OpeningTime = new(9, 0),
            ClosingTime = new(17, 0), IsClosed = change == "hours"
        });
        db.VeterinarianAvailabilities.Add(new VeterinarianAvailability
        {
            Veterinarian = vet, Date = DateOnly.FromDateTime(time),
            StartTime = new(9, 0), EndTime = new(17, 0)
        });
        if (change != "assignment")
            db.VeterinarianServices.Add(new VeterinarianService { Veterinarian = vet, Service = service });

        await db.SaveChangesAsync();
        Assert.False((await Change(fixture.Admin, id, Pending, Approved)).Success);
        Assert.Equal(Pending, (await Read(id)).Status);
    }
}
