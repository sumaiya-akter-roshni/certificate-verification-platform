using System.Text;
using CertVerify.Application.BulkUploads;

namespace CertVerify.Infrastructure.BulkUploads;

/// <summary>The separator of a CSV file, or the first limit it goes past and in which row.</summary>
internal readonly record struct CsvShapeResult(char Separator, SheetProblem Problem, int RowNumber);

/// <summary>
/// Goes once through a CSV file before ExcelDataReader reads it, and keeps no cell. ExcelDataReader builds a whole
/// cell, and a list of every row, before the reader can measure them: one quoted cell of 10 MB cost it 363 MB, and a
/// file of blank lines 6.4 GB. The rules here are ExcelDataReader 3.9's, found by trying them (UploadFileReaderTests):
/// a cell in quotes may hold separators and line breaks, two quotes in it are one, spaces and tabs may come before the
/// opening quote, text after the closing quote belongs to the cell, and a quote anywhere else is a letter.
/// The separator found here is given to ExcelDataReader, so both always split the file the same way.
/// </summary>
internal static class CsvShape
{
    /// <summary>Far longer than a cell of 1,000 letters needs, even in quotes with every quote doubled.</summary>
    public const int MaxCellChars = 8 * 1024;

    /// <summary>The most columns Excel has, so a file that Excel saved never has more cells in a row.</summary>
    public const int MaxCellsInRow = 16_384;

    /// <summary>The separators ExcelDataReader tries. The one that splits the headings into the most cells is used; the first of them on a tie.</summary>
    private static readonly char[] Separators = [',', ';', '\t', '|', '#'];

    public static CsvShapeResult Of(Stream content, int maxRows)
    {
        var start = content.Position;
        var maxRowsRead = (long)maxRows * SheetLimits.RowsReadPerAllowedRow;
        var scans = Array.ConvertAll(Separators, separator => new Scan(separator, maxRowsRead));
        Scan? chosen = null;
        using (var text = new StreamReader(content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 16 * 1024, leaveOpen: true))
        {
            var buffer = new char[16 * 1024];
            int read;
            while (chosen?.Problem is null or SheetProblem.None && (read = text.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (var i = 0; i < read; i++)
                {
                    if (chosen is not null)
                    {
                        chosen.Next(buffer[i]);
                        continue;
                    }

                    foreach (var scan in scans)
                    {
                        scan.Next(buffer[i]);
                    }

                    if (Array.TrueForAll(scans, scan => scan.HeadingsKnown))
                    {
                        chosen = MostCells(scans);
                    }
                }
            }
        }

        content.Position = start;
        if (chosen is null)
        {
            Array.ForEach(scans, scan => scan.End());
            chosen = MostCells(scans);
        }
        else
        {
            chosen.End();
        }

        return new CsvShapeResult(chosen.Separator, chosen.Problem, chosen.RowNumber);
    }

    private static Scan MostCells(Scan[] scans)
    {
        var most = scans[0];
        foreach (var scan in scans)
        {
            if (scan.HeadingCells > most.HeadingCells)
            {
                most = scan;
            }
        }

        return most;
    }

    /// <summary>Follows the file with one separator, letter by letter, and stops at the first limit.</summary>
    private sealed class Scan(char separator, long maxRowsRead)
    {
        private State _state;
        private bool _afterCarriageReturn;
        private int _cellsBefore;
        private int _cellLength;
        private long _rows;

        private enum State
        {
            CellStart,
            Plain,
            Quoted,
            QuoteInQuoted,
        }

        public char Separator => separator;

        public int HeadingCells { get; private set; }

        /// <summary>Row 1 has ended, or a limit was passed in it: the separator can be chosen.</summary>
        public bool HeadingsKnown => _rows > 0 || Problem != SheetProblem.None;

        public SheetProblem Problem { get; private set; }

        public int RowNumber { get; private set; }

        public void Next(char letter)
        {
            if (Problem != SheetProblem.None)
            {
                return;
            }

            if (_afterCarriageReturn)
            {
                _afterCarriageReturn = false;
                if (letter == '\n')
                {
                    return;
                }
            }

            if (_state == State.Quoted || (_state == State.QuoteInQuoted && letter == '"'))
            {
                // In quotes everything is part of the cell; a quote ends them, unless the next letter is a quote too.
                _state = _state == State.Quoted && letter == '"' ? State.QuoteInQuoted : State.Quoted;
                Grow();
                return;
            }

            if (letter == separator)
            {
                EndCell();
                return;
            }

            if (letter is '\r' or '\n')
            {
                _afterCarriageReturn = letter == '\r';
                EndRow();
                return;
            }

            _state = _state switch
            {
                State.CellStart when letter == '"' => State.Quoted,
                State.CellStart when letter is ' ' or '\t' => State.CellStart,
                _ => State.Plain,
            };
            Grow();
        }

        /// <summary>The end of the file ends its last row, if it has anything in it.</summary>
        public void End()
        {
            if (Problem == SheetProblem.None && (_state != State.CellStart || _cellsBefore > 0 || _cellLength > 0))
            {
                EndRow();
            }
        }

        private void Grow()
        {
            if (++_cellLength > MaxCellChars)
            {
                Fail(SheetProblem.CellTooLong);
            }
        }

        private void EndCell()
        {
            _cellsBefore++;
            _cellLength = 0;
            _state = State.CellStart;
            if (_rows == 0)
            {
                HeadingCells = _cellsBefore + 1;
            }

            if (_cellsBefore + 1 > MaxCellsInRow)
            {
                Fail(SheetProblem.TooManyColumns);
            }
        }

        private void EndRow()
        {
            if (_rows == 0)
            {
                HeadingCells = _cellsBefore + 1;
            }

            _rows++;
            _cellsBefore = 0;
            _cellLength = 0;
            _state = State.CellStart;
            if (_rows - 1 > maxRowsRead)
            {
                Fail(SheetProblem.TooManyBlankRows);
            }
        }

        private void Fail(SheetProblem problem)
        {
            Problem = problem;
            RowNumber = (int)Math.Min(_rows + 1, int.MaxValue);
        }
    }
}
