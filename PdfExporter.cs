using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace MeteriaalManagement
{
    public sealed record ListExportDetails(string Title, string Description, DateTime? StartDate, DateTime? EndDate);

    public static class PdfExporter
    {
        private const double PageWidth = 842;
        private const double PageHeight = 595;
        private const double Margin = 32;
        private const double CellPadding = 4;
        private const double FontSize = 7.5;
        private const double LineHeight = 9;
        private const double FooterTop = 445;
        private const double RemarksBoxTop = 464;
        private const double RemarksBoxHeight = 40;
        private const double SignatureWritingSpace = 20 * 72.0 / 25.4;
        private static readonly double[] ColumnWidths = { 74.5, 170.5, 96, 53, 128, 256 };
        private static readonly string[] Headers = { "ID", "Naam", "Code", "Aantal", "Locatie", "Beschrijving" };

        public static void ExportList(string fileName, string listType, IEnumerable<InventoryItem> items, ListExportDetails details)
        {
            var isLoan = listType.Contains("Bruikleen", StringComparison.OrdinalIgnoreCase);
            var rows = items.Select(item => new[]
            {
                Clean(item.Id),
                GetPdfItemName(item),
                Clean(item.Code),
                item.Quantity.ToString(CultureInfo.InvariantCulture),
                Clean(item.Location),
                Clean(item.Description)
            }).ToList();

            var content = new StringBuilder();
            var y = Margin;
            DrawText(content, Margin, y, string.IsNullOrWhiteSpace(details.Title) ? listType : Clean(details.Title), 15, true);
            y += 25;

            AddMetadata(content, ref y, "Titel:", details.Title);
            AddMetadata(content, ref y, "Datum:", DateTime.Now.ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(details.Description))
                AddMetadata(content, ref y, "Beschrijving:", details.Description);
            if (isLoan)
            {
                AddMetadata(content, ref y, "Start datum:", details.StartDate?.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) ?? string.Empty);
                AddMetadata(content, ref y, "Eind datum:", details.EndDate?.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) ?? string.Empty);
            }

            y += 7;
            DrawHeader(content, ref y);
            foreach (var row in rows)
            {
                var wrapped = row.Select((value, index) => Wrap(value, ColumnWidths[index] - CellPadding * 2, FontSize)).ToArray();
                var rowHeight = wrapped.Max(lines => lines.Count) * LineHeight + CellPadding * 2;
                DrawRow(content, y, rowHeight, wrapped);
                y += rowHeight;
            }

            var naturalHeight = y - Margin;
            var availableHeight = FooterTop - Margin;
            var scale = Math.Min(1, availableHeight / Math.Max(naturalHeight, 1));
            var translateX = PageWidth * (1 - scale) / 2;
            var translateY = (PageHeight - Margin) * (1 - scale);

            var page = new StringBuilder();
            page.AppendLine($"q {Number(scale)} 0 0 {Number(scale)} {Number(translateX)} {Number(translateY)} cm");
            page.Append(content);
            page.AppendLine("Q");
            DrawRemarksBox(page);
            if (isLoan)
                DrawSignatures(page);

            WritePdf(fileName, new[] { page });
        }

        private static void AddMetadata(StringBuilder page, ref double y, string label, string? value)
        {
            var lines = Wrap(Clean(value), PageWidth - Margin * 2 - 75, 8);
            DrawText(page, Margin, y, label, 8, true);
            for (var i = 0; i < lines.Count; i++)
            {
                DrawText(page, Margin + 75, y, lines[i], 8, false);
                if (i < lines.Count - 1)
                {
                    y += 10;
                    DrawText(page, Margin, y, string.Empty, 8, true);
                }
            }
            y += 12;
        }

        private static void DrawHeader(StringBuilder page, ref double y)
        {
            const double height = 20;
            var x = Margin;
            for (var i = 0; i < Headers.Length; i++)
            {
                DrawCell(page, x, y, ColumnWidths[i], height);
                DrawText(page, x + CellPadding, y + 5, Headers[i], 8, true);
                x += ColumnWidths[i];
            }
            y += height;
        }

        private static void DrawRow(StringBuilder page, double y, double height, IReadOnlyList<List<string>> cells)
        {
            var x = Margin;
            for (var column = 0; column < cells.Count; column++)
            {
                DrawCell(page, x, y, ColumnWidths[column], height);
                for (var line = 0; line < cells[column].Count; line++)
                    DrawText(page, x + CellPadding, y + CellPadding + 1 + line * LineHeight, cells[column][line], FontSize, false);
                x += ColumnWidths[column];
            }
        }

        private static void DrawCell(StringBuilder page, double x, double top, double width, double height)
        {
            var bottom = PageHeight - top - height;
            page.AppendLine($"q 1 1 1 rg {Number(x)} {Number(bottom)} {Number(width)} {Number(height)} re f 0 0 0 RG 0.6 w {Number(x)} {Number(bottom)} {Number(width)} {Number(height)} re S Q");
        }

        private static void DrawRemarksBox(StringBuilder page)
        {
            DrawText(page, Margin, RemarksBoxTop - 12, "Opmerkingen:", 8, true);
            DrawOutlineBox(page, Margin, RemarksBoxTop, PageWidth - Margin * 2, RemarksBoxHeight);
        }

        private static void DrawSignatures(StringBuilder page)
        {
            var left = Margin;
            var right = PageWidth / 2 + 10;
            var signatureWidth = PageWidth / 2 - Margin - 10;
            var lineTop = RemarksBoxTop + RemarksBoxHeight + SignatureWritingSpace;
            DrawLine(page, left, lineTop, left + signatureWidth, lineTop);
            DrawLine(page, right, lineTop, right + signatureWidth, lineTop);
            DrawText(page, left, lineTop + 5, "Handtekening uitlener", 7.5, false);
            DrawText(page, right, lineTop + 5, "Handtekening lenende partij", 7.5, false);
        }

        private static void DrawOutlineBox(StringBuilder page, double x, double top, double width, double height)
        {
            var bottom = PageHeight - top - height;
            page.AppendLine($"q 1 1 1 rg {Number(x)} {Number(bottom)} {Number(width)} {Number(height)} re f 0 0 0 RG 0.6 w {Number(x)} {Number(bottom)} {Number(width)} {Number(height)} re S Q");
        }

        private static void DrawLine(StringBuilder page, double x1, double top, double x2, double otherTop)
        {
            page.AppendLine($"q 0 0 0 RG 0.7 w {Number(x1)} {Number(PageHeight - top)} m {Number(x2)} {Number(PageHeight - otherTop)} l S Q");
        }

        private static void DrawText(StringBuilder page, double x, double top, string text, double fontSize, bool bold)
        {
            var baseline = PageHeight - top - fontSize;
            page.AppendLine($"BT /{(bold ? "F2" : "F1")} {Number(fontSize)} Tf 0 0 0 rg 1 0 0 1 {Number(x)} {Number(baseline)} Tm ({Escape(text)}) Tj ET");
        }

        private static List<string> Wrap(string value, double width, double fontSize)
        {
            if (string.IsNullOrEmpty(value))
                return new List<string> { string.Empty };

            var maxChars = Math.Max(1, (int)(width / (fontSize * 0.52)));
            var result = new List<string>();
            foreach (var paragraph in value.Split('\n'))
            {
                var current = new StringBuilder();
                foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var remaining = word;
                    while (remaining.Length > maxChars)
                    {
                        if (current.Length > 0)
                        {
                            result.Add(current.ToString());
                            current.Clear();
                        }
                        result.Add(remaining[..maxChars]);
                        remaining = remaining[maxChars..];
                    }

                    if (current.Length > 0 && current.Length + remaining.Length + 1 > maxChars)
                    {
                        result.Add(current.ToString());
                        current.Clear();
                    }
                    if (current.Length > 0)
                        current.Append(' ');
                    current.Append(remaining);
                }
                result.Add(current.ToString());
            }
            return result;
        }

        private static void WritePdf(string fileName, IReadOnlyList<StringBuilder> pages)
        {
            var pageIds = Enumerable.Range(0, pages.Count).Select(index => 5 + index * 2).ToArray();
            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                $"<< /Type /Pages /Kids [{string.Join(" ", pageIds.Select(id => $"{id} 0 R"))}] /Count {pages.Count} >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"
            };

            for (var i = 0; i < pages.Count; i++)
            {
                var contentId = pageIds[i] + 1;
                var stream = pages[i].ToString();
                var streamBytes = Encoding.Latin1.GetBytes(stream);
                objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Number(PageWidth)} {Number(PageHeight)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentId} 0 R >>");
                objects.Add($"<< /Length {streamBytes.Length} >>\nstream\n{stream}endstream");
            }

            using var fs = new FileStream(fileName, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(fs, Encoding.Latin1);
            WriteBytes(writer, "%PDF-1.4\n");
            var offsets = new List<long> { 0 };
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(fs.Position);
                WriteBytes(writer, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
            }
            var xref = fs.Position;
            WriteBytes(writer, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
            foreach (var offset in offsets.Skip(1))
                WriteBytes(writer, offset.ToString("0000000000", CultureInfo.InvariantCulture) + " 00000 n \n");
            WriteBytes(writer, $"trailer << /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        }

        private static void WriteBytes(BinaryWriter writer, string value) => writer.Write(Encoding.Latin1.GetBytes(value));
        private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Clean(string? value) => (value ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
        private static string GetPdfItemName(InventoryItem item)
        {
            var name = Clean(item.Name);
            if (item.IsContainer)
                return $"Kist: {name}";
            return string.IsNullOrWhiteSpace(item.ContainerId)
                ? name
                : $"In kist {Clean(item.ContainerId)}: {name}";
        }
        private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    }
}