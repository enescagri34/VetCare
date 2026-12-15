# VetCare gereksinim denetimi

**15 Aralık 2026** · Başlangıç sürümü `b72f562`. Kapsam, kullanıcının aktardığı ödev yönergesidir. Depoda ayrı bir resmî yönerge dosyası bulunmadı.

Frontend çalışmasından önce yapılan ilk incelemede 132 test geçti. Randevuda durum geçişleri vardı. Gerçek düzenleme ve fiziksel silme, açık değerlendirme profili, iki kişisel panel ve rapor eksikti. Diğer CRUD işlemlerinin bazıları yalnız kodda görülebildiğinden tarayıcı doğrulamasına kadar açık bırakıldı. Aşağıdaki tablo uygulama sonrasındaki sonucu gösterir.

Z zorunlu, İ isteğe bağlı. Durumlar **Tamamlandı**, **Kısmen tamamlandı**, **Eksik**, **Doğrulanamadı**, **Kapsam dışı**. Controller adlarında Controller son eki, görünüm adlarında Views ve cshtml kısaltılmıştır. Kimlik ekranları Razor Pages kullanır. Uygulama [kaynakları](../VetCare/VetCare), [testler](../VetCare/VetCare.Tests) ve [doğrulama koşulları](FINAL_CHECKLIST.md) birlikte okunmalıdır.

## Uygulama ve iş kuralları

| Gereksinim | Tür | Durum | Controller veya giriş | Servis veya veri | View | İlgili test | Doğrulama kanıtı | Eksik işlem |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| C#, ASP.NET Core MVC, .NET 10 LTS | Z | Tamamlandı | Program, Home | DI | Home/Index | Build ve HTTP | Debug ve Release, net10.0, HTTPS 200 | — |
| EF Core Code First, SQL Server ve migration | Z | Tamamlandı | Program | ApplicationDbContext | — | AppointmentFixture, EF CLI | Boş LocalDB, iki migration, model farkı yok | — |
| LINQ | Z | Tamamlandı | CatalogApi, Admin | DashboardService | Admin/Index | PublicCatalogFiltersServicesAndPaginates | [Filtreyle tek sonuç](screenshots/rest-request.png) | — |
| Identity, üye kaydı, üç rol | Z | Tamamlandı | Register, Login | UserManager, DbInitializer | Account | Tarayıcı ve SafeguardTests | 3 rol, Admin girişi, Member kaydı, hekim girişi | — |
| Yerel değerlendirme yöneticisi | Z | Tamamlandı | Login, AuthApi | AccountConfirmation, DbInitializer | Login | EvaluationProfileRequiresExplicitDevelopmentSwitch | Test e-postası ve rastgele kısa parola ile açık profil, kapalı profil, Production, işaretsiz eski kullanıcı ve tekrar başlatma | Gerçek bilgiler yalnız değerlendirme bilgisayarında girilecek |
| Rol ve sahiplik | Z | Tamamlandı | Pets, Appointments, Examinations | PetHistoryService, AppointmentService | Details, History | MvcEnforcesAccessAndAntiforgery, MembersHaveReadOnlyAccessToTheirPets | Yabancı kayıt gizlendi, yetkisiz yazma reddedildi | — |
| Tek klinik ve saatleri | Z | Tamamlandı | Clinic, ClinicHours | ApplicationDbContext | Index | MVC POST, haftalık takvim ve randevu | [Ana sayfa](screenshots/home.png), açık günde saat üretimi | — |
| Çoklu klinik CRUD | İ | Kapsam dışı | Clinic | Tek klinik | Clinic/Index | — | Yönerge tek klinik kabul ediyor | — |
| Hizmet CRUD | Z | Tamamlandı | Services | ApplicationDbContext | Index, Form | MVC ve SQL | [Liste](screenshots/services.png), deneme ücreti 140’tan 180’e güncellendi ve kayıt silindi | — |
| Veteriner CRUD | Z | Tamamlandı | Veterinarians | UserManager, ApplicationDbContext | Index, Form | MVC ve SQL | [Liste](screenshots/vets.png), ayrı hekim oluşturuldu, unvan değişti ve profil silindi | — |
| Uzmanlık ve eşleştirmeler | Z | Tamamlandı | Specializations, VeterinarianAssignments | ApplicationDbContext | Form, Edit | MVC ve SQL, AJAX | [Eşleştirme](screenshots/assignments.png), üç hizmet bağlantısı, deneme uzmanlığı güncelleme ve silme | — |
| Müsaitlik CRUD | Z | Tamamlandı | Availability | ApplicationDbContext | Index, Form | MVC ve SQL | [Program](screenshots/availability.png), ikinci hekimde bitiş 11.00’dan 12.00’ye alındı, deneme kaydı silindi | — |
| Hayvan CRUD | Z | Tamamlandı | Pets | PetHistoryService, ApplicationDbContext | Index, Form | MVC ve SQL | [Hayvanlar](screenshots/pets.png), üye kaydı 5 kg’dan 7 kg’a değiştirildi ve silindi | — |
| Aşı CRUD | Z | Tamamlandı | Vaccinations | PetHistoryService | Index, Form | VaccinationTests ve MVC | [Liste](screenshots/vaccinations.png), not değişimi ve silme SQL’de kontrol edildi | — |
| Muayene ve sağlık geçmişi | Z | Tamamlandı | Examinations, Pets | ExaminationService, PetHistoryService | Details, Form, History | ExaminationTests | [Geçmiş](screenshots/history.png), tekillik, sahiplik, hekim sınırları | — |
| Randevu oluşturma, liste ve detay | Z | Tamamlandı | Appointments | AppointmentService | Create, Index, Details | MvcCreatesPendingBookingWithoutTrustingPostedRoleOrStatus | [Oluşturma](screenshots/booking.png) ve [detay](screenshots/details.png) | — |
| Randevu güncelleme ve yeniden onay | Z | Tamamlandı | Appointments.Edit | EditAsync, SaveAsync | Create | EditExcludesSelfAndReplans, NoteOnlyEditKeepsApprovalAndSlot, StartedReservationCannotBeMovedIntoFuture | [Düzenleme](screenshots/edit.png), sürüm, fiyat, durum, değişmez hayvan ve 409 | — |
| İptal ve kalıcı silme | Z | Tamamlandı | Appointments.Cancel, Delete | ChangeStatusAsync, DeleteAsync | _Actions | PhysicalDeleteRequiresSafeState, EditAndDeleteRequireOwnershipRoleCsrfAndConfirmation | Tarayıcıda üye iptali ve Admin onayı, SQL’de satır yok. Bağlı muayene korundu | — |
| Süre ve eşzamanlılık | Z | Tamamlandı | Appointments, AppointmentsApi, ClinicTools | FindSlotsAsync, SaveAsync | Create | ConcurrentEditAndCreateAllowOnlyOneReservation, ConcurrentMcpAndMcpOrRestHaveOneWinner | Yarışan işlemlerde tek kayıt, bitişe komşu saat geçerli | — |

## Arayüz ve entegrasyon

| Gereksinim | Tür | Durum | Controller veya giriş | Servis veya veri | View | İlgili test | Doğrulama kanıtı | Eksik işlem |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| HTML5, CSS3, Bootstrap 5, JavaScript ve jQuery | Z | Tamamlandı | MVC ve Identity | Yerel statik dosyalar | _Layout, _AdminLayout | Chrome, 4 genişlik | [Mobil](screenshots/mobile.png), iki menü ve klavye | — |
| İstemci ve sunucu doğrulaması | Z | Tamamlandı | Register, Appointments | DataAnnotations, Identity | Register, Create | Boş kayıt formu, InvalidFieldsNeverPersist | Tarayıcıda alan hatası, geçersiz POST kalıcı değil | — |
| Ana sayfa, marka, gizlilik ve hata sayfaları | Z | Tamamlandı | Home, Identity | EF Core | Index, Privacy, Error, AccessDenied | PublicCatalogAndDoctorFilterExposeOnlyActiveAssignments, LocalizedErrorsAndAccountAreReachable | Pasif satırlar gizli, güvenli giriş dönüşü, 404 ve 500 görünümü | — |
| Admin paneli ve 11 menü | Z | Tamamlandı | Admin | DashboardService | Admin/Index | Chrome, her bağlantıya GET | [Sayaçlar](screenshots/admin.png), 11 bölüm ve ana sayfa HTTP 200 | — |
| Üye ve hekim panelleri | Z | Tamamlandı | Dashboard | DashboardService | Dashboard/Index, _Visits | DashboardScopesVisitsAndPets, InactiveVetCannotOpenDashboard | [Üye](screenshots/member.png), [hekim](screenshots/veterinarian.png), yabancı veri ve pasif profil kontrolleri | — |
| Dinamik hekim ve saat seçimi | Z | Tamamlandı | Appointments.Doctors, Slots | AppointmentService | Create, booking.js | PublicCatalogAndDoctorFilterExposeOnlyActiveAssignments, Chrome | [Özet](screenshots/mobile-booking.png), Space ve yön tuşları, 09.30–10.00 | — |
| REST, DTO, LINQ, HTTP kodları | Z | Tamamlandı | Controllers/Api | ApiAccess, AppointmentService, PetHistoryService | [API belgesi](api/README.md) | 42 ApiTests | 24 işlem, [canlı yanıt](screenshots/rest-request.png), 201, 204 ve hata testleri | — |
| MCP C# SDK, yetki ve keşif | Z | Tamamlandı | Program, ClinicTools | McpConfiguration, ApiAccess | Inspector | DiscoveryShowsOnlyThreeToolsAndCorrectInputSchemas, TransportRejectsUnsafeRequests | [Araçlar](screenshots/mcp/02-tools-list.png), Production 404 | — |
| Üç MCP aracı, SQL yazma, ortak servis | Z | Tamamlandı | ClinicTools, Appointments, AppointmentsApi | AppointmentService, PetHistoryService | Inspector, Details | CreatedBookingIsPendingInSqlRestAndMvcAndCannotBeBookedAgain | [İlk çağrılar](mcp/tool-examples.md), [ikinci kurulum](screenshots/mcp-appointment.png) | — |
| Fiziksel cihaz ve ekran okuyucu | İ | Doğrulanamadı | Tüm ekranlar | — | — | Sadece Chrome | 196 görünüm kontrolü | Donanım üzerinde doğrulanmadı |
| Uzak MCP ve tam OAuth 2.1 | İ | Kapsam dışı | /mcp | Yerel Identity | — | Production 404 | Yalnız Development ve Testing | — |

## Belgeler ve teslim

| Gereksinim | Tür | Durum | Controller | Servis | View | İlgili test | Kanıt | Eksik işlem |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Rapor, ER, gerçek görseller | Z | Tamamlandı | — | EF, SQL kataloğu | — | SVG ve bağlantı denetimi | [32 bölüm](../README.md), [19 tablo](diagrams/erd.svg), 31 PNG | Uzak kopyaya aktarım bekliyor |
| Savunma hazırlığı | Z | Tamamlandı | — | — | — | Dosya ve metot eşleştirmesi | [36 soru ve 10 dakika](DEFENSE_GUIDE.md) | Sunum provası öğrenciye ait |
| Public GitHub ve ilk README | Z | Tamamlandı | — | — | — | GitHub metadata, git ls-tree | [Public depo](https://github.com/enescagri34/VetCare), c96451f | — |
| En az 10 commit, 10 farklı gün | Z | Kısmen tamamlandı | — | — | — | git log | 18 commit, 7–15 Aralık arasında 9 gün | Bir gerçek farklı gün |
| Üç satırlık SABİS TXT | Z | Tamamlandı | — | — | — | Satır ve değer kontrolü | [Doldurulmuş şablon](../SABIS.txt) | Son kontrol |
| GitHub’a son aktarım ve SABİS’e yükleme | Z | Eksik | — | — | — | Git durumu | Yerel değişiklikler, yükleme yapılmadı | Kullanıcı onayıyla commit ve push, öğrenci tarafından TXT yükleme |
