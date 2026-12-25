// Only the helper the Bink reader needs, after Pal3.Core/Utilities/CoreUtility.cs of Pal3.Unity (GPL-3.0).
namespace Pal3.Core.Utilities
{
    using System;
    using System.IO;

    internal static class CoreUtility
    {
        public static void ReadExactly(Stream stream, Span<byte> buffer)
        {
            while (buffer.Length > 0) { int n = stream.Read(buffer); if (n <= 0) throw new EndOfStreamException(); buffer = buffer.Slice(n); }
        }
    }
}
