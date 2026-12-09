namespace Rise.Domain.Legal;

/// <summary>
/// the legal texts the guests can read on the site, same values as Rise.Shared.Legal.LegalDocumentKind
/// </summary>
public enum LegalDocumentKind
{
    /// <summary>privacy statement, the page /privacy</summary>
    PrivacyStatement = 1,

    /// <summary>general terms and conditions, the page /terms</summary>
    GeneralTerms = 2,
}
