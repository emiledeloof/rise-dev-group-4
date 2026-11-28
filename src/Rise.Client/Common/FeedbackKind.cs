namespace Rise.Client.Common;

/// <summary>
/// tone of a message for the user, decides the color and the icon
/// </summary>
public enum FeedbackKind
{
    /// <summary>an action worked, olive green</summary>
    Success,

    /// <summary>an action failed, burgundy</summary>
    Error,
}
