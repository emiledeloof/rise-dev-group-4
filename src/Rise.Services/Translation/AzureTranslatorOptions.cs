using Destructurama.Attributed;

namespace Rise.Services.Translation;

/// <summary>
/// settings of the Azure AI Translator, bound from the Translator section
/// ! ApiKey is a secret: user secrets in development, the env var Translator__ApiKey elsewhere, never in appsettings
/// without ApiKey the translate button answers with an error and nothing is changed
/// </summary>
public class AzureTranslatorOptions
{
    public const string SectionName = "Translator";

    /// <summary>
    /// the global text translation endpoint, works for every region with the key and region headers
    /// </summary>
    public string Endpoint { get; init; } = "https://api.cognitive.microsofttranslator.com/";

    /// <summary>
    /// region of the Translator resource, eg westeurope, not needed for a global resource
    /// </summary>
    public string? Region { get; init; }

    /// <summary>
    /// key 1 or key 2 of the Translator resource
    /// </summary>
    [NotLogged]
    public string? ApiKey { get; init; }

    /// <summary>
    /// true when texts can be sent to Azure
    /// </summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
