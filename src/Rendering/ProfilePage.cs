using System.Globalization;
using System.Net;
using ProfileLink.Models;

namespace ProfileLink.Rendering;

// Paylaşılan linkin gösterdiği HTML. Program.cs'ten ayrı bir dosyada:
// endpoint tanımlarıyla sayfa şablonu aynı dosyada durunca ikisi de okunmaz hale geliyordu.
public static class ProfilePage
{
    // Olmayan bir ID URL'den geliyor ve sayfaya basılıyor. Encode ediliyor (XSS yok),
    // ama uzunluğu da sınırlıyoruz: kilobaytlık bir URL parçası sayfayı doldurmasın.
    private const int MaxDisplayedIdLength = 32;

    // Profil verisi kullanıcıdan geliyor — HTML'e basmadan önce encode ediyoruz, yoksa XSS.
    public static string Render(Profile profile)
    {
        var name = WebUtility.HtmlEncode(profile.Name);
        var headline = WebUtility.HtmlEncode(profile.Headline);
        var skills = string.Join("\n      ",
            profile.Skills.Select(s => $"<li>{WebUtility.HtmlEncode(s)}</li>"));

        // Tarih InvariantCulture ile: sunucunun locale'ine göre ay adı değişmesin,
        // aynı link herkeste aynı görünsün.
        var createdAt = profile.CreatedAt.ToUniversalTime()
            .ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture);

        // Layout kendi encode'unu yapıyor — ham ismi geçiyoruz, yoksa title çift encode olur.
        return $"""
        {Layout(profile.Name)}
          <main>
            <h1>{name}</h1>
            <p class="headline">{headline}</p>
            <h2>Skills</h2>
            <ul>
              {skills}
            </ul>
            <footer>
              <span>ID: <code>{WebUtility.HtmlEncode(profile.Id)}</code></span>
              <span>{createdAt} UTC</span>
            </footer>
          </main>
        </body>
        </html>
        """;
    }

    public static string RenderNotFound(string id)
    {
        var shown = id.Length > MaxDisplayedIdLength
            ? id[..MaxDisplayedIdLength] + "…"
            : id;

        return $"""
        {Layout("Profil bulunamadı")}
          <main>
            <h1>Profil bulunamadı</h1>
            <p class="headline">
              <code>{WebUtility.HtmlEncode(shown)}</code> ID'sine sahip bir profil yok.
              Link yanlış kopyalanmış olabilir.
            </p>
          </main>
        </body>
        </html>
        """;
    }

    // $$ + {{ }} kullanıyoruz: CSS'in süslü parantezleri interpolation olarak yorumlanmasın diye.
    // noindex: erişim kontrolü tahmin edilemez link olduğu için, arama motorunun
    // linkleri indekslemesi tüm modeli anlamsız kılardı.
    private static string Layout(string title) => $$"""
    <!doctype html>
    <html lang="tr">
    <head>
      <meta charset="utf-8">
      <meta name="viewport" content="width=device-width, initial-scale=1">
      <meta name="robots" content="noindex, nofollow">
      <title>{{WebUtility.HtmlEncode(title)}} — ProfileLink</title>
      <style>
        :root { color-scheme: light dark; }
        body { font: 16px/1.6 system-ui, sans-serif; max-width: 42rem; margin: 4rem auto; padding: 0 1.5rem; }
        h1 { margin-bottom: .25rem; font-size: 2rem; overflow-wrap: anywhere; }
        h2 { font-size: .8rem; text-transform: uppercase; letter-spacing: .08em; opacity: .6; margin-top: 2rem; }
        .headline { margin-top: 0; font-size: 1.1rem; opacity: .8; overflow-wrap: anywhere; }
        ul { list-style: none; padding: 0; display: flex; flex-wrap: wrap; gap: .5rem; }
        li { border: 1px solid currentColor; border-radius: 999px; padding: .2rem .8rem; font-size: .9rem; opacity: .85; }
        footer { display: flex; justify-content: space-between; gap: 1rem; flex-wrap: wrap;
                 margin-top: 3rem; padding-top: 1rem; border-top: 1px solid; border-color: color-mix(in srgb, currentColor 20%, transparent);
                 font-size: .85rem; opacity: .6; }
      </style>
    </head>
    <body>
    """;
}
