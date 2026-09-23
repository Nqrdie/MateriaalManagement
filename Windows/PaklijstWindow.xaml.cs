using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using ClosedXML.Excel;

namespace MeteriaalManagement
{
    public partial class PaklijstWindow : Window
    {
        private readonly ObservableCollection<InventoryItem> _allItems;
        private readonly bool _asBruikleen;

        private readonly ObservableCollection<InventoryItem> _availableItems = new();
        private readonly ObservableCollection<InventoryItem> _paklijstItems = new();

        private ICollectionView? _availableView;
        private string _searchText = string.Empty;

        public PaklijstWindow(ObservableCollection<InventoryItem> allItems, bool asBruikleen = false)
        {
            InitializeComponent();
            _allItems = allItems ?? throw new ArgumentNullException(nameof(allItems));
            _asBruikleen = asBruikleen;

            RefreshLists();

            AvailableList.ItemsSource = _availableItems;
            PaklijstList.ItemsSource = _paklijstItems;

            _availableView = CollectionViewSource.GetDefaultView(_availableItems);
            if (_availableView is not null)
                _availableView.Filter = AvailableFilter;

            Closed -= PaklijstWindow_Closed;
            Closed += PaklijstWindow_Closed;

            Title = _asBruikleen ? "Bruikleen" : "Paklijst";
            HeaderSelected.Text = _asBruikleen ? "Items in bruikleen" : "Items in paklijst";
            AddButton.Content = _asBruikleen ? "Toevoegen aan bruikleen" : "Toevoegen aan paklijst";
            RemoveButton.Content = _asBruikleen ? "Verwijderen uit bruikleen" : "Verwijderen uit paklijst";
            CompleteButton.Content = _asBruikleen ? "Bruikleen voltooien" : "Paklijst voltooien";
        }

        private void PaklijstWindow_Closed(object? sender, EventArgs e)
        {
            // Selecties blijven bewaard totdat de gebruiker wist of voltooit.
        }

        private bool IsSelected(InventoryItem item) => _asBruikleen ? item.InBruikleen : item.InPaklijst;
        private void SetSelected(InventoryItem item, bool value)
        {
            if (_asBruikleen)
            {
                item.InBruikleen = value;
                if (value) item.InPaklijst = false;
            }
            else
            {
                item.InPaklijst = value;
                if (value) item.InBruikleen = false;
            }
        }

        private bool AvailableFilter(object obj)
        {
            if (obj is not InventoryItem it) return false;

            if (it.Status != InventoryStatus.Beschikbaar && !IsSelected(it))
                return false;

            if (string.IsNullOrEmpty(_searchText))
                return true;

            var q = _searchText;
            return (it.Name?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || (it.Code?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || (it.Location?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || (it.Id?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || (it.Description?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        private void RefreshLists()
        {
            _availableItems.Clear();
            _paklijstItems.Clear();
            var visibleIds = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var it in _allItems)
            {
                if (it.Status == InventoryStatus.Beschikbaar && !IsSelected(it) && string.IsNullOrWhiteSpace(it.ContainerId))
                    _availableItems.Add(it);

                if (!IsSelected(it))
                    continue;

                AddVisiblePaklijstItem(it, visibleIds);
                if (it.IsContainer)
                {
                    foreach (var child in _allItems.Where(child => string.Equals(child.ContainerId, it.Id, StringComparison.OrdinalIgnoreCase)))
                        AddVisiblePaklijstItem(child, visibleIds);
                }
            }

            _availableView?.Refresh();
        }

        private void AddVisiblePaklijstItem(InventoryItem item, System.Collections.Generic.HashSet<string> visibleIds)
        {
            var key = item.Id ?? string.Empty;
            if (visibleIds.Add(key))
                _paklijstItems.Add(item);
        }

        private void AddToPaklijst(InventoryItem sel)
        {
            if (sel is null) return;
            SetSelected(sel, true);
            if (!_paklijstItems.Contains(sel))
                _paklijstItems.Add(sel);
            _availableItems.Remove(sel);
            _availableView?.Refresh();
        }

        private void RemoveFromPaklijst(InventoryItem sel)
        {
            if (sel is null) return;
            SetSelected(sel, false);
            if (!_availableItems.Contains(sel) && sel.Status == InventoryStatus.Beschikbaar)
                _availableItems.Add(sel);
            _paklijstItems.Remove(sel);
            _availableView?.Refresh();
        }

        private void AddSelectedToPaklijst()
        {
            var selected = AvailableList.SelectedItems.Cast<InventoryItem>().ToList();
            foreach (var s in selected) AddToPaklijst(s);
        }

        private void RemoveSelectedFromPaklijst()
        {
            var selected = PaklijstList.SelectedItems.Cast<InventoryItem>().ToList();
            foreach (var s in selected) RemoveFromPaklijst(s);
        }

        private void AddButton_Click(object sender, RoutedEventArgs e) => AddSelectedToPaklijst();
        private void RemoveButton_Click(object sender, RoutedEventArgs e) => RemoveSelectedFromPaklijst();
        private void AvailableList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => AddSelectedToPaklijst();
        private void PaklijstList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => RemoveSelectedFromPaklijst();

        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            var items = _paklijstItems.ToList();
            foreach (var it in items) SetSelected(it, false);
            RefreshLists();
        }

        private void ExportButton_Click(object sender, RoutedEventArgs e) => DownloadCurrentList();

        private bool DownloadCurrentList()
        {
            if (_paklijstItems.Count == 0)
            {
                MessageBox.Show("Er zijn geen items in de lijst om te downloaden.", "Leeg", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }

            var sfd = new SaveFileDialog
            {
                Filter = "Excel-bestand (*.xlsx)|*.xlsx|CSV-bestand (*.csv)|*.csv|Alle bestanden (*.*)|*.*",
                FileName = _asBruikleen ? "bruikleen.xlsx" : "paklijst.xlsx",
                Title = _asBruikleen ? "Bruikleen downloaden" : "Paklijst downloaden"
            };

            if (sfd.ShowDialog() != true) return false;

            try
            {
                var exportItems = _paklijstItems.ToList();
                var sb = new StringBuilder();
                sb.AppendLine("ID;Naam;Code;Status;Aantal;Locatie;Beschrijving");
                foreach (var it in exportItems)
                {
                    var fields = new[]
                    {
                        EscapeCsv(it.Id),
                        EscapeCsv(it.PaklijstName),
                        EscapeCsv(it.Code),
                        EscapeCsv(it.StatusText),
                        EscapeCsv(it.Quantity.ToString()),
                        EscapeCsv(it.Location),
                        EscapeCsv(it.Description)
                    };
                    sb.AppendLine(string.Join(";", fields));

                }

                if (string.Equals(Path.GetExtension(sfd.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
                    WriteExcelWorkbook(sfd.FileName, exportItems);
                else
                    File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                // Bestand opgeslagen.
                RefreshLists();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fout bij exporteren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private static string EscapeCsv(string? s)
        {
            if (s is null) return "";
            if (s.Contains('"')) s = s.Replace("\"", "\"\"");
            if (s.Contains(';') || s.Contains('"') || s.Contains('\n') || s.Contains('\r')) return $"\"{s}\"";
            return s;
        }

        private static void WriteExcelCompatibleFile(string fileName, IEnumerable<InventoryItem> items)
        {
            var html = new StringBuilder();
            html.AppendLine("<html><head><meta charset=\"utf-8\"><style>");
            html.AppendLine("table{border-collapse:collapse;font-family:Segoe UI,Arial;font-size:10pt}th{background:#003E6F;color:white;font-weight:bold;text-align:left}th,td{border:1px solid #E47725;padding:6px 8px;vertical-align:top}td{mso-number-format:'\\@';white-space:normal} .id{width:90px}.name{width:220px}.code{width:130px}.status{width:130px}.quantity{width:80px}.location{width:190px}.description{width:320px}");
            html.AppendLine("</style></head><body><table>");
            html.AppendLine("<tr><th class='id'>ID</th><th class='name'>Naam</th><th class='code'>Code</th><th class='status'>Status</th><th class='quantity'>Aantal</th><th class='location'>Locatie</th><th class='description'>Beschrijving</th></tr>");

            foreach (var item in items)
            {
                html.Append("<tr><td class='id'>").Append(HtmlEscape(item.Id))
                    .Append("</td><td class='name'>").Append(HtmlEscape(item.PaklijstName))
                    .Append("</td><td class='code'>").Append(HtmlEscape(item.Code))
                    .Append("</td><td class='status'>").Append(HtmlEscape(item.StatusText))
                    .Append("</td><td class='quantity'>").Append(item.Quantity)
                    .Append("</td><td class='location'>").Append(HtmlEscape(item.Location))
                    .Append("</td><td class='description'>").Append(HtmlEscape(item.Description))
                    .AppendLine("</td></tr>");
            }

            html.AppendLine("</table></body></html>");
            File.WriteAllText(fileName, html.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static void WriteExcelWorkbook(string fileName, IEnumerable<InventoryItem> items)
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Paklijst");
            var headers = new[] { "ID", "Naam", "Code", "Status", "Aantal", "Locatie", "Beschrijving" };

            for (var column = 0; column < headers.Length; column++)
                sheet.Cell(1, column + 1).Value = headers[column];

            var row = 2;
            foreach (var item in items)
            {
                sheet.Cell(row, 1).Value = item.Id;
                sheet.Cell(row, 2).Value = item.PaklijstName;
                sheet.Cell(row, 3).Value = item.Code;
                sheet.Cell(row, 4).Value = item.StatusText;
                sheet.Cell(row, 5).Value = item.Quantity;
                sheet.Cell(row, 6).Value = item.Location;
                sheet.Cell(row, 7).Value = item.Description;
                row++;
            }

            var usedRange = sheet.Range(1, 1, Math.Max(1, row - 1), headers.Length);
            usedRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            usedRange.Style.Alignment.WrapText = true;
            usedRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            usedRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            usedRange.Style.Border.OutsideBorderColor = XLColor.FromHtml("#E47725");
            usedRange.Style.Border.InsideBorderColor = XLColor.FromHtml("#E47725");

            var header = sheet.Range(1, 1, 1, headers.Length);
            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Fill.BackgroundColor = XLColor.FromHtml("#003E6F");
            header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Row(1).Height = 24;

            sheet.Column(1).Width = 14;
            sheet.Column(2).Width = 28;
            sheet.Column(3).Width = 18;
            sheet.Column(4).Width = 18;
            sheet.Column(5).Width = 12;
            sheet.Column(6).Width = 26;
            sheet.Column(7).Width = 48;
            sheet.SheetView.FreezeRows(1);
            usedRange.SetAutoFilter();
            workbook.SaveAs(fileName);
        }

        private static string HtmlEscape(string? value) =>
            (value ?? string.Empty)
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;");

        private void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Filter = "Excel- of CSV-bestand (*.xlsx;*.csv)|*.xlsx;*.csv|Excel-bestand (*.xlsx)|*.xlsx|CSV-bestand (*.csv)|*.csv|Alle bestanden (*.*)|*.*",
                Title = "Open returned paklijst"
            };

            if (ofd.ShowDialog() != true) return;

            try
            {
                if (string.Equals(Path.GetExtension(ofd.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
                {
                    using var workbook = new XLWorkbook(ofd.FileName);
                    foreach (var row in workbook.Worksheet(1).RowsUsed().Skip(1))
                    {
                        ProcessReturnedRow(Enumerable.Range(1, 7)
                            .Select(column => row.Cell(column).GetString()).ToArray());
                    }
                }
                else
                {
                    var lines = File.ReadAllLines(ofd.FileName, Encoding.UTF8);
                    foreach (var line in lines.Skip(1))
                    {
                        if (!string.IsNullOrWhiteSpace(line))
                            ProcessReturnedRow(ParseCsvLine(line));
                    }
                }

                RefreshLists();
                // Import voltooid.
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fout bij importeren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ProcessReturnedRow(string[] parts)
        {
            if (parts.Length < 1)
                return;

            var item = _allItems.FirstOrDefault(i => i.Id == parts[0]);
            if (item is null)
                return;

            var expectedQuantity = item.Quantity;
            var returnedQuantity = expectedQuantity;
            if (parts.Length >= 5 && int.TryParse(parts[4], out var parsedQuantity))
                returnedQuantity = Math.Max(0, parsedQuantity);

            var missingQuantity = Math.Max(0, expectedQuantity - returnedQuantity);

            if (parts.Length >= 6 && !string.IsNullOrWhiteSpace(parts[5]))
                item.Location = parts[5];

            if (missingQuantity > 0)
            {
                var missingId = GetMissingItemId(parts[0]);
                var missingItem = _allItems.FirstOrDefault(i => i.Id == missingId);
                if (missingItem is null)
                {
                    _allItems.Add(new InventoryItem(item.Name, item.Code, InventoryStatus.Vermist,
                        item.Location, missingId, missingQuantity,
                        $"{missingQuantity} stuk(s) ontbreken bij retour."));
                }
                else
                {
                    missingItem.Quantity = missingQuantity;
                    missingItem.Status = InventoryStatus.Vermist;
                }
            }

            SetSelected(item, false);
            if (returnedQuantity == 0)
            {
                _allItems.Remove(item);
                return;
            }

            item.Quantity = returnedQuantity;
            item.Status = InventoryStatus.Beschikbaar;
        }

        private string GetMissingItemId(string originalId)
        {
            var baseId = $"{originalId}-VERMIST";
            var existingId = _allItems.FirstOrDefault(i => i.Id.StartsWith(baseId + "-", StringComparison.OrdinalIgnoreCase))?.Id;
            if (existingId is not null)
                return existingId;

            var index = 1;
            var id = $"{baseId}-{index}";
            while (_allItems.Any(i => i.Id == id))
                id = $"{baseId}-{++index}";

            return id;
        }

        private static string[] ParseCsvLine(string line)
        {
            var result = new System.Collections.Generic.List<string>();
            var sb = new StringBuilder();
            var inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == ';' && !inQuotes)
                {
                    result.Add(sb.ToString());
                    sb.Clear();
                }
                else
                {
                    sb.Append(c);
                }
            }
            result.Add(sb.ToString());
            return result.ToArray();
        }

        private void CompleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (_paklijstItems.Count == 0)
            {
                MessageBox.Show("De lijst is leeg.", "Leeg", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var prompt = new DownloadPromptWindow(_asBruikleen ? "Bruikleen" : "Paklijst") { Owner = this };
            if (prompt.ShowDialog() == true && prompt.ShouldDownload)
                DownloadCurrentList();

            var targetStatus = _asBruikleen ? InventoryStatus.Bruikleen : InventoryStatus.InGebruik;
            foreach (var item in _paklijstItems.ToList())
            {
                item.Status = targetStatus;
                SetSelected(item, false);
            }
            RefreshLists();
            // Voltooid zonder extra popup.
            Close();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

        private void PaklijstCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox cb && cb.DataContext is InventoryItem it)
                AddToPaklijst(it);
        }

        private void PaklijstCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox cb && cb.DataContext is InventoryItem it)
                RemoveFromPaklijst(it);
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox tb)
            {
                _searchText = tb.Text?.Trim() ?? string.Empty;
                _availableView?.Refresh();
            }
        }
    }
}