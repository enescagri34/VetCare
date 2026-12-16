# VetCare teknik rehberi ve canlı demo

[Proje raporu](../README.md) · [Gereksinim matrisi](REQUIREMENTS_CHECKLIST.md) · [Teknik doğrulama raporu](FINAL_CHECKLIST.md)

## 1. Kaynak kod ve işlem akışı

Bu bölüm bir randevu isteğinin MVC, REST veya MCP üzerinden alınmasından SQL’e kaydedilmesine kadar kullanılan sınıfları ve denetimleri gösterir.

### İstekten ekrana

| Konu | Dosya ve kod parçası | Uygulama davranışı |
| --- | --- | --- |
| MVC | [Program.cs](../VetCare/VetCare/Program.cs) · `pattern: "{controller=Home}/{action=Index}/{id?}"` | /Appointments/Details/6 isteğinde controller, action ve id ayrılır. Hiç yol verilmezse Home/Index açılır. |
| Controller, Model ve View | [AppointmentsController.Edit](../VetCare/VetCare/Controllers/AppointmentsController.cs) · `return View("Create", model);` · [form](../VetCare/VetCare/Views/Appointments/Create.cshtml) | Controller erişilebilir Appointment kaydını bulur. Modelin alanlarını forma taşır. Razor aynı şablonda düzenleme başlığını ve butonunu seçer. |
| ViewModel | [AppointmentFormViewModel](../VetCare/VetCare/ViewModels/AppointmentFormViewModel.cs) · `[BindNever] public int? EditingId { get; set; }` | Formun ihtiyaç duyduğu seçenek listeleri ve sürüm bilgisi ayrı tutulur. Hedef kimliği rotadan gelir. Fiyat ve durum istemciden atanmaz. |
| İstemci ve sunucu doğrulaması | [form modeli](../VetCare/VetCare/ViewModels/AppointmentFormViewModel.cs) · `[StringLength(500)]` ve [POST Edit](../VetCare/VetCare/Controllers/AppointmentsController.cs) · `if (ModelState.IsValid)` | Tarayıcı hızlı geri bildirim verir. JavaScript devre dışı kalsa bile sunucu uzunluk, tarih, erişim ve zaman uygunluğunu denetler. |
| AJAX | [booking.js](../VetCare/VetCare/wwwroot/js/booking.js) · `slotsRequest?.abort()` ve `if (current.signal.aborted) return;` | Kullanıcı hızla tarih değiştirirse tarayıcı önceki isteği iptal eder. Dönen eski veri yeni seçimin üzerine yazılmaz. |
| Servis katmanı | [AppointmentService](../VetCare/VetCare/Services/AppointmentService.cs) · `private async Task<AppointmentResult> SaveAsync(` | CreateAsync ve EditAsync ortak kayıt algoritmasına girer. Düzenleme sırasında servis mevcut kaydı ve sürümünü de denetler. |
| Dependency Injection | [Program](../VetCare/VetCare/Program.cs) · `builder.Services.AddScoped<AppointmentService>();` ve [ClinicTools](../VetCare/VetCare/MCP/Tools/ClinicTools.cs) · `ClinicTools(AppointmentService appointments, PetHistoryService history)` | DI container istemin kapsamındaki servis örneklerini kurucuya verir. DbContext de bu kapsamı paylaşır. Paralel isteklerin izlenen nesneleri ayrıdır. |

### Modelden SQL’e

| Konu | Dosya ve kod parçası | Veri modeli ve sorgular |
| --- | --- | --- |
| Code First | [Appointment.cs](../VetCare/VetCare/Models/Appointment.cs) · `public int PetId` ve [ApplicationDbContext](../VetCare/VetCare/Data/ApplicationDbContext.cs) · `.HasOne(a => a.Pet)` | C# özellikleri sütunları, Fluent API ilişkileri tanımlar. Randevunun sahibi hayvan üzerinden bulunur. |
| Migration | [AddVetCareDomain](../VetCare/VetCare/Data/Migrations/20261207220850_AddVetCareDomain.cs) · `migrationBuilder.CreateTable(` | EF model farkından Up ve Down işlemleri üretir. database update, geçmiş tablosuna bakarak eksikleri uygular. Yeni bir sorgu veya ekran tablo değişikliği gerektirmez. |
| ApplicationDbContext | [Data/ApplicationDbContext.cs](../VetCare/VetCare/Data/ApplicationDbContext.cs) · `IdentityDbContext<ApplicationUser>`, `public DbSet<Appointment> Appointments` | Identity ve klinik varlıkları aynı bağlamdadır. OnModelCreating anahtarları ve ilişkileri kurar. SaveChangesAsync izlenen değişiklikleri yazar. |
| Bileşik anahtar | [OnModelCreating](../VetCare/VetCare/Data/ApplicationDbContext.cs) · `.HasKey(vs => new` ve `vs.VeterinarianId`, `vs.ServiceId` | Aynı hizmet aynı hekime ikinci kez bağlanamaz. Farklı hekimler aynı hizmeti verebilir. |
| LINQ | [CatalogApiController](../VetCare/VetCare/Controllers/Api/CatalogApiController.cs) · `query.Where(s => s.DurationMinutes >= filter.MinDuration)` | IQueryable ifadesine filtre eklenir. EF, desteklediği ifadeleri SQL’e çevirir. Önce tüm tabloyu belleğe almak gereksizdir. |
| İstatistikler | [DashboardService.AdminAsync](../VetCare/VetCare/Services/DashboardService.cs) · `.SumAsync(a => a.Price, ct)` | Toplamdan önce Completed filtresi vardır. Bir hizmetin bugünkü katalog fiyatı yerine randevuya kaydedilmiş tutar kullanılır. |
| Tek muayene | [ExaminationService.SaveAsync](../VetCare/VetCare/Services/ExaminationService.cs) · `Completed(user).Where(a => a.Id == appointmentId)` | İlk koşul yetkili ve tamamlanmış randevudur. Benzersiz AppointmentId ikinci muayene satırını engeller. Sorgu randevu kimliğini kullanır. |

### Kimlik ve güvenlik

| Konu | Dosya ve kod parçası | Güvenlik denetimi |
| --- | --- | --- |
| Identity | [Register.OnPostAsync](../VetCare/VetCare/Areas/Identity/Pages/Account/Register.cshtml.cs) · `_userManager.AddToRoleAsync(` ve `user, RoleNames.Member` | Parola UserManager aracılığıyla özetlenir. Kayıt ve rol ataması bir işlem içindedir. Formdan Admin rolü seçilemez. |
| Authentication | [Login.OnPostAsync](../VetCare/VetCare/Areas/Identity/Pages/Account/Login.cshtml.cs) · `_signInManager.PasswordSignInAsync(` | Kimlik ve parola doğrulanır. Başarılı girişte tarayıcı için oturum çerezi oluşur. Kilitlenme ve iki faktör sonuçları ayrı işlenir. |
| Authorization ve üç rol | [RoleNames](../VetCare/VetCare/Models/RoleNames.cs) · `Admin`, `Member`, `Veterinarian` ve [AppointmentsController.Delete](../VetCare/VetCare/Controllers/AppointmentsController.cs) · `Authorize(Roles = RoleNames.Admin)` | Kimliği doğrulanan kişinin hangi işlemleri yapabileceği belirlenir. Hekim onay verebilir. Sahip kendi randevusunu düzenleyebilir. Kalıcı silme yöneticiye aittir. |
| IDOR | [AccessibleAppointments](../VetCare/VetCare/Services/AppointmentService.cs) · `query.Where(a => a.Pet.OwnerId == userId)` | Kullanıcı adres çubuğundaki kimliği değiştirirse yalnızca kendi kayıtları içinden arama yapılır. Başka üyeye ait kimlik de olmayan kimlik gibi 404 verir. |
| CSRF | [AppointmentsController](../VetCare/VetCare/Controllers/AppointmentsController.cs) · `[HttpPost, ValidateAntiForgeryToken]` | Form Tag Helper gizli token oluşturur. MVC onu çerezle birlikte doğrular. Başka bir site kullanıcının açık oturumuna dayanarak silme yaptıramaz. |
| XSS | [booking.js](../VetCare/VetCare/wwwroot/js/booking.js) · `item.textContent = value` ve [FinalTests](../VetCare/VetCare.Tests/FinalTests.cs) · `Assert.Contains("&lt;script&gt;marker"` | Kullanıcı metni DOM’a metin olarak eklenir. Razor’ın notu HTML kodladığı da test edilir. |
| Değerlendirme istisnası | [DbInitializer.SeedAsync](../VetCare/VetCare/Data/DbInitializer.cs) · `if (!isDevelopment)`, [AccountConfirmation](../VetCare/VetCare/Data/AccountConfirmation.cs) · `config.GetValue<bool>("Evaluation:Enabled")` | İlk kurulumda özel hesap işaretlenir. Girişte profil ve adres doğrulanır. Normal kullanıcıların şifre doğrulayıcıları korunur. |

### HTTP üzerinden veri paylaşımı

| Konu | Dosya ve kod parçası | Örnek açıklama |
| --- | --- | --- |
| REST | [PetsApiController](../VetCare/VetCare/Controllers/Api/PetsApiController.cs) · `HttpGet("{id:int}/health-history")` | URI bir hayvanın geçmişini tanımlar. GET okur. Yeni randevu POST ile oluşturulur. İstemci HTML yerine JSON alır. |
| DTO | [ApiDtos.cs](../VetCare/VetCare/DTOs/ApiDtos.cs) · `public record AvailableSlotDto(DateTime StartTime, DateTime EndTime);` | Saat istemcisi yalnızca başlangıç ve bitiş alır. EF ilişkileri, kullanıcı tablosu ve parola özeti taşınmaz. |
| HTTP kodları | [AppointmentsApiController](../VetCare/VetCare/Controllers/Api/AppointmentsApiController.cs) · `return CreatedAtAction(nameof(Details), new { id }, result.Created);` | 201 ve Location yeni kaydı gösterir. Gövdesiz başarı 204, geçersiz giriş 400, kimlik eksikliği 401, yetki engeli 403, bulunamayan kayıt 404, çakışma 409. |
| Opak Bearer | [AuthApiController.Token](../VetCare/VetCare/Controllers/Api/AuthApiController.cs) · `settings.BearerTokenProtector.Protect(` ve [ApiConfiguration](../VetCare/VetCare/Controllers/Api/ApiConfiguration.cs) · `TimeSpan.FromMinutes(30)` | İstemci süreli bileti taşır. İçeriği sunucu Data Protection ile açar. Kaydedilmiş bir JWT ayrıştırıcısı veya OAuth sunucusu yoktur. |

### Randevuda yarış koşulu

[AppointmentService.cs](../VetCare/VetCare/Services/AppointmentService.cs) içindeki `FindSlotsAsync` uygun başlangıçları hesaplar. Bu liste görüntülendikten sonra başka bir istemci aynı saati seçebilir. `SaveAsync` kayıt anında uygunluğu tekrar kontrol eder. `ChangeStatusAsync` izin verilen durum geçişlerini uygular.

| Konu | Kaynaktaki ifade | Beklenen sonuç |
| --- | --- | --- |
| Çakışma | `a.StartTime < end && a.EndTime > start` | 10.00–10.30 doluyken 10.15 çakışır, 10.30 serbest olabilir. Hem hekim hem hayvan sorgulanır. |
| Serializable | `IsolationLevel.Serializable` | SQL Server okunan aralığa yarışan yazmaların tutarsız sonuç oluşturmasını önler. Daha fazla bekleme veya kilitlenme maliyeti vardır. |
| Eşzamanlılık | `SqlException { Number: 1205 }` ve [ConcurrentEditAndCreateAllowOnlyOneReservation](../VetCare/VetCare.Tests/FinalTests.cs) · `Assert.Single(results, r => r.Success)` | İki ayrı DbContext aynı saate yazar. Biri uygunluk veya kilit çakışması sonucu kaybeder. Test kazanan sayısını ve SQL’deki satır sayısını ayrı doğrular. |
| Düzenleme | `var excludedId = editingId ?? pending?.Id;` ve `Version(original) != version` | Kayıt kendisiyle çakışmaz. Kullanıcının eski bir sekmeden yeni değişiklikleri ezmesi engellenir. Fiyat, süre veya program değişince yeniden onay gerekir. |
| Durum makinesi | `AppointmentStatus.Approved when staff && !upcoming` · `AllowedTransitions` | Görevli, başlayan onaylı randevuyu tamamlayabilir. Geçiş POST’ta yeniden doğrulanır. Üyenin yetkisi daha dardır. |
| İptal ve silme | `.ExecuteDeleteAsync(ct)` · `DeleteAsync` | İptal kayıt bırakır ve saati açar. Muayenesi bulunmayan iptal veya ret kaydı için yöneticinin onaylı silme isteği fiziksel silme yapar. |

### MCP ve otomatik testler

| Konu | Dosya ve kod parçası | Açıklama |
| --- | --- | --- |
| MCP | [McpConfiguration](../VetCare/VetCare/MCP/McpConfiguration.cs) · `builder.Services.AddMcpServer()` | Bir istemcinin sunucudaki araçları ortak protokolle öğrenip çağırmasını sağlar. Inspector istemci olarak yeterlidir. |
| Tool discovery | [ClinicTools](../VetCare/VetCare/MCP/Tools/ClinicTools.cs) · `[McpServerTool(Name = "get_pet_vaccination_schedule"` ve [DiscoveryShowsOnlyThreeToolsAndCorrectInputSchemas](../VetCare/VetCare.Tests/McpTests.cs) | Modern oturumda server/discover sunucuyu, tools/list izinli araçları ve girdi şemalarını bildirir. Çağrı tools/call ile yapılır. |
| Streamable HTTP | [McpConfiguration](../VetCare/VetCare/MCP/McpConfiguration.cs) · `.WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)` | MCP mesajları HTTP üzerinden aynı adrese gelir. Sunucu önceki isteğin kullanıcısına güvenmez. Her isteğin yetkisi yeniden doğrulanır. |
| Üç giriş, ortak kural | [MVC](../VetCare/VetCare/Controllers/AppointmentsController.cs), [REST](../VetCare/VetCare/Controllers/Api/AppointmentsApiController.cs), [MCP](../VetCare/VetCare/MCP/Tools/ClinicTools.cs) · `appointments.CreateAsync(user, petId, veterinarianId, serviceId, start,` | Her giriş parametreleri ve kimliği aynı AppointmentService işlemine taşır. Düzenleme ve silme yalnızca MVC’de sunulur. |
| MCP yazma güvenliği | [ClinicTools.Create](../VetCare/VetCare/MCP/Tools/ClinicTools.cs) · `[Authorize(Roles = ApiAccess.Owners)]`, [Program](../VetCare/VetCare/Program.cs) · `app.MapMcp("/mcp").RequireAuthorization(ApiAccess.Policy)` | Bilet, araç yetkisi, sahiplik ve takvim ayrı denetlenir. Araç adı veya ReadOnly işareti güvenlik sınırı oluşturmaz. |
| Otomatik test | [AppointmentFixture](../VetCare/VetCare.Tests/AppointmentFixture.cs) · `await context.Database.MigrateAsync();` ve `await db.Database.EnsureDeletedAsync();` | Her fixture kendi GUID’li LocalDB veritabanını kurar. WebApplicationFactory içinden gerçek HTTP işlem hattına istek yapılır. Temizlemeden önce test veritabanı öneki doğrulanır. |

## 2. Kurulum ve demo verisi

1. [Kurulum talimatlarının](../README.md) 25–27. bölümlerini ayrı bir LocalDB veritabanıyla uygulayın. Uygulamayı `https` profiliyle başlatın. Admin, Member ve Veterinarian için ayrı tarayıcı profilleri kullanın.
2. Admin panelinde aktif bir klinik tanımlayın. Hafta içi çalışma saatlerini 09.00–18.00 olarak kaydedin. Genel Muayene hizmetini 30 dakika ve 750 TL olarak oluşturun.
3. İç Hastalıkları uzmanlığını ve Elif Örnek adlı hekimi tanımlayın. Hekimi hizmetle eşleştirin. Aşağıdaki yöntemle seçtiğiniz gün için 09.00–13.00 müsaitliği ekleyin.
4. Deniz Demo adına üye olun ve Misket’i kaydedin. Yetkili hesapla örnek bir aşı ekleyin. Uygulama tarihi için bugünden 14 gün önceyi, sonraki doz için 14 gün sonrayı seçin.
5. [Inspector bağlantısını](mcp/README.md) üye hesabıyla kurun. 10.00, 10.15 ve 11.00 başlangıçlarının boş olduğunu doğrulayın. Yalnızca örnek veriler kullanın. Parolaları ve erişim belirteçlerini paylaşmayın.

### Tarih ve kayıt kimlikleri

[REST istekleri](api/README.md) ve [Inspector örnekleri](mcp/tool-examples.md) önceki oturumlara ait tarih ve kimlikler içerir. Hafta içi çalışan bir klinik için aşağıdaki PowerShell komutları bugünden sonraki ilk hafta içi günü ve o günün 11.00 başlangıcını verir.

```powershell
$gun = (Get-Date).Date.AddDays(1)
while ($gun.DayOfWeek -in @([DayOfWeek]::Saturday, [DayOfWeek]::Sunday)) {
    $gun = $gun.AddDays(1)
}
$env:VETCARE_DATE = $gun.ToString("yyyy-MM-dd")
$env:VETCARE_DATE
$gun.AddHours(11).ToString("yyyy-MM-ddTHH:mm:ss")
```

Klinik o gün kapalıysa veya hekimin takvimi doluysa önümüzdeki 90 gün içinde uygun başka bir gün seçin. Hekim müsaitliği, MVC, REST ve MCP için aynı tarihi kullanın.

- [VetCare.http](../VetCare.http) için Visual Studio’yu `VETCARE_DATE` değişkenini alacak şekilde bu oturumdan başlatın. Postman kullanıyorsanız `date` alanını güncelleyin. Her iki istemcide de hizmet, hekim ve hayvan kimliklerini yerel kayıtlarla eşleştirin.
- Inspector’da `date` alanına ilk çıktıyı girin. `startTime` için uygun saatler yanıtından yerel bir başlangıç seçin. İkinci çıktıyı yalnızca 11.00 boşsa kullanın. Sonuna `Z` eklemeyin.

## 3. On dakikalık canlı demo

| Süre | İşlem | Beklenen sonuç |
| --- | --- | --- |
| 00.00–01.30 | Admin ile giriş yapın. Klinik saatlerini, hizmeti, hekim eşleştirmesini ve müsaitliği açın. | Aktif hekim seçilen gün Genel Muayene hizmeti için uygundur. |
| 01.30–03.00 | Üye hesabıyla iki sekmede Misket için aynı hekim, hizmet ve günü seçin. İlkinde 10.00, diğerinde 10.15 seçiliyken yalnızca ilk formu gönderin. | 10.00–10.30 talebi `Pending` durumundadır. |
| 03.00–04.00 | Atanmış hekimle talebi onaylayın. İkinci formu yenilemeden üyenin randevu listesini açın. | İlk talep `Approved` durumundadır. |
| 04.00–05.00 | İkinci sekmedeki 10.15 formunu gönderin. | Sunucu çakışmayı reddeder. Tek randevu görünür. Bitişe komşu 10.30 başlangıcı uygundur. |
| 05.00–06.00 | `GET /api/services?search=Genel&minDuration=15` ve kimliksiz `GET /api/appointments` sorgularını çalıştırın. Üye kimliğiyle 10.15 talebini tekrar gönderin. | Hizmet filtresi 200, kimliksiz sorgu 401, çakışan talep 409 döndürür. |
| 06.00–07.30 | Inspector’da `tools/list` çağırın. `get_available_appointment_slots` için `serviceId`, `veterinarianId` ve `date` girin. `get_pet_vaccination_schedule` için Misket’in `petId` değerini kullanın. | Üç araç, uygun başlangıçlar, aşı geçmişi ve yaklaşan doz görünür. |
| 07.30–09.00 | Kullanıcı onayıyla `create_appointment` aracına hayvan, hekim ve hizmet kimlikleriyle uygun 11.00 başlangıcını gönderin. Aynı çağrıyı tekrarlayın. | İlk çağrı 750 TL tutarında bekleyen kayıt oluşturur. Tekrarda `SlotUnavailable` döner. Toplam iki randevu kalır. |
| 09.00–10.00 | [ER diyagramında](diagrams/erd.svg) randevu ve muayene ilişkisini, ardından [test sonuçlarını](FINAL_CHECKLIST.md) inceleyin. | Her randevuya en fazla bir muayene bağlanır. |

Tamamlanmış örnek randevu yoksa [sağlık geçmişi ekranını](screenshots/history.png) kullanın. Demo sonunda oturumları kapatın. Yalnızca demo için oluşturduğunuz geçici Inspector yapılandırmasını ve değerlendirme ayarlarını kaldırın.
