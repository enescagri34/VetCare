# VetCare MCP sunucusu

Model Context Protocol (MCP), bir istemcinin bir uygulamanın sunduğu araçları keşfedip tanımlı parametrelerle çağırmasını sağlar. VetCare'de istemci, yetkili kullanıcının aşı kayıtlarını ve uygun saatleri okuyabilir. Kullanıcının seçtiği saat için gerçek bir randevu talebi de oluşturabilir.

**Yerel adres** `https://localhost:7071/mcp` · **Transport** Streamable HTTP · **Protokol** `2026-07-28` · **Durum** Stateless

- [Resmî C# SDK](https://github.com/modelcontextprotocol/csharp-sdk) ve [ModelContextProtocol.AspNetCore 2.4.1](https://www.nuget.org/packages/ModelContextProtocol.AspNetCore/2.4.1) mevcut `net10.0` uygulamasında çalışır. [SDK HTTP yapılandırması](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/getting-started.html) doğrultusunda `AddMcpServer`, `WithHttpTransport`, `HttpServerSessionMode.Stateless`, `WithTools<ClinicTools>`, `AddAuthorizationFilters` ve `MapMcp` kullanılır.
- [Modern protokol](https://modelcontextprotocol.io/specification/2026-07-28/basic/versioning) keşfi `server/discover` ile başlar. Bunu `tools/list` ve `tools/call` izler. Bu sürümde eski `initialize` el sıkışması ve oturum kimliği gerekmez. Tarayıcıda adresi doğrudan açmak bir araç çağrısı yapmaz.
- [Doğrulanan çağrılar ve ekran görüntüleri](tool-examples.md) ile [istemci şablonu](client-config.example.json) ayrı dosyalardadır.

## Araçlar ve yetkiler

| Araç | Girdiler | Admin | Member | Aktif Veterinarian |
| --- | --- | --- | --- | --- |
| `get_available_appointment_slots` | serviceId, veterinarianId, date | Evet | Evet | Hayır |
| `get_pet_vaccination_schedule` | petId | Tüm kayıtlar | Kendi hayvanları | Yalnızca kendi aşı kayıtları |
| `create_appointment` | petId, veterinarianId, serviceId, startTime, isteğe bağlı ownerNotes | Evet | Kendi hayvanları | Hayır |

Kimlikler pozitif tamsayıdır. `date` için YYYY-MM-DD, `startTime` için yerel YYYY-MM-DDTHH:mm veya YYYY-MM-DDTHH:mm:ss kullanın. Planlama aralığı bugün ile 90 gün sonrasıdır. Geçmiş başlangıçlar, UTC belirteci ve ofsetler reddedilir. Not en fazla 500 karakterdir. Boşsa alanı atlayabilirsiniz.

İlk iki araç salt okunurdur. Randevu oluşturma ekleme yapar ve idempotent değildir. **Çağrıdan önce** istemci hayvanı, hekimi, hizmeti, saati ve ücreti göstermeli, kullanıcıdan açık onay almalıdır. Onay gelmediyse çağrı yapılmamalıdır. Sunucu bu istemci onayını ayrıca toplayan bir ekran sunmaz. Araç açıklamaları ve annotation değerleri yetkilendirme veya onay sağlamaz. Yanıt kaybolduğunda tekrar yazmadan önce [REST API](../api/README.md) veya MVC üzerinden randevuyu kontrol edin.

## Uygulamayı başlatma

1. .NET 10 hedefini destekleyen SDK, güncel ASP.NET Core 10 çalışma zamanı, güvenilir localhost HTTPS sertifikası ve Windows SQL Server LocalDB kullanın. Depo kökünde çalışın.
2. Manuel demoda `ConnectionStrings__DefaultConnection` ortam değişkenini yalnızca demo için ayrılmış, migration'ları uygulanmış bir veritabanına yönlendirin. Uygulamanın varsayılan veritabanında demo yazma işlemi çalıştırmayın. Demo için onaylı bir üye ve hayvanı, aktif klinik, çalışma saatleri, atanmış aktif hizmet ve hekim, uygun takvim ve örnek aşı kayıtları hazırlayın.
3. Aşağıdaki komutlarla sertifika durumunu kontrol edip HTTPS profilini açın. Profil [launchSettings.json](../../VetCare/VetCare/Properties/launchSettings.json) içinde tanımlıdır.

```powershell
dotnet dev-certs https --check --trust
dotnet run --project VetCare/VetCare/VetCare.csproj --launch-profile https
```

Yalnızca otomatik doğrulama yapmak için sunucuyu ayrıca başlatmanıza veya demo kaydı hazırlamanıza gerek yoktur. Aşağıdaki komutlar ayrı geçici veritabanları kullanır.

```powershell
dotnet test VetCare/VetCare.slnx -c Release --filter "Category=McpProtocol|Category=McpService"
dotnet test VetCare/VetCare.slnx -c Release
```

## Inspector bağlantısı

[Resmî Inspector](https://modelcontextprotocol.io/docs/tools/inspector) 2.19.0 ve Node.js 24.24.0 ile doğrulandı. Uyumlu Node sürüm aralıkları `^22.23.4 || ^24.22.1 || >=26.12.1`. Kontrol için `node --version` çalıştırın. Herhangi bir TLS kontrolünü kapatmayın.

1. Yerel test üyesiyle [API girişini](../api/README.md) kullanın. `POST /api/auth/token` başarılı olunca yalnızca `accessToken` değerini alın. Test parolalarını ve token'ı ekran görüntülerinden, kabuk geçmişinden ve loglardan uzak tutun.
2. [Şablon](client-config.example.json) bir yer tutucu içerir. Aşağıdaki PowerShell 7 örneği özel bir geçici kopyayı doldurur. Token'ı gizli giriş istemine **Bearer öneki olmadan** girin. [Inspector yapılandırmasında](https://github.com/modelcontextprotocol/inspector/blob/main/docs/mcp-server-configuration.md) header değerleri düz metin olabileceğinden kopyayı yalnızca size ait geçici dizinde tutun. Kaynak dosyaya, kalıcı kataloğa veya Git'e kaydetmeyin.

```powershell
$sessionPath = Join-Path ([IO.Path]::GetTempPath()) ("vetcare-" + [guid]::NewGuid() + ".json")
$config = Get-Content ./docs/mcp/client-config.example.json -Raw | ConvertFrom-Json
$token = Read-Host "Yerel test erişim belirteci" -AsSecureString
try {
    $config.mcpServers.VetCare.headers.Authorization = "Bearer " + [Net.NetworkCredential]::new("", $token).Password
    $config | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $sessionPath -Encoding utf8
    npx.cmd --yes @modelcontextprotocol/inspector@2.19.0 --config $sessionPath --server VetCare
} finally {
    Remove-Item -LiteralPath $sessionPath -ErrorAction SilentlyContinue
    $token.Dispose()
    Remove-Variable config,token
}
```

3. Açılan Inspector web arayüzünde **Servers → VetCare** anahtarını açın. Bağlantı türü **Streamable HTTP**, protokol seçimi **modern** olmalıdır. **Connected** ve `MCP 2026-07-28` göründüğünde **Tools** bölümüne geçin. Üye veya yönetici üç aracı görür. Hekimin listesinde yalnızca aşı aracı bulunur.
4. [Demo akışını](tool-examples.md) sırayla uygulayın. Araç adını seçip alanları doldurun. **Execute Tool** sonrasında **Structured Output** ve hata durumunu inceleyin. Başka kullanıcıya ait hayvan ve çakışma denemelerini yalnızca test verileriyle yapın.
5. İşlem bitince Inspector'ı kapatın. Konsolda Ctrl+C kullanın ve dosyanın silindiğini doğrulayın. Süreç beklenmedik biçimde kapanırsa geçici kopyayı ayrıca temizleyin. Inspector'ın kendi oturum bağlantısı da gizli tutulmalıdır.

CLI ile yalnızca şema kontrolü için yukarıdaki `try` içindeki `npx.cmd` satırının yerine şu komutu kullanabilirsiniz.

```powershell
npx.cmd --yes @modelcontextprotocol/inspector@2.19.0 --cli --config $sessionPath --server VetCare --protocol-era modern --stored-auth-only --method tools/list --strict
```

Node güvenilir yerel geliştirme sertifikasını tanımıyorsa doğrulanmış localhost sertifikasının **sadece açık kısmını** PEM olarak dışa aktarın. Inspector'ı başlatmadan önce aynı terminalde `$env:NODE_EXTRA_CA_CERTS` değişkenine bu dosyanın yolunu verin. Özel anahtar paylaşmayın. Demo sırasında TLS doğrulaması açık kaldı.

## Güvenlik ve ortak servisler

- `/mcp` yalnızca Development ve Testing ortamlarında eşlenir. Diğer ortamlarda 404 döner. Gerçek bağlantıda HTTPS, loopback istemci, localhost Host başlığı ve doğru port zorunludur. Gönderilen Origin birebir aynı HTTPS adresi olmalıdır. Tarayıcı dışı istemciler Origin göndermeyebilir. Ek CORS izni yoktur. İstek gövdesi Kestrel'de 64 KiB ile sınırlıdır.
- Her istek `ApiBearer` politikasıyla doğrulanır. VetCare'in kendi Identity şeması ve Data Protection anahtarları kullanılır. Bilet 30 dakika geçerlidir. Kimlik, güvenlik damgası, hesap onayı, kilit, iki faktör durumu, güncel roller ve aktif hekim kontrol edilir. Eksik, süresi dolmuş veya doğrulanamayan bilet 401, geçerli biletle güncel yetkisini kaybeden hesap 403 alır. MVC çerezi tek başına geçersizdir.
- SDK yetki filtreleri hem araç keşfinde hem çağrıda rol sınırlarını uygular. Her çağrı kendi DI kapsamında çalışır. Kimlik istek bağlamındaki doğrulanmış `ClaimsPrincipal` üzerinden gelir. Kullanıcı, rol, sahiplik ve yönetici bilgileri araç parametresi olamaz. API ve MCP aynı yerel VetCare uygulamasına aittir. Harici token doğrulayıcısı veya başka servise token aktarımı yoktur.
- `AppointmentService` çalışma saatleri, müsaitlik, hizmet ve çakışmaları denetler. Oluşturma, sahiplik ve uygunluğu Serializable işlem içinde tekrar kontrol eder. MVC, API ve MCP aynı kaydı kullanır. `PetHistoryService` hayvan ve aşı kapsamını ve tarih durumlarını sağlar. Muayene kayıtları araç yanıtına dahil edilmez. SDK günlükleri kapalıdır. Yanıtlar `no-store` alır.
- **Kapsam yerel akademik demodur.** Manuel Identity opaque Bearer, tam [MCP OAuth yetkilendirmesi](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization) sunmaz. Ayrı MCP audience kontrolü, OAuth discovery, yetkilendirme sunucusu ve yenileme akışı yoktur. Uzaktan erişim için OAuth 2.1, PKCE, korunan kaynak ve yetkilendirme sunucusu metadatası, resource indicator, hedef kaynak ve issuer doğrulaması, işlem kapsamları, hız sınırı ve dağıtım güvenliği ayrıca tasarlanmalıdır.
