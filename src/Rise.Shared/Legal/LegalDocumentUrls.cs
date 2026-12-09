namespace Rise.Shared.Legal;

/// <summary>
/// url of a legal pdf, built the same way on the server and the client
/// </summary>
public static class LegalDocumentUrls
{
    /// <summary>start of the url, relative so it works on every host</summary>
    public const string Prefix = "api/legal-documents/";

    /// <summary>url of the pdf with this id, eg api/legal-documents/4/pdf</summary>
    public static string For(int id) => $"{Prefix}{id}/pdf";
}
