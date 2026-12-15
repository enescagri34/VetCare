# Inspector ile doğrulanan demo

15 Aralık 2026'da resmî Inspector 2.19.0, yerel Kestrel ve geçici SQL Server LocalDB kullanıldı. Aşağıdaki değerler yalnızca bu denemenin örnek hesap ve kayıtlarına aittir. Yeni bir denemede tarihleri ve kimlikleri yenileyin. [Bağlantı ve güvenlik adımları](README.md) tamamlandıktan sonra **Tools** bölümünü açın.

| Ekran | Doğrulama |
| --- | --- |
| [01 · Bağlantı](../screenshots/mcp/01-connection.png) | Streamable HTTP, MCP 2026-07-28 ve başarılı server/discover |
| [02 · Araç listesi](../screenshots/mcp/02-tools-list.png) | Member rolüyle üç araç ve tools/list |
| [03 · Uygun saatler](../screenshots/mcp/03-available-slots.png) | Genel Muayene için uygun başlangıçlar ve bitişler |
| [04 · Aşı takvimi](../screenshots/mcp/04-vaccination-schedule.png) | İki demo kaydı ve tarih durumları |
| [05 · Oluşturma](../screenshots/mcp/05-create-appointment.png) | Pending randevu ve hesaplanan ücret |
| [06 · Çakışma](../screenshots/mcp/06-conflict-error.png) | Aynı isteğin tekrarında Tool Error |
| [07 · MVC](../screenshots/mcp/07-appointment-in-mvc.png) | Aynı hayvan, hekim, hizmet, saat, not ve ücret |

Örnekler `tools/call` içindeki `arguments` ve sonuçtaki `structuredContent` alanlarını gösterir. SDK aynı veriyi metin içeriğinde de döndürür.

## 1. get_available_appointment_slots

```json
{"serviceId":2,"veterinarianId":1,"date":"2026-12-16"}
```

26 uygun başlangıç döndü. Aşağıda yalnızca seçilen saat gösteriliyor.

```json
{
  "serviceId": 2,
  "serviceName": "Genel Muayene",
  "veterinarianId": 1,
  "veterinarianName": "vet Test",
  "date": "2026-12-16",
  "durationMinutes": 30,
  "price": 200.00,
  "availableSlots": [
    {"startTime":"2026-12-16T10:00:00","endTime":"2026-12-16T10:30:00"}
  ]
}
```

Uygun saat yoksa `availableSlots` boş döner. Pasif veya eşleştirilmemiş hizmet ve veteriner için katalog detayları da boş bırakılır. Geçersiz tarih ya da sıfır kimlik `InvalidInput` hatası üretir. Sorgu saati ayırmaz.

## 2. get_pet_vaccination_schedule

```json
{"petId":1}
```

```json
{
  "petId": 1,
  "petName": "Pati",
  "species": "Kedi",
  "vaccinationHistory": [
    {"vaccineName":"Demo A","vaccinationDate":"2026-12-03","nextDoseDate":"2027-01-02","status":"Yaklaşıyor"},
    {"vaccineName":"Demo B","vaccinationDate":"2026-10-31","nextDoseDate":"2026-12-12","status":"Tarihi Geçmiş"}
  ],
  "upcomingVaccinations": [
    {"vaccineName":"Demo A","vaccinationDate":"2026-12-03","nextDoseDate":"2027-01-02","status":"Yaklaşıyor"}
  ],
  "overdueVaccinations": [
    {"vaccineName":"Demo B","vaccinationDate":"2026-10-31","nextDoseDate":"2026-12-12","status":"Tarihi Geçmiş"}
  ]
}
```

Tarih yoksa **Belirtilmedi**, bugünden önceyse **Tarihi Geçmiş**, bugünden itibaren 30. gün dahil **Yaklaşıyor**, daha sonraysa **Planlandı** kullanılır. Gelecek listesi bugünü ve sonrasını kapsar. Her durum ilgili kaydın sonraki doz tarihini anlatır. Sonraki bir kaydın önceki dozu karşıladığı veya bir aşının eksik olduğu sonucuna varılmaz.

## 3. create_appointment

Kullanıcıya Pati, Genel Muayene, vet Test, 16 Aralık 10.00–10.30 ve 200,00 ₺ bilgilerini gösterin. Kullanıcı onay verirse çağırın. Bu denemede yalnızca geçici veritabanına yazıldı.

```json
{
  "petId": 1, "veterinarianId": 1, "serviceId": 2,
  "startTime": "2026-12-16T10:00:00", "ownerNotes": "MCP Inspector demo"
}
```

```json
{
  "success": true, "appointmentId": 1, "petId": 1,
  "veterinarianId": 1, "serviceId": 2,
  "startTime": "2026-12-16T10:00:00", "endTime": "2026-12-16T10:30:00",
  "durationMinutes": 30, "price": 200.00, "status": "Pending",
  "message": "Randevu talebi oluşturuldu."
}
```

SQL Server'da tek satır ve durum 0 görüldü. Aynı üyeyle `GET /api/appointments/1` Pending, `/Appointments/Details/1` ise Onay bekliyor gösterdi. MVC saat listesinde 10.00 artık yoktu. MCP sorgusu 23 başlangıç döndürdü. 30 dakikalık randevuyla kesişen 09.45, 10.00 ve 10.15 listeden çıktı.

## 4. Aynı saatin tekrar istenmesi

Aynı oluşturma girdileriyle ikinci çağrı `isError: true` döndürdü. Yeni satır eklenmedi.

```json
{"success":false,"code":"SlotUnavailable","message":"Seçilen saat uygun değil veya artık dolu."}
```

Çakışmada listeyi yeniden alın. Eşzamanlı işlem sırasında `ConcurrentChange` da alınabilir. Yeni bir saat için yeniden kullanıcı onayı gerekir.

## 5. Başka üyeye ait aşı kaydı

Aynı Member hesabıyla `get_pet_vaccination_schedule` aracına `{"petId":2}` gönderildi. Inspector CLI hata kodu 5 ve MCP `isError: true` döndürdü. Olmayan hayvan için de aynı hata kullanılır.

```json
{"success":false,"code":"NotFound","message":"Kayıt bulunamadı."}
```
