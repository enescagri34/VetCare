# Adım 17 · Son kontrol ve teslim listesi

**15 Aralık 2026 · Kullanıcı incelemesi bekleniyor.** Son tarih 18 Aralık 2026. Uygulama ve rapor yerel çalışma ağacında. On farklı commit günü ve son sürümün yayımlanması açık. SABİS’e yükleme yapılmadı.

[Proje raporu](../README.md) · [Gereksinim matrisi](REQUIREMENTS_CHECKLIST.md) · [Savunma](DEFENSE_GUIDE.md) · [Durum ve dosyalar](../DEVELOPMENT_STATUS.md)

## 1. Teknik sonuçlar

| Kontrol | 15 Aralık sonucu |
| --- | --- |
| Proje hedefi | net10.0. Windows, global .NET SDK 11.0.101, Microsoft.NETCore.App ve Microsoft.AspNetCore.App 10.0.16 |
| Debug ve Release | İki projede iki yapılandırma da 0 hata, 0 uyarı |
| Debug ve Release xUnit | Her koşuda 150 geçti, 0 başarısız, 0 atlandı. Önceki 132 test değişmeden geçti. 18 yeni senaryo |
| Test dağılımı | Appointment 20, Examination 18, Vaccination 9, Safeguard 4, API 42, MCP 37, MCP servis 2, Final 18 |
| NuGet | Doğrudan ve geçişli bağımlılıklar için yapılandırılmış kaynaklarda bilinen güvenlik açığı raporlanmadı |
| SQL | İki migration, EF bekleyen model değişikliği yok. Eski migration dosyaları korundu |
| REST | 24 işlem. Gerçek HTTPS çağrısı, filtre, DTO ve HTTP 200 [kanıtı](screenshots/rest-request.png) |
| MCP | Development Inspector CLI üç araç listeledi. create_appointment SQL’de Pending oluşturdu. [MVC sonucu](screenshots/mcp-appointment.png). Production için 404 testi geçti |
| Rapor | 32 başlık, iki SVG diyagram, Mermaid ER kaynağı, 24 yeni gerçek ekran ve 7 korunmuş MCP ekranı |
| Savunma | 36 soru-cevap, kaynak kod parçaları, hazırlık listesi ve 10 dakikalık akış |
| SABİS | [Doldurulmuş üç satırlık şablon](../SABIS.txt) öğrenci numarası, ad ve depo adresini içerir. Ders grubu sadece raporda |

İlk bütünleşik koşuda üç kontrol, bitiş saatini yeni bir başlangıç gibi algıladı. AJAX yanıtındaki bitiş gün içindeki dakika sayısına dönüştürüldü. Ekranda 09.30–10.00 aralığı ve eski testlerin tamamı tekrar doğrulandı. Test beklentileri gevşetilmedi.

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

- [x] Git’in izlediği ve ignore etmediği yeni dosyalar ayrı dizine kopyalandı. Önceki build klasörleri taşınmadı. Aynı Windows bilgisayarında mevcut SDK, NuGet önbelleği, sertifika ve LocalDB kullanıldı.
- [x] Restore ve Release build tamamlandı. Geçici dizindeki dotnet-ef 10.0.16 ile boş veritabanına CreateIdentitySchema ve AddVetCareDomain uygulandı. EF model farkı denetimi geçti.
- [x] Üç rol oluştu. Geçici e-posta ve rastgele üç karakterli parolayla açık Development profiline giriş yapıldı. Üye kaydı ve hekim girişi gerçek formlardan geçti. Kullanıcının asıl hesabı ve parolası değiştirilmedi.
- [x] User Secrets komutunun JSON girişi ayrı bir geçici kimlikle denendi, üç anahtar görüldü ve temizlendi. Tarayıcı demosunda aynı yapılandırma anahtarları yalnız sunucu işlemine ortam değişkeni olarak verildi.
- [x] Kestrel HTTPS, MVC, OpenAPI, filtreli API ve Inspector 2.19.0 CLI doğrulandı. Node 24.24.0 ve yerel geliştirme sertifikasının açık kısmı kullanıldı. TLS doğrulaması kapatılmadı.
- [x] Kestrel başlatma izinde Microsoft.NETCore.App ve Microsoft.AspNetCore.App 10.0.16 yüklendi. Canlı OpenAPI belgesinde 24 HTTP işlemi sayıldı.
- [x] Hizmet, uzmanlık, hekim, üye hayvanı, aşı ve müsaitlik için gerçek form sayfaları ve doğrulama anahtarlı MVC POST istekleri kullanıldı. Oluşturma, okuma, değişen alan ve silme sonucuna SQL’den bakıldı.
- [x] Randevuda üye talebi oluşturuldu, saat değişti, atanan hekim onayladı. Başka deneme randevusu üye tarafından iptal edilip yönetici onayıyla silindi. Tarihli sağlık geçmişini göstermek için izole SQL’e bir geçmiş Completed örnek satırı eklendi. Muayenesi MVC üzerinden kaydedildi. Gerçek durum geçişi ayrıca otomatik testlerde çalıştırıldı.
- [x] Testler `VetCareTests_` önekli geçici veritabanlarını kullandı. `VetCareDb` için yalnız toplamlar okundu. Başlangıç ve bitişte 1 onaylı randevu, 1 aşı, 0 muayene, 2 migration görüldü.
- [x] Temiz kurulum veritabanı, EF hedefi doğrulandıktan sonra kaldırıldı. Kalan geçici veritabanı sayısı 0. Deneme parolaları, geçici Inspector yetki dosyası, çalışma zamanı izi ve TRX dosyaları temizlendi.

Otomatik onay denetimi, depo dışındaki `%TEMP%\VetCare17-f8a4e1` klasörünün topluca silinmesini engelledi. Geçici proje kopyası, yardımcı araçlar ve görsel önizlemeler bu klasörde kaldı. Git dosya listesinde yer almıyorlar.

Başka bir fiziksel bilgisayarda veya yeni bir Windows kullanıcı profilinde sıfırdan kurulum denenmedi. Uzak depodan klonlama, son değişiklikler yayımlanmadığından bu denemenin parçası değildi.

## 3. Tarayıcı ve erişilebilirlik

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
- [x] Güncel dosya listesi ve erişilebilir Git nesnelerinde dosya adı ve metin örüntüleri kontrol edildi. Güncel kaynakta gerçek parola, API anahtarı, canlı Bearer veya Inspector token’ı, özel anahtar, hassas bağlantı parolası, gerçek sağlık kaydı ya da User Secrets dosyası saptanmadı. Görseller yalnız demo verisiyle alındı. Örüntü taraması tüm sırların yokluğunu matematiksel olarak kanıtlamaz.
- [x] Güncel Git dosya listesinde LocalDB dosyaları, bin, obj, test sonucu ve geçici istemci dosyaları yok. .gitignore yerel JSON ayarlarını, özel anahtarları, ağ kayıtlarını ve test çıktılarını kapsıyor. Rapor, şablon, diyagramlar ve PNG dosyaları ignore edilmiyor.
- [x] 201 göreli Markdown bağlantısı Git yol yazımıyla karşılaştırıldı. 12 ayrı dış adres HTTP 200 verdi. Yerel OpenAPI adresi uygulama çalışırken kontrol edildi. README içindeki beş PowerShell bloğu sözdizimi kontrolünden geçti.
- [x] **Geçmiş bulgusu.** `87908c2` sürümündeki DbInitializer, ödevin zayıf demo parolasını karşılaştırma sabiti olarak içeriyordu. `424886c` ile kaldırılmıştı. Geçmişten erişilebilir. Başka amaçla kullanılmışsa o hesabın parolası değiştirilmeli. Geçmiş yeniden yazılmadı.
- [x] GitHub görünürlüğü public, varsayılan dal main. İlk commit `c96451f` içinde README.md var. Başlangıç HEAD ve yerel origin/main `b72f562`. Staging, commit, push ve force push yapılmadı.

## 5. Teslimi kapatmadan önce

1. **Son inceleme bekleniyor.** Öğrenci numarası b241210088, ad Enes Çağrı Çalışkan, grup 2-A ve GitHub adresi dolduruldu. Boş kimlik alanı yok.
2. **Farklı gün şartı açık.** 7–15 Aralık tarihlerinin her birinde sırasıyla 3, 2, 1, 1, 1, 2, 3, 2, 1 commit var. Toplam 18 commit ve **9 farklı gün**. 15 Aralık’taki ek commit gün sayısını artırmaz. 16 veya 17 Aralık’ta gerçek çalışma ve doğrulamanın ardından en az bir yeni commit gerekir. Geriye tarih atılmamalıdır.
3. **Yayımlama bekleniyor.** Onayın ardından gerçek değişiklikleri anlamlı gruplar halinde kaydedip son tarihten önce GitHub’a gönder. Uzak main’de README, diyagramlar, testler ve görüntülerin açıldığını anonim pencerede kontrol et.
4. **SABİS yüklemesi öğrenciye ait.** Son doğrulamadan sonra yalnız [SABIS.txt](../SABIS.txt) dosyasını yükle. Ek Word veya PDF raporu gerekmiyor. 18 Aralık 2026 teslim tarihinden sonra depoyu değiştirme.

### Gerçek değişikliklere uygun commit önerileri

- `Complete appointment editing, protected deletion and evaluation account checks`
- `Build role dashboards and responsive Turkish booking and Identity views`
- `Document verified setup, ER model, test evidence and defense walkthrough`

Her grubun gerekli bağımlılıklarıyla birlikte derlendiğini kontrol et. Gün sayısını `git log --format=%ad --date=short | Sort-Object -Unique` ile tekrar doğrula.
