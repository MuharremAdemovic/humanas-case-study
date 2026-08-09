namespace ProfileLink.Models;

// Kayıtlı profil. Id sunucuda üretilir, client göndermez.
// Skills IReadOnlyList: profil kaydedildikten sonra dışarıdan değiştirilmesin.
public record Profile(
    string Id,
    string Name,
    string Headline,
    IReadOnlyList<string> Skills,
    DateTimeOffset CreatedAt);

// Alan sınırları: sınır yokken tek bir istemci 100.000 karakterlik bir isimle
// hem diski hem de paylaşılan sayfayı şişirebiliyordu. Sayılar tek yerde dursun ki
// validation, HTML ve dokümantasyon aynı değerleri kullansın.
public static class ProfileLimits
{
    public const int MaxNameLength = 80;
    public const int MaxHeadlineLength = 160;
    public const int MaxSkills = 25;
    public const int MaxSkillLength = 40;
}

public record CreateProfileRequest(string? Name, string? Headline, List<string>? Skills)
{
    // Hatalar alan bazında dönüyor (problem+json validation formatı): istemci
    // hangi alanın neden reddedildiğini metinden ayrıştırmak zorunda kalmasın.
    // Tüm alanlar birlikte doğrulanır, ilk hatada durulmaz.
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, List<string>>();

        void Add(string field, string message)
        {
            if (!errors.TryGetValue(field, out var list))
                errors[field] = list = new List<string>();
            list.Add(message);
        }

        if (string.IsNullOrWhiteSpace(Name))
            Add("name", "Name is required.");
        else if (Name.Trim().Length > ProfileLimits.MaxNameLength)
            Add("name", $"Name must be at most {ProfileLimits.MaxNameLength} characters.");

        if (string.IsNullOrWhiteSpace(Headline))
            Add("headline", "Headline is required.");
        else if (Headline.Trim().Length > ProfileLimits.MaxHeadlineLength)
            Add("headline", $"Headline must be at most {ProfileLimits.MaxHeadlineLength} characters.");

        // Boş/whitespace skill'leri burada da eliyoruz: store bunları filtrelediği için
        // [""] gibi bir liste validation'dan geçip profili sıfır skill'le kaydettiriyordu.
        var skills = Skills?.Where(s => !string.IsNullOrWhiteSpace(s)).ToList() ?? new List<string>();

        if (skills.Count == 0)
            Add("skills", "At least one skill is required.");
        else if (skills.Count > ProfileLimits.MaxSkills)
            Add("skills", $"At most {ProfileLimits.MaxSkills} skills are allowed.");

        if (skills.Any(s => s.Trim().Length > ProfileLimits.MaxSkillLength))
            Add("skills", $"Each skill must be at most {ProfileLimits.MaxSkillLength} characters.");

        return errors.ToDictionary(e => e.Key, e => e.Value.ToArray());
    }
}

public record CreateProfileResponse(string Id, string Url);
