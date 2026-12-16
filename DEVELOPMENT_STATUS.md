# VetCare geliştirme durumu

**16 Aralık 2026 · GitHub’daki `a8cdaf2` sürümünün temiz kurulumu ve sunum provası geçti. Teslim onayı bekleniyor.**

Bu sürüm [proje raporunu](README.md), [gereksinim denetimini](docs/REQUIREMENTS_CHECKLIST.md), [son test ve teslim listesini](docs/FINAL_CHECKLIST.md), [savunma rehberini](docs/DEFENSE_GUIDE.md) ve [doldurulmuş SABİS şablonunu](SABIS.txt) içerir. Son tarih 18 Aralık 2026.

## 16 Aralık teslim doğrulaması

- Herkese açık GitHub deposundan ayrı bir dizine klonlanan `main` dalında 19 commit ve 9 farklı commit günü doğrulandı. Uygulama, arayüz, README, görseller ve SABIS.txt yayımlanmış durumda.
- Debug ve Release derlemeleri uyarısız tamamlandı. Her yapılandırmada **150/150** test geçti. Doğrudan ve geçişli NuGet paketlerinde bilinen açık raporlanmadı.
- Boş LocalDB veritabanına iki migration uygulandı. EF model farkı bulmadı. ER diyagramı SQL’deki 19 tablo, 118 sütun ve 22 yabancı anahtarla eşleşti.
- Ayrı User Secrets profilindeki değerlendirme hesabıyla Chrome üzerinden HTTPS girişi yapıldı. `/Admin` HTTP 200 döndürdü. Üye ve veteriner oturumları, randevu onayı ve çakışma kontrolü geçti. OpenAPI belgesinde 24 HTTP işlemi sayıldı. Inspector CLI ile üç MCP aracı çağrıldı.
- GitHub’da README’nin 14 görseli yüklendi. Göreli bağlantılar ve SABIS.txt dosyasının üç satırı doğrulandı. Güncel demo tarihini seçmek için [savunma rehberini](docs/DEFENSE_GUIDE.md) kullan.
- Bu turda yalnızca dört belge güncellendi. Ayrıntılar ve geçmişteki parola bulgusu [son kontrol listesinde](docs/FINAL_CHECKLIST.md).

## Adım 17 sonuçları · 15 Aralık 2026

- Randevu için Admin ve sahip Member düzenlemesi, yeniden onay, eski form sürümü ve süre kontrolü eklendi. Kalıcı silme yalnız Admin için, muayenesiz iptal veya ret kaydında POST, CSRF ve açık onayla çalışıyor. İptal mekanizması korundu.
- Açık Development değerlendirme profili yerel yapılandırma kullanıyor. Testler eski işaretsiz öğrenci hesabını, kapalı profili, Production ve tekrar seed davranışını içeriyor. Kullanıcının gerçek hesap ayarları değiştirilmedi.
- Ana sayfa, yönetici, üye ve hekim panelleri veri tabanından besleniyor. Ortak logo, favicon, çizim, menüler, takvim kartları, Türkçe hesap yönetimi ve hata görünümleri eklendi.
- Debug ve Release 0 hata, 0 uyarı. Her iki xUnit koşusunda 132 eski + 18 yeni = **150 geçen, 0 başarısız, 0 atlanan**. NuGet doğrudan ve geçişli taramasında bilinen açık raporlanmadı.
- Temiz klasör ve ayrı SQL Server LocalDB üzerinde kurulum, 2 migration, 3 rol, giriş ve kayıt, HTTPS, 24 işlemli API ve 3 araçlı yerel MCP doğrulandı. Bekleyen model değişikliği yok. VetCareDb sıfırlanmadı.
- Chrome’da 49 ekran/rol birleşimi 375, 768, 1024 ve 1440 px genişlikte kontrol edildi. Fiziksel cihaz denenmedi. 24 yeni ve 7 korunmuş görüntü var. [ER diyagramı](docs/diagrams/erd.svg) 19 tabloyu ve 22 FK’yi gösteriyor.
- Eski bir Git sürümünde kaldırılmış demo parolası karşılaştırması bulundu. Güncel kaynakta sabit değer yok. Yalnız ayrı yerel değerlendirme hesabı kullanılmalı. Tam OAuth 2.1, üretim altyapısı, e-posta teslimi ve yük testi kapsamı açık.
- 15 Aralık denemesinin geçici veritabanları ve kimlik bilgileri kaldırıldı. Yardımcı araçlar ve önizlemeler depo dışında kaldı.

## Adım 17 dosya dökümü

Kaynak dosya yolları `VetCare/VetCare` altındadır. Aynı dizindeki toplu görünüm değişiklikleri gruplanmıştır.

| Durum | Dosyalar |
| --- | --- |
| Yeni sunucu ve test | `Controllers/DashboardController.cs`, `Services/DashboardService.cs`, `Data/TurkishIdentityErrors.cs`, `ViewModels/PortalViewModels.cs`, `../VetCare.Tests/FinalTests.cs` |
| Yeni arayüz | `Views/Dashboard/Index.cshtml`, `Views/Shared/_Brand.cshtml`, `Views/Shared/_Visits.cshtml`, `wwwroot/images/mark.svg`, `wwwroot/images/friends.svg`, `wwwroot/js/booking.js` |
| Düzenlenen sunucu | `Program.cs`, `Data/AccountConfirmation.cs`, `Data/DbInitializer.cs`, `Services/AppointmentService.cs`, `Models/Clinic.cs`, `Models/Specialization.cs`, `ViewModels/AppointmentFormViewModel.cs` ve `../VetCare.Tests/AppointmentFixture.cs` |
| Düzenlenen controller | `Controllers` içinde Admin, Appointments, Home, Pets ve Api/AuthApi |
| Düzenlenen görünümler | `Views` içinde Admin/Index, Home/Index ve Privacy, Appointments/Create ve _Actions, Pets/Index, Vaccinations/Form, Veterinarians/Form, _ViewImports, Shared altındaki Error, _AdminLayout, _Layout, _LoginPartial ve _ExaminationFields |
| Ortak stil ve hesap ekranları | `wwwroot/css/site.css`, `wwwroot/css/admin.css`, `wwwroot/js/site.js`, `Areas/Identity/Pages/Account` ve Manage içindeki Razor sayfaları, metinler ve doğrulama mesajları |
| Kaldırılan | Kullanılmayan `ViewModels/AdminDashboardViewModel.cs` ve eski `Views/Shared/_Layout.cshtml.css` |
| Depo kökü | Güncellenen `README.md`, `DEVELOPMENT_STATUS.md`, `.gitignore`. Yeni `SABIS.txt`, `docs/REQUIREMENTS_CHECKLIST.md`, `docs/FINAL_CHECKLIST.md`, `docs/DEFENSE_GUIDE.md`, `docs/diagrams` içindeki erd.mmd, erd.svg, architecture.svg ve `docs/screenshots` içindeki 24 yeni PNG |

## Açık teslim adımları

`a8cdaf2` için 7–15 Aralık aralığındaki dokuz gün doğrulandı. On farklı gün şartı için 16 veya 17 Aralık’ta gerçek çalışmayı içeren bir commit daha gerekiyor. 16 Aralık doğrulama belgeleri yerelde, henüz commit veya push yapılmadı. Onaydan sonra GitHub’daki son sürümü ve gün sayısını tekrar kontrol et. SABİS’e yalnız [SABIS.txt](SABIS.txt) yüklenmeli. Teslim tarihi 18 Aralık 2026.

## Arşiv · Adım 16 MCP

Aşağıdaki sonuçlar önceki aşamanın ölçümleridir.

### MCP sunucusu

Mevcut MVC ve REST API uygulamasında stateless Streamable HTTP sunucusu `https://localhost:7071/mcp` adresine eklendi. [Resmî SDK](https://github.com/modelcontextprotocol/csharp-sdk) için `ModelContextProtocol.AspNetCore 2.4.1` doğrudan bağımlılıktır. `ModelContextProtocol` ve `ModelContextProtocol.Core` 2.4.1 geçişli gelir. Yeni proje veya migration yoktur.

[Inspector 2.19.0](https://modelcontextprotocol.io/docs/tools/inspector) ve resmî C# istemcisiyle `2026-07-28` protokolü doğrulandı. Modern akışta `server/discover`, `tools/list` ve `tools/call` kullanılır. SDK oturum kimliği tutmaz. Sistemdeki Node 24.13.1 Inspector için yetersizdi. Geçici klasörde Node 24.24.0 ile çalışıldı. Sistem seviyesinde kurulum yapılmadı.

| Araç | Parametreler | Yetki ve doğrulanan sonuç |
| --- | --- | --- |
| get_available_appointment_slots | serviceId, veterinarianId, date | Admin ve Member. 16 Aralık 2026 için 26 başlangıç, 30 dakika, 200,00 ₺ |
| get_pet_vaccination_schedule | petId | Admin tümü, Member kendi hayvanları, aktif Veterinarian yalnızca kendi aşı kayıtları. Pati için bir yaklaşan ve bir geçmiş tarih. Başka üyenin hayvanına NotFound |
| create_appointment | petId, veterinarianId, serviceId, startTime, isteğe bağlı ownerNotes | Admin ve kendi hayvanı için Member. 10.00–10.30 Pending kaydı. Tekrarda SlotUnavailable |

[Kurulum ve yetkiler](docs/mcp/README.md) · [Örnek istemci yapılandırması](docs/mcp/client-config.example.json) · [Gerçek araç yanıtları ve yedi ekran görüntüsü](docs/mcp/tool-examples.md)

- Randevu yazma işlemi `AppointmentService.CreateAsync` üzerinden mevcut Serializable işlem ve sahiplik denetimleriyle yapılır. Kayıt anındaki sunucu değerleri REST ve MCP yanıtları için aynı DTO'da saklanır. Uygun saatler `GetAvailableSlotsAsync` üzerinden gelir. Aşılar `PetHistoryService` içindeki yetki kapsamı ve MVC ile aynı tarih sınıflandırmasını kullanır. Muayene verileri araçlara eklenmedi.
- Stateless çağrılarda `ApiBearer` her isteği doğrular. SDK yetki filtreleri araç keşfi ve çağrıda rol sınırlarını uygular. Güvenlik damgası, rol, hesap onayı, kilit ve veteriner aktifliği denetlenir. Kullanıcı bilgisi istek bağlamından alınır. MVC çerezi yetki vermez.
- Development ve Testing ortamlarıyla sınırlıdır. HTTPS, loopback, localhost ve port denetimi, varsa aynı Origin, 64 KiB gövde sınırı, no-store ve SDK log filtresi uygulanır. Production'da 404 döner. CORS açılmadı.
- Inspector web arayüzünde üç araç çalıştırıldı. CLI ile de şema, uygun saatler, aşı kaydı ve yetki reddi doğrulandı. İsteğe bağlı ownerNotes için nullable şemadan kaynaklanan taşınabilirlik uyarısı giderildi. Son sıkı şema denetimi uyarısız tamamlandı.
- İzole Kestrel demosunda SQL, REST ve MVC aynı randevuyu doğruladı. MVC detay ekranı aynı geçici veritabanıyla Development profilinde ayrıca açıldı. İlk denemede Testing profilinin derleme dizininden statik stiller yüklenmedi. Son görüntü gerçek Development ekranıdır. İkinci yazma reddedildi. Çakışan üç başlangıç kapandı. Demo verileri ve oturum dosyaları temizlendi.

### Son derleme ve testler

| Grup | Sonuç |
| --- | --- |
| Önceki 93 test | 93 başarılı. Appointment 20, Examination 18, Vaccination 9, Safeguard 4, API 42 |
| MCP araç çağrıları | 22 başarılı. SDK ile gerçek çağrı, sahiplik, rol, girdi, günlük, MVC ve REST tutarlılığı, paralel kullanıcılar ve çakışmalar |
| Protokol ve taşıma katmanı | 15 başarılı. Keşif ve şema 1, HTTP güvenliği 9, hesap değişimi sonrası yeniden doğrulama 5 |
| Ortak servisler | 2 başarılı. Etkin hizmet eşleşmesi ve kayıt anındaki durumun korunması |
| Release toplam | **132 başarılı, 0 başarısız, 0 atlanan** |
| Debug ve Release | Her birinde 0 uyarı, 0 hata |
| Doğrudan ve geçişli NuGet taraması | İki projede bilinen açık bildirilmedi. Paket sürümü çakışması görülmedi |

37 entegrasyon testi ve 2 servis testi eklendi. SDK araç testleri TestServer üzerinden HTTP ile çalıştı. Metotların doğrudan çağrıldığı birim testleri protokol testleri arasında sayılmadı. Ayrı Kestrel ve Inspector denemesi toplamın dışındadır. Geçici sınıf veritabanlarına gerçek migration'lar uygulandı. VetCareDb yalnızca okundu. Son durumda 1 Approved randevu, 1 aşı, 0 muayene, 2 migration ve 0 geçici test veritabanı var.

```powershell
dotnet build VetCare/VetCare.slnx -c Debug
dotnet build VetCare/VetCare.slnx -c Release --no-restore
dotnet test VetCare/VetCare.slnx -c Release --no-build
dotnet list VetCare/VetCare.slnx package --vulnerable --include-transitive --no-restore
```

### Çalışma zamanı ve güvenlik

15 Aralık kontrolünde `dotnet --info` Windows x64 ve SDK 11.0.101 gösterdi. Proje hedefi net10.0 olarak kaldı. `dotnet --list-runtimes` çıktısında Microsoft.AspNetCore.App ve Microsoft.NETCore.App 10.0.16 ile 11.0.1 mevcut. Önceki 10.0.12 artık listelenmiyor. [Microsoft CVE-2026-136581 duyurusundaki](https://github.com/dotnet/announcements/issues/547) ilk düzeltilen .NET 10 sürümü 10.0.16 kurulu. Bu görevde sistem güncellemesi yapılmadı.

### Adım 16 dosyaları

Uygulama yolları `VetCare/VetCare/` klasörüne göredir.

| Durum | Dosyalar |
| --- | --- |
| Yeni sunucu ve test | `MCP/McpConfiguration.cs`, `MCP/Tools/ClinicTools.cs`, `../VetCare.Tests/McpTests.cs` |
| Yeni belgeler | Kökten `docs/mcp/README.md`, `docs/mcp/client-config.example.json`, `docs/mcp/tool-examples.md`, `docs/screenshots/mcp/` altında 7 PNG |
| Güncellenen uygulama | `Program.cs`, `VetCare.csproj`, `Controllers/Api/AppointmentsApiController.cs`, `Services/AppointmentService.cs`, `Services/AppointmentResult.cs`, `Services/PetHistoryService.cs`, `Views/Vaccinations/Index.cshtml` |
| Güncellenen test ve belgeler | `../VetCare.Tests/AppointmentFixture.cs`, kökte `README.md` ve `DEVELOPMENT_STATUS.md` |

## Arşiv · Adım 15 REST API

### REST API kapsamı ve yetki matrisi

Mevcut .NET 10 MVC projesine 23 farklı yol üzerinde 24 HTTP işlemi eklendi. Ayrı uygulama, veritabanı veya mikroservis oluşturulmadı. [API rehberi](docs/api/README.md) tüm işlemlerin metotlarını, parametrelerini, erişim koşullarını, gövdelerini, DTO'larını ve durum kodlarını listeler.

| İşlemler | Yetki |
| --- | --- |
| POST /api/auth/token | Açık giriş, onaylı ve uygun Identity hesabı |
| GET /api/clinics, /api/clinics/{id}, /api/clinics/{id}/working-hours | Açık, aktif klinik |
| GET /api/services, /api/services/{id} | Açık, aktif klinik ve hizmet |
| GET /api/veterinarians, /api/veterinarians/{id} ve aynı yolun /services, /specializations, /availability alt kaynakları | Açık, aktif klinik ve veteriner |
| GET /api/pets, /api/pets/{id}, /api/pets/{id}/health-history | Admin tümü, Member kendi hayvanları |
| GET /api/pets/{id}/vaccinations, /api/pets/{id}/examinations | Admin tümü, Member kendi hayvanları, aktif Veterinarian kendi aşıları ve kendisine atanmış Completed randevuların muayeneleri |
| GET /api/appointments, /api/appointments/{id} | Admin tümü, Member kendi hayvanlarının, aktif Veterinarian kendisine atanmış randevular |
| GET /api/appointments/available-slots ve POST /api/appointments | Admin ve Member, oluşturmada hayvan sahipliği kontrol edilir |
| POST /api/appointments/{id}/approve, /reject, /complete | Admin ve atanan aktif Veterinarian, geçerli durum ve zaman şartıyla |
| POST /api/appointments/{id}/cancel | Admin ve atanan aktif Veterinarian, ayrıca kendi gelecek randevusu için Member. Yalnızca Pending ve Approved |

### Servis katmanı ve LINQ

- `AppointmentService` randevu kapsamını istemci filtrelerinden önce kurar. Oluşturma ve onay aynı süre, takvim, klinik, hekim ve hayvan çakışma kurallarını kullanır. Serializable işlem ve mevcut durum geçişleri korundu. MVC uygun saat listesinin JSON biçimi aynı kaldı. API hem başlangıcı hem bitişi verir.
- Tarih filtresi açık çalışma aralıklarıyla birlikte gerçek rezervasyon olanağını değerlendirir. Adaylar için aynı günün hizmet ve saat eşleşmeleri, müsaitlikleri ve dolulukları en fazla üç toplu sorguda alınır. 15 dakikalık olası başlangıçlar bellekte karşılaştırılır. Hekim başına sorgu yapılmaz. Sonuç kimlikleri yeniden sorguya katılarak sayım ve sayfalama yapılır.
- `PetHistoryService` hayvan ve aşı kapsamını MVC ve API ile paylaşır. `ExaminationService` atama ve Completed koşulunu uygular. Sağlık geçmişinde önce hayvan erişimi doğrulanır.
- `IQueryable`, `AsNoTracking`, `Where`, `Any`, `Select`, `FirstOrDefaultAsync` ve `SingleOrDefaultAsync` üzerinden yetki, filtre ve DTO seçimi yapılır. Büyük listelerde `OrderBy` / `ThenBy` ve kimlikle kararlı sıralama, `CountAsync`, `Skip`, `Take` kullanılır. Başlangıç sayfası 1, boyut 20, üst sınır 100.
- `AppointmentResult.Code` üzerinden 400, 403, 404, 409 ve 500 ayrılır. Metin karşılaştırılmaz. Alan hataları `ValidationProblemDetails`, diğerleri `ProblemDetails` döner. Eski durumla gönderilen işlem 409, kapsam dışı kayıt 404 alır. Beklenmeyen hata yanıtları teknik ayrıntıları gizler.

### DTO ve kimlik doğrulama

| Alan | Modeller |
| --- | --- |
| Ortak | LoginRequestDto, AccessTokenDto, PageDto, PageQuery, ServiceQuery, CalendarQuery, VeterinarianQuery, AppointmentQuery |
| Katalog | ClinicDto, ClinicWorkingHourDto, ServiceDto, VeterinarianDto, VeterinarianDetailDto, SpecializationDto, VeterinarianAvailabilityDto |
| Sağlık | PetDto, VaccinationRecordDto, ExaminationRecordDto, HistoryAppointmentDto, PlannedCareDto, PetHealthHistoryDto |
| Randevu | AvailableSlotDto, AppointmentDto, AppointmentDetailDto, CreateAppointmentRequestDto, RejectAppointmentRequestDto, CancelAppointmentRequestDto |

- Identity parola kontrolü, onay, kilitlenme, geliştirme hesabı istisnaları ve güncel veritabanı rolleri kullanıldı. [Identity Bearer](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-api-authorization?view=aspnetcore-10.0) şeması için 30 dakikalık opak erişim bileti yalnızca başarılı girişte verilir. JWT ve yenileme akışı yoktur. İki faktörlü hesaplarda tek aşamalı giriş reddedilir. Her korumalı istekte güvenlik damgası, güncel roller ve hesabın erişimi denetlenir.
- MVC çerezleri ve antiforgery korundu. API yalnızca Bearer kabul eder. `MapIdentityApi`, ek kayıt yolu ve CORS izni açılmadı. HTTPS zorunlu, API yanıtları `no-store`. DTO'larda Identity alanları veya kullanıcı kimlikleri taşınmaz. İstemci rol, fiyat, süre, durum ve zaman damgası belirleyemez.
- Klinik saati yerel ISO 8601 kabul edilir. UTC ve ofsetli başlangıç 400 alır. Oluşturma ve güncelleme damgaları UTC tutulur.

### Doğrulama sonuçları

| Denetim | Sonuç |
| --- | --- |
| Başlangıç ve son durumda önceki testler | 51/51 başarılı. Appointment 20, Examination 18, Vaccination 9, Safeguard 4 |
| Yeni ApiTests | 42/42 başarılı |
| Release toplam | **93 başarılı, 0 başarısız, 0 atlanan** |
| Debug ve Release | Her birinde 0 hata, 0 uyarı |
| NuGet doğrudan ve geçişli tarama | Her iki proje için bilinen açık bildirilmedi |
| Test veritabanları | Her test sınıfına ayrı SQL Server LocalDB, gerçek migration'lar, son kontrolde 0 geçici veritabanı |
| Mevcut VetCareDb | Yalnızca okundu. Önce ve sonra 1 Approved randevu, 0 muayene. Uygulanmış migration sayısı 2 |

`WebApplicationFactory` ve TestServer isteklerinde gerçek Identity girişi ve Bearer doğrulaması kullanıldı. Sahte authentication handler eklenmedi. Katalog ve birleşik filtreler, sınır değerleri, dolu takvim, MVC tutarlılığı, eşzamanlı hekim ve hayvan çakışmaları, rol ve sahiplik, 201 ve Location, 409, iptal sonrası yeni kayıt, ret, tamamlama, sahte alanlar, gizlilik, token, çerez ayrımı, hesap kısıtları, HTTPS ve OpenAPI ortam ayrımı test edildi. İlk denemede kapalı kayıt yoluna 404 bekleyen test 405 aldı. Test artık yönlendiricinin her iki engelleme yanıtını ve hata gövdesini denetliyor. Kayıt yolu açılmadı.

```powershell
dotnet build VetCare/VetCare.slnx -c Debug
dotnet build VetCare/VetCare.slnx -c Release
dotnet test VetCare/VetCare.slnx -c Release --no-build
dotnet list VetCare/VetCare.slnx package --vulnerable --include-transitive --no-restore
```

### İstemciler ve gerçek örnekler

- Development HTTPS profiliyle [OpenAPI v1](https://localhost:7071/openapi/v1.json) sunulur. [Resmî ASP.NET Core OpenAPI](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0) paketi `Microsoft.AspNetCore.OpenApi 10.0.16` eklendi. `Microsoft.OpenApi 2.13.0` geçişli gelir. Ek arayüz, test paketi veya migration yok.
- [Postman koleksiyonunu](docs/api/VetCare.postman_collection.json) ve [örnek ortamı](docs/api/VetCare.postman_environment.example.json) içe aktarın. İki test hesabının yerel değerlerini, tarih ve kimlikleri ayarlayın. Ayrı test veritabanında iki girişten başlayarak istekleri sırayla çalıştırın. [API rehberinde](docs/api/README.md) kullanım ayrıntıları ve [VetCare.http](VetCare.http) değişkenleri var.
- İki dosyadaki 26 isteğin yöntem, adres ve durum kodları karşılaştırıldı. JSON ve betik sözdizimi kontrol edildi. Geçici HTTP testinde koleksiyon sırası, gerçek test hesabı girişleri, randevu kimliği, onay ve iptal sonrası saat dahil 26 yanıt doğrulandı. Bu ek kontrol 93 teste dahil değildir. Postman ve Visual Studio arayüzleri çalıştırılmadı.
- Gerçek örnekte `POST /api/appointments` gövdesi `{"petId":1,"veterinarianId":1,"serviceId":2,"startTime":"2026-12-15T10:00:00","ownerNotes":"Test"}` oldu. 201 döndü, Location yolu `/api/appointments/1`, durum Pending, bitiş 10.30, süre 30 dakika ve fiyat 200,00 idi. Aynı isteğin tekrarı 409 ve `SlotUnavailable` verdi. [Yanıt gövdeleri](docs/api/README.md#doğrulanan-http-örnekleri) geçici veritabanından alındı.

### Dosyalar

Uygulama yolları `VetCare/VetCare/` klasörüne göredir.

| Durum | Yollar |
| --- | --- |
| Yeni API | `Controllers/Api/` içinde `ApiConfiguration.cs`, `AuthApiController.cs`, `CatalogApiController.cs`, `PetsApiController.cs`, `AppointmentsApiController.cs` |
| Yeni modeller ve servis | `DTOs/ApiDtos.cs`, `DTOs/Queries.cs`, `Services/ApiAccess.cs` |
| Yeni test ve istemciler | `../VetCare.Tests/ApiTests.cs`, depo kökünde `VetCare.http`, `docs/api/README.md`, `docs/api/VetCare.postman_collection.json`, `docs/api/VetCare.postman_environment.example.json` |
| Değişen uygulama | `Program.cs`, `VetCare.csproj`, `Controllers/` içinde `AppointmentsController.cs`, `PetsController.cs`, `VaccinationsController.cs` |
| Değişen servisler | `Services/` içinde `AppointmentResult.cs`, `AppointmentService.cs`, `ExaminationService.cs`, `PetHistoryService.cs` |
| Değişen test ve rapor | `../VetCare.Tests/AppointmentFixture.cs`, depo kökünde `README.md`, `DEVELOPMENT_STATUS.md` |
