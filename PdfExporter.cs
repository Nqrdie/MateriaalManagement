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
        public static void ExportList(string fileName, string listType, IEnumerable<InventoryItem> items, ListExportDetails details)
        {
            var lines = new List<string>();
            lines.Add(string.IsNullOrWhiteSpace(details.Title) ? listType : details.Title.Trim());
            if (!string.IsNullOrWhiteSpace(details.Description)) lines.Add(details.Description.Trim());
            if (details.StartDate.HasValue) lines.Add($"Start datum: {details.StartDate:dd-MM-yyyy}");
            if (details.EndDate.HasValue) lines.Add($"Eind datum: {details.EndDate:dd-MM-yyyy}");
            lines.Add($"Aangemaakt: {DateTime.Now:dd-MM-yyyy HH:mm}");
            lines.Add("");
            lines.Add("ID | Naam | Code | Aantal | Locatie | Beschrijving");
            lines.Add(new string('-', 105));
            foreach (var item in items)
            {
                lines.Add($"{Clean(item.Id),-10} | {Clean(item.PaklijstName),-28} | {Clean(item.Code),-14} | {item.Quantity,-6} | {Clean(item.Location),-18} | {Clean(item.Description)}");
            }
            if (listType.Contains("Bruikleen", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add("");
                lines.Add("");
                lines.Add("Handtekening uitlener: ______________________________________");
                lines.Add("");
                lines.Add("Handtekening lener:    ______________________________________");
            }
            WriteSimplePdf(fileName, lines);
        }

        private static string Clean(string? value) => (value ?? string.Empty).Replace("\r", " ").Replace("\n", " ");

        private static void WriteSimplePdf(string fileName, IReadOnlyList<string> lines)
        {
            var objects = new List<string>();
            objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
            objects.Add("<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
            objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents 6 0 R >>");
            objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");
            objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>");
            var content = new StringBuilder();
            content.AppendLine("BT");
            content.AppendLine("/F2 18 Tf 36 555 Td");
            if (lines.Count > 0) content.AppendLine($"({Escape(lines[0])}) Tj");
            content.AppendLine("/F1 9 Tf 0 -24 Td");
            foreach (var line in lines.Skip(1))
            {
                var remaining = line;
                do
                {
                    var part = remaining.Length > 138 ? remaining[..138] : remaining;
                    content.AppendLine($"({Escape(part)}) Tj");
                    content.AppendLine("0 -13 Td");
                    remaining = remaining.Length > 138 ? remaining[138..] : string.Empty;
                } while (remaining.Length > 0);
            }
            content.AppendLine("ET");
            var stream = content.ToString();
            objects.Add($"<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}endstream");

            using var fs = new FileStream(fileName, FileMode.Create, FileAccess.Write);
            using var writer = new StreamWriter(fs, Encoding.ASCII) { NewLine = "\n" };
            writer.WriteLine("%PDF-1.4");
            var offsets = new List<long> { 0 };
            for (var i = 0; i < objects.Count; i++)
            {
                writer.Flush(); offsets.Add(fs.Position);
                writer.WriteLine($"{i + 1} 0 obj");
                writer.WriteLine(objects[i]);
                writer.WriteLine("endobj");
            }
            writer.Flush(); var xref = fs.Position;
            writer.WriteLine($"xref\n0 {objects.Count + 1}\n0000000000 65535 f ");
            foreach (var off in offsets.Skip(1)) writer.WriteLine(off.ToString("0000000000", CultureInfo.InvariantCulture) + " 00000 n ");
            writer.WriteLine($"trailer << /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        }

        private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    }
}
