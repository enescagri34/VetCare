# Adım 17 · Son kontrol ve teslim listesi

**16 Aralık 2026 · GitHub’daki [a8cdaf2](https://github.com/enescagri34/VetCare/commit/a8cdaf2a570aef1f37002ad07dcb41eabeeaa375) sürümü doğrulandı.** Teslim tarihi 18 Aralık 2026. On farklı commit günü şartı, son belge değişikliklerinin yayımlanması ve SABİS yüklemesi açık.

[Proje raporu](../README.md) · [15 Aralık gereksinim matrisi](REQUIREMENTS_CHECKLIST.md) · [Savunma](DEFENSE_GUIDE.md) · [Durum ve dosyalar](../DEVELOPMENT_STATUS.md)

## 1. Teknik sonuçlar

| Kontrol | 16 Aralık sonucu |
| --- | --- |
| Proje hedefi | net10.0. Windows, global .NET SDK 11.0.101, Microsoft.NETCore.App ve Microsoft.AspNetCore.App 10.0.16 |
| Debug ve Release | İki projede iki yapılandırma da 0 hata, 0 uyarı |
| Debug ve Release xUnit | Her koşuda 150 geçti, 0 başarısız, 0 atlandı |
| Test dağılımı | Appointment 20, Examination 18, Vaccination 9, Safeguard 4, API 42, MCP 37, MCP servis 2, Final 18 |
| NuGet | Doğrudan ve geçişli bağımlılıklar için yapılandırılmış kaynaklarda bilinen güvenlik açığı raporlanmadı |
| SQL | İki migration, EF bekleyen model değişikliği yok. Eski migration dosyaları korundu |
| REST | Canlı OpenAPI belgesinde 24 HTTP işlemi. Filtreli GET 200, kimliksiz korumalı GET 401, çakışan POST 409 |
| MCP | Inspector CLI 2.19.0 ile üç araç listelendi ve çağrıldı. Yeni randevu MVC, REST ve SQL’de görüldü |
| ER | [Mermaid kaynağı](diagrams/erd.mmd) ve [SVG](diagrams/erd.svg) incelendi. SQL şemasında 19 tablo, 118 sütun ve 22 yabancı anahtar doğrulandı |
| GitHub | README’deki 14 görsel Chrome’da yüklendi. Göreli bağlantı kontrolleri geçti |
| SABİS | [Üç satır](../SABIS.txt) sırasıyla `b241210088`, Enes Çağrı Çalışkan ve `https://github.com/enescagri34/VetCare`. Rapordaki grup 2-A |

### Tekrar çalıştırma

```powershell
dotnet restore VetCare/VetCare.slnx
dotnet build VetCare/VetCare.slnx -c Debug --no-restore
dotnet build VetCare/VetCare.slnx -c Release --no-restore
dotnet test VetCare/VetCare.slnx -c Debug --no-build
dotnet test VetCare/VetCare.slnx -c Release --no-build
dotnet list VetCare/VetCare.slnx package --vulnerable --include-transitive --no-restore
git diff --check
```

[FinalTests.cs](../VetCare/VetCare.Tests/FinalTests.cs) içindeki 18 senaryo düzenleme, sürüm yarışları, not değişikliği, başlamış randevu, altı silme durumu, yetki, CSRF, sahiplik, pasif hekim, katalog, AJAX ve değerlendirme profili gibi sınırları kapsar. Tarayıcı adımları test sayısının dışındadır.

## 2. Temiz kurulum ve veri güvenliği

- [x] Herkese açık GitHub deposu ayrı bir geçici dizine klonlandı. Aynı bilgisayardaki SDK, NuGet önbelleği, güvenilen geliştirme sertifikası ve SQL Server Express LocalDB kullanıldı.
- [x] İlk restore sırasında NuGet güvenlik kaynağında `NU1900` uyarısı, EF aracı kurulumunda bağlantı sorunu görüldü. Restore yeniden çalıştırıldığında geçti. Migration için önbellekteki `dotnet-ef` 10.0.16 kullanıldı. Sonrasında README’deki kurulum komutu da başarılı oldu ve model kontrolü tekrar geçti.
- [x] Ayrı ve boş LocalDB veritabanına `CreateIdentitySchema` ve `AddVetCareDomain` uygulandı. Uygulama başlangıcında `Admin`, `Member` ve `Veterinarian` rolleri oluştu.
- [x] `Evaluation:Enabled`, `Evaluation:Email` ve `Evaluation:Password` ayrı bir APPDATA dizininde User Secrets’a standart girdiden aktarıldı. Otomatik denemede parola etkileşimli istem yerine bellekte sağlandı. Normal kullanıcı parola ilkesi değiştirilmedi.
- [x] Release derlemesi `https` profiliyle çalıştırıldı. Chrome 159 ve Playwright ile `b241210088@sakarya.edu.tr` ve yönergedeki parola kullanılarak giriş yapıldı. `/Admin` genel bakış sayfası HTTP 200 verdi. E-posta doğrulanmıştı, hesap kilidi yoktu.
- [x] Kestrel durduruldu. Yalnız bu deneme için açılan veritabanı EF hedefi kontrol edilerek kaldırıldı. Deneme ve otomatik test veritabanı sayısı sıfıra döndü. Mevcut `VetCareDb` kullanılmadı. Geçici Inspector yapılandırması ve denemeye ait User Secrets anahtarları temizlendi. Asıl User Secrets dosyasının SHA-256 özeti değişmedi.

### 16 Aralık sunum provası

1. Admin klinik saatlerini, 30 dakikalık Genel Muayene hizmetini (750 TL), uzmanlığı ve hekimi tanımladı. Hizmeti hekimle eşleştirip 17 Aralık için 09.00–13.00 müsaitliği kaydetti.
2. Üye kaydı ve girişi yapıldı. Misket ve örnek aşı kaydı oluşturuldu. Üye 10.00–10.30 randevusu istedi. Atanmış veteriner kendi oturumunda talebi onayladı.
3. Önceden açık ikinci sekmeden 10.15 talebi gönderildi. MVC çakışmayı engelledi. Aynı talep üye kimliğiyle REST üzerinden 409 döndürdü. 10.30 başlangıcı boş kaldı. `GET /api/services?search=Genel&minDuration=15` beklenen hizmeti döndürdü.
4. Node.js 24.24.0 ve Inspector CLI ile `get_available_appointment_slots` 12 uygun başlangıç, `get_pet_vaccination_schedule` bir geçmiş aşı ve yaklaşan bir doz döndürdü. `create_appointment` 11.00–11.30 için `Pending` kayıt oluşturdu. Tekrarda `SlotUnavailable` alındı. SQL’de toplam iki randevu kaldı.

Bu tarihler prova kaydıdır. Canlı sunum için [gün seçimi ve işlem sırasını](DEFENSE_GUIDE.md) kullan.

## 3. Tarayıcı ve erişilebilirlik · 15 Aralık arşivi

Aşağıdaki 196 yerleşim kontrolü 15 Aralık’ta yapıldı. 16 Aralık’ta Chrome ile temiz kurulum, rol akışları ve GitHub görselleri kontrol edildi.

Chrome 159.0.8154.58, Playwright ve axe-core ile 49 sayfa/rol birleşimi dört genişlikte açıldı. Otomasyon ve yardımcı paketler geçici çalışma alanında tutuldu. Proje için Node bağımlılığı eklenmedi.

| CSS genişliği | Açılan ekran | Sayfa düzeyinde yatay taşma | Etiketsiz denetim veya bozuk resim | Otomatik erişilebilirlik taraması |
| ---: | ---: | ---: | ---: | --- |
| 375 px | 49 | 0 | 0 | 49 ekran |
| 768 px | 49 | 0 | 0 | — |
| 1024 px | 49 | 0 | 0 | — |
| 1440 px | 49 | 0 | 0 | 49 ekran |

İlk kontrolde hekim ve aşı düzenleme sayfalarında üç salt okunur alanın label eşleşmesi düzeltildi. Klavye odağıyla açılan içerik bağlantısının sayfayı kaydırması giderildi. Son turda **196 yerleşim kontrolünde** sorun bulunmadı. İki uç genişlikte axe-core’un WCAG 2 A, AA ve 2.1 AA etiketleriyle çalıştırılan kurallar ihlal bildirmedi. Bu sonuç eksiksiz WCAG uyumluluk beyanı değildir.

| Alan | Kontrol edilen sayfalar |
| --- | --- |
| Genel ve Identity | Ana sayfa, giriş, kayıt, gizlilik, erişim engeli, bulunmayan yol, Home/Error, hesap profili, e-posta, şifre, kişisel veri, iki adımlı doğrulama ve kurulum |
| Yönetim | Genel bakış, klinik, saatler, hizmetler, hekimler, eşleştirme, uzmanlıklar, müsaitlik, hayvanlar, randevular, aşılar ve muayeneler |
| Üye | Panel, hayvan listesi, sağlık geçmişi, randevu listesi, detay, düzenleme ve oluşturma |
| Veteriner | Panel, aşı ve muayene listesi, muayene düzenleme ve detay |
| Ek formlar | Hizmet, veteriner, uzmanlık, hayvan, aşı ve müsaitlik için oluşturma ve düzenleme |

- [x] On bir yönetim bağlantısı ve ana sayfa 200 döndürdü. Mobil navbar ve sidebar Enter ile açılıp kapandı. İlk Tab odağı “İçeriğe geç” üzerinde 3 px görünür çerçeve aldı.
- [x] Üyelik formu boş gönderimde alan hatası verdi. Misafir randevu bağlantısı girişten sonra yerel randevu formuna döndü. Saat seçimi Space ve yön tuşlarıyla çalıştı.
- [x] Boş bir tarih ve tarayıcıdan kesilen saat isteği ayrı mesajlar üretti, kayıt düğmesi kilitlendi. Geciktirilen eski istek yeni günün saatlerini değiştirmedi. Dış dönüş adresi giriş formuna taşınmadı.
- [x] Tablo sarmalayıcıları kendi içinde kayabilir. Odak, kontrast, form etiketleri, kartlar, butonlar, saatler ve özet incelendi. Hata görünümü 500 durumuyla doğrudan açıldı. Üretim sunucusunda kasıtlı çökme oluşturulmadı.
- [ ] Fiziksel telefon, ekran okuyucu, diğer tarayıcı motorları, gerçek e-posta teslimi, üretim TLS, yük testi ve uzak OAuth 2.1 doğrulanmadı.

## 4. Güvenlik ve depo

- [x] Identity ve API kimliği, rol ve sahiplik, CSRF, XSS kodlaması, IDOR, fazla alan gönderimi, no-store, eşzamanlı kayıt, MCP erişimi ve Production sınırları test edildi.
- [x] Yayımlanan sürümde 308 dosya ve Git geçmişinde erişilebilen 464 dosya nesnesi ad ve içerik örüntüleriyle tarandı. Güncel kaynakta sabit değerlendirme parolası, erişim belirteci, özel anahtar veya parolalı bağlantı bilgisi saptanmadı. Tarama bütün sırları bulma garantisi vermez.
- [x] İzlenen dosyalarda veritabanı, User Secrets, derleme çıktısı, test sonucu veya geçici Inspector yapılandırması bulunmadı. `Properties/serviceDependencies.local.json` yalnızca Visual Studio için yerel SQL türünü ve bağlantı anahtarı adlarını içeriyor.
- [x] `a8cdaf2` üzerinde 201 göreli Markdown başvurusu kontrol edildi. README’deki 78 göreli başvuru çözüldü. GitHub’ın oluşturduğu README’de 84 ayrı dosya, dizin ve görsel adresi HTTP 200 verdi. 12 PNG birebir, iki SVG satır sonları eşitlendikten sonra yerel kopyayla eşleşti.
- [x] **Geçmiş bulgusu.** `87908c2` sürümündeki DbInitializer, ödevin zayıf demo parolasını karşılaştırma sabiti olarak içeriyordu. `424886c` ile kaldırılmıştı. Geçmişten erişilebilir. Başka amaçla kullanılmışsa o hesabın parolası değiştirilmeli. Geçmiş yeniden yazılmadı.
- [x] GitHub deposu herkese açık. Varsayılan dal `main`. İlk commit `c96451f` README.md içeriyor. Kontrol sırasında yerel ve uzak sürüm `a8cdaf2` idi. Git geçmişi değiştirilmedi.

## 5. Teslimi kapatmadan önce

Gereksinim matrisindeki 18 commit ve yayımlama bekliyor bilgileri 15 Aralık başlangıcına aittir. Güncel durum aşağıdadır.

1. **Onuncu commit günü açık.** `a8cdaf2` itibarıyla 7–15 Aralık tarihlerinde sırasıyla 3, 2, 3, 1, 1, 2, 3, 2, 2 commit var. Toplam **19 commit ve 9 farklı gün**. 16 veya 17 Aralık’ta bu doğrulama belgeleri onaylanıp kaydedilirse onuncu gün tamamlanır.
2. **Yayımlama.** Uygulama ve rapor GitHub’da. 16 Aralık belge güncellemeleri henüz yerelde. Onaydan sonra commit ve push yapıldığında uzak `main` sürümünü, README’yi ve `git log --format=%ad --date=short | Sort-Object -Unique` çıktısını tekrar kontrol et.
3. **SABİS.** Öğrenci bilgileri değişmedi. Son kontrolden sonra yalnızca [SABIS.txt](../SABIS.txt) dosyasını yükle. Teslim tarihi 18 Aralık 2026. Teslim süresi bittikten sonra depoyu değiştirme.
