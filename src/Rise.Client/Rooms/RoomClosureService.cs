using System.Net.Http.Json;
using Ardalis.Result;
using Rise.Client.Common;
using Rise.Shared.Rooms;

namespace Rise.Client.Rooms;

public class RoomClosureService(HttpClient httpClient) : IRoomClosureService
{
    private const string Url = "/api/room-closures";

    public async Task<Result<IReadOnlyList<RoomClosureDto.Index>>> GetIndexAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync(Url, ctx);
        return await ResultReader.ReadAsync<IReadOnlyList<RoomClosureDto.Index>>(response, ctx);
    }

    public async Task<Result<int>> CreateAsync(RoomClosureRequest.Create request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync(Url, request, ctx);
        return await ResultReader.ReadAsync<int>(response, ctx);
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"{Url}/{id}", ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    public async Task<Result> ActivateAsync(int id, CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsync($"{Url}/{id}/activate", null, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    public async Task<Result> DeactivateAsync(int id, CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsync($"{Url}/{id}/deactivate", null, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }
}
