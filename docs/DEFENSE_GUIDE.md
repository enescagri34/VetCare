# VetCare savunma rehberi

**Ana anlatım.** Bir üyenin Misket için yarın saat 10.00’a 30 dakikalık muayene aldığını düşün. Formdaki seçimler hangi veritabanı kaydını değiştiriyor, kimin değiştirebildiği nerede kontrol ediliyor, aynı saati ikinci kişi isterse ne oluyor? Bu üç sorunun yanıtını kodda göster.

[Proje raporu](../README.md) · [Gereksinimler](REQUIREMENTS_CHECKLIST.md) · [Gerçek MCP oturumu](mcp/tool-examples.md)

## 1. Kodu izleme haritası

Bağlantılar doğrudan kaynak dosyalara gider. Şu kısa parçaları editörde arat. Bazıları tek bir ifade veya özniteliktir. Çevresindeki yetki ve hata yollarını da incele.

### İstekten ekrana

| Konu | Dosya ve kod parçası | Savunmada anlatılacak davranış |
| --- | --- | --- |
| MVC | [Program.cs](../VetCare/VetCare/Program.cs) · `pattern: "{controller=Home}/{action=Index}/{id?}"` | /Appointments/Details/6 isteğinde controller, action ve id ayrılır. Hiç yol verilmezse Home/Index açılır. |
| Controller, Model ve View | [AppointmentsController.Edit](../VetCare/VetCare/Controllers/AppointmentsController.cs) · `return View("Create", model);` · [form](../VetCare/VetCare/Views/Appointments/Create.cshtml) | Controller erişilebilir Appointment kaydını bulur. Modelin alanlarını forma taşır. Razor aynı şablonda düzenleme başlığını ve butonunu seçer. |
| ViewModel | [AppointmentFormViewModel](../VetCare/VetCare/ViewModels/AppointmentFormViewModel.cs) · `[BindNever] public int? EditingId { get; set; }` | Formun ihtiyaç duyduğu seçenek listeleri ve sürüm bilgisi ayrı tutulur. Hedef kimliği rotadan gelir. Fiyat ve durum istemciden atanmaz. |
| İki katmanlı validation | [form modeli](../VetCare/VetCare/ViewModels/AppointmentFormViewModel.cs) · `[StringLength(500)]` ve [POST Edit](../VetCare/VetCare/Controllers/AppointmentsController.cs) · `if (ModelState.IsValid)` | Tarayıcı hızlı geri bildirim verir. JavaScript devre dışı kalsa bile sunucu uzunluk, tarih, erişim ve zaman uygunluğunu denetler. |
| AJAX | [booking.js](../VetCare/VetCare/wwwroot/js/booking.js) · `slotsRequest?.abort()` ve `if (current.signal.aborted) return;` | Kullanıcı hızla tarih değiştirirse eski isteği iptal ederim. Dönen eski veri yeni seçimin üzerine yazılmaz. |
| Servis katmanı | [AppointmentService](../VetCare/VetCare/Services/AppointmentService.cs) · `private async Task<AppointmentResult> SaveAsync(` | CreateAsync ve EditAsync ortak kayıt algoritmasına girer. Değişiklikte ayrıca eski kaydı ve sürümünü kontrol ederim. |
| Dependency Injection | [Program](../VetCare/VetCare/Program.cs) · `builder.Services.AddScoped<AppointmentService>();` ve [ClinicTools](../VetCare/VetCare/MCP/Tools/ClinicTools.cs) · `ClinicTools(AppointmentService appointments, PetHistoryService history)` | DI container istemin kapsamındaki servis örneklerini kurucuya verir. DbContext de bu kapsamı paylaşır. Paralel isteklerin izlenen nesneleri ayrıdır. |

### Modelden SQL’e

| Konu | Dosya ve kod parçası | Ne açıklamalı? |
| --- | --- | --- |
| Code First | [Appointment.cs](../VetCare/VetCare/Models/Appointment.cs) · `public int PetId` ve [ApplicationDbContext](../VetCare/VetCare/Data/ApplicationDbContext.cs) · `.HasOne(a => a.Pet)` | C# özellikleri sütunları, Fluent API ilişkileri tanımlar. Randevunun sahibi hayvan üzerinden bulunur. |
| Migration | [AddVetCareDomain](../VetCare/VetCare/Data/Migrations/20261207220850_AddVetCareDomain.cs) · `migrationBuilder.CreateTable(` | EF model farkından Up ve Down işlemleri üretir. database update, geçmiş tablosuna bakarak eksikleri uygular. Yeni bir sorgu veya ekran tablo değişikliği gerektirmez. |
| ApplicationDbContext | [Data/ApplicationDbContext.cs](../VetCare/VetCare/Data/ApplicationDbContext.cs) · `IdentityDbContext<ApplicationUser>`, `public DbSet<Appointment> Appointments` | Identity ve klinik varlıkları aynı bağlamdadır. OnModelCreating anahtarları ve ilişkileri kurar. SaveChangesAsync izlenen değişiklikleri yazar. |
| Bileşik anahtar | [OnModelCreating](../VetCare/VetCare/Data/ApplicationDbContext.cs) · `.HasKey(vs => new` ve `vs.VeterinarianId`, `vs.ServiceId` | Aynı hizmet aynı hekime ikinci kez bağlanamaz. Farklı hekimler aynı hizmeti verebilir. |
| LINQ | [CatalogApiController](../VetCare/VetCare/Controllers/Api/CatalogApiController.cs) · `query.Where(s => s.DurationMinutes >= filter.MinDuration)` | IQueryable ifadesine filtre eklenir. EF, desteklediği ifadeleri SQL’e çevirir. Önce tüm tabloyu belleğe almak gereksizdir. |
| İstatistikler | [DashboardService.AdminAsync](../VetCare/VetCare/Services/DashboardService.cs) · `.SumAsync(a => a.Price, ct)` | Toplamdan önce Completed filtresi vardır. Bir hizmetin bugünkü katalog fiyatı yerine randevuya kaydedilmiş tutar kullanılır. |
| Tek muayene | [ExaminationService.SaveAsync](../VetCare/VetCare/Services/ExaminationService.cs) · `Completed(user).Where(a => a.Id == appointmentId)` | İlk koşul yetkili ve tamamlanmış randevudur. Benzersiz AppointmentId ikinci muayene satırını engeller. Ayrı muayene kimliği sanıp yanlış kaydı açma. |

### Kimlik ve güvenlik

| Konu | Dosya ve kod parçası | Neyi korur? |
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

[AppointmentService.cs](../VetCare/VetCare/Services/AppointmentService.cs) içinde **FindSlotsAsync → SaveAsync → ChangeStatusAsync** metotlarını aç. Müsaitlik gösterildikten sonra ikinci bir istemci aynı saati seçebilir.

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

## 2. Öğretim elemanının sorabileceği 36 soru

1. **Neden MVC?** Sunucu tarafında HTML üretip doğrulama ve yetkilendirmeyi ASP.NET Core içinde tutabiliyorum.
2. **Identity neden Razor Pages?** Kimlik akışları PageModel ve OnPostAsync üzerinden çalışıyor. Klinik işlemlerini MVC controller’ları yürütüyor.
3. **ViewModel neden gerekli?** Formun seçenek listeleri ve girdi sınırları kalıcı tablonun ihtiyaçlarından farklı.
4. **Scoped ne kadar yaşar?** Bu uygulamada bir HTTP isteği boyunca aynı kapsam içinde kullanılır.
5. **DbContext neden singleton yapılmaz?** Değişiklik takibi istekler arasında karışır ve aynı örnekte paralel sorgu güvenli değildir.
6. **Migration’ın uygulandığını nasıl anlarsın?** EF migration geçmişini ve kurulan tabloları kontrol ederim. Model farkını has-pending-model-changes ile denetlerim.
7. **Neden yeni migration yok?** Var olan ilişkiler, fiyat, süre ve zaman damgaları yeterliydi. Şema değişmedi.
8. **Bir kullanıcı kaç hekim profiline sahip olabilir?** En fazla bir. Veterinarians.UserId benzersiz.
9. **Hekim birden çok hizmet verebilir mi?** Evet, VeterinarianServices satırları eşleşme çiftlerini saklar.
10. **Klinik neden silinemiyor?** Tek klinik varsayımı var. Aynı kayıt güncellenir, geçerli randevular korunur.
11. **LINQ ne zaman SQL olur?** EF sorgusu örneğin ToListAsync veya CountAsync ile yürütüldüğünde.
12. **AsNoTracking ne kazandırır?** Salt okunan nesneler için değişiklik izleyicisinin maliyetini azaltır.
13. **Giriş yapmak her kaydı açar mı?** Hayır. Rolün ardından kullanıcı ile hedef satırın ilişkisi kontrol edilir.
14. **Yeni üye formdan kendini Admin yapabilir mi?** Rol kullanıcı girdisinden alınmaz. Sunucu Member atar.
15. **Başka bir üyenin hayvan numarası gönderilirse?** Sorgu sahiplikle sınırlandığından kayıt dönmez.
16. **CSRF ile XSS farkı nedir?** CSRF açık oturumu istek göndermek için kullanır. XSS güvenilmeyen içeriğin betik gibi çalışmasıdır.
17. **Neden silme GET olamaz?** Okuma bağlantısının açılması veriyi değiştirmemeli. POST, antiforgery ve onay gerekir.
18. **İstemci fiyatı 1 gönderirse?** Kayıt sırasında Service.Price kullanılır.
19. **15 dakikalık adım her hizmetin süresi mi?** Hayır, başlangıç aralığıdır. Süre hizmetten gelir.
20. **30 dakikalık hizmet 12.00’deki moladan önce 11.45’te başlayabilir mi?** Aralığın tamamı pencereye sığmadığından başlayamaz.
21. **Aynı hayvan iki hekime aynı anda yazılabilir mi?** Kayıt anındaki hayvan çakışması denetimi reddeder.
22. **Müsait saat ekranda belirdiyse kesin midir?** Kayıt yapılana kadar başka kullanıcı alabilir.
23. **Sadece eşsiz bir başlangıç indeksi yeterli mi?** Farklı başlangıçlı ama kesişen süreleri yakalayamaz.
24. **Düzenleme neden kendi satırını dışlar?** Değişmeden kalan saat aralığının dolu sayılmasını önler.
25. **İki sekmede düzenleme olursa?** İlk kayıt zaman damgasını yeniler. Eski sürüm 409 alır.
26. **Onaylı randevu notu değişirse?** Diğer rezervasyon koşulları aynıysa onay korunur.
27. **Completed kaydı neden silinmez?** Sağlık geçmişi ve muayene bağlantısının korunması gerekir.
28. **Aşıda geçmiş tarih neyi anlatır?** İlgili kaydın sonraki doz tarihi geçmiştir. Tıbbi sonuç çıkarılmaz.
29. **Dashboard tutarı ciro mu?** Hayır. Tamamlanan hizmetlerin kayıtlı ücret toplamıdır.
30. **401 ile 403 arasındaki ayrım?** İlkinde geçerli kimlik yoktur. İkincisinde erişim reddedilir.
31. **DTO hangi hatayı önler?** Yanıtta ilişki ağının veya gereksiz hesap alanlarının taşınmasını sınırlar.
32. **Bearer içeriğini tarayıcı çözebilir mi?** Bu bilet opaktır. Sunucu doğrular ve güncel güvenlik damgasını karşılaştırır.
33. **Inspector yapay zekâ modeli mi?** MCP keşfi ve araç çağrısını doğrudan yapan bir istemcidir.
34. **MCP yazması neden ikinci kez aynı saati oluşturamaz?** İlk talep Pending olarak süreyi tutar. Sonraki çağrı ortak serviste çakışır.
35. **Production’da MCP neden kapalı?** Bu sürüm yerel değerlendirme içindir. Uzak OAuth 2.1 yetkilendirme altyapısı kurulmadı.
36. **150 test her şeyi kanıtlar mı?** Hayır. Belirli senaryoları doğrular. Fiziksel cihaz, e-posta sağlayıcısı ve yük davranışı ayrıca denenmelidir.

## 3. On dakikalık canlı demo

### Ön hazırlık

- [Kurulum](../README.md) adımlarını ayrı bir demo veritabanında tamamla. Admin, Member ve hekim için ayrı tarayıcı profilleri aç. Hesap bilgilerini sunum ekranına getirme.
- Aktif demo kliniği, yarın açık bir gün ve 09.00–18.00 çalışma aralığı oluştur. Genel Muayene için 30 dakika ve 750 TL belirle. Elif Örnek adlı demo hekimi, hizmete ve bir uzmanlığa bağla. 09.00–13.00 müsaitlik ekle.
- Deniz Demo üyesiyle Misket ve Tarçın adlı hayvanları kaydet. Bir örnek aşı ve gelecek doz tarihi ekle. İkinci üye için ayrı bir hayvan hazırla. Gerçek kimlik veya sağlık bilgisi kullanma.
- Muayene göstermek için sunumdan önce başlangıç zamanı geçmiş olacak bir randevu oluşturup zamanında onayla. Başladıktan sonra tamamla ve örnek bulgu ekle. Vakit yoksa [kayıtlı ekranı](screenshots/history.png) göster. Sistem saatini veya SQL durumunu değiştirme.
- [Inspector adımlarını](mcp/README.md) tamamla. Token süresini kontrol et. 10.00 ve 11.00 gibi iki ayrı boş saat bırak. Sunumdan hemen önce testleri çalıştır. [Kayıtlı yanıtlar](mcp/tool-examples.md) bağlantı kesilirse yedektir.

| Süre | Yapılacak işlem ve anlatım |
| --- | --- |
| 00.00–00.45 | Ana sayfada aktif hizmeti ve hekimi göster. Ziyaretçinin randevu bağlantısından girişe yönlendiğini açıkla. |
| 00.45–02.00 | Admin panelinden kliniğe, saatlere ve hekim eşleştirmesine geç. Tamamlanan hizmet tutarının kaynağını göster. |
| 02.00–03.15 | Üye panelinde hayvanı ve aşı tarihini aç. Randevu formunda 10.00’ı seç, 10.30 bitişini göster ve talebi oluştur. |
| 03.15–04.30 | Hekimden onayla. Üye olarak 10.15’e taşı. Yeniden Pending olduğunu göster. FindSlotsAsync içindeki kesişimi açıkla. |
| 04.30–05.20 | Ayrı deneme talebini iptal et. Yalnız Admin’de görünen kalıcı silme onayını göster. Klinik geçmişini koru. |
| 05.20–06.10 | Önceden tamamlanmış kaydı aç. Hekim muayenesini ve üye sağlık geçmişindeki karşılığını göster. |
| 06.10–07.00 | GET /api/services?Search=Genel ile filtreyi ve DTO alanlarını göster. Yetkisiz korumalı API isteğinde 401 bekle. |
| 07.00–08.35 | Inspector araç listesini, aşıyı ve boş saati göster. Kullanıcı onayıyla 11.00 için create_appointment çağır. MVC panelini yenile. |
| 08.35–09.25 | Aynı çağrının çakışmasını göster. Serializable, sahiplik ve ikinci üyede erişim engelini açıkla. |
| 09.25–10.00 | ER diyagramındaki randevu ve muayene ilişkisini, son test sayısını ve yerel MCP sınırını göster. |

Sunumdan sonra çıkış yap, geçici Inspector yapılandırmasını ve değerlendirme ayarlarını kaldır. Token, parola ve kişisel veri içeren ekranda görüntü alma.
