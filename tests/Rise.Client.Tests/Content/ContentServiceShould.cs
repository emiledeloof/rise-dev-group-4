using System.Net;
using System.Net.Http.Json;
using Ardalis.Result;
using Rise.Client.Content;
using Rise.Shared.Content;
using Shouldly;

namespace Rise.Client.Tests.Content;

public class ContentServiceShould
{
    [Fact]
    public async Task ShareCacheAcrossInstancesAndInvalidateOnUpdate()
    {
        var cache = new ContentCache();
        var calls = 0;

        var handler = new StubHttpMessageHandler(req =>
        {
            calls++;
            if (req.Method == HttpMethod.Get)
            {
                var payload = Result.Success(new ContentDto.PageContent
                {
                    PageKey = "home",
                    Title = "Home",
                    PublicRoute = "/",
                    Language = "en",
                    Entries =
                    [
                        new ContentDto.Entry
                        {
                            FieldKey = "hero.title",
                            Type = ContentDto.TextType,
                            Label = "Hero title",
                            Value = "Initial Title",
                            DefaultValue = "Initial Title",
                            IsFallback = false,
                        },
                    ],
                });
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(payload),
                };
            }

            var updatedPayload = Result.Success(new ContentDto.PageContent
            {
                PageKey = "home",
                Title = "Home",
                PublicRoute = "/",
                Language = "en",
                Entries =
                [
                    new ContentDto.Entry
                    {
                        FieldKey = "hero.title",
                        Type = ContentDto.TextType,
                        Label = "Hero title",
                        Value = "Updated Title",
                        DefaultValue = "Initial Title",
                        IsFallback = false,
                    },
                ],
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(updatedPayload),
            };
        });

        var serviceA = new ContentService(new HttpClient(handler) { BaseAddress = new Uri("https://localhost") }, cache);
        var serviceB = new ContentService(new HttpClient(handler) { BaseAddress = new Uri("https://localhost") }, cache);

        var first = await serviceA.GetPageAsync("home", "en");
        var second = await serviceB.GetPageAsync("home", "en");

        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        calls.ShouldBe(1);
        second.Value.Entries[0].Value.ShouldBe("Initial Title");

        await serviceA.UpdatePageAsync(new ContentRequest.UpdatePage
        {
            PageKey = "home",
            Language = "en",
            Entries = [new ContentRequest.UpdateEntry { FieldKey = "hero.title", Value = "Updated Title" }],
        });

        var afterUpdate = await serviceB.GetPageAsync("home", "en");
        afterUpdate.IsSuccess.ShouldBeTrue();
        afterUpdate.Value.Entries[0].Value.ShouldBe("Updated Title");
        calls.ShouldBe(2);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
