namespace ProfileLink.Models;


//Kayitli profil Id Serverda uretilir client gondermez
public record Profile(
    string Id,
    string Name,
    string Headline,
    List<string> Skills,
    DateTimeOffset CreatedAt);


public record CreateProfileRequest(string? Name, string? Headline, List<string>? Skills )
{
    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(Name))
            errors.Add("Name is required");

        if (string.IsNullOrWhiteSpace(Headline))
            errors.Add("Headline is required");

        // Boş/whitespace skill'leri burada da eliyoruz: store bunları filtrelediği için
        // [""] gibi bir liste validation'dan geçip profili sıfır skill'le kaydettiriyordu.
        if (Skills is null || !Skills.Any(s => !string.IsNullOrWhiteSpace(s)))
            errors.Add("At least one skill is required");
        return errors;  
    }
}


public record CreateProfileResponse(string Id,  string Url);
