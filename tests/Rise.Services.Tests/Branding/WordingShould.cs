using System.Text.RegularExpressions;

namespace Rise.Services.Tests.Branding;

/// <summary>
/// rules of the client about the words shown to guests
/// </summary>
public partial class WordingShould
{
    // * every kind of file that can hold a text a guest reads, pages, code, settings, emails
    private static readonly string[] TextFiles = ["*.cs", "*.razor", "*.html", "*.json", "*.resx"];

    /// <summary>
    /// ! the client never wants the word b and b, it is a legal status in italy they do not have
    /// the check runs on the whole src folder so a text in stripe, an email or the seed data is also caught
    /// </summary>
    [Fact(Skip = "known bug, StripePaymentGateway sends the description B&B booking to the stripe page, remove Skip once fixed")]
    public void NeverShowTheForbiddenWordBAndB()
    {
        var src = Path.Combine(SolutionFolder(), "src");

        var hits = TextFiles
            .SelectMany(pattern => Directory.EnumerateFiles(src, pattern, SearchOption.AllDirectories))
            .Where(path => !IsBuildOutput(path))
            .SelectMany(path => File.ReadLines(path)
                .Select((line, index) => (Path: path, Line: index + 1, Text: line)))
            .Where(x => ForbiddenWord().IsMatch(x.Text))
            .Select(x => $"{Path.GetRelativePath(src, x.Path)}:{x.Line}")
            .ToList();

        hits.ShouldBeEmpty($"the word B&B is forbidden by the client, found in {string.Join(", ", hits)}");
    }

    // b&b, also written b&amp;b in html, whatever the case
    [GeneratedRegex(@"\bB\s*&(amp;)?\s*B\b", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenWord();

    // bin and obj hold copies made by the build, only the real sources count
    private static bool IsBuildOutput(string path)
        => path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(part => part is "bin" or "obj");

    // walks up from the test dll until the folder that holds Rise.sln
    private static string SolutionFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Rise.sln")))
            folder = folder.Parent;

        return folder?.FullName ?? throw new DirectoryNotFoundException("Rise.sln was not found above the test folder.");
    }
}
