using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VetCare.Assistant;

public interface IGeminiKey { string? Read(); }

internal sealed class GeminiSecrets(IWebHostEnvironment env) : IGeminiKey
{
    private readonly IConfiguration? secrets = env.IsDevelopment()
        ? new ConfigurationBuilder().AddUserSecrets<GeminiSecrets>(optional: true).Build() : null;
    public string? Read() => secrets?["Gemini:ApiKey"];
}

public sealed class ChatModel(IHttpClientFactory factory, IConfiguration config, IGeminiKey keys)
{
    private readonly string model = config["Gemini:Model"] ?? "gemini-3.8-flash";
    internal string? Active => !string.IsNullOrWhiteSpace(keys.Read()) &&
        Regex.IsMatch(model, @"^gemini-[0-9.]+-flash(?:-lite)?$") ? "Gemini" : null;
    internal bool Offline { get; private set; }
    internal bool NextDose { get; private set; }

    private async Task<JsonElement> GenerateAsync(object payload, CancellationToken ct)
    {
        using var http = factory.CreateClient("Gemini");
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent")
        {
            Content = JsonContent.Create(payload)
        };
        req.Headers.Add("x-goog-api-key", keys.Read());
        using var response = await http.SendAsync(req, ct);
        response.EnsureSuccessStatusCode();
        var data = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        return data.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts");
    }

    // Serbest metin, klinik kayıtlar ve gerçek kimlikler dışarı çıkmaz.
    private static readonly Regex Vocabulary = new(
        @"\b(aşı|aşım|aşısı|aşıları|aşılarım|aşılarını|aşısının|doz|dozu|geçmişi|geçmişini|takvimi|takvimini|takvimimi|randevu|randevusu|randevuları|al|almak|oluştur|istiyorum|yap|saat|saatler|saatleri|saatlerini|müsait|uygun|boş|bul|göster|ne|zaman|hangi|için|bir|sonraki|yaklaşan|geçmiş|bugün|yarın|öbür|gün|veteriner|hekim|hizmet|kontrol|muayene|tarih|randevum|planla|alma|iptal|değil|istemiyorum|ilaç|reçete|tanı|teşhis)\b");

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal async Task<ChatInput?> PlanAsync(string question, Choice[] pets, Choice[] services,
        Choice[] vets, CancellationToken ct)
    {
        if (Active == null) { Offline = true; return null; }
        var text = question.ToLower(Turkish);
        var words = string.Join(' ', Vocabulary.Matches(text).Select(m => m.Value));
        if (words.Length == 0 || Regex.IsMatch(words, @"\b(ilaç|reçete|tanı|teşhis|iptal|istemiyorum)\b")) return null;

        // Ad eşlemesi yerel. Sağlayıcı yalnız metinde bulunan geçici seçenek etiketlerini görür.
        var aliases = new Dictionary<string, int>();
        void Match(Choice[] items, string prefix)
        {
            foreach (var item in items)
            {
                if (!Regex.IsMatch(text, @"(?<!\p{L})" + Regex.Escape(item.Name.ToLower(Turkish)) + @"(?!\p{L})")) continue;
                aliases[prefix + (aliases.Count + 1)] = item.Id;
            }
        }
        Match(pets, "pet"); Match(services, "service"); Match(vets, "vet");
        // Tarihleri de yerelde çöz. Örneğin geçmiş bir aşı tarihi isteme eklenmez.
        var date = Regex.Match(text, @"\b[0-9]{4}-[0-9]{2}-[0-9]{2}\b").Value;
        if (date.Length == 0)
        {
            int? offset = words.Contains("öbür gün") ? 2 : words.Contains("yarın") ? 1 : words.Contains("bugün") ? 0 : null;
            if (offset != null) date = DateTime.Today.AddDays(offset.Value).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        var alias = new { type = "string", description = "Yalnız eşleşen geçici etiket" };
        var booking = new { pet = alias, service = alias, vet = alias, date = new { type = "string", description = "Tarih etiketi varsa day1" } };
        object Tool(string name, string description, object properties) => new
        {
            name, description, parameters = new { type = "object", properties }
        };
        var functions = new[]
        {
            Tool(ClinicClient.Vaccines, "Aşı takvimi, geçmişi veya sonraki doz. Sonraki ve yaklaşan için nextDose true.",
                new { pet = alias, nextDose = new { type = "boolean" } }),
            Tool(ClinicClient.Slots, "Randevu için müsait saatleri bul.", booking),
            Tool(ClinicClient.Create, "Randevu talebi hazırla. Önce saat seçimi ve açık onay gerekir.", booking)
        };
        try
        {
            var instruction = "Türkçe talep için tek bir araç seç. " +
                "Etiketler hayvan için pet, hizmet için service, hekim için vet ile başlar. Yalnız listelenen etiketleri kullan. " +
                "Eksik alanları atla. Tarih belirtilmezse tarih verme. İlgisiz taleplerde araç çağırma.";
            var parts = await GenerateAsync(new
            {
                systemInstruction = new { parts = new[] { new { text = instruction } } },
                contents = new[] { new { role = "user", parts = new[] {
                    new { text = $"{words} {(date.Length > 0 ? "day1" : "")} {string.Join(' ', aliases.Keys)}" } } } },
                tools = new[] { new { functionDeclarations = functions } },
                toolConfig = new { functionCallingConfig = new { mode = "AUTO" } }
            }, ct);
            var calls = parts.EnumerateArray().Where(p => p.TryGetProperty("functionCall", out _)).ToArray();
            if (calls.Length != 1) return null;
            var fn = calls[0].GetProperty("functionCall");
            var action = fn.GetProperty("name").GetString() switch
            {
                ClinicClient.Vaccines => "vaccines", ClinicClient.Slots or ClinicClient.Create => "slots", _ => null
            };
            if (action == null) return null;
            var args = fn.TryGetProperty("args", out var supplied) ? supplied : JsonSerializer.SerializeToElement(new { });
            int? Id(string key) => args.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String &&
                value.GetString() is { } name && name.StartsWith(key, StringComparison.Ordinal)
                && aliases.TryGetValue(name, out var id) ? id : null;
            NextDose = args.TryGetProperty("nextDose", out var next) && next.ValueKind == JsonValueKind.True;
            return new(action, Id("pet"), Id("service"), Id("vet"), date.Length > 0 ? date : null);
        }
        catch (Exception) when (!ct.IsCancellationRequested) { Offline = true; return null; }
    }
}
