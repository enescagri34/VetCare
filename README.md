# VetCare — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| Öğrenci numarası | Ad soyad | Ders grubu | GitHub |
| --- | --- | --- | --- |
| b241210088 | Enes Çağrı Çalışkan | 2-A | [enescagri34/VetCare](https://github.com/enescagri34/VetCare) |

**Proje raporu · 17 Aralık 2026**

[Gereksinim matrisi](docs/REQUIREMENTS_CHECKLIST.md) · [REST API](docs/api/README.md) · [MCP](docs/mcp/README.md) · [Kod ve demo rehberi](docs/DEFENSE_GUIDE.md) · [Teknik doğrulama raporu](docs/FINAL_CHECKLIST.md)

## 1. Proje tanıtımı

VetCare tek bir veteriner kliniğinde randevu, aşı ve muayene kayıtlarını yönetir. Hayvan sahibi uygun bir zaman seçer. Klinik talebi değerlendirir. Muayene tamamlandığında bulgular ve sonraki kontrol tarihi aynı randevuyla ilişkilendirilir. Üye bütün süreci hayvanının sağlık geçmişinde izler.

![Örnek klinik verileriyle VetCare ana sayfası](docs/screenshots/home.png)

Görüntüler geçici veritabanlarındaki kurgusal demo kayıtlarını gösterir. Yeni bir kurulumda klinik, hizmet ve hekim kartları ancak yönetici veri girdikten sonra dolar.

## 2. Projenin amacı

Üye, hekim ve yöneticinin aynı randevunun güncel durumunu görebilmesi, aynı zaman aralığının iki kez ayrılmaması ve sağlık bilgilerinin erişim yetkisine göre sunulması hedeflenir.

## 3. Problem tanımı

10.00’da başlayan 45 dakikalık bir hizmet, 10.30’da başlayacak başka bir hizmetle çakışır. Sadece başlangıç saatlerini karşılaştırmak bu çakışmayı kaçırır. İki kişi müsait saatleri aynı anda açtığında liste de güncelliğini kaybedebilir. VetCare süreyi, çalışma saatini, hekim programını ve mevcut rezervasyonları kayıt sırasında yeniden denetler.

## 4. Temel özellikler

- Ziyaretçi aktif hizmetleri, ücretleri, hekimleri, uzmanlıkları ve haftalık çalışma saatlerini görür. Randevu bağlantısı girişten sonra yerel forma döner.
- Yönetici kliniği, hizmetleri, hekim hesaplarını, uzmanlıkları, eşleştirmeleri ve takvimi yönetir. Panelde durum dağılımı, yaklaşan ve son değişen randevular bulunur.
- Üye kendi hayvanlarını, aşı tarihlerini, kontrolleri ve randevularını takip eder. Hekim kendi programında bugünü, bekleyenleri ve tamamlanan muayeneleri görür.
- Hizmet, veteriner, evcil hayvan, aşı ve randevu için oluşturma, okuma, düzenleme ve kurallı silme MVC üzerinden yapılır. İlişkili kayıtlar silmeye engel olabilir. Tek klinik bilgisi ve haftalık saatler güncellenir.

## 5. Kullanılan teknolojiler

| Katman | Uygulama |
| --- | --- |
| Sunucu | C#, ASP.NET Core MVC, Razor Pages, .NET 10 LTS, Identity |
| Veri | EF Core 10 Code First, LINQ, SQL Server LocalDB, iki migration |
| Arayüz | Razor, Bootstrap 5, HTML5, CSS değişkenleri, JavaScript Fetch ve AbortController, jQuery Validation ve Unobtrusive |
| Entegrasyon | JSON, DTO, OpenAPI, Identity Bearer, ModelContextProtocol.AspNetCore 2.4.1 |
| Doğrulama | xUnit, WebApplicationFactory, SQL Server LocalDB, Chrome, Playwright ve Inspector 2.19.0 |

Pati ve sağlık işaretli [logo ve favicon](VetCare/VetCare/wwwroot/images/mark.svg) ile [kedi ve köpek çizimi](VetCare/VetCare/wwwroot/images/friends.svg) proje için çizilmiş yerel SVG dosyalarıdır. Arayüz kütüphaneleri ve lisansları [wwwroot/lib](VetCare/VetCare/wwwroot/lib) altındadır. Stil kuralları [site.css](VetCare/VetCare/wwwroot/css/site.css) ve [admin.css](VetCare/VetCare/wwwroot/css/admin.css) içinde paylaşılır.

## 6. Sistem mimarisi

![VetCare istek ve veri akışı](docs/diagrams/architecture.svg)

[Program.cs](VetCare/VetCare/Program.cs) tek uygulamada MVC, Identity, API ve yerel MCP uçlarını kaydeder. Erişim denetimi isteyen işlemler rol ve kayıt kapsamı süzgecinden geçer. Ana sayfa ve açık katalog oturum gerektirmez. Yönetim formlarının bir bölümü doğrudan EF Core kullanır.

## 7. MVC mimarisi

[AppointmentsController](VetCare/VetCare/Controllers/AppointmentsController.cs) GET isteğinde kullanıcıya açık hayvanları ve hizmetleri [AppointmentFormViewModel](VetCare/VetCare/ViewModels/AppointmentFormViewModel.cs) içine doldurur. [Create.cshtml](VetCare/VetCare/Views/Appointments/Create.cshtml) oluşturma ve düzenleme formunu üretir. [booking.js](VetCare/VetCare/wwwroot/js/booking.js) hizmet seçimine göre hekimleri ve saatleri alır, önceki isteği iptal eder. POST isteği model doğrulamasından sonra servise gider.

## 8. Service Layer

| Servis | Sorumluluk |
| --- | --- |
| [AppointmentService](VetCare/VetCare/Services/AppointmentService.cs) | Erişilebilen randevular, uygun zamanlar, talep, düzenleme, durum ve silme |
| [PetHistoryService](VetCare/VetCare/Services/PetHistoryService.cs) | Hayvan ve aşı kapsamı, doz tarihleri, sağlık geçmişi |
| [ExaminationService](VetCare/VetCare/Services/ExaminationService.cs) | Tamamlanan randevuda tek muayene, yazma ve okuma sınırları |
| [DashboardService](VetCare/VetCare/Services/DashboardService.cs) | Yönetim sayıları, üyeye ve hekime özel sorgular |
| [ApiAccess](VetCare/VetCare/Services/ApiAccess.cs) | Korumalı isteklerde güncel kimlik, rol ve aktiflik kontrolü |

## 9. Kullanıcı rolleri ve yetkiler

| Rol | Yetki ve kapsam |
| --- | --- |
| Admin | Klinik yönetimi, hekim oluşturma, tüm randevular, aşı ve muayene yönetimi. Fiziksel randevu silme yalnızca bu rolde. |
| Member | Kayıtta sunucunun verdiği rol. Kendi hayvanlarını yönetir, onlar için randevu alır, uygun talepleri değiştirir veya iptal eder. Sağlık kayıtlarını okur. |
| Veterinarian | Aktif profil ve bağlı kullanıcı kimliği gerekir. Kendi programını ve atanan randevuları yönetir. Kendi aşı ve muayene kapsamı ile sınırlıdır. |

## 10. Veritabanı ER diyagramı

[SVG’yi büyüt](docs/diagrams/erd.svg) · [Mermaid kaynağı](docs/diagrams/erd.mmd) · [EF modeli](VetCare/VetCare/Data/ApplicationDbContext.cs) · [Migration snapshot](VetCare/VetCare/Data/Migrations/ApplicationDbContextModelSnapshot.cs)

![Identity ve klinik tabloları, anahtarları ve ilişkileri](docs/diagrams/erd.svg)

Diyagram iki migration sonrasındaki SQL kataloğundan üretildi. 19 uygulama tablosu, 118 sütun ve 22 yabancı anahtar içerir. EF’nin sürüm tablosu hariçtir. PK birincil, FK yabancı, UK tek sütunlu benzersiz anahtarı, ? boş bırakılabilir alanı gösterir. Aynı tabloda birden fazla PK satırı birleşik anahtardır. Çift çizgi tam bir, daire sıfır, çatallı uç çok anlamındadır. Düz bağlantıda FK, alt tablonun PK’sına dahildir.

## 11. Entity ilişkileri

- Her hekim bir kullanıcıya bağlıdır. Her kullanıcı için en fazla bir hekim profili olabilir. Bir kullanıcının birçok hayvanı olabilir.
- Kullanıcı ve rol arasındaki çoktan çoğa ilişkinin köprüsü `AspNetUserRoles` tablosudur. Identity ayrıca kullanıcı ve rol claim’lerini, dış girişleri ve kullanıcı token kayıtlarını yönetir.
- Bir kliniğin birden fazla hekimi, hizmeti ve çalışma günü bulunur. `ClinicId + DayOfWeek` benzersizdir. Hekime bağlı müsaitlikler tarih ve saat aralığı taşır.
- `VeterinarianServices` ve `VeterinarianSpecializations` tabloları, hekim ve karşı kaydın kimliklerinden oluşan bileşik anahtarlarla çoktan çoğa ilişkileri kurar.
- Randevu bir hayvana, hekime ve hizmete bağlıdır. `ExaminationRecords.AppointmentId` benzersizdir. Bir randevunun sıfır veya bir muayenesi olabilir. Aşı doğrudan hayvan ve hekime bağlıdır.

## 12. Randevu algoritması

1. Bugünden 90 gün sonrasına kadar yerel klinik tarihini kabul et. Geçen başlangıçları ele.
2. Klinik, hizmet, hekim aktifliğini ve aynı klinikte hizmet eşleştirmesini denetle.
3. Açılıştan itibaren 15 dakika arayla aday üret. Hizmetin tamamı hem çalışma saatlerine hem de bir müsaitlik aralığına sığmalı.
4. Hekimin dolu aralıklarını çıkar. Kayıtta hayvanın başka bir hekimle çakışmasını da denetle. Ekrandaki saat seçimi rezervasyon yapmaz.
5. `SaveAsync` içinde Serializable transaction başlatılır. Sahiplik, takvim ve çakışma yeniden sorgulanır. Süre, bitiş ve ücret sunucuda belirlenir. Yeni kayıt `Pending` olarak saklanır.

## 13. Süreye bağlı çakışma kontrolü

```csharp
a.StartTime < end && a.EndTime > start
```

Başlangıç dahil, bitiş hariçtir. 10.00–10.30 ile 10.15–10.45 çakışır. 10.30’da başlayan yeni kayıt ilk aralığa bitişiktir. `Pending` ve `Approved` süreyi tutar. Düzenlenen kaydın kimliği sorgudan çıkarılır. Diğer rezervasyonlar geçerliliğini korur. Aynı kayıt için eski form sürümü ve aynı saate yarışan iki istek ayrı ayrı denetlenir.

## 14. Randevu durum geçişleri

| Kaynak | Koşul | Hedef |
| --- | --- | --- |
| Pending | Admin veya atanmış hekim, başlamadan önce yeniden uygunluk denetimi | Approved |
| Pending | Görevli, 1–500 karakter ret nedeni | Rejected |
| Pending veya Approved | Sahibi olan üye başlamadan önce, görevli geçiş kuralları içinde | Cancelled |
| Approved | Başlangıç saatine ulaşıldığında görevli | Completed |
| Approved | Başlamadan önce yeniden planlama | Pending |

**Düzenleme.** Admin ve sahibi olan Member, henüz başlamamış Pending veya Approved randevuyu aynı hayvan için düzenleyebilir. Hizmet, hekim, tarih/saat, fiyat veya süre değişirse yeniden onay gerekir. Yalnızca not değişirse onay korunur. Muayeneli, tamamlanmış ve diğer son durumdaki kayıtlar düzenlemeye kapalıdır.

**Silme.** Aktif kayıt önce iptal edilir. Admin, yalnızca muayenesiz Cancelled veya Rejected kaydını açık onay ve CSRF doğrulamalı POST ile kalıcı silebilir. Durum ve muayene yokluğu aynı SQL silme koşulunda kontrol edilir. Completed kayıtları korunur. İptal kaydı geçmişte bırakır.

## 15. Aşı ve muayene yönetimi

Aşı formu uygulama ve sonraki doz tarihini tutar. Geçmiş tarih, bugün ve sonraki 30 gün, daha ileri tarih ve tarihi belirtilmeyen doz ayrı sınıflandırılır. Sonuçlar kayıt bazındadır. Muayene için tamamlanmış randevu gerekir. Bulgular, tanı, tedavi, öneriler ve isteğe bağlı kontrol tarihi saklanır. Üye bunları [sağlık geçmişinden](docs/screenshots/history.png) okuyabilir.

## 16. LINQ kullanımı

[CatalogApiController](VetCare/VetCare/Controllers/Api/CatalogApiController.cs) içindeki hizmet sorgusundan iki filtre aşağıdadır.

```csharp
if (!string.IsNullOrWhiteSpace(filter.Search))
    query = query.Where(s => s.Name.Contains(filter.Search.Trim()));
if (filter.MinDuration.HasValue)
    query = query.Where(s => s.DurationMinutes >= filter.MinDuration);
```

Sorgu aktif kayıtlarla başlar. Veritabanında filtreleme ve sayfalama yapılır. `Select` ile yanıt alanları seçilir. Yönetim panelinde `GroupBy` ve `SumAsync` durum sayılarını ve tamamlanan hizmet bedelini hesaplar. Bu bedel tahsilat anlamına gelmez.

## 17. REST API uçları

Tablodaki yollara `/api` öneki eklenir. [24 işlemin parametreleri, yetkileri ve yanıtları](docs/api/README.md) · [HTTP dosyası](VetCare.http) · [Postman koleksiyonu](docs/api/VetCare.postman_collection.json) · [Örnek ortam](docs/api/VetCare.postman_environment.example.json)

| Grup | Yöntem ve yollar | Adet |
| --- | --- | ---: |
| Kimlik | POST `/auth/token` | 1 |
| Klinik | GET `/clinics`, `/clinics/{id}`, `/clinics/{id}/working-hours` | 3 |
| Hizmet | GET `/services`, `/services/{id}` | 2 |
| Hekim | GET `/veterinarians` ve `/veterinarians/{id}`, ayrıntı altında `/services`, `/specializations`, `/availability` | 5 |
| Hayvan | GET `/pets` ve `/pets/{id}`, ayrıntı altında `/vaccinations`, `/examinations`, `/health-history` | 5 |
| Randevu | GET `/appointments`, `/appointments/{id}`, `/appointments/available-slots` | 3 |
| Talep ve geçişler | POST `/appointments`, `/appointments/{id}` altında `/approve`, `/reject`, `/cancel`, `/complete` | 5 |

Geliştirme ortamında `/openapi/v1.json` sözleşmesi yayımlanır. Randevu düzenleme ve kalıcı silme MVC işlemleridir. API veri aktarımında [DTO sınıflarını](VetCare/VetCare/DTOs/ApiDtos.cs) kullanır.

## 18. Gerçek REST API request ve response örnekleri

15 Aralık’ta geçici kurulumda sorgulanan hizmet için gerçek istek ve kısaltılmamış gövde aşağıdadır. Kimlikler ve fiyatlar kurulum verisine bağlıdır.

```http
GET /api/services?Search=Genel&MinDuration=15 HTTP/1.1
Host: localhost:7071
Accept: */*
```

```json
{"page":1,"pageSize":20,"totalCount":1,"totalPages":1,"items":[{"id":1,"clinicId":1,"name":"Genel Muayene","description":"Genel sağlık değerlendirmesi ve bakım planı.","durationMinutes":30,"price":750.00,"isActive":true}]}
```

![Haricî Swagger UI istemcisinde gerçek GET, URL ve 200 sunucu yanıtı](docs/screenshots/rest-request.png)

[Chrome’da JSON](docs/screenshots/rest.png) · [Yetkili POST ve durum değişimi örnekleri](docs/api/README.md). Swagger UI yalnızca testte istemci olarak açıldı. Görüntüdeki **Server response** canlı sonucu, alttaki **Example Value** sözleşme örneğini gösterir.

## 19. Authentication ve Authorization

Identity girişte kullanıcıyı doğrular. MVC çerez kullanır. Korumalı API ve MCP çağrılarında `POST /api/auth/token` ile alınan 30 dakikalık opak Bearer bileti gerekir. İstemci bileti ayrıştırmaz. API erişimi hesap durumu, güvenlik damgası, rol ve aktif hekim kontrolünü yeniler. İki faktörlü hesaba tek aşamalı token verilmez.

Başarılı okumalar 200, randevu oluşturma 201 ve Location, durum değişimi 204 döndürür. Hatalı veri 400, eksik veya geçersiz kimlik 401, rol engeli 403, bulunmayan ya da sahiplik dışındaki kayıt 404, çakışma 409 ile ifade edilir.

## 20. MCP entegrasyonu

[Model Context Protocol sunucusu](VetCare/VetCare/MCP/McpConfiguration.cs) yerel Development ortamında `https://localhost:7071/mcp` adresinde çalışır. Testing ortamı otomatik testler içindir. Production’da yol 404 döner. Resmî C# SDK ile stateless Streamable HTTP kullanılır. Inspector 2.19.0 ile modern protokolde `server/discover`, `tools/list` ve `tools/call` çalıştırıldı. Ücretli bir model aboneliği gerekmez.

**Sınır.** Bu uygulama yerel Identity Bearer bileti kullanır. Tam OAuth 2.1 uyumluluğu, üçüncü taraf istemci yetkilendirme sunucusu ve uzak MCP dağıtımı sunmaz. [Inspector kurulumu ve yerel istemci kullanımı](docs/mcp/README.md).

### VetCare AI Asistan

Development ortamında `https://localhost:7071` üzerinden **Member** olarak giriş yapın. Sağ alttaki sohbet balonunu açıp üye parolanızı formda yeniden doğrulayın. Anahtar olmadan **MCP Demo Modu** çalışır. Hazır seçenekler gerçek MCP sunucusunu çağırır.

Türkçe doğal dil için Visual Studio’da VetCare web projesinde **Kullanıcı Gizli Dizilerini Yönet** seçeneğiyle `Gemini:ApiKey` değerini ekleyip uygulamayı yeniden başlatın. Anahtarı yalnızca User Secrets içinde tutun. Model `Gemini:Model` ile seçilir. Varsayılan model `gemini-3.5-flash-lite` olarak ayarlandı. User Secrets içindeki `Gemini:Model` değeri varsa bu ayara göre önceliklidir. [Gemini kurulumu, canlı deneme ve veri sınırları](docs/mcp/README.md).

Örneğin “Pati'nin bir sonraki aşısı ne zaman?” veya “Yarın Pati için randevu almak istiyorum” yazın. Tarih, hekim veya hizmet eksikse panelden seçim yapın. Randevu yalnızca **Onayla ve randevu oluştur** düğmesiyle kaydedilir. Araç adını açarak parametreleri, yapılandırılmış sonucu ve çağrı süresini inceleyebilirsiniz.

[Asistan paneli](docs/screenshots/assistant/01-panel.png) · [Aşı takvimi](docs/screenshots/assistant/02-vaccinations.png) · [MCP çağrısı](docs/screenshots/assistant/03-call.png) · [Randevu onayı](docs/screenshots/assistant/05-approval.png)

## 21. Üç MCP aracı

[ClinicTools.cs](VetCare/VetCare/MCP/Tools/ClinicTools.cs) içinde kayıtlı araçların kapsamı şöyledir.

| Araç | Giriş ve etki | Erişim |
| --- | --- | --- |
| `get_available_appointment_slots` | Hizmet, hekim ve tarih için uygun başlangıç ve bitişler. Rezervasyon oluşturmaz. | Admin, Member |
| `get_pet_vaccination_schedule` | Hayvan kimliğiyle aşı geçmişi, yaklaşan ve geçmiş doz tarihleri | Admin, hayvan sahibi, kendi uygulamaları için aktif hekim |
| `create_appointment` | Hayvan, hekim, hizmet, yerel başlangıç ve isteğe bağlı notla SQL’e Pending yazar | Admin, kendi hayvanı için Member |

## 22. Gerçek MCP çağrı örnekleri

Aşağıdaki satırlar ilk Inspector oturumunda kullanılan `arguments` alanlarıdır. Tablodaki tarih ve kimlikler o oturuma aittir. Canlı denemede [demo rehberine](docs/DEFENSE_GUIDE.md) göre gelecekteki açık bir günü, güncel kayıt kimliklerini ve boş bir saati seçin.

| Araç | Girdi | Gözlenen sonuç |
| --- | --- | --- |
| get_available_appointment_slots | `{"serviceId":2,"veterinarianId":1,"date":"2026-12-16"}` | 26 başlangıç seçeneği |
| get_pet_vaccination_schedule | `{"petId":1}` | Pati için iki kayıt |
| create_appointment | `{"petId":1,"veterinarianId":1,"serviceId":2,"startTime":"2026-12-16T10:00:00","ownerNotes":"MCP Inspector demo"}` | 1 numaralı talep, 10.00–10.30, 200,00 ₺. Tekrarda çakışma. |

[Gerçek yapılandırılmış yanıtlar ve yetki hatası](docs/mcp/tool-examples.md). İstemci yazmadan önce seçimi kullanıcıya onaylatmalıdır. MCP sunucusu ayrıca onay toplamaz. Web asistanı kendi sunucu tarafında tek kullanımlık onay denetimi uygular.

## 23. MCP Inspector ekran görüntüleri

| Bağlantı ve keşif | İlk okuma |
| --- | --- |
| ![Inspector bağlantı](docs/screenshots/mcp/01-connection.png) | ![Üç araç](docs/screenshots/mcp/02-tools-list.png) |
| ![Müsait saatler](docs/screenshots/mcp/03-available-slots.png) | ![Aşı takvimi](docs/screenshots/mcp/04-vaccination-schedule.png) |
| ![Başarılı yazma](docs/screenshots/mcp/05-create-appointment.png) | ![Aynı saatte çakışma](docs/screenshots/mcp/06-conflict-error.png) |

[İlk çağrının MVC karşılığı](docs/screenshots/mcp/07-appointment-in-mvc.png). İlk yedi görüntü özgün oturumu korur. Ayrı bir temiz kurulumda Inspector CLI, Misket için 18 Aralık 2026 saat 11.00’de yeni bir kayıt oluşturdu. [Yeni arayüzdeki 6 numaralı kayıt](docs/screenshots/mcp-appointment.png) bu ikinci oturuma aittir.

## 24. Ortak servis mimarisi

| İşlem | MVC | API | MCP | Paylaşılan metot |
| --- | --- | --- | --- | --- |
| Müsaitlik | Appointments/Slots | GET available-slots | get_available_appointment_slots | `AppointmentService.GetAvailableSlotsAsync` |
| Randevu | Appointments/Create | POST appointments | create_appointment | `AppointmentService.CreateAsync` |
| Aşı kapsamı | Vaccinations | GET pets/{id}/vaccinations | get_pet_vaccination_schedule | `PetHistoryService.AccessibleVaccinations` |

MVC kullanıcıya form veya yönlendirme, API HTTP yanıtı, MCP araç sonucu döndürür. Aynı saat için REST ve MCP birlikte yazmayı denerse iki giriş de aynı işlem sınırından geçer.

## 25. Kurulum talimatları

Windows, PowerShell 7, Git, .NET 10 SDK ve ASP.NET Core 10 Runtime, SQL Server Express LocalDB gerekir. Doğrulanan ortamda global SDK 11.0.101, proje hedefi `net10.0`, iki paylaşılan .NET 10 çalışma zamanı 10.0.16 idi. Node.js yalnızca Inspector gibi yardımcı araçlar için gerekir.

Yeni bir kopyada aşağıdaki komutları sırayla çalıştırın. Sonraki bölümler aynı PowerShell oturumunu kullanır. Mevcut çalışma kopyanız varsa depo kökünden `$project` satırıyla başlayın.

```powershell
git clone https://github.com/enescagri34/VetCare.git
Set-Location VetCare
$project = "VetCare/VetCare/VetCare.csproj"
$solution = "VetCare/VetCare.slnx"
dotnet --list-sdks
dotnet --list-runtimes
sqllocaldb info
dotnet dev-certs https --trust
dotnet restore $solution
dotnet build $solution -c Release --no-restore
```

## 26. Migration işlemleri

**İsteğe bağlı temiz kurulum.** Klonlar aynı User Secrets ayarlarını paylaşır. Mevcut ayarları koruyarak deneme yapmak için ayrı bir PowerShell oturumunda 25. bölümden sonra aşağıdaki komutu çalıştırın. Migration, hesap oluşturma, çalıştırma ve temizleme için aynı terminali kullanın. Normal Visual Studio kurulumu için bu adımı atlayın.

```powershell
$env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))).FullName
```

Varsayılan bağlantı `VetCareDb` kullanır. Değerlendirmeyi ayırmak için aşağıdaki ortam değişkeniyle **yeni ve boş** bir veritabanı adı seçin. Mevcut veritabanını silmeyin. Araç geçici bir dizine kurulur.

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"
$env:ConnectionStrings__DefaultConnection = 'Server=(localdb)\MSSQLLocalDB;Database=VetCareEvaluation;Integrated Security=true;TrustServerCertificate=true;MultipleActiveResultSets=true'
$tools = Join-Path ([IO.Path]::GetTempPath()) ("VetCareTools-" + [guid]::NewGuid())
dotnet tool install dotnet-ef --tool-path $tools --version 10.0.16
$ef = Join-Path $tools "dotnet-ef.exe"
& $ef database update --project $project --configuration Release --no-build
& $ef migrations has-pending-model-changes --project $project --configuration Release --no-build
```

[Migration dizinindeki](VetCare/VetCare/Data/Migrations) `CreateIdentitySchema` ve `AddVetCareDomain` uygulanır. Uygulama açılışta rolleri oluşturur. Yeni migration üretmeye gerek yoktur.

## 27. Development Admin hesabının yapılandırılması

Ders değerlendirmesi için **b241210088@sakarya.edu.tr** kullanılır. Yönergedeki parolayı yalnızca aşağıdaki gizli giriş istemine yazın. Komut, değeri standart girdiden User Secrets’a gönderir. Projede `UserSecretsId` tanımlıdır. Bu yerel depo şifreli bir kasa değildir. Paylaşılan bilgisayarda bırakmayın.

```powershell
$secret = Read-Host "Yönergedeki değerlendirme parolası" -AsSecureString
try {
    @{ Evaluation = @{
        Enabled = "true"
        Email = "b241210088@sakarya.edu.tr"
        Password = [System.Net.NetworkCredential]::new("", $secret).Password
    }} | ConvertTo-Json -Compress | dotnet user-secrets set --project $project
} finally {
    $secret.Dispose()
}
dotnet run --project $project -c Release --no-build --launch-profile https
```

`https://localhost:7071` adresinde giriş yapın. **Yönetim** bağlantısıyla `/Admin` sayfasını açın. İlk kurulumda klinik ve saatleri, hizmetleri, uzmanlıkları, hekimi, eşleştirmeyi ve müsaitliği bu sırayla kaydedin. Başka bir tarayıcı profilinde üye olun ve hayvan ekleyin. [Demo verisi önerileri](docs/DEFENSE_GUIDE.md).

[DbInitializer](VetCare/VetCare/Data/DbInitializer.cs) yalnızca Development’ta açık değerlendirme profilinde bu istisnayı uygular. Yeni hesap için Identity’nin PasswordHasher bileşenini kullanır. Eski sürümden gelen işaretsiz bir hesapta kullanıcı adı ve doğrulanmış e-posta yapılandırmayla eşleşmeli, tek rol Admin olmalı ve eski kısa parola Identity ile doğrulanmalıdır. Bu koşullarda yalnızca eksik yerel hesap işaretleri eklenir. Başka hesaba rol verilmez, mevcut parola değiştirilmez. Normal kayıt ilkesi en az sekiz karakter, büyük ve küçük harf, rakam ve özel karakter gerektirir.

**Visual Studio ile tekrar çalıştırma.** User Secrets bir kez yapılandırıldıktan sonra `https` profili bunları otomatik okur. Varsayılan bağlantı `VetCareDb` kullanır. Önceki bölümdeki geçici bağlantı yalnızca o PowerShell oturumuna aittir. Değerlendirme hesabını kullanmaya devam edecekseniz aşağıdaki kaldırma komutlarını çalıştırmayın. Normal yerel yönetici için değerlendirme kapalıyken `AdminSeed:Email` ve `AdminSeed:Password` güçlü parolayla kullanılabilir.

**Değerlendirme profilini kapatmak için** uygulamayı durdurun ve yalnızca eklediğiniz üç ayarı kaldırın. User Secrets aynı proje kimliğini kullanan kopyalarda paylaşılır. Ortam değişkenini de yalnızca o terminalde ayarladıysanız kaldırın.

```powershell
dotnet user-secrets remove "Evaluation:Enabled" --project $project
dotnet user-secrets remove "Evaluation:Email" --project $project
dotnet user-secrets remove "Evaluation:Password" --project $project
Remove-Item Env:ConnectionStrings__DefaultConnection
```

[AccountConfirmation](VetCare/VetCare/Data/AccountConfirmation.cs) profil kapalıyken değerlendirme kullanıcısının girişini engeller. Production bu hesabı oluşturmaz veya kabul etmez. Yerel değerlendirme veritabanını başka ortama taşımayın.

## 28. Uygulama ekran görüntüleri

| Yönetim | Üye ve hekim |
| --- | --- |
| ![Yönetici özeti](docs/screenshots/admin.png) | ![Üye paneli](docs/screenshots/member.png) |
| ![Hekim paneli](docs/screenshots/veterinarian.png) | ![Saat seçimi ve ücret](docs/screenshots/booking.png) |

| Akış | Tam boy görüntüler |
| --- | --- |
| Kimlik | [Giriş](docs/screenshots/login.png) · [Kayıt](docs/screenshots/register.png) |
| Klinik | [Hizmetler](docs/screenshots/services.png) · [Hekimler](docs/screenshots/vets.png) · [Eşleştirmeler](docs/screenshots/assignments.png) · [Müsaitlik](docs/screenshots/availability.png) |
| Sağlık | [Hayvanlar](docs/screenshots/pets.png) · [Geçmiş](docs/screenshots/history.png) · [Aşılar](docs/screenshots/vaccinations.png) · [Muayeneler](docs/screenshots/examinations.png) |
| Randevu | [Liste](docs/screenshots/appointments.png) · [Düzenleme](docs/screenshots/edit.png) · [Hekim onayı öncesi](docs/screenshots/approval.png) · [Onaylı detay](docs/screenshots/details.png) |
| Mobil genişlik | [375 px ana sayfa](docs/screenshots/mobile.png) · [Randevu özeti](docs/screenshots/mobile-booking.png) |

## 29. Otomatik test sonuçları

17 Aralık 2026’da Debug ve Release yapılandırmalarının her birinde **176 test geçti, 0 test başarısız oldu, 0 test atlandı**. Derlemeler 0 hata ve 0 uyarıyla tamamlandı. İlk 150 teste ek olarak 26 asistan testi çalıştırıldı. [FinalTests](VetCare/VetCare.Tests/FinalTests.cs) randevu düzenleme, silme ve erişim denetimlerini kapsar.

| Alan | Geçen test |
| --- | ---: |
| Randevu | 20 |
| Muayene | 18 |
| Aşı | 9 |
| Güvenlik sınırları | 4 |
| REST | 42 |
| MCP ve MCP servisleri | 39 |
| Düzenleme, silme ve erişim denetimleri (FinalTests) | 18 |
| [Asistan ve gerçek MCP çağrıları](VetCare/VetCare.Tests/AssistantTests.cs) | 10 |
| [Gemini istek ve yanıt biçimi](VetCare/VetCare.Tests/GeminiContractTests.cs) | 16 |

Otomatik Gemini testleri denetimli HTTP yanıtları kullanır. Ayrı bir canlı denemede Gemini, Türkçe aşı sorusu için doğru aracı seçti ve gerçek MCP sonucu kurgusal SQL kaydıyla eşleşti. Chrome üzerinden MCP Demo Modu, ayrı LocalDB ve kurgusal kayıtlarla doğrulandı.

```powershell
dotnet build VetCare/VetCare.slnx -c Debug
dotnet test VetCare/VetCare.slnx -c Debug --no-build
dotnet test VetCare/VetCare.slnx -c Release
dotnet list VetCare/VetCare.slnx package --vulnerable --include-transitive --no-restore
```

Testler geçici LocalDB veritabanları oluşturup temizler. Tarayıcı doğrulaması xUnit sayısına dahil değildir. [Ayrıntılı sonuçlar](docs/FINAL_CHECKLIST.md).

## 30. Güvenlik mekanizmaları

- Identity parola özetleme, beş hatalı girişten sonra beş dakikalık kilit, yerel dönüş adresi kontrolü ve ortama göre ayrılmış Data Protection kapsamı kullanılır.
- Durum değiştiren MVC formlarında antiforgery, sunucu tarafında doğrulama ve rol denetimi vardır. Hayvan ve randevu kimliği değiştirildiğinde sahiplik yeniden sorgulanır.
- ViewModel ve açık alan atamaları fazla alan bağlamayı sınırlar. Razor kullanıcı verisini kodlar. Saat özeti kullanıcı metnini `textContent` ile ekler. Sağlık sayfaları, paneller, API ve MCP önbelleğe karşı `no-store` kullanır.
- MCP HTTPS, localhost, loopback, port, varsa Origin, istek boyutu ve kimlik denetimlerinden geçer. İstemci token’ı kaynak denetimine eklenmez.
- Doğrudan ve geçişli NuGet paket taramasında yapılandırılmış kaynaklar bilinen açık bildirmedi. Bu kontrol bağımsız bir güvenlik incelemesinin tamamını karşılamaz.

## 31. Bilinen sınırlamalar

Tek klinik ve yerel klinik saati varsayılır. Yük testi, fiziksel mobil cihazlar, ekran okuyucular ve üretim dağıtımı doğrulanmadı. E-posta gönderim altyapısı kurulmalıdır. Development üye kaydında adresi doğrulanmış kabul eder. Tahsilat, otomatik tıbbi karar ve uzak OAuth altyapısı yoktur. Tarih örnekleri zamanla geçersiz olur. Eski bir commit’te kaldırılmış demo parolası karşılaştırması vardır. Bu değer yalnızca izole ders değerlendirmesine ayrılmalıdır.

## 32. Geliştirici bilgileri

Enes Çağrı Çalışkan · b241210088 · 2-A · [GitHub deposu](https://github.com/enescagri34/VetCare)

[SABİS teslim dosyası](SABIS.txt)
