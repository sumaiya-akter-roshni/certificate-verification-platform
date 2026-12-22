using System.IO.Compression;
using System.Text;
using CertVerify.Application.BulkUploads;

namespace CertVerify.Infrastructure.BulkUploads;

/// <summary>
/// Checks the parts of a workbook, a zip file, before ExcelDataReader reads it, then goes back to the start of the file.
/// </summary>
internal static class WorkbookParts
{
    /// <summary>
    /// A real upload of 10,000 rows unpacks to a few megabytes (see the tests); one that would unpack to more than these
    /// is refused before it is unpacked. The reader keeps all shared strings in memory as .NET text, two bytes a letter,
    /// so they have the smallest limit. The sizes cannot lie: .NET unpacks a part only up to the size its header gives.
    /// </summary>
    public const long MaxUnpackedBytes = 24L * 1024 * 1024;
    public const long MaxPartBytes = 16L * 1024 * 1024;
    public const long MaxSharedStringsBytes = 8L * 1024 * 1024;
    public const int MaxParts = 200;

    /// <summary>
    /// The longest stretch of an XML part from one &lt; to the next: a tag and the text after it, or a whole comment.
    /// ExcelDataReader builds every name, attribute and text whole: one text of 15 million letters cost it 167 MB.
    /// A cell of 1,000 letters takes at most 4,000 bytes, and Excel's longest formula 8,192 letters.
    /// </summary>
    public const int MaxStretchBytes = 64 * 1024;

    private const string SharedStrings = "xl/sharedStrings.xml";

    /// <summary>Enough of the start of a part for its XML declaration.</summary>
    private const int HeadBytes = 1024;

    private static readonly byte[] Utf8Mark = [0xEF, 0xBB, 0xBF];

    /// <summary>
    /// How an XML reader recognizes text that is not UTF-8 (XML 1.0, appendix F): marks and a first &lt; in UTF-16 or
    /// UTF-32, and &lt;?xm in EBCDIC. In those, the byte of &lt; can stand inside another letter.
    /// </summary>
    private static readonly byte[][] OtherEncodings =
    [
        [0xFF, 0xFE], [0xFE, 0xFF], [0x00, 0x00, 0xFE, 0xFF],
        [0x3C, 0x00], [0x00, 0x3C], [0x00, 0x00, 0x00, 0x3C], [0x00, 0x00, 0x3C, 0x00],
        [0x4C, 0x6F, 0xA7, 0x94],
    ];

    private enum Markup
    {
        Tags,
        Comment,
        CharacterData,
        Instruction,
    }

    public static SheetProblem Check(Stream content)
    {
        var start = content.Position;
        try
        {
            using var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
            if (!SmallEnough(zip))
            {
                return SheetProblem.Unreadable;
            }

            var buffer = new byte[64 * 1024];
            foreach (var entry in zip.Entries)
            {
                using var part = entry.Open();
                var problem = Stretches(part, buffer);
                if (problem != SheetProblem.None)
                {
                    return problem;
                }
            }

            return SheetProblem.None;
        }
        finally
        {
            content.Position = start;
        }
    }

    private static bool SmallEnough(ZipArchive zip)
    {
        if (zip.Entries.Count > MaxParts)
        {
            return false;
        }

        long total = 0;
        foreach (var entry in zip.Entries)
        {
            total += entry.Length;
            var partLimit = entry.FullName.Equals(SharedStrings, StringComparison.OrdinalIgnoreCase) ? MaxSharedStringsBytes : MaxPartBytes;
            if (entry.Length > partLimit || total > MaxUnpackedBytes)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Goes through one part byte by byte. A part that does not start with &lt; is not XML (a picture, for example), and
    /// an XML reader stops at its first byte, so it is left alone. In UTF-8 the byte of &lt; is never part of another letter.
    /// </summary>
    private static SheetProblem Stretches(Stream part, byte[] buffer)
    {
        var read = part.ReadAtLeast(buffer, HeadBytes, throwOnEndOfStream: false);
        var head = buffer.AsSpan(0, read);
        foreach (var mark in OtherEncodings)
        {
            if (head.StartsWith(mark))
            {
                return SheetProblem.Unreadable;
            }
        }

        var position = head.StartsWith(Utf8Mark) ? Utf8Mark.Length : 0;
        var lead = true;
        var markup = Markup.Tags;
        var stretch = 0;
        ulong last = 0;
        while (read > 0)
        {
            for (; position < read; position++)
            {
                var letter = buffer[position];
                if (lead)
                {
                    if (letter is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
                    {
                        if (++stretch > MaxStretchBytes)
                        {
                            return SheetProblem.CellTooLong;
                        }

                        continue;
                    }

                    if (letter != '<')
                    {
                        return SheetProblem.None;
                    }

                    if (!Utf8Declared(buffer.AsSpan(position, read - position)))
                    {
                        return SheetProblem.Unreadable;
                    }

                    lead = false;
                }

                last = (last << 8) | letter;
                stretch++;
                if (markup == Markup.Tags && letter == '<')
                {
                    stretch = 0;
                }

                markup = markup switch
                {
                    Markup.Tags when stretch == 1 && letter == '?' => Markup.Instruction,
                    Markup.Tags when stretch == 3 && (last & 0xFF_FFFF) == 0x21_2D2D => Markup.Comment, // !--
                    Markup.Tags when stretch == 8 && last == 0x21_5B_43_44_41_54_41_5B => Markup.CharacterData, // ![CDATA[
                    Markup.Comment when (last & 0xFF_FFFF) == 0x2D_2D3E => Markup.Tags, // -->
                    Markup.CharacterData when (last & 0xFF_FFFF) == 0x5D_5D3E => Markup.Tags, // ]]>
                    Markup.Instruction when (last & 0xFFFF) == 0x3F3E => Markup.Tags, // ?>
                    _ => markup,
                };

                if (stretch > MaxStretchBytes)
                {
                    return SheetProblem.CellTooLong;
                }
            }

            read = part.Read(buffer, 0, buffer.Length);
            position = 0;
        }

        return SheetProblem.None;
    }

    /// <summary>
    /// An XML reader follows the encoding that the declaration names, and some encodings put the byte of &lt; inside
    /// other letters. Excel, Google Sheets and LibreOffice write UTF-8, so a part in any other encoding is refused.
    /// </summary>
    private static bool Utf8Declared(ReadOnlySpan<byte> start)
    {
        if (!start.StartsWith("<?xml"u8))
        {
            return true;
        }

        var end = start.IndexOf("?>"u8);
        if (end < 0)
        {
            return false;
        }

        var declaration = Encoding.ASCII.GetString(start[..end]);
        var at = declaration.IndexOf("encoding", StringComparison.Ordinal);
        if (at < 0)
        {
            return true;
        }

        var value = declaration[(at + "encoding".Length)..].TrimStart().TrimStart('=').TrimStart();
        if (value.Length == 0 || value[0] is not ('"' or '\''))
        {
            return false;
        }

        var close = value.IndexOf(value[0], 1);
        var name = close < 0 ? "" : value[1..close];
        return name.Equals("utf-8", StringComparison.OrdinalIgnoreCase) || name.Equals("utf8", StringComparison.OrdinalIgnoreCase);
    }
}
