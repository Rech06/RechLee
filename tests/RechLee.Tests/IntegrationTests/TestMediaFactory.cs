using System.Text;

namespace RechLee.Tests.IntegrationTests;

internal static class TestMediaFactory
{
    public static byte[] CreateValidPng(int totalLength = 64)
    {
        var bytes = new byte[Math.Max(16, totalLength)];
        byte[] header = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
        header.CopyTo(bytes, 0);
        return bytes;
    }

    public static byte[] CreateValidJpeg(int totalLength = 64)
    {
        var bytes = new byte[Math.Max(16, totalLength)];
        byte[] header = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
        header.CopyTo(bytes, 0);
        return bytes;
    }

    public static byte[] CreateValidMp4(int totalLength = 64)
    {
        var bytes = new byte[Math.Max(32, totalLength)];
        byte[] header =
        [
            0x00, 0x00, 0x00, 0x18,
            (byte)'f', (byte)'t', (byte)'y', (byte)'p',
            (byte)'i', (byte)'s', (byte)'o', (byte)'m',
            0x00, 0x00, 0x02, 0x00
        ];
        header.CopyTo(bytes, 0);
        for (var i = header.Length; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(i % 251);
        }

        return bytes;
    }

    public static byte[] CreateFakeSvgPayload()
    {
        return Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>");
    }

    public static byte[] CreateValidMp3Id3(int totalLength = 64)
    {
        var bytes = new byte[Math.Max(16, totalLength)];
        byte[] header = [(byte)'I', (byte)'D', (byte)'3', 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];
        header.CopyTo(bytes, 0);
        return bytes;
    }

    public static byte[] CreateValidMp3FrameSync(int totalLength = 64)
    {
        var bytes = new byte[Math.Max(16, totalLength)];
        byte[] header = [0xFF, 0xFB, 0x90, 0x64];
        header.CopyTo(bytes, 0);
        return bytes;
    }

    public static byte[] CreateValidWav(int totalLength = 64)
    {
        var bytes = new byte[Math.Max(44, totalLength)];
        byte[] header =
        [
            (byte)'R', (byte)'I', (byte)'F', (byte)'F',
            0x24, 0x00, 0x00, 0x00,
            (byte)'W', (byte)'A', (byte)'V', (byte)'E',
            (byte)'f', (byte)'m', (byte)'t', (byte)' '
        ];
        header.CopyTo(bytes, 0);
        return bytes;
    }

    public static byte[] CreateValidM4a(int totalLength = 64)
    {
        var bytes = new byte[Math.Max(32, totalLength)];
        byte[] header =
        [
            0x00, 0x00, 0x00, 0x18,
            (byte)'f', (byte)'t', (byte)'y', (byte)'p',
            (byte)'M', (byte)'4', (byte)'A', (byte)' ',
            0x00, 0x00, 0x00, 0x00
        ];
        header.CopyTo(bytes, 0);
        return bytes;
    }
}
