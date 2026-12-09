namespace Rise.Shared.Media;

/// <summary>
/// finds the format of an image from its first bytes, the name and the type sent by the browser can lie
/// </summary>
public static class ImageSignature
{
    /// <summary>extensions shown in the file picker of the browser, only a hint, the bytes decide</summary>
    public const string AcceptedExtensions = ".jpg,.jpeg,.png,.webp";

    /// <summary>
    /// image/jpeg, image/png or image/webp, null when the bytes are not one of these images
    /// </summary>
    public static string? DetectContentType(ReadOnlySpan<byte> content)
    {
        // jpg starts with FF D8 FF
        if (content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF)
            return "image/jpeg";

        // png starts with 89 50 4E 47 0D 0A 1A 0A
        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (content.StartsWith(png))
            return "image/png";

        // webp is a riff file: RIFF, 4 bytes of size, then WEBP
        if (content.Length >= 12
            && content[..4].SequenceEqual("RIFF"u8)
            && content.Slice(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp";

        return null;
    }
}
