using System.Net;
using Microsoft.EntityFrameworkCore;
using VetCare.Models;
using Xunit;
using static VetCare.Tests.AppointmentFixture;

namespace VetCare.Tests;

public class VaccinationTests(AppointmentFixture fixture) : IClassFixture<AppointmentFixture>
{
    private Dictionary<string, string> Form(string name) => new()
    {
        ["PetId"] = fixture.PetId.ToString(), ["VeterinarianId"] = fixture.VetId.ToString(),
        ["VaccineName"] = name, ["VaccinationDate"] = DateTime.Today.ToString("yyyy-MM-dd"),
        ["NextDoseDate"] = DateTime.Today.AddDays(14).ToString("yyyy-MM-dd")
    };

    [Theory]
    [InlineData(AppointmentStatus.Approved)]
    [InlineData(AppointmentStatus.Completed)]
    public async Task AssignedVetCanCreateAndEditWithoutChangingOwnerOrVet(AppointmentStatus status)
    {
        await fixture.AddAppointmentAsync(status, start: DateTime.Today.AddHours(9));
        var name = $"Dose-{status}";
        using var vet = await fixture.ClientAsync(fixture.Vet);
        var response = await PostAsync(vet, "/Vaccinations/Create", Form(name), "/Vaccinations/Create");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = fixture.Open();
        var id = await db.VaccinationRecords.Where(v => v.VaccineName == name).Select(v => v.Id).SingleAsync();
        var update = Form(name + "-2");
        update["VeterinarianId"] = fixture.OtherVetId.ToString();
        update["PetId"] = fixture.OtherPetId.ToString();
        var edit = $"/Vaccinations/Edit/{id}";
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(vet, edit, update, edit)).StatusCode);
        var saved = await db.VaccinationRecords.SingleAsync(v => v.Id == id);
        Assert.Equal(fixture.PetId, saved.PetId);
        Assert.Equal(fixture.VetId, saved.VeterinarianId);
        Assert.Equal(name + "-2", saved.VaccineName);
    }

    [Theory]
    [InlineData("PetId")]
    [InlineData("VeterinarianId")]
    [InlineData("VaccinationDate")]
    [InlineData("NextDoseDate")]
    public async Task InvalidOrUnauthorizedVaccinationIsNotCreated(string field)
    {
        await fixture.AddAppointmentAsync();
        await fixture.AddAppointmentAsync(AppointmentStatus.Pending, petId: fixture.OtherPetId);
        using var vet = await fixture.ClientAsync(fixture.Vet);
        var data = Form(field);
        if (field == "PetId") data[field] = fixture.OtherPetId.ToString();
        if (field == "VeterinarianId") data[field] = fixture.OtherVetId.ToString();
        if (field == "VaccinationDate") data.Remove(field);
        if (field == "NextDoseDate") data[field] = data["VaccinationDate"];
        var response = await PostAsync(vet, "/Vaccinations/Create", data);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = fixture.Open();
        Assert.False(await db.VaccinationRecords.AnyAsync(v => v.VaccineName == field));
    }

    [Fact]
    public async Task AnotherVetCannotEditEvenWithAnAppointmentForTheSamePet()
    {
        await fixture.AddAppointmentAsync(vetId: fixture.OtherVetId);
        await using var db = fixture.Open();
        var record = new VaccinationRecord
        {
            PetId = fixture.PetId, VeterinarianId = fixture.VetId, VaccineName = "PrivateDose",
            VaccinationDate = DateOnly.FromDateTime(DateTime.Today)
        };
        db.Add(record);
        await db.SaveChangesAsync();
        using var other = await fixture.ClientAsync(fixture.OtherVet);
        var edit = $"/Vaccinations/Edit/{record.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(edit)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(other, edit, Form("Other"))).StatusCode);
        Assert.DoesNotContain("PrivateDose", await other.GetStringAsync("/Vaccinations"));
        await db.Entry(record).ReloadAsync();
        Assert.Equal("PrivateDose", record.VaccineName);
    }

    [Fact]
    public async Task InactiveVetCannotCreateOrEdit()
    {
        await fixture.AddAppointmentAsync(vetId: fixture.InactiveVetId);
        using var client = await fixture.ClientAsync(fixture.InactiveVet);
        var fields = Form("Inactive");
        fields["VeterinarianId"] = fixture.InactiveVetId.ToString();
        var denied = await PostAsync(client, "/Vaccinations/Create", fields);
        Assert.Contains("AccessDenied", denied.Headers.Location!.OriginalString);
        await using var db = fixture.Open();
        Assert.False(await db.VaccinationRecords.AnyAsync(v => v.VaccineName == "Inactive"));
        var record = new VaccinationRecord
        {
            PetId = fixture.PetId, VeterinarianId = fixture.InactiveVetId, VaccineName = "PriorDose",
            VaccinationDate = DateOnly.FromDateTime(DateTime.Today)
        };
        db.Add(record);
        await db.SaveChangesAsync();
        var response = await PostAsync(client, $"/Vaccinations/Edit/{record.Id}", fields);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OwnerCanSeeOnlyOwnVaccinationsAndMedicalHistory()
    {
        var id = await fixture.AddAppointmentAsync();
        using var vet = await fixture.ClientAsync(fixture.Vet);
        var date = DateTime.Today.AddDays(7);
        var submitted = await PostAsync(vet, $"/Examinations/Create/{id}",
            new() { ["Findings"] = "Sample", ["FollowUpDate"] = date.ToString("yyyy-MM-dd") });
        Assert.Equal(HttpStatusCode.Redirect, submitted.StatusCode);
        await PostAsync(vet, "/Vaccinations/Create", Form("MyVaccine"));
        using var admin = await fixture.ClientAsync(fixture.Admin);
        var fields = Form("OtherVaccine");
        fields["PetId"] = fixture.OtherPetId.ToString();
        await PostAsync(admin, "/Vaccinations/Create", fields);

        using var owner = await fixture.ClientAsync(fixture.Member);
        var html = await owner.GetStringAsync("/Vaccinations");
        Assert.Contains("MyVaccine", html);
        Assert.DoesNotContain("OtherVaccine", html);
        Assert.DoesNotContain("/Vaccinations/Edit/", html);
        var denied = await PostAsync(owner, "/Vaccinations/Create", fields);
        Assert.Contains("AccessDenied", denied.Headers.Location!.OriginalString);

        var path = $"/Pets/History/{fixture.PetId}";
        Assert.Contains(path, await owner.GetStringAsync("/Pets"));
        var history = await owner.GetStringAsync(path);
        Assert.Contains("MyVaccine", history);
        Assert.Contains(date.ToString("dd.MM.yyyy"), history);
        Assert.Contains(date.AddDays(7).ToString("dd.MM.yyyy"), history);
        Assert.Contains($"/Examinations/Details/{id}", history);
        Assert.Contains($"/Appointments/Details/{id}", history);
        Assert.DoesNotContain("OtherVaccine", history);
        var other = $"/Pets/History/{fixture.OtherPetId}";
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(other)).StatusCode);
        Assert.Contains("OtherVaccine", await admin.GetStringAsync(other));
    }
}
