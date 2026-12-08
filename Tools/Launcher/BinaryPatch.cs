using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace FbtLauncher
{
    /// <summary>
    /// Streaming applier for FBTD1 binary delta patches (bsdiff-style CTRL + DIFF + EXTRA over GZip).
    /// Compatible with .NET Framework 4.8 and .NET 10; uses constant O(1) memory regardless of file size.
    /// </summary>
    public static class BinaryPatch
    {
        public static readonly byte[] Magic = { (byte)'F', (byte)'B', (byte)'T', (byte)'D', (byte)'1', 0, 0, 0 };
        public const int HeaderSize = 48;

        public readonly struct PatchHeader
        {
            public long OldSize { get; }
            public long NewSize { get; }
            public long CtrlGzLen { get; }
            public long DiffGzLen { get; }
            public long ExtraGzLen { get; }

            public PatchHeader(long oldSize, long newSize, long ctrlGzLen, long diffGzLen, long extraGzLen)
            {
                OldSize = oldSize;
                NewSize = newSize;
                CtrlGzLen = ctrlGzLen;
                DiffGzLen = diffGzLen;
                ExtraGzLen = extraGzLen;
            }
        }

        public static PatchHeader ReadHeader(Stream stream)
        {
            var buf = new byte[HeaderSize];
            ReadExact(stream, buf, 0, HeaderSize, "заголовок патча");
            for (int i = 0; i < Magic.Length; i++)
            {
                if (buf[i] != Magic[i])
                    throw new InvalidDataException("Неверная сигнатура бинарного патча (ожидался FBTD1).");
            }

            long oldSize = ReadInt64LE(buf, 8);
            long newSize = ReadInt64LE(buf, 16);
            long ctrlLen = ReadInt64LE(buf, 24);
            long diffLen = ReadInt64LE(buf, 32);
            long extraLen = ReadInt64LE(buf, 40);

            if (oldSize < 0 || newSize < 0 || ctrlLen <= 0 || diffLen <= 0 || extraLen <= 0)
                throw new InvalidDataException("Некорректные размеры в заголовке патча.");

            return new PatchHeader(oldSize, newSize, ctrlLen, diffLen, extraLen);
        }

        public static void WriteHeader(Stream stream, PatchHeader header)
        {
            var buf = new byte[HeaderSize];
            Buffer.BlockCopy(Magic, 0, buf, 0, Magic.Length);
            WriteInt64LE(buf, 8, header.OldSize);
            WriteInt64LE(buf, 16, header.NewSize);
            WriteInt64LE(buf, 24, header.CtrlGzLen);
            WriteInt64LE(buf, 32, header.DiffGzLen);
            WriteInt64LE(buf, 40, header.ExtraGzLen);
            stream.Write(buf, 0, HeaderSize);
        }

        /// <summary>
        /// Applies an FBTD1 patch file to <paramref name="oldFilePath"/> and writes the reconstructed output
        /// to <paramref name="outputFilePath"/>, returning the lowercase SHA-256 hex of the output.
        /// </summary>
        public static string ApplyFile(
            string oldFilePath,
            string patchFilePath,
            string outputFilePath,
            long? expectedNewSize = null)
        {
            var oldInfo = new FileInfo(oldFilePath);
            if (!oldInfo.Exists)
                throw new FileNotFoundException("Исходный файл для патча не найден.", oldFilePath);

            var patchInfo = new FileInfo(patchFilePath);
            if (!patchInfo.Exists || patchInfo.Length < HeaderSize)
                throw new InvalidDataException("Файл патча отсутствует или повреждён.");

            PatchHeader header;
            using (var headerFs = new FileStream(patchFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096))
            {
                header = ReadHeader(headerFs);
            }

            if (oldInfo.Length != header.OldSize)
                throw new InvalidDataException($"Размер исходного файла не совпадает с патчем ({oldInfo.Length} != {header.OldSize}).");

            if (expectedNewSize.HasValue && header.NewSize != expectedNewSize.Value)
                throw new InvalidDataException($"Целевой размер патча не совпадает с манифестом ({header.NewSize} != {expectedNewSize.Value}).");

            long expectedPatchLen;
            try
            {
                expectedPatchLen = checked(HeaderSize + header.CtrlGzLen + header.DiffGzLen + header.ExtraGzLen);
            }
            catch (OverflowException)
            {
                throw new InvalidDataException("Переполнение размеров в заголовке патча.");
            }

            if (patchInfo.Length != expectedPatchLen)
                throw new InvalidDataException($"Размер файла патча не совпадает с заголовком ({patchInfo.Length} != {expectedPatchLen}).");

            long ctrlOffset = HeaderSize;
            long diffOffset = ctrlOffset + header.CtrlGzLen;
            long extraOffset = diffOffset + header.DiffGzLen;

            using (var oldFs = new FileStream(oldFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
            using (var ctrlRaw = new BoundedFileStream(patchFilePath, ctrlOffset, header.CtrlGzLen))
            using (var diffRaw = new BoundedFileStream(patchFilePath, diffOffset, header.DiffGzLen))
            using (var extraRaw = new BoundedFileStream(patchFilePath, extraOffset, header.ExtraGzLen))
            using (var ctrlGz = new GZipStream(ctrlRaw, CompressionMode.Decompress))
            using (var diffGz = new GZipStream(diffRaw, CompressionMode.Decompress))
            using (var extraGz = new GZipStream(extraRaw, CompressionMode.Decompress))
            using (var outFs = new FileStream(outputFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
            using (var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                const int bufSize = 65536;
                var oldBuf = new byte[bufSize];
                var diffBuf = new byte[bufSize];

                long oldPos = 0;
                long newPos = 0;

                while (TryReadVarUInt(ctrlGz, out ulong diffLenU))
                {
                    if (!TryReadVarUInt(ctrlGz, out ulong extraLenU) || !TryReadVarInt(ctrlGz, out long seekDelta))
                        throw new InvalidDataException("Неожиданный конец управляющего потока патча.");

                    if (diffLenU > (ulong)header.NewSize || extraLenU > (ulong)header.NewSize)
                        throw new InvalidDataException("Некорректная длина команды патча.");

                    long diffLen = (long)diffLenU;
                    long extraLen = (long)extraLenU;

                    if (diffLen > 0)
                    {
                        if (oldPos < 0 || oldPos > header.OldSize - diffLen)
                            throw new InvalidDataException($"Выход за пределы исходного файла при патчинге (oldPos={oldPos}, diffLen={diffLen}).");
                        if (newPos > header.NewSize - diffLen)
                            throw new InvalidDataException("Патч превышает заявленный размер целевого файла (diff).");

                        if (oldFs.Position != oldPos)
                            oldFs.Seek(oldPos, SeekOrigin.Begin);

                        long rem = diffLen;
                        while (rem > 0)
                        {
                            int chunk = (int)Math.Min(rem, bufSize);
                            ReadExact(oldFs, oldBuf, 0, chunk, "исходный файл");
                            ReadExact(diffGz, diffBuf, 0, chunk, "поток diff");
                            for (int i = 0; i < chunk; i++)
                                diffBuf[i] = unchecked((byte)(oldBuf[i] + diffBuf[i]));

                            outFs.Write(diffBuf, 0, chunk);
                            hasher.AppendData(diffBuf, 0, chunk);
                            rem -= chunk;
                        }

                        oldPos += diffLen;
                        newPos += diffLen;
                    }

                    if (extraLen > 0)
                    {
                        if (newPos > header.NewSize - extraLen)
                            throw new InvalidDataException("Патч превышает заявленный размер целевого файла (extra).");

                        long rem = extraLen;
                        while (rem > 0)
                        {
                            int chunk = (int)Math.Min(rem, bufSize);
                            ReadExact(extraGz, diffBuf, 0, chunk, "поток extra");
                            outFs.Write(diffBuf, 0, chunk);
                            hasher.AppendData(diffBuf, 0, chunk);
                            rem -= chunk;
                        }

                        newPos += extraLen;
                    }

                    try
                    {
                        oldPos = checked(oldPos + seekDelta);
                    }
                    catch (OverflowException)
                    {
                        throw new InvalidDataException("Переполнение позиции seek в патче.");
                    }
                }

                if (newPos != header.NewSize)
                    throw new InvalidDataException($"Итоговый размер после патча не совпал ({newPos} != {header.NewSize}).");

                outFs.Flush();
                return ManifestCodec.ToHexLower(hasher.GetHashAndReset());
            }
        }

        public static void WriteVarUInt(Stream s, ulong value)
        {
            while (value >= 0x80UL)
            {
                s.WriteByte((byte)((value & 0x7FUL) | 0x80UL));
                value >>= 7;
            }
            s.WriteByte((byte)value);
        }

        public static void WriteVarInt(Stream s, long value)
        {
            ulong zigzag = (ulong)((value << 1) ^ (value >> 63));
            WriteVarUInt(s, zigzag);
        }

        private static bool TryReadVarUInt(Stream s, out ulong value)
        {
            value = 0;
            int shift = 0;
            while (true)
            {
                int b = s.ReadByte();
                if (b < 0)
                {
                    if (shift == 0) return false;
                    throw new InvalidDataException("Обрезанный varint в потоке патча.");
                }

                value |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                    return true;

                shift += 7;
                if (shift > 63)
                    throw new InvalidDataException("Слишком длинный varint в потоке патча.");
            }
        }

        private static bool TryReadVarInt(Stream s, out long value)
        {
            if (!TryReadVarUInt(s, out ulong zigzag))
            {
                value = 0;
                return false;
            }
            value = (long)(zigzag >> 1) ^ -(long)(zigzag & 1UL);
            return true;
        }

        private static void ReadExact(Stream s, byte[] buf, int offset, int count, string label)
        {
            int total = 0;
            while (total < count)
            {
                int n = s.Read(buf, offset + total, count - total);
                if (n <= 0)
                    throw new InvalidDataException($"Неожиданный конец данных ({label}).");
                total += n;
            }
        }

        private static long ReadInt64LE(byte[] buf, int offset)
        {
            ulong v = 0;
            for (int i = 7; i >= 0; i--)
                v = (v << 8) | buf[offset + i];
            return unchecked((long)v);
        }

        private static void WriteInt64LE(byte[] buf, int offset, long value)
        {
            ulong v = unchecked((ulong)value);
            for (int i = 0; i < 8; i++)
            {
                buf[offset + i] = (byte)(v & 0xFF);
                v >>= 8;
            }
        }

        private sealed class BoundedFileStream : Stream
        {
            private readonly FileStream _fs;
            private long _remaining;

            public BoundedFileStream(string path, long offset, long length)
            {
                _fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
                _fs.Seek(offset, SeekOrigin.Begin);
                _remaining = length;
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_remaining <= 0) return 0;
                int toRead = (int)Math.Min(count, _remaining);
                int n = _fs.Read(buffer, offset, toRead);
                _remaining -= n;
                return n;
            }

            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                if (disposing) _fs.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
