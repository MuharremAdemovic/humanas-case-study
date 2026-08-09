using ProfileLink.Infrastructure;
using ProfileLink.Models;
using ProfileLink.Rendering;
using ProfileLink.Services;

var builder = WebApplication.CreateBuilder(args);

// Veri dosyası content root'ta duruyor. bin/ altında olsaydı (AppContext.BaseDirectory)
// bir `dotnet clean` tüm profilleri silerdi — kalıcı olsun diye dosyaya yazmanın anlamı kalmazdı.
builder.Services.AddSingleton<IProfileStore>(
    new JsonFileProfileStore(Path.Combine(builder.Environment.ContentRootPath, "profiles.json")));

// Tüm hatalar tek biçimde dönsün: problem+json (RFC 9457). Validation 400'ü,
// bozuk gövde 400'ü, 404, 405, 415 ve beklenmedik 500 — hepsi aynı gövde şekli.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();

// Bozuk gövde varsayılan olarak sadece Development'ta exception fırlatır; Production'da
// sessizce gövdesiz bir 400'e dönüşürdü. Her ortamda fırlatsın ki yukarıdaki handler
// devreye girsin ve istemci aynı hatada aynı yanıtı görsün.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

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

// Sıra önemli: exception handler dıştan sarmalı ki endpoint'te oluşan hata buraya düşsün.
// Development'ın stack trace'li hata sayfasını bilerek devre dışı bırakıyoruz — bir API'nin
// hata sözleşmesi ortama göre değişmemeli. Ayrıntı loglara yazılıyor, gövdeye değil.
app.UseExceptionHandler();

// Gövdesi olmayan durum kodlarını (405, 415 ve altyapının ürettiği boş 400'ler)
// problem+json ile dolduruyor. Kendi gövdesini yazan yanıtlara dokunmaz.
app.UseStatusCodePages();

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

    // Kök adres Swagger'a gitsin — uygulama açıldığında ilk karşılaşılan yer burası.
    // Yönlendirme de Swagger'la aynı blokta: dışarıda olsaydı Swagger'ın kapalı olduğu
    // ortamlarda kök adres var olmayan bir sayfaya yönlendirirdi.
    app.MapGet("/", () => Results.Redirect("/swagger"))
       .ExcludeFromDescription();
}

app.MapPost("/profiles", async (
    CreateProfileRequest request,
    IProfileStore store,
    HttpContext http,
    CancellationToken ct) =>
{
    var errors = request.Validate();
    if (errors.Count > 0)
        return Results.ValidationProblem(errors, title: "Validation failed");

    var profile = await store.CreateAsync(request, ct);
    var url = $"{http.Request.Scheme}://{http.Request.Host}/p/{profile.Id}";

    return Results.Created(url, new CreateProfileResponse(profile.Id, url));
})
.WithName("CreateProfile")
.WithSummary("Profil oluşturur ve paylaşılabilir link üretir")
.WithDescription(
    $"Name (≤{ProfileLimits.MaxNameLength}), headline (≤{ProfileLimits.MaxHeadlineLength}) ve "
  + $"en az bir skill zorunludur (en fazla {ProfileLimits.MaxSkills} adet, her biri "
  + $"≤{ProfileLimits.MaxSkillLength} karakter). Her istek yeni bir ID üretir.")
.Produces<CreateProfileResponse>(StatusCodes.Status201Created)
.ProducesValidationProblem();

app.MapGet("/profiles/{id}", async (string id, IProfileStore store, CancellationToken ct) =>
{
    var profile = await store.GetByIdAsync(id, ct);

    return profile is null
        ? Results.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Profile not found",
            detail: "Bu ID'ye sahip bir profil yok. Link yanlış yazılmış olabilir.")
        : Results.Ok(profile);
})
.WithName("GetProfileJson")
.WithSummary("Profili JSON olarak döner")
.Produces<Profile>(StatusCodes.Status200OK)
.ProducesProblem(StatusCodes.Status404NotFound);

// Paylaşılan linkin açıldığı yer: tarayıcıda okunabilir olsun diye JSON değil HTML.
app.MapGet("/p/{id}", async (string id, IProfileStore store, HttpContext http, CancellationToken ct) =>
{
    // Link'i bilen profili görebiliyor; arama motorunun linki indekslemesi
    // bu modeli anlamsız kılardı. Meta etiketin yanında header da veriyoruz.
    http.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";

    var profile = await store.GetByIdAsync(id, ct);

    return profile is null
        ? Results.Content(ProfilePage.RenderNotFound(id), "text/html; charset=utf-8", null, StatusCodes.Status404NotFound)
        : Results.Content(ProfilePage.Render(profile), "text/html; charset=utf-8");
})
.WithName("GetProfilePage")
.WithSummary("Paylaşılan link — profili HTML sayfası olarak gösterir")
.WithDescription("POST /profiles yanıtındaki url bu adrese işaret eder. Tarayıcıda açılmak içindir.")
.Produces(StatusCodes.Status200OK, contentType: "text/html")
.Produces(StatusCodes.Status404NotFound, contentType: "text/html");

app.Run();

// Test projesinin WebApplicationFactory ile bu uygulamayı ayağa kaldırabilmesi için:
// top-level statement'ların ürettiği Program sınıfı varsayılan olarak internal.
public partial class Program;
