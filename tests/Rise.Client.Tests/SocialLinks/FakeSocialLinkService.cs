using Ardalis.Result;
using Rise.Shared.SocialLinks;

namespace Rise.Client.SocialLinks;

/// <summary>
/// social links kept in memory, registered for every bunit test by the base context because the footer reads them
/// </summary>
public class FakeSocialLinkService : ISocialLinkService
{
    /// <summary>links answered by the list, in order</summary>
    public List<SocialLinkDto.Index> Links { get; } = [];

    /// <summary>answer of the list instead of <see cref="Links"/>, eg an error</summary>
    public Result<SocialLinkResponse.Index>? IndexAnswer { get; set; }

    /// <summary>answer of create and edit instead of saving, eg the refusal of the server</summary>
    public IResult? SaveAnswer { get; set; }

    /// <summary>answer of delete instead of deleting</summary>
    public Result? DeleteAnswer { get; set; }

    public List<SocialLinkRequest.Create> Created { get; } = [];
    public List<SocialLinkRequest.Edit> Edited { get; } = [];
    public List<int> Deleted { get; } = [];

    public static SocialLinkDto.Index Link(int id, string name, string url = "https://example.com", string logo = "api/media/1") => new()
    {
        Id = id,
        Name = name,
        Url = url,
        LogoUrl = logo,
    };

    public Task<Result<SocialLinkResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
        => Task.FromResult(IndexAnswer ?? Result.Success(new SocialLinkResponse.Index { Links = Links.ToList() }));

    public Task<Result<SocialLinkResponse.Create>> CreateAsync(SocialLinkRequest.Create request, CancellationToken ctx = default)
    {
        // a copy, like the json sent over http, the form keeps changing after a refusal
        Created.Add(new SocialLinkRequest.Create { Name = request.Name, Url = request.Url, LogoUrl = request.LogoUrl });
        if (SaveAnswer is not null)
            return Task.FromResult(Copy<SocialLinkResponse.Create>(SaveAnswer));

        var id = Links.Count == 0 ? 1 : Links.Max(l => l.Id) + 1;
        Links.Add(Link(id, request.Name.Trim(), request.Url.Trim(), request.LogoUrl));
        return Task.FromResult(Result.Success(new SocialLinkResponse.Create { Id = id }));
    }

    public Task<Result> EditAsync(SocialLinkRequest.Edit request, CancellationToken ctx = default)
    {
        Edited.Add(new SocialLinkRequest.Edit { SocialLinkId = request.SocialLinkId, Name = request.Name, Url = request.Url, LogoUrl = request.LogoUrl });
        if (SaveAnswer is not null)
            return Task.FromResult(Copy(SaveAnswer));

        var index = Links.FindIndex(l => l.Id == request.SocialLinkId);
        if (index < 0)
            return Task.FromResult(Result.NotFound());
        Links[index] = Link(request.SocialLinkId, request.Name.Trim(), request.Url.Trim(), request.LogoUrl);
        return Task.FromResult(Result.Success());
    }

    public Task<Result> DeleteAsync(int socialLinkId, CancellationToken ctx = default)
    {
        Deleted.Add(socialLinkId);
        if (DeleteAnswer is not null)
            return Task.FromResult(DeleteAnswer);

        Links.RemoveAll(l => l.Id == socialLinkId);
        return Task.FromResult(Result.Success());
    }

    // the same status, errors and validation errors, for the type of the method
    private static Result<T> Copy<T>(IResult answer) => answer.Status switch
    {
        ResultStatus.Invalid => Result<T>.Invalid(answer.ValidationErrors.ToList()),
        ResultStatus.NotFound => Result<T>.NotFound(answer.Errors.ToArray()),
        ResultStatus.Conflict => Result<T>.Conflict(answer.Errors.ToArray()),
        _ => Result<T>.Error(answer.Errors.FirstOrDefault() ?? "error"),
    };

    private static Result Copy(IResult answer) => answer.Status switch
    {
        ResultStatus.Invalid => Result.Invalid(answer.ValidationErrors.ToList()),
        ResultStatus.NotFound => Result.NotFound(answer.Errors.ToArray()),
        ResultStatus.Conflict => Result.Conflict(answer.Errors.ToArray()),
        _ => Result.Error(answer.Errors.FirstOrDefault() ?? "error"),
    };
}
