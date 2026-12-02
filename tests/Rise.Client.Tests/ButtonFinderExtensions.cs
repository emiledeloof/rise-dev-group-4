using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;

namespace Rise.Client;

/// <summary>
/// finds btns by their text, the admin tables share their btns so they have no page classes
/// </summary>
public static class ButtonFinderExtensions
{
    private const string Buttons = "button, a.button";

    /// <summary>
    /// all btns of the page with this text, eg every Edit of a table
    /// </summary>
    public static IReadOnlyList<IElement> FindButtons<T>(this IRenderedComponent<T> cut, string text) where T : IComponent
        => cut.FindAll(Buttons).Where(b => b.TextContent.Trim() == text).ToList();

    /// <summary>
    /// the first btn of the page with this text
    /// </summary>
    public static IElement FindButton<T>(this IRenderedComponent<T> cut, string text) where T : IComponent
        => cut.FindButtons(text).FirstOrDefault()
           ?? throw new InvalidOperationException($"No button with the text '{text}'.");

    /// <summary>
    /// the btn with this text inside an element, eg a table row
    /// </summary>
    public static IElement FindButton(this IElement element, string text)
        => element.QuerySelectorAll(Buttons).FirstOrDefault(b => b.TextContent.Trim() == text)
           ?? throw new InvalidOperationException($"No button with the text '{text}'.");
}
