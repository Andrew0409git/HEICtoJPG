using System;
using System.Buffers.Binary;

namespace Heic2Jpg;

/// <summary>
/// Минимальный EXIF/TIFF-парсер: достаёт только Orientation (тег 0x0112).
/// EXIF в HEIC хранится как «Exif\0\0» + TIFF либо 4-байтовое смещение + TIFF.
/// </summary>
public static class ExifParser
{
    /// <summary>Возвращает ориентацию (1–8); 1, если EXIF нет или тег не найден.</summary>
    public static ExifOrientation GetOrientation(ReadOnlySpan<byte> exif)
    {
        if (exif.Length < 12) return ExifOrientation.Normal;

        int offset = FindTiffOffset(exif);
        if (offset < 0) return ExifOrientation.Normal;

        bool little = exif[offset] == (byte)'I'; // «II» = LE, «MM» = BE
        var tiff = exif.Slice(offset);

        int ifdOffset = ReadU32AsInt(tiff, 4, little); // 4-байтовое смещение IFD0
        if (ifdOffset < 0 || ifdOffset + 2 > tiff.Length) return ExifOrientation.Normal;

        int count = ReadU16(tiff, ifdOffset, little);
        // IFD0: count(2) + count×12 + next-IFD(4); ищем тег 0x0112 (Orientation)
        for (int i = 0; i < count; i++)
        {
            int e = ifdOffset + 2 + i * 12;
            if (e + 12 > tiff.Length) break;
            ushort tag = ReadU16(tiff, e, little);
            if (tag == 0x0112)
            {
                ushort type = ReadU16(tiff, e + 2, little);
                int count2 = ReadU32AsInt(tiff, e + 4, little);
                if (type == 3 && count2 == 1) // SHORT, 1 значение
                {
                    ushort value = ReadU16(tiff, e + 8, little);
                    return value is >= 1 and <= 8 ? (ExifOrientation)value : ExifOrientation.Normal;
                }
            }
        }
        return ExifOrientation.Normal;
    }

    /// <summary>Ищет TIFF-заголовок («II»/«MM») в начале EXIF-полезной нагрузки.</summary>
    private static int FindTiffOffset(ReadOnlySpan<byte> exif)
    {
        // Вариант 1: «Exif\0\0» + TIFF
        if (exif.Length > 6 &&
            exif[0] == (byte)'E' && exif[1] == (byte)'x' &&
            exif[2] == (byte)'i' && exif[3] == (byte)'f' &&
            (exif[6] == (byte)'I' || exif[6] == (byte)'M'))
            return 6;

        // Вариант 2: TIFF сразу в начале
        if (exif[0] is (byte)'I' or (byte)'M')
            return 0;

        // Вариант 3: 4-байтовое смещение (как отдаёт libheif) — ищем заголовок неподалёку
        int limit = Math.Min(exif.Length - 8, 64);
        for (int i = 1; i <= limit; i++)
        {
            if (exif[i] is (byte)'I' or (byte)'M')
                return i;
        }
        return -1;
    }

    private static ushort ReadU16(ReadOnlySpan<byte> b, int pos, bool little)
    {
        return little
            ? BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(pos, 2))
            : BinaryPrimitives.ReadUInt16BigEndian(b.Slice(pos, 2));
    }

    private static int ReadU32AsInt(ReadOnlySpan<byte> b, int pos, bool little)
    {
        return little
            ? BinaryPrimitives.ReadInt32LittleEndian(b.Slice(pos, 4))
            : BinaryPrimitives.ReadInt32BigEndian(b.Slice(pos, 4));
    }
}
