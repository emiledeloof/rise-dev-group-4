using Rise.Client.Common;

namespace Rise.Client.Components;

public partial class Footer : LocalizedComponentBase
{
    protected override Task OnInitializedAsync() => LoadTextAsync();
}
