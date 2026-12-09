using Microsoft.Net.Http.Headers;
using Rise.Services.Legal;

namespace Rise.Server.Endpoints.Legal;

/// <summary>
/// serves a legal pdf to the browser, public because every guest must be able to read it
/// </summary>
// * the url is api/legal-documents/{id}/pdf, the privacy and terms pages show it in a frame and link to it
public class Pdf(LegalDocumentReader reader) : EndpointWithoutRequest
{
    // a new pdf gets a new id, so the bytes of an id never change and the browser can keep them
    private const string CacheControl = "public, max-age=604800, immutable";

    /// <summary>
    /// route and access rights of the endpoint
    /// </summary>
    public override void Configure()
    {
        Get("/api/legal-documents/{legalDocumentId:int}/pdf");
        AllowAnonymous();
    }

    /// <summary>
    /// the pdf, shown by the browser and not downloaded, 404 for an unknown or replaced one
    /// </summary>
    public override async Task HandleAsync(CancellationToken ct)
    {
        var result = await reader.GetAsync(Route<int>("legalDocumentId"), ct);
        if (!result.IsSuccess)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        var document = result.Value;
        var headers = HttpContext.Response.Headers;
        headers.CacheControl = CacheControl;

        // ! the site refuses every frame, only this pdf may be framed, and only by a page of the site itself
        headers.XFrameOptions = "SAMEORIGIN";
        if (headers.ContentSecurityPolicy.ToString() is { Length: > 0 } policy)
            headers.ContentSecurityPolicy = policy.Replace("frame-ancestors 'none'", "frame-ancestors 'self'");

        // inline keeps the pdf in the browser, the name is the one a save of the viewer proposes
        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(document.FileName);
        headers.ContentDisposition = disposition.ToString();

        await Send.BytesAsync(
            document.Content,
            contentType: "application/pdf",
            lastModified: new DateTimeOffset(DateTime.SpecifyKind(document.UploadedAt, DateTimeKind.Utc)),
            cancellation: ct);
    }
}
