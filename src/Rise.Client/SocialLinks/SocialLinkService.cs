using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.SocialLinks;

namespace Rise.Client.SocialLinks;

/// <summary>client side of ISocialLinkService, calls the social link endpoints over http</summary>
public class SocialLinkService(HttpClient httpClient) : ISocialLinkService
{
    private const string Url = "/api/social-links";

    /// <summary>get on the social links url, public, the footer calls it too</summary>
    public async Task<Result<SocialLinkResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync(Url, ctx);
        return await ResultReader.ReadAsync<SocialLinkResponse.Index>(response, ctx);
    }

    /// <summary>post with the new link in the body</summary>
    public async Task<Result<SocialLinkResponse.Create>> CreateAsync(SocialLinkRequest.Create request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync(Url, request, ctx);
        return await ResultReader.ReadAsync<SocialLinkResponse.Create>(response, ctx);
    }

    /// <summary>put with the changed link in the body</summary>
    public async Task<Result> EditAsync(SocialLinkRequest.Edit request, CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync(Url, request, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    /// <summary>delete on the url of the link</summary>
    public async Task<Result> DeleteAsync(int socialLinkId, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"{Url}/{socialLinkId}", ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }
}
