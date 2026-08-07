using System.Text.Json;
using ProfileLink.Models;

namespace ProfileLink.Services;

public interface IProfileStore
{
    Task<Profile> CreateAsync(CreateProfileRequest request, CancellationToken ct = default);
    Task<Profile?> GetByIdAsync(string id, CancellationToken ct = default);
}

// Karar: veriyi lokal bir JSON dosyasında tutuyoruz (memory değil).
// Restart'ta ölen bir "paylaşılabilir link" gerçekten paylaşılabilir sayılmaz.
// Interface sayesinde ileride gerçek DB'ye geçiş tek sınıf değişikliği.
public sealed class JsonFileProfileStore : IProfileStore
{
    private readonly string _path;
    private readonly SemaphoreSlim _lock = new(1, 1); // async-uyumlu kilit
    private readonly Dictionary<string, Profile> _profiles;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public JsonFileProfileStore(string path)
    {
        _path = path;
        _profiles = Load(path);
    }

    private static Dictionary<string, Profile> Load(string path)
    {
        if (!File.Exists(path))
            return new();

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, Profile>>(
                File.ReadAllText(path), JsonOptions) ?? new();
        }
        catch (JsonException)
        {
            // Bozuk dosya yüzünden uygulama hiç ayağa kalkmasın istemiyoruz — singleton
            // olduğu için startup'ta patlardı ve kullanıcı dosyayı elle silmeden açamazdı.
            // Yine de sessizce silmiyoruz: yedeğe alıp temiz başlıyoruz.
            File.Move(path, $"{path}.corrupt-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}", overwrite: true);
            return new();
        }
    }

    // Karar: her Create yeni ID üretir — "aynı profil için eski linki geri ver"
    // yapmıyoruz. Login/e-posta olmadan iki isteğin aynı kişi olduğunu
    // güvenilir bilemeyiz; isim eşleşmesine güvenmek aynı isimli iki kişiyi
    // sessizce birleştirir. Ara sıra duplicate, yanlış merge'den iyidir.
    public async Task<Profile> CreateAsync(CreateProfileRequest request, CancellationToken ct = default)
    {
        // Store, çağıranın doğrulama yaptığına güvenmiyor: aşağıdaki `Name!` gibi
        // null-forgiving'ler ancak bu guard varsa gerçekten güvenli.
        var errors = request.Validate();
        if (errors.Count > 0)
            throw new ArgumentException($"Invalid profile request: {string.Join("; ", errors)}", nameof(request));

        await _lock.WaitAsync(ct);
        try
        {
            // Çakışma kontrolü ile ID üretimi kilit İÇİNDE — race condition olmasın
            string id;
            do { id = IdGenerator.NewId(); } while (_profiles.ContainsKey(id));

            var profile = new Profile(
                id,
                request.Name!.Trim(),          // Validate() geçti, null olamaz
                request.Headline!.Trim(),
                (request.Skills ?? new List<string>())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => s.Trim())
                    .ToList(),
                DateTimeOffset.UtcNow);

            _profiles[id] = profile;
            await SaveAsync(ct);
            return profile;
        }
        finally
        {
            _lock.Release();
        }
    }

    // Doğrudan _path'e yazarken crash olursa dosya yarım kalır ve bir daha okunamaz.
    // Önce temp'e yazıp atomik olarak taşıyoruz: dosya ya eski ya yeni haliyle bulunur.
    private async Task SaveAsync(CancellationToken ct)
    {
        var tempPath = _path + ".tmp";
        await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(_profiles, JsonOptions), ct);
        File.Move(tempPath, _path, overwrite: true);
    }

    public async Task<Profile?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            return _profiles.TryGetValue(id, out var profile) ? profile : null;
        }
        finally
        {
            _lock.Release();
        }
    }
}