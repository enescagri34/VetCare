# VetCare teknik doğrulama raporu

**16 Aralık 2026 · Son doğrulanmış commit `2305e63`**

[Proje raporu](../README.md) · [Gereksinim matrisi](REQUIREMENTS_CHECKLIST.md) · [Teknik rehber ve canlı demo](DEFENSE_GUIDE.md)

## 1. Kapsam ve sonuçlar

GitHub’dan klonlanan `a8cdaf2` üzerinde temiz kurulum, derleme, otomatik testler ve uçtan uca doğrulama gerçekleştirildi. `2305e63` ile yalnızca belgeler değişti. İki sürümün uygulama ve test kaynakları aynı. Aşağıdaki sonuçlar aynı 150 senaryonun iki yapılandırmadaki çalışmasını gösterir.

| Yapılandırma | Derleme hatası | Uyarı | Geçen | Başarısız | Atlanan |
| --- | ---: | ---: | ---: | ---: | ---: |
| Debug | 0 | 0 | 150 | 0 | 0 |
| Release | 0 | 0 | 150 | 0 | 0 |

[Test projesinde](../VetCare/VetCare.Tests) randevu için 20, muayene için 18, aşı için 9, güvenlik için 4, REST API için 42, MCP için 39 ve [FinalTests](../VetCare/VetCare.Tests/FinalTests.cs) sınıfında 18 senaryo bulunuyor. Tarayıcı ve Inspector kontrolleri bu sayıya dahil değildir.

## 2. Temiz kurulum ve veri modeli

| Kontrol | Sonuç |
| --- | --- |
| Ortam | Windows, .NET SDK 11.0.101, hedef `net10.0`, .NET ve ASP.NET Core çalışma zamanları 10.0.16, SQL Server Express LocalDB |
| Bağımlılıklar | İlk NuGet bağlantısında `NU1900` uyarısı görüldü. Tekrarlanan restore başarılı oldu. Doğrudan ve geçişli paketlerde bilinen açık raporlanmadı. |
| Migration | Önbellekteki `dotnet-ef` 10.0.16 ile boş veritabanına `CreateIdentitySchema` ve `AddVetCareDomain` uygulandı. README’deki araç kurulumu da tekrarlandı. EF bekleyen model değişikliği bildirmedi. |
| Şema | [ER diyagramı](diagrams/erd.svg) ve [Mermaid kaynağı](diagrams/erd.mmd) SQL şemasındaki 19 tablo, 118 sütun ve 22 yabancı anahtarla eşleşti. |
| Identity | `Admin`, `Member` ve `Veterinarian` rolleri oluşturuldu. Chrome üzerinden yönergedeki hesapla HTTPS oturumu açıldı. `/Admin` HTTP 200 döndürdü. |
| İzolasyon | Ayrı bir LocalDB veritabanı ve geçici User Secrets dizini kullanıldı. Deneme sonunda geçici veritabanı ve kimlik bilgileri kaldırıldı. Asıl User Secrets dosyasının SHA-256 özeti değişmedi. |

## 3. Uçtan uca randevu işlemleri

16 Aralık’ta yapılan doğrulamada yönetici, 30 dakikalık Genel Muayene hizmetini bir hekimle eşleştirdi. Hekime 17 Aralık için 09.00–13.00 müsaitliği tanımlandı. Üye kendi hesabında Misket’i kaydetti. Aşağıdaki işlemler aynı takvim üzerinde denendi.

| Arayüz | İşlem | Gözlenen sonuç |
| --- | --- | --- |
| MVC | Üye 10.00–10.30 talebi oluşturdu. Atanmış hekim onayladı. | Randevu `Pending` durumundan `Approved` durumuna geçti. |
| MVC ve REST | Açık kalan ikinci formdan ve üye kimliğiyle API üzerinden 10.15 talebi gönderildi. | MVC kaydı engelledi. API HTTP 409 döndürdü. 10.30 başlangıcı boş kaldı. |
| [REST API](api/README.md) | OpenAPI belgesi, filtreli hizmet sorgusu ve kimliksiz randevu sorgusu incelendi. | 24 HTTP işlemi sayıldı. Filtreli istek 200, kimliksiz istek 401 döndürdü. |
| [MCP Inspector](mcp/README.md) | `tools/list` ardından `get_available_appointment_slots` ve `get_pet_vaccination_schedule` çağrıldı. | Üç araç listelendi. 12 uygun başlangıç, bir geçmiş aşı ve yaklaşan bir doz görüldü. |
| MCP, SQL, REST ve MVC | `create_appointment` ile 11.00–11.30 talebi oluşturuldu ve aynı çağrı tekrarlandı. | 750 TL tutarındaki `Pending` kayıt üç katmanda doğrulandı. Tekrarda `SlotUnavailable` döndü. Toplam iki randevu kaldı. |

MCP doğrulamasında Node.js 24.24.0 ve Inspector CLI 2.19.0 kullanıldı. [Örnek çağrılar](mcp/tool-examples.md) önceki oturuma aittir. Tekrar çalıştırırken güncel kayıt kimlikleri ve gelecekteki uygun bir saat seçilmelidir.

## 4. Tarayıcı ve erişilebilirlik

15 Aralık 2026’da Chrome 159, Playwright ve axe-core ile 49 sayfa ve rol birleşimi dört ekran genişliğinde incelendi. 16 Aralık’ta Chrome üzerinde giriş, rol akışları ve GitHub’daki README görselleri doğrulandı.

| CSS genişliği | Açılan ekran | Sayfa düzeyinde yatay taşma | Etiketsiz denetim veya bozuk resim | Otomatik erişilebilirlik taraması |
| ---: | ---: | ---: | ---: | --- |
| 375 px | 49 | 0 | 0 | 49 ekran |
| 768 px | 49 | 0 | 0 | — |
| 1024 px | 49 | 0 | 0 | — |
| 1440 px | 49 | 0 | 0 | 49 ekran |

196 yerleşim kontrolünde sayfa düzeyinde yatay taşma görülmedi. İki uç genişlikte axe-core’un WCAG 2 A, AA ve 2.1 AA için çalıştırılan kuralları ihlal bildirmedi. Otomatik tarama tam erişilebilirlik değerlendirmesi sağlamaz.

## 5. Güvenlik ve kapsam sınırları

- Rol ve kayıt sahipliği, CSRF, XSS kodlaması, yetkisiz alan gönderimi, eşzamanlı kayıtlar, MCP erişimi ve Production ortamındaki kısıtlamalar test edildi.
- Kaynak ve dosya adı taramasında güncel dosyalarda sabit değerlendirme parolası, erişim belirteci, özel anahtar veya parolalı bağlantı bilgisi saptanmadı. Örüntü taramasının kapsamı sınırlıdır.
- `87908c2` sürümünde yer alan demo parolası karşılaştırması `424886c` ile kaldırıldı. Eski değer Git geçmişinden erişilebilir. Değerlendirme hesabının kullanımı izole Development ortamıyla sınırlıdır.
- Fiziksel cihaz, ekran okuyucu, diğer tarayıcı motorları, gerçek e-posta teslimi, üretim dağıtımı ve yük testleri doğrulama kapsamı dışındadır.

## 6. Sonuçları yeniden üretme

[README’nin](../README.md) 25–27. bölümleri gerekli araçları, ayrı veritabanını ve HTTPS profilini açıklar. Aşağıdaki komutlar depo kökünde çalıştırılır. Testler kendilerine ait geçici LocalDB veritabanlarını kullanır.

```powershell
dotnet restore VetCare/VetCare.slnx
dotnet build VetCare/VetCare.slnx -c Debug --no-restore
dotnet build VetCare/VetCare.slnx -c Release --no-restore
dotnet test VetCare/VetCare.slnx -c Debug --no-build
dotnet test VetCare/VetCare.slnx -c Release --no-build
dotnet list VetCare/VetCare.slnx package --vulnerable --include-transitive --no-restore
git diff --check
```
