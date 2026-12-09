using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Common;
using Rise.Shared.Common;
using Rise.Shared.Legal;

namespace Rise.Client.Legal;

/// <summary>
/// the pdfs of the privacy statement and the general terms, a main version and a translation per language, in the content manager
/// </summary>
// * a picked file is checked and sent at once, there is no form to save, so no unsaved changes either
public partial class LegalDocumentsManager
{
    [Inject] public required ILegalDocumentService LegalDocumentService { get; set; }
    [Inject] public required ToastService Toasts { get; set; }

    private static readonly LegalDocumentRequest.Upload.Validator Validator = new();

    // the two legal texts, in the order of the footer
    private static readonly (LegalDocumentKind Kind, string Title, string Route)[] Documents =
    [
        (LegalDocumentKind.GeneralTerms, "General terms and conditions", "/terms"),
        (LegalDocumentKind.PrivacyStatement, "Privacy statement", "/privacy"),
    ];

    // every live pdf, null while loading
    private List<LegalDocumentDto.Version>? _versions;
    private bool _loadFailed;

    // the slot an upload or a removal is running for, the other btns wait for it
    private string? _busySlot;

    // message of the last refused file per slot, stays until the next try in that slot
    private readonly Dictionary<string, string> _errors = [];

    protected override async Task OnInitializedAsync()
    {
        var result = await LegalDocumentService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;
        _versions = result.IsSuccess ? result.Value.Versions : [];
    }

    private LegalDocumentDto.Version? Find(LegalDocumentKind kind, string? language)
        => _versions?.FirstOrDefault(v => v.Kind == kind && v.Language == language);

    private static string SlotKey(LegalDocumentKind kind, string? language) => $"{kind}-{language ?? "main"}".ToLowerInvariant();

    private static string HeadingId(LegalDocumentKind kind) => $"legal-{kind}".ToLowerInvariant();

    private static string TitleOf(LegalDocumentKind kind) => Documents.First(d => d.Kind == kind).Title;

    // number of picked files, renders fresh file inputs so the same file can be picked again
    private int _attempts;

    private string? ErrorOf(string slot) => _errors.GetValueOrDefault(slot);

    private bool HasTranslation(LegalDocumentKind kind) => _versions?.Any(v => v.Kind == kind && !v.IsMainVersion) == true;

    // 245 KB or 1.4 MB, enough to see a wrong file at a glance
    private static string SizeOf(int bytes) => bytes < 1024 * 1024
        ? $"{Math.Max(1, bytes / 1024)} KB"
        : $"{bytes / (1024d * 1024d):0.#} MB";

    private async Task UploadAsync(LegalDocumentKind kind, string? language, InputFileChangeEventArgs e)
    {
        var slot = SlotKey(kind, language);
        _errors.Remove(slot);
        var file = e.File;
        var what = $"{TitleOf(kind)} ({(language is null ? "main version" : Languages.Names[language])})";

        // ! checked before reading, OpenReadStream throws on a bigger file
        if (file.Size > LegalDocumentRequest.MaxSizeInBytes)
        {
            _errors[slot] = LegalDocumentRequest.TooBigMessage;
            _attempts++;
            return;
        }

        _busySlot = slot;
        try
        {
            var request = new LegalDocumentRequest.Upload
            {
                Kind = kind,
                Language = language,
                FileName = file.Name,
                Content = await ReadAsync(file),
            };

            // * the same rules as the server, an image renamed to .pdf is stopped here with a clear message
            var validation = await Validator.ValidateAsync(request);
            if (!validation.IsValid)
            {
                _errors[slot] = validation.Errors[0].ErrorMessage;
                return;
            }

            var result = await LegalDocumentService.UploadAsync(request);
            if (!result.IsSuccess)
            {
                // stays next to the file, the admin sees which slot was refused and why
                _errors[slot] = result.FirstError("The PDF could not be uploaded, please try again.");
                return;
            }

            _versions!.RemoveAll(v => v.Kind == kind && v.Language == language);
            _versions.Add(result.Value.Version);
            Toasts.Success($"{what} saved.");
        }
        catch (Exception ex) when (ex is IOException or Microsoft.JSInterop.JSException)
        {
            // the browser lost the file, eg it was moved while it was read
            _errors[slot] = "The file could not be read, please pick it again.";
        }
        finally
        {
            _busySlot = null;
            // only now, the file input had to stay until the file was read
            _attempts++;
        }
    }

    private async Task DeleteAsync(LegalDocumentDto.Version version)
    {
        var slot = SlotKey(version.Kind, version.Language);
        _errors.Remove(slot);
        _busySlot = slot;
        try
        {
            var result = await LegalDocumentService.DeleteAsync(version.Id);
            var what = $"{TitleOf(version.Kind)} ({Languages.Names[version.Language!]})";
            if (Toasts.FromResult(result, $"{what} removed, this language shows the main version again.", $"{what} could not be removed."))
                _versions!.Remove(version);
        }
        finally
        {
            _busySlot = null;
        }
    }

    private static async Task<byte[]> ReadAsync(IBrowserFile file)
    {
        await using var stream = file.OpenReadStream(LegalDocumentRequest.MaxSizeInBytes);
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        return memory.ToArray();
    }
}
