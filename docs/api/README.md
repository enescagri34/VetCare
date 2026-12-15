# VetCare REST API

Aynı .NET 10 uygulaması MVC sayfalarını ve HTTPS üzerinden `/api` yollarını sunar. [OpenAPI v1 belgesi](https://localhost:7071/openapi/v1.json) yalnızca Development ortamında üretilir. JSON belgesini bir API istemcisine aktarabilirsiniz. Ek bir arayüz kurulmadı.

## Yerel kullanım

Depo kökünden, migration'ları uygulanmış **ayrı bir test veritabanı** ve geliştirme sertifikasıyla çalıştırın. Uygulamanın `ConnectionStrings__DefaultConnection` değerini bu veritabanına yönlendirin. Test koleksiyonu randevu oluşturur, onaylar ve iptal eder. İptal edilen satır veritabanında kalır. Mevcut klinik verisi üzerinde çalıştırmayın.

```powershell
dotnet run --project VetCare/VetCare/VetCare.csproj --launch-profile https
```

Manuel kurulum gerektirmeyen HTTP entegrasyon testleri için .NET 10 SDK ve SQL Server LocalDB bulunan bilgisayarda `dotnet test VetCare/VetCare.slnx -c Release --filter FullyQualifiedName~ApiTests` çalıştırın. Testler kendi geçici veritabanında örnek hesapları, hayvanları ve takvimi hazırlar. Bu hesaplar manuel isteklerde kullanılamaz.

### Postman

1. [Koleksiyonu](VetCare.postman_collection.json) ve [örnek ortamı](VetCare.postman_environment.example.json) içe aktarın, yerel ortamı seçin. HTTPS adresini ve sertifikayı doğrulayın.
2. Yalnızca yerel değerler olarak `memberEmail`, `memberPassword`, `staffEmail`, `staffPassword` girin. İlk hesap onaylı bir Member, ikincisi Admin veya seçili aktif Veterinarian olmalı. Giriş betikleri JSON gövdesini ortamdan üretir. Sırları paylaşmayın, ortamı dolu haliyle dışa aktarmayın.
3. `clinicId`, `serviceId`, `veterinarianId`, `specializationId` ve üyenin `petId` değerini gerçek test kayıtlarıyla eşleştirin. `date` için önümüzdeki 90 gün içinde çalışma saati, hizmet eşleşmesi ve yeterli boş süresi olan bir gün seçin. Örnek kimlikler sabit verilere karşılık gelmeyebilir.
4. İstekleri sırayla çalıştırın. İki giriş `memberToken` ve `staffToken` değerlerini doldurur. Oturumsuz istek için 401 beklenir. Uygun saatler ilk başlangıcı `startTime` alanına yazar. Boş liste gelirse oluşturma adımına geçmeden seçimleri değiştirin.
5. Oluşturmada 201 ve `Location` kontrol edilir, yeni kimlik `appointmentId` olarak saklanır. Üyenin onay denemesi 403, görevlinin onayı ve üyenin iptali 204 döner. Son sorgu saatin yeniden açıldığını kontrol eder. Bitince yerel parola ve token değerlerini temizleyin.

### Visual Studio

[İstek dosyasını](../../VetCare.http) açmadan önce IDE sürecinin erişebileceği `VETCARE_MEMBER_EMAIL`, `VETCARE_MEMBER_PASSWORD`, `VETCARE_STAFF_EMAIL`, `VETCARE_STAFF_PASSWORD` ve `VETCARE_DATE` ortam değişkenlerini tanımlayın. Dosya başındaki kimlikleri ayarlayın. İstekleri sırayla gönderin. [Adlandırılmış yanıtlar](https://learn.microsoft.com/en-us/aspnet/core/test/http-files?view=aspnetcore-10.0) girişleri, ilk uygun saati ve yeni randevuyu birbirine bağlar. Yanıtlar hassas veri içerebilir. Paylaşmadan önce temizleyin.

## Kimlik doğrulama

`POST /api/auth/token` için `Content-Type: application/json` ile `LoginRequestDto` gönderin. `email` ve `password` zorunludur. Başarılı yanıt `AccessTokenDto` içinde `tokenType` (Bearer), `accessToken` ve `expiresIn` (1800 saniye) döndürür. Erişim belirteci yalnızca giriş yanıtında bulunur. Ardından `Authorization: Bearer {{memberToken}}` veya görevli için `Authorization: Bearer {{staffToken}}` kullanın. Süre dolunca tekrar giriş yapın.

- [ASP.NET Core Identity Bearer](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-api-authorization?view=aspnetcore-10.0) şeması Data Protection ile korunan opak bir bilet doğrular. JWT standart bir yapıda claim taşır. VetCare belirtecinin içeriğini istemci ayrıştıramaz. JWT, OAuth sunucusu ve refresh token akışı kullanılmıyor.
- Kimlik ve roller Identity'den gelir. Girişte parola, hesap onayı, kilitlenme ve demo hesap kısıtları uygulanır. Beş hatalı denemede beş dakikalık kilit politikası geçerlidir. İki faktörlü hesaplara bu tek aşamalı akıştan token verilmez. Her korumalı istekte güncel hesap, güvenlik damgası, rol kümesi ve veteriner aktifliği denetlenir.
- API üyelik kaydı açmaz. Yeni üyelik ve rol ataması mevcut MVC akışında kalır. API, MVC çereziyle yazma veya okuma yetkisi vermez. MVC formlarının antiforgery koruması sürer. Ek CORS izni yoktur. API yanıtlarında `Cache-Control: no-store` uygulanır.

## İşlemler ve erişim matrisi

Tablodaki yollar `/api` ile başlar. **A** Admin, **M** Member, **V** aktif Veterinarian anlamındadır. Açık işlem için token gerekmez. Diğer bütün satırlarda Bearer zorunludur. M kendi hayvanları ve randevularıyla, V kendisine atanmış randevularla sınırlıdır. A tüm kayıtlara iş kuralları çerçevesinde erişir. Katalog her rol için yalnızca aktif ve yayımlanabilir kayıtları gösterir.

| Metot ve yol | Erişim | Sorgu veya JSON gövdesi | Başarılı yanıt | Özel hatalar |
| --- | --- | --- | --- | --- |
| POST /auth/token | Açık | LoginRequestDto | 200 AccessTokenDto | 400, 401, 403 |
| GET /clinics | Açık | — | 200 ClinicDto[] | — |
| GET /clinics/{id} | Açık | — | 200 ClinicDto | 404 |
| GET /clinics/{id}/working-hours | Açık | — | 200 ClinicWorkingHourDto[] | 404 |
| GET /services | Açık | search, minDuration, maxDuration, minPrice, maxPrice, isActive, sayfa | 200 PageDto&lt;ServiceDto&gt; | 400 |
| GET /services/{id} | Açık | — | 200 ServiceDto | 404 |
| GET /veterinarians | Açık | serviceId, specializationId, date, search, sayfa | 200 PageDto&lt;VeterinarianDto&gt; | 400 |
| GET /veterinarians/{id} | Açık | — | 200 VeterinarianDetailDto | 404 |
| GET /veterinarians/{id}/services | Açık | — | 200 ServiceDto[] | 404 |
| GET /veterinarians/{id}/specializations | Açık | — | 200 SpecializationDto[] | 404 |
| GET /veterinarians/{id}/availability | Açık | date, sayfa | 200 PageDto&lt;VeterinarianAvailabilityDto&gt; | 400, 404 |
| GET /pets | A, M | sayfa | 200 PageDto&lt;PetDto&gt; | 400 |
| GET /pets/{id} | A, M | — | 200 PetDto | 404 |
| GET /pets/{id}/vaccinations | A, M, V kendi aşıları | sayfa | 200 PageDto&lt;VaccinationRecordDto&gt; | 400, 404 |
| GET /pets/{id}/examinations | A, M, V kendi tamamlanan muayeneleri | sayfa | 200 PageDto&lt;ExaminationRecordDto&gt; | 400, 404 |
| GET /pets/{id}/health-history | A, M | — | 200 PetHealthHistoryDto | 404 |
| GET /appointments | A, M, V | status, veterinarianId, petId, serviceId, fromDate, toDate, sayfa | 200 PageDto&lt;AppointmentDto&gt; | 400 |
| GET /appointments/{id} | A, M, V | — | 200 AppointmentDetailDto | 404 |
| GET /appointments/available-slots | A, M | serviceId, veterinarianId, date zorunlu | 200 AvailableSlotDto[] | 400 |
| POST /appointments | A, M | CreateAppointmentRequestDto | 201 AppointmentDetailDto ve Location | 400, 404, 409 |
| POST /appointments/{id}/approve | A, V | Gövdesiz | 204 | 404, 409 |
| POST /appointments/{id}/reject | A, V | RejectAppointmentRequestDto | 204 | 400, 404, 409 |
| POST /appointments/{id}/cancel | A, M, V | İsteğe bağlı CancelAppointmentRequestDto | 204 | 400, 404, 409 |
| POST /appointments/{id}/complete | A, V | Gövdesiz | 204 | 404, 409 |

### Filtreler ve sayfalama

- Sayfa işaretli tüm sorgularda `page=1`, `pageSize=20` varsayılandır. Boyut 1–100, sayfa numarası 1–21474836 aralığındadır. `PageDto` alanları `page`, `pageSize`, `totalCount`, `totalPages`, `items` şeklindedir. Son sayfadan ileri gidilirse boş `items` döner. Yetki kapsamı filtrelerden ve sayımdan önce uygulanır.
- Hizmet araması isimde, veteriner araması ad ve soyad üzerinde çalışır. En çok 100 karakter kabul edilir. Hizmet süresi dakika cinsinden 0–480, fiyat 0–1000000 aralığında filtrelenebilir. Sınırlar dahildir. `isActive=false` boş sonuç verir.
- Örnek birleşik filtre `GET /api/veterinarians?serviceId=2&specializationId=1&date=2026-12-15&search=vet&page=1&pageSize=10`. `date` varsa seçilen hizmete veya hizmet verilmemişse en az bir aktif hizmete yeterli boş zaman gerekir. `availability` yalnızca tanımlı müsait çalışma aralıklarını verir. Kapasite için `available-slots` kullanın.
- `status` değerleri Pending, Approved, Rejected, Completed ve Cancelled. `fromDate` ve `toDate` yerel başlangıç gününe göre iki sınırı da içerir. Geçmiş randevular sorgulanabilir. Planlama için kullanılan `date` ise bugün ile 90 gün sonrası arasındadır. Tarihler `yyyy-MM-dd` biçimindedir.
- Birleşik geçmiş tek hayvanın aşılarını, muayenelerini, randevularını ve yaklaşan doz veya kontrollerini döndürür. Bu özet sayfalanmaz. Büyük geçmişlerde ayrı sayfalı listeleri kullanın.

### Randevu sözleşmesi

`petId`, `veterinarianId`, `serviceId` pozitif tamsayılar ve `startTime` zorunludur. `ownerNotes` isteğe bağlıdır ve en çok 500 karakterdir. Klinik yerel saati ISO 8601 biçiminde `yyyy-MM-ddTHH:mm` veya `yyyy-MM-ddTHH:mm:ss` olarak gönderilir. Geçmiş zaman, 90 günlük pencerenin dışı, `Z` ve `+03:00` gibi ofsetler 400 döner. Sunucu ve SQL Server saat dilimleri klinik ile uyumlu olmalıdır. Türkiye kurulumu için İstanbul saati kullanın. `createdAt` ve `updatedAt` UTC'dir.

Uygun saat bulunmazsa 200 ve `[]` döner. **Saat sorgusu rezervasyon yapmaz.** Oluşturma sırasında sahiplik, hizmet, klinik, takvim, veteriner ve hayvan çakışması aynı Serializable işlemde yeniden kontrol edilir. Sunucu bitişi, süreyi, fiyatı, Pending durumunu ve zaman damgalarını belirler. İstekle gönderilen fazladan yetki, sahiplik ve hesaplanan alanlar kullanılmaz.

- Yalnızca gelecekteki Pending randevu onaylanabilir. Onayda uygunluk tekrar denetlenir.
- Pending randevunun reddi için `{"rejectionReason":"Takvim değişti"}` gibi 1–500 karakterlik dolu bir gerekçe gerekir.
- M yalnızca gelecekteki Pending veya Approved randevusunu iptal edebilir. A ve atanmış V bu iki durumda başlangıçtan sonra da iptal edebilir. İptalde `{"expectedStatus":"Pending"}` veya `{"expectedStatus":"Approved"}` ile istemcinin gördüğü durumu iletin. Gövde yoksa sunucu güncel durumu okur.
- Approved randevu başlangıç anından itibaren tamamlanabilir. Rejected, Cancelled ve Completed son durumlardır.

### Hatalar

Hatalar `application/problem+json` biçimindedir. Alan doğrulaması için `ValidationProblemDetails.errors`, diğer hatalar için `ProblemDetails` kullanılır. Randevu işlem hatalarında varsa `code` alanını değerlendirin.

| HTTP | Anlamı |
| --- | --- |
| 400 | HTTP üzerinden istek, bozuk JSON, alan ya da filtre hatası |
| 401 | Eksik, süresi geçmiş veya geçersiz token ya da başarısız giriş |
| 403 | Rol yetersiz, veteriner pasif veya mevcut oturumun hesap denetimi başarısız |
| 404 | Kayıt yok, yayımlanmıyor veya erişim kapsamının dışında |
| 409 | SlotUnavailable, InvalidTransition veya ConcurrentChange. Güncel kaydı ve takvimi yeniden okuyun |
| 500 | Beklenmeyen hata veya kayıt hatası. Yanıtta iç sistem ayrıntısı verilmez |

Kimlik hataları HTML giriş sayfasına yönlendirme yapmaz. Ayrı istek hızı sınırı eklenmedi. 429 bu sürümün sözleşmesinde yoktur.

## Doğrulanan HTTP örnekleri

14 Aralık 2026 tarihli `ApiTests.CreateStatusLifecycleAndExamples` çalıştırmasında TestServer ve geçici SQL Server LocalDB kullanıldı. Örnekte token gösterilmiyor. Tekrar çalıştırırken tarihi ve kimlikleri yenileyin.

```http
GET /api/appointments/available-slots?serviceId=2&veterinarianId=1&date=2026-12-15
Authorization: Bearer {{memberToken}}
```

200 yanıtındaki diziden seçilen bir kayıt

```json
{"startTime":"2026-12-15T10:00:00","endTime":"2026-12-15T10:30:00"}
```

```http
POST /api/appointments
Authorization: Bearer {{memberToken}}
Content-Type: application/json

{"petId":1,"veterinarianId":1,"serviceId":2,"startTime":"2026-12-15T10:00:00","ownerNotes":"Test"}
```

**201 Created** döndü. `Location` başlığının yol bölümü `/api/appointments/1` olarak doğrulandı.

```json
{
  "id": 1, "petId": 1, "veterinarianId": 1, "serviceId": 2,
  "startTime": "2026-12-15T10:00:00", "endTime": "2026-12-15T10:30:00",
  "durationMinutes": 30, "price": 200.00, "status": "Pending",
  "ownerNotes": "Test", "rejectionReason": null,
  "createdAt": "2026-12-14T18:28:29.3712703Z", "updatedAt": null
}
```

Aynı POST tekrarlandığında **409 Conflict** döndü. İsteğe özgü `traceId` örnekten çıkarıldı.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Seçilen saat uygun değil veya artık dolu.",
  "status": 409,
  "code": "SlotUnavailable"
}
```

Atanmış veterinerin `POST /api/appointments/1/approve` isteği 204 döndü. Üye eski Pending durumuyla iptal istediğinde 409, Approved ile iptal ettiğinde 204 aldı. Aynı saat yeni bir randevu için tekrar kullanılabildi.
