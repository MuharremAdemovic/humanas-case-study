using System.Net;
using ProfileLink.Models;
using ProfileLink.Services;

var builder = WebApplication.CreateBuilder(args);

// Veri dosyası content root'ta duruyor. bin/ altında olsaydı (AppContext.BaseDirectory)
// bir `dotnet clean` tüm profilleri silerdi — kalıcı olsun diye dosyaya yazmanın anlamı kalmazdı.
builder.Services.AddSingleton<IProfileStore>(
    new JsonFileProfileStore(Path.Combine(builder.Environment.ContentRootPath, "profiles.json")));

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "ProfileLink API";
        document.Info.Version = "v1";
        document.Info.Description =
            "Profil oluşturup paylaşılabilir bir link üretir. Link açıldığında profil okunabilir şekilde gösterilir.";
        return Task.CompletedTask;
    });
});

var app = builder.Build();

// Swagger sadece Development'ta: prod'da API yüzeyini herkese açık dokümante etmenin gereği yok.
if (app.Environment.IsDevelopment())
{
    // Dokümanı ASP.NET Core'un yerleşik OpenAPI'si üretiyor (/openapi/v1.json),
    // arayüzü ise Swashbuckle'ın sadece UI paketi sunuyor.
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "ProfileLink v1");
        options.DocumentTitle = "ProfileLink API";
        options.RoutePrefix = "swagger";
    });
}

// Kök adres Swagger'a gitsin — uygulama açıldığında ilk karşılaşılan yer burası.
app.MapGet("/", () => Results.Redirect("/swagger"))
   .ExcludeFromDescription();

app.MapPost("/profiles", async (
    CreateProfileRequest request,
    IProfileStore store,
    HttpContext http,
    CancellationToken ct) =>
{
    var errors = request.Validate();
    if (errors.Count > 0)
        return Results.BadRequest(new { title = "Validation failed", errors });

    var profile = await store.CreateAsync(request, ct);
    var url = $"{http.Request.Scheme}://{http.Request.Host}/p/{profile.Id}";

    return Results.Created(url, new CreateProfileResponse(profile.Id, url));
})
.WithName("CreateProfile")
.WithSummary("Profil oluşturur ve paylaşılabilir link üretir")
.WithDescription("Name, headline ve en az bir skill zorunludur. Her istek yeni bir ID üretir.")
.Produces<CreateProfileResponse>(StatusCodes.Status201Created)
.Produces(StatusCodes.Status400BadRequest);

app.MapGet("/profiles/{id}", async (string id, IProfileStore store, CancellationToken ct) =>
{
    var profile = await store.GetByIdAsync(id, ct);

    return profile is null
        ? Results.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Profile not found",
            detail: $"'{id}' ID'sine sahip bir profil yok. Link yanlış yazılmış olabilir.")
        : Results.Ok(profile);
})
.WithName("GetProfileJson")
.WithSummary("Profili JSON olarak döner")
.Produces<Profile>(StatusCodes.Status200OK)
.ProducesProblem(StatusCodes.Status404NotFound);

// Paylaşılan linkin açıldığı yer: tarayıcıda okunabilir olsun diye JSON değil HTML.
app.MapGet("/p/{id}", async (string id, IProfileStore store, CancellationToken ct) =>
{
    var profile = await store.GetByIdAsync(id, ct);

    return profile is null
        ? Results.Content(NotFoundHtml(id), "text/html; charset=utf-8", null, StatusCodes.Status404NotFound)
        : Results.Content(ProfileHtml(profile), "text/html; charset=utf-8");
})
.WithName("GetProfilePage")
.WithSummary("Paylaşılan link — profili HTML sayfası olarak gösterir")
.WithDescription("POST /profiles yanıtındaki url bu adrese işaret eder. Tarayıcıda açılmak içindir.")
.Produces(StatusCodes.Status200OK, contentType: "text/html")
.Produces(StatusCodes.Status404NotFound, contentType: "text/html");

app.Run();

// Profil verisi kullanıcıdan geliyor — HTML'e basmadan önce encode ediyoruz, yoksa XSS.
static string ProfileHtml(Profile profile)
{
    var name = WebUtility.HtmlEncode(profile.Name);
    var headline = WebUtility.HtmlEncode(profile.Headline);
    var skills = string.Join("\n      ",
        profile.Skills.Select(s => $"<li>{WebUtility.HtmlEncode(s)}</li>"));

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
          <span>{profile.CreatedAt:dd MMM yyyy, HH:mm} UTC</span>
        </footer>
      </main>
    </body>
    </html>
    """;
}

static string NotFoundHtml(string id) => $"""
{Layout("Profil bulunamadı")}
  <main>
    <h1>Profil bulunamadı</h1>
    <p class="headline">
      <code>{WebUtility.HtmlEncode(id)}</code> ID'sine sahip bir profil yok.
      Link yanlış kopyalanmış olabilir.
    </p>
  </main>
</body>
</html>
""";

// $$ + {{ }} kullanıyoruz: CSS'in süslü parantezleri interpolation olarak yorumlanmasın diye.
static string Layout(string title) => $$"""
<!doctype html>
<html lang="tr">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>{{WebUtility.HtmlEncode(title)}} — ProfileLink</title>
  <style>
    :root { color-scheme: light dark; }
    body { font: 16px/1.6 system-ui, sans-serif; max-width: 42rem; margin: 4rem auto; padding: 0 1.5rem; }
    h1 { margin-bottom: .25rem; font-size: 2rem; }
    h2 { font-size: .8rem; text-transform: uppercase; letter-spacing: .08em; opacity: .6; margin-top: 2rem; }
    .headline { margin-top: 0; font-size: 1.1rem; opacity: .8; }
    ul { list-style: none; padding: 0; display: flex; flex-wrap: wrap; gap: .5rem; }
    li { border: 1px solid currentColor; border-radius: 999px; padding: .2rem .8rem; font-size: .9rem; opacity: .85; }
    footer { display: flex; justify-content: space-between; gap: 1rem; flex-wrap: wrap;
             margin-top: 3rem; padding-top: 1rem; border-top: 1px solid; border-color: color-mix(in srgb, currentColor 20%, transparent);
             font-size: .85rem; opacity: .6; }
  </style>
</head>
<body>
""";
