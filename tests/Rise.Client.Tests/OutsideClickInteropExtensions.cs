namespace Rise.Client;

/// <summary>
/// fakes wwwroot/js/outside-click.js for components with a popup that closes on a click outside, eg the date picker
/// </summary>
public static class OutsideClickInteropExtensions
{
    /// <summary>
    /// answers outsideClick.register with a fake listener whose dispose() does nothing
    /// </summary>
    public static BunitJSModuleInterop SetupOutsideClick(this BunitJSInterop jsInterop)
    {
        var listener = jsInterop.SetupModule(invocation => invocation.Identifier == "outsideClick.register");
        listener.SetupVoid("dispose").SetVoidResult();
        return listener;
    }
}
