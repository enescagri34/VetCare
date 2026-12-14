using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetCare.Models;
using Xunit;
using static VetCare.Tests.AppointmentFixture;

namespace VetCare.Tests;

public class SafeguardTests(AppointmentFixture fixture) : IClassFixture<AppointmentFixture>
{
    [Theory]
    [InlineData(AppointmentStatus.Pending)]
    [InlineData(AppointmentStatus.Approved)]
    public async Task ActiveAppointmentProtectsClinicCalendar(AppointmentStatus status)
    {
        var start = await fixture.NewSlotAsync();
        await fixture.AddAppointmentAsync(status, start: start);
        using var admin = await fixture.ClientAsync(fixture.Admin);
        var hours = new Dictionary<string, string>();
        for (var i = 0; i < 7; i++)
        {
            hours[$"Hours[{i}].OpeningTime"] = "09:00";
            hours[$"Hours[{i}].ClosingTime"] = "17:00";
        }

        async Task Reject(string path, Dictionary<string, string> fields)
        {
            var result = await PostAsync(admin, path, fields);
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            Assert.Contains("aktif randevu", await result.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        }

        await Reject("/Clinic", new() { ["Name"] = "Test", ["Address"] = "Test", ["IsActive"] = "false" });
        int day = ((int)start.DayOfWeek + 6) % 7;
        hours[$"Hours[{day}].IsClosed"] = "true";
        await Reject("/ClinicHours", hours);
        hours[$"Hours[{day}].IsClosed"] = "false";
        hours[$"Hours[{day}].OpeningTime"] = "10:15";
        await Reject("/ClinicHours", hours);
        hours[$"Hours[{day}].OpeningTime"] = "09:05";
        await Reject("/ClinicHours", hours);
        hours[$"Hours[{day}].OpeningTime"] = "08:45";
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(admin, "/ClinicHours", hours)).StatusCode);

        await Reject($"/Veterinarians/Edit/{fixture.VetId}", new()
        {
            ["FirstName"] = "Test", ["LastName"] = "Vet", ["IsActive"] = "false"
        });
        var service = new Dictionary<string, string>
        {
            ["Name"] = "Test", ["DurationMinutes"] = "30", ["Price"] = "200", ["IsActive"] = "false"
        };
        await Reject($"/Services/Edit/{fixture.ServiceId}", service);
        service["IsActive"] = "true";
        service["DurationMinutes"] = "45";
        await Reject($"/Services/Edit/{fixture.ServiceId}", service);
        await Reject($"/VeterinarianAssignments/Edit/{fixture.VetId}", new());

        await using var db = fixture.Open();
        var date = DateOnly.FromDateTime(start);
        var availability = await db.VeterinarianAvailabilities.SingleAsync(a =>
            a.Date == date && a.VeterinarianId == fixture.VetId && a.StartTime.Hour == 9);
        await PostAsync(admin, $"/Availability/Delete/{availability.Id}", new());
        Assert.True(await db.VeterinarianAvailabilities.AnyAsync(a => a.Id == availability.Id));
        Assert.True((await db.Clinics.SingleAsync()).IsActive);
        Assert.True((await db.Veterinarians.SingleAsync(v => v.Id == fixture.VetId)).IsActive);
        var saved = await db.Services.SingleAsync(s => s.Id == fixture.ServiceId);
        Assert.True(saved.IsActive);
        Assert.Equal(30, saved.DurationMinutes);
        Assert.True(await db.VeterinarianServices.AnyAsync(v =>
            v.VeterinarianId == fixture.VetId && v.ServiceId == fixture.ServiceId));
    }

    [Fact]
    public async Task CancelledAppointmentDoesNotPreventRemoval()
    {
        await fixture.AddAppointmentAsync(AppointmentStatus.Cancelled, fixture.OtherVetId,
            start: DateTime.Today.AddDays(15));
        using var admin = await fixture.ClientAsync(fixture.Admin);
        var result = await PostAsync(admin, $"/VeterinarianAssignments/Edit/{fixture.OtherVetId}", new());
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        await using var db = fixture.Open();
        Assert.False(await db.VeterinarianServices.AnyAsync(v => v.VeterinarianId == fixture.OtherVetId));
    }

    [Fact]
    public async Task ProductionHidesConfirmationAndRejectsDevelopmentAccounts()
    {
        const string email = "local-admin@example.test";
        const string legacy = "legacy@example.test";
        var password = Guid.NewGuid().ToString("N") + "Az1!";
        var shortPassword = Guid.NewGuid().ToString("N")[..3];
        using var dev = fixture.EnvironmentClient("Development", email, password);
        using var prod = fixture.EnvironmentClient("Production", "should-not-exist@example.test", password);
        var html = await prod.GetStringAsync("/Identity/Account/RegisterConfirmation?email=" + email);
        Assert.DoesNotContain("confirm-link", html);
        Assert.DoesNotContain("/Account/ConfirmEmail?", html);

        await using var db = fixture.Open();
        Assert.False(await db.Users.AnyAsync(u => u.Email == "should-not-exist@example.test"));
        var local = await db.Users.SingleAsync(u => u.Email == email);
        Assert.True(await db.UserClaims.AnyAsync(c => c.UserId == local.Id &&
            c.ClaimType == VetCare.Data.DbInitializer.DevelopmentOnlyClaim));
        var old = new ApplicationUser
        {
            Email = legacy, UserName = legacy, EmailConfirmed = true, FirstName = "Legacy", LastName = "Admin",
            NormalizedEmail = legacy.ToUpperInvariant(), NormalizedUserName = legacy.ToUpperInvariant()
        };
        old.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(old, shortPassword);
        db.Users.Add(old);
        db.UserRoles.Add(new IdentityUserRole<string>
        {
            UserId = old.Id, RoleId = await db.Roles.Where(r => r.Name == RoleNames.Admin).Select(r => r.Id).SingleAsync()
        });
        await db.SaveChangesAsync();

        const string path = "/Identity/Account/Login";
        static Task<HttpResponseMessage> Login(HttpClient client, string username, string secret) =>
            PostAsync(client, path, new() { ["Input.Email"] = username, ["Input.Password"] = secret }, path);

        Assert.Equal(HttpStatusCode.OK, (await Login(prod, email, password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(prod, legacy, shortPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await prod.GetAsync("/Admin")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Login(dev, legacy, shortPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await dev.GetAsync("/Admin")).StatusCode);
        using var second = fixture.EnvironmentClient("Development", email, password);
        Assert.Equal(HttpStatusCode.Redirect, (await Login(second, email, password)).StatusCode);
    }
}
