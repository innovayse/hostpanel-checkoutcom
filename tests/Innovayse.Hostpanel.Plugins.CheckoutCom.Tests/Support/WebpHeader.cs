using System.Text;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

/// <summary>Reads the pixel size of a WebP image from its header, with no image library.</summary>
internal static class WebpHeader
{
    /// <summary>The fewest bytes a WebP file holds before its size fields.</summary>
    private const int MinimumLength = 30;

    /// <summary>Reads the size of a WebP image.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy or lossless WebP image.
    /// </returns>
    public static (int Width, int Height)? ReadSize(byte[] bytes)
    {
        if (bytes.Length < MinimumLength
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        return Encoding.ASCII.GetString(bytes, 12, 4) switch
        {
            "VP8 " => (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF),
            "VP8L" => LosslessSize(BitConverter.ToUInt32(bytes, 21)),
            "VP8X" => (Le24(bytes, 24) + 1, Le24(bytes, 27) + 1),
            _ => null,
        };
    }

    /// <summary>Reads the size packed into the four bytes of a lossless image header.</summary>
    /// <param name="bits">The four header bytes after the signature.</param>
    /// <returns>The width and height.</returns>
    private static (int Width, int Height) LosslessSize(uint bits)
    {
        return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
    }

    /// <summary>Reads a 24 bit little endian number.</summary>
    /// <param name="bytes">The file content.</param>
    /// <param name="offset">The index of the first byte.</param>
    /// <returns>The number.</returns>
    private static int Le24(byte[] bytes, int offset)
    {
        return bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
    }
}
