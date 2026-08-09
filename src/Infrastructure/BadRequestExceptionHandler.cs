using Microsoft.AspNetCore.Diagnostics;

namespace ProfileLink.Infrastructure;

// Gövdesi eksik veya bozuk bir istek ("", "null", "{bad}", yanlış tip) ASP.NET'in
// ham hatasına düşüyordu: Development'ta stack trace içeren bir HTML sayfası,
// Production'da gövdesiz bir 400. Validation hataları problem+json döndüğü için
// istemci aynı endpoint'ten iki farklı hata biçimi görüyordu.
//
// Burada BadHttpRequestException'ı yakalayıp problem+json'a çeviriyoruz. Detayda
// exception mesajını değil sabit bir metni dönüyoruz — mesaj parametre adı gibi
// iç detayları sızdırıyor.
public sealed class BadRequestExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not BadHttpRequestException badRequest)
            return false; // Gerçek 500'ler varsayılan işleyiciye kalsın.

        http.Response.StatusCode = badRequest.StatusCode;

        // 413 (gövde çok büyük) gibi diğer kodlarda gövde biçimiyle ilgili bir açıklama
        // yanıltıcı olurdu; ayrıntıyı sadece gerçekten okunamayan gövdeler için veriyoruz.
        var detail = badRequest.StatusCode == StatusCodes.Status400BadRequest
            ? "İstek gövdesi okunamadı. Content-Type application/json olmalı ve gövde "
            + "name, headline, skills alanlarını içeren geçerli bir JSON olmalı."
            : null;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = badRequest,
            ProblemDetails =
            {
                Status = badRequest.StatusCode,
                Title = "Malformed request",
                Detail = detail
            }
        });
    }
}
