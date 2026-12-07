using System;
using System.IO;
#if NETSTANDARD2_1_OR_GREATER
using System.Buffers;
#endif

namespace AssetsTools.NET.Extra
{
    public static class Net35Polyfill
    {
        //https://stackoverflow.com/a/13022108
        public static void CopyToCompat(this Stream input, Stream output, long bytes = -1, int bufferSize = 80 * 1024)
        {
            // set to largest value so we always go over buffer (hopefully)
            if (bytes < 0)
                bytes = long.MaxValue;

            if (bytes < bufferSize)
                bufferSize = (int)bytes;

            byte[] buffer = CopyToBuffer.Rent(bufferSize);
            try
            {
                int read;

                // bufferSize will always be an int so if bytes is larger, it's also under the size of an int
                while (bytes > 0 && (read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, bytes))) > 0)
                {
                    output.Write(buffer, 0, read);
                    bytes -= read;
                }
            }
            finally
            {
                CopyToBuffer.Return(buffer);
            }
        }

        //https://stackoverflow.com/a/4108907
        public static bool HasFlag(Enum variable, Enum value)
        {
#if NET40_OR_GREATER
            return variable.HasFlag(value);
#else
            if (variable == null)
                return false;

            if (value == null)
                throw new ArgumentNullException("value");

            if (!Enum.IsDefined(variable.GetType(), value))
            {
                throw new ArgumentException(string.Format(
                    "Enumeration type mismatch.  The flag is of type '{0}', was expecting '{1}'.",
                    value.GetType(), variable.GetType()));
            }

            ulong num = Convert.ToUInt64(value);
            return ((Convert.ToUInt64(variable) & num) == num);
#endif
        }

        public static bool TryParseHexString(string str, out byte[] data)
        {
            data = new byte[0];
            if ((str.Length % 2) != 0)
                return false;

            data = new byte[str.Length / 2];
            for (int srcIdx = 0, dstIdx = 0; srcIdx < str.Length; srcIdx += 2, dstIdx++)
            {
                uint charA = HexCharacterValue(str[srcIdx]);
                uint charB = HexCharacterValue(str[srcIdx + 1]);
                if (charA == uint.MaxValue || charB == uint.MaxValue)
                    return false;

                data[dstIdx] = (byte)((charA << 4) | charB);
            }

            return true;
        }

        private static uint HexCharacterValue(char c)
        {
            return c switch
            {
                '0' => 0,
                '1' => 1,
                '2' => 2,
                '3' => 3,
                '4' => 4,
                '5' => 5,
                '6' => 6,
                '7' => 7,
                '8' => 8,
                '9' => 9,
                'a' => 10,
                'b' => 11,
                'c' => 12,
                'd' => 13,
                'e' => 14,
                'f' => 15,
                _ => uint.MaxValue
            };
        }

        private static class CopyToBuffer
        {
#if NETCOREAPP || NETSTANDARD2_1_OR_GREATER
            public static byte[] Rent(int size) => ArrayPool<byte>.Shared.Rent(size);
            public static void Return(byte[] buffer) => ArrayPool<byte>.Shared.Return(buffer);
#else
            private const int MinSize = 4 * 1024;
            private const int MaxCacheSize = 80 * 1024;

            [ThreadStatic] private static byte[] cachedBuffer;

            public static byte[] Rent(int size)
            {
                if (cachedBuffer != null && cachedBuffer.Length >= size)
                {
                    byte[] bufferToReturn = cachedBuffer;
                    cachedBuffer = null;
                    return bufferToReturn;
                }

                return new byte[Math.Max(MinSize, size)];
            }

            public static void Return(byte[] buffer)
            {
                if (buffer == null || buffer.Length > MaxCacheSize)
                    return;

                // cachedBuffer can take the returned buffer if the returned buffer is bigger
                if (cachedBuffer == null || cachedBuffer.Length < buffer.Length)
                    cachedBuffer = buffer;
            }
#endif
        }
    }
}
