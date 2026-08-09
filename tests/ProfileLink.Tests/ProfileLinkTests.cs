using ProfileLink.Models;
using ProfileLink.Rendering;
using ProfileLink.Services;

namespace ProfileLink.Tests;

// Kapsamlı bir test paketi değil, bilinçli olarak kısa bir seçki: bir karar
// bozulduğunda bunu elle fark etmenin zor olduğu yerler. Eşzamanlılık, bozuk
// dosyadan kurtarma ve encode hataları elle test edilirken neredeyse hiç
// tetiklenmiyor ama bozulduklarında sessizce veri kaybettiriyor veya açık bırakıyor.
// Her test kendi geçici klasöründe çalışır; testler birbirinin dosyasını görmez.
public class ProfileLinkTests : IDisposable
{
    private readonly string _dir =
        Directory.CreateTempSubdirectory("profilelink-tests-").FullName;

    private string Path => System.IO.Path.Combine(_dir, "profiles.json");

    private static CreateProfileRequest Request(params string[] skills)
        => new("Ada Lovelace", "Mathematician", skills.Length == 0
            ? new List<string> { "Analysis" }
            : skills.ToList());

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // Validation ilk hatada durmaz: kullanıcı üç kez deneme yapmasın.
    [Fact]
    public void Eksik_zorunlu_alanlarin_hepsi_birden_raporlanir()
    {
        var errors = new CreateProfileRequest(null, "   ", null).Validate();

        Assert.Equal(new[] { "headline", "name", "skills" }, errors.Keys.Order());
    }

    // Regresyon: store boş elemanları filtrelediği için, sadece "liste boş değil"
    // kontrolü bu isteği geçirip profili sıfır skill'le kaydettiriyordu.
    [Fact]
    public void Sadece_bos_stringlerden_olusan_skills_reddedilir()
    {
        var request = new CreateProfileRequest("Ada", "Mathematician", new List<string> { "", "  " });

        Assert.Contains("skills", request.Validate().Keys);
    }

    // Sınır yokken tek bir istek 100.000 karakterlik bir isimle diski şişirebiliyordu.
    [Fact]
    public void Alan_uzunluk_sinirlari_uygulanir()
    {
        var tamSinirda = new CreateProfileRequest(
            new string('a', ProfileLimits.MaxNameLength), "Mathematician", new List<string> { "Analysis" });
        Assert.Empty(tamSinirda.Validate());

        var birKarakterFazla = tamSinirda with { Name = new string('a', ProfileLimits.MaxNameLength + 1) };
        Assert.Contains("name", birKarakterFazla.Validate().Keys);

        var cokFazlaSkill = tamSinirda with
        {
            Skills = Enumerable.Range(0, ProfileLimits.MaxSkills + 1).Select(i => $"skill{i}").ToList()
        };
        Assert.Contains("skills", cokFazlaSkill.Validate().Keys);
    }

    [Fact]
    public async Task Profil_ayni_ID_ile_okunur_olmayan_ID_null_doner()
    {
        var store = new JsonFileProfileStore(Path);

        var created = await store.CreateAsync(Request());

        Assert.Equal(created, await store.GetByIdAsync(created.Id));
        Assert.Null(await store.GetByIdAsync("yoktur123"));
    }

    // Kararın test edilmiş hali: aynı içerik iki kez gönderilirse iki ayrı link çıkar.
    [Fact]
    public async Task Her_create_yeni_ID_uretir()
    {
        var store = new JsonFileProfileStore(Path);

        var first = await store.CreateAsync(Request());
        var second = await store.CreateAsync(Request());

        Assert.NotEqual(first.Id, second.Id);
        Assert.NotNull(await store.GetByIdAsync(first.Id));
        Assert.NotNull(await store.GetByIdAsync(second.Id));
    }

    // "Paylaşılabilir link" restart'ı atlatamıyorsa paylaşılabilir değildir.
    [Fact]
    public async Task Profiller_yeniden_baslatmadan_sonra_kalici()
    {
        var created = await new JsonFileProfileStore(Path).CreateAsync(Request());

        var reopened = await new JsonFileProfileStore(Path).GetByIdAsync(created.Id);

        Assert.NotNull(reopened);
        Assert.Equal(created.Name, reopened.Name);
        Assert.Equal(created.Skills, reopened.Skills);
    }

    [Fact]
    public async Task Skill_listesi_trimlenir_bos_ve_tekrarlar_atilir()
    {
        var store = new JsonFileProfileStore(Path);

        var profile = await store.CreateAsync(Request("  C#  ", "", "C#", "c#", "SQL"));

        Assert.Equal(new[] { "C#", "SQL" }, profile.Skills);
    }

    // Bozuk dosya uygulamayı startup'ta düşürmemeli; ama sessizce de silinmemeli.
    [Fact]
    public async Task Bozuk_dosya_yedege_alinir_ve_uygulama_acilir()
    {
        await File.WriteAllTextAsync(Path, "{ bu gecerli json degil");

        var store = new JsonFileProfileStore(Path);
        var created = await store.CreateAsync(Request());

        Assert.NotNull(await store.GetByIdAsync(created.Id));
        Assert.NotEmpty(Directory.GetFiles(_dir, "profiles.json.corrupt-*"));
    }

    // Geçerli JSON ama şekli bozuk (elle düzenlenmiş) dosya deserialize sırasında
    // patlamaz; hata ilk okuma isteğinde NullReferenceException olarak çıkardı.
    [Fact]
    public async Task Sekli_bozuk_kayitlar_atlanir_saglam_olanlar_okunur()
    {
        await File.WriteAllTextAsync(Path, """
        {
          "nullKayit": null,
          "skillsYok": { "id": "skillsYok", "name": "A", "headline": "B", "skills": null, "createdAt": "2026-01-01T00:00:00+00:00" },
          "saglam": { "id": "saglam", "name": "Ada", "headline": "Mathematician", "skills": ["Analysis"], "createdAt": "2026-01-01T00:00:00+00:00" }
        }
        """);

        var store = new JsonFileProfileStore(Path);

        Assert.Null(await store.GetByIdAsync("nullKayit"));
        Assert.Null(await store.GetByIdAsync("skillsYok"));
        Assert.Equal("Ada", (await store.GetByIdAsync("saglam"))!.Name);
    }

    // ID üretimi ve dosyaya yazma kilit içinde: eşzamanlı istekler ne ID çakıştırmalı
    // ne de birbirinin yazdığını ezmeli.
    [Fact]
    public async Task Es_zamanli_create_cagrilarinda_ID_cakismaz_ve_hicbiri_kaybolmaz()
    {
        var store = new JsonFileProfileStore(Path);

        var profiles = await Task.WhenAll(
            Enumerable.Range(0, 50).Select(_ => store.CreateAsync(Request())));

        var ids = profiles.Select(p => p.Id).ToHashSet();
        Assert.Equal(50, ids.Count);

        var reopened = new JsonFileProfileStore(Path);
        foreach (var id in ids)
            Assert.NotNull(await reopened.GetByIdAsync(id));
    }

    // Profil verisi kullanıcıdan geliyor ve HTML'e basılıyor: encode edilmezse XSS.
    // İkinci Assert bir regresyon: title zaten encode edilmiş metni bir kez daha
    // encode ediyordu ve sekmede "&amp;lt;script&amp;gt;" görünüyordu.
    [Fact]
    public void Kullanici_verisi_HTML_olarak_yorumlanmaz_ve_cift_encode_edilmez()
    {
        var profile = new Profile("abc123", "<script>alert(1)</script>", "a & b",
            new[] { "<img src=x onerror=alert(1)>" }, DateTimeOffset.UnixEpoch);

        var html = ProfilePage.Render(profile);

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.DoesNotContain("<img src=x", html);
        Assert.Contains("a &amp; b", html);
        Assert.Contains("<title>&lt;script&gt;alert(1)&lt;/script&gt; — ProfileLink</title>", html);
        Assert.DoesNotContain("&amp;lt;", html);
    }
}
