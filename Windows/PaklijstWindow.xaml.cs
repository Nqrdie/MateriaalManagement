using System;
using System.Collections.Generic;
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
        public bool Completed { get; private set; }
        public string CompletedSummary { get; private set; } = string.Empty;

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

            if (it.Status?.IsUsableForLists != true && !IsSelected(it))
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
                if (it.Status?.IsUsableForLists == true && !IsSelected(it) && string.IsNullOrWhiteSpace(it.ContainerId))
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
            if (!_availableItems.Contains(sel) && sel.Status?.IsUsableForLists == true)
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
            if (selected.Count > 0 && MessageBox.Show($"{selected.Count} item(s) uit de lijst verwijderen?", "Bevestig verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            foreach (var s in selected) RemoveFromPaklijst(s);
        }

        private void AddButton_Click(object sender, RoutedEventArgs e) => AddSelectedToPaklijst();
        private void RemoveButton_Click(object sender, RoutedEventArgs e) => RemoveSelectedFromPaklijst();
        private void AvailableList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => AddSelectedToPaklijst();
        private void PaklijstList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => RemoveSelectedFromPaklijst();

        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Alle items uit deze selectie verwijderen?", "Bevestig verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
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
                Filter = "Excel-bestand (*.xlsx)|*.xlsx|Alle bestanden (*.*)|*.*",
                FileName = _asBruikleen ? "bruikleen-retour.xlsx" : "paklijst.xlsx",
                Title = _asBruikleen ? "Bruikleen downloaden" : "Paklijst downloaden"
            };

            if (sfd.ShowDialog() != true) return false;

            try
            {
                var exportItems = BuildExportItems(_paklijstItems);
                var details = new ListExportDetails(_asBruikleen ? "Bruikleen" : "Paklijst", string.Empty, _asBruikleen ? DateTime.Today : null, _asBruikleen ? DateTime.Today : null);
                WriteExcelWorkbook(sfd.FileName, exportItems, details, _asBruikleen);
                var pdfFileName = Path.ChangeExtension(sfd.FileName, ".pdf");
                PdfExporter.ExportList(pdfFileName, _asBruikleen ? "Bruikleen" : "Paklijst", exportItems, details);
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


        private static List<InventoryItem> BuildExportItems(IEnumerable<InventoryItem> items)
        {
            var result = new List<InventoryItem>();
            var groupedStackKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in items)
            {
                if (!item.IsContainer && !string.IsNullOrWhiteSpace(item.GroupId))
                {
                    var groupKey = $"{item.GroupId}|{item.ContainerId ?? string.Empty}";
                    if (groupedStackKeys.Add(groupKey))
                    {
                        var stackItems = items
                            .Where(candidate => !candidate.IsContainer
                                                && string.Equals(candidate.GroupId, item.GroupId, StringComparison.OrdinalIgnoreCase)
                                                && string.Equals(candidate.ContainerId ?? string.Empty, item.ContainerId ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                            .ToList();
                        result.Add(CreateExportItem(stackItems));
                    }
                    continue;
                }

                result.Add(CreateExportItem(new[] { item }));
            }

            return result;
        }

        private static InventoryItem CreateExportItem(IReadOnlyCollection<InventoryItem> items)
        {
            var first = items.First();
            var quantity = items.Sum(item => Math.Max(1, item.Quantity));
            var exportItem = new InventoryItem(first.Name, first.Code, first.Status, first.Location, first.Id, quantity, first.Description)
            {
                ContainerId = first.ContainerId,
                GroupId = first.GroupId,
                IsContainer = first.IsContainer,
                InPaklijst = first.InPaklijst,
                InBruikleen = first.InBruikleen
            };
            return exportItem;
        }

        private static void WriteExcelWorkbook(string fileName, IEnumerable<InventoryItem> items, ListExportDetails details, bool asBruikleen)
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add(asBruikleen ? "Bruikleen retour" : "Paklijst");
            var row = 1;
            sheet.Cell(row, 1).Value = "Titel:";
            sheet.Cell(row++, 2).Value = details.Title;
            sheet.Cell(row, 1).Value = "Datum:";
            sheet.Cell(row++, 2).Value = DateTime.Now.ToString("dd-MM-yyyy HH:mm");
            if (!string.IsNullOrWhiteSpace(details.Description))
            {
                sheet.Cell(row, 1).Value = "Beschrijving:";
                sheet.Cell(row++, 2).Value = details.Description;
            }
            if (asBruikleen)
            {
                sheet.Cell(row, 1).Value = "Start datum:";
                sheet.Cell(row++, 2).Value = details.StartDate?.ToString("dd-MM-yyyy") ?? string.Empty;
                sheet.Cell(row, 1).Value = "Eind datum:";
                sheet.Cell(row++, 2).Value = details.EndDate?.ToString("dd-MM-yyyy") ?? string.Empty;
            }
            row++;
            var headerRow = row;
            var headers = new[] { "ID", "Naam", "Code", "Aantal", "Locatie", "Beschrijving" };
            for (var column = 0; column < headers.Length; column++)
                sheet.Cell(row, column + 1).Value = headers[column];
            row++;
            foreach (var item in items)
            {
                sheet.Cell(row, 1).Value = item.Id;
                sheet.Cell(row, 2).Value = item.PaklijstName;
                sheet.Cell(row, 3).Value = item.Code;
                sheet.Cell(row, 4).Value = item.Quantity;
                sheet.Cell(row, 5).Value = item.Location;
                sheet.Cell(row, 6).Value = item.Description;
                row++;
            }
            var usedRange = sheet.Range(1, 1, Math.Max(1, row - 1), headers.Length);
            usedRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            usedRange.Style.Alignment.WrapText = true;
            usedRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            usedRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            usedRange.Style.Border.OutsideBorderColor = XLColor.FromHtml("#E47725");
            usedRange.Style.Border.InsideBorderColor = XLColor.FromHtml("#E47725");
            var header = sheet.Range(headerRow, 1, headerRow, headers.Length);
            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Fill.BackgroundColor = XLColor.FromHtml("#003E6F");
            sheet.Column(1).Width = 14;
            sheet.Column(2).Width = 32;
            sheet.Column(3).Width = 18;
            sheet.Column(4).Width = 10;
            sheet.Column(5).Width = 24;
            sheet.Column(6).Width = 48;
            sheet.SheetView.FreezeRows(headerRow);
            sheet.Range(headerRow, 1, Math.Max(headerRow, row - 1), headers.Length).SetAutoFilter();
            workbook.SaveAs(fileName);
        }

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
                    foreach (var row in workbook.Worksheet(1).RowsUsed())
                    {
                        if (row.Cell(1).GetString().Equals("ID", StringComparison.OrdinalIgnoreCase))
                            continue;
                        var idValue = row.Cell(1).GetString();
                        if (string.IsNullOrWhiteSpace(idValue) || idValue.Contains(":", StringComparison.Ordinal))
                            continue;
                        ProcessReturnedRow(Enumerable.Range(1, 6)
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
            if (parts.Length < 1 || string.IsNullOrWhiteSpace(parts[0]))
                return;

            var returnedId = parts[0].Trim();
            var item = _allItems.FirstOrDefault(i => string.Equals(i.Id, returnedId, StringComparison.OrdinalIgnoreCase));
            var returnedQuantity = 1;
            if (parts.Length >= 4 && int.TryParse(parts[3], out var parsedQuantity))
                returnedQuantity = Math.Max(0, parsedQuantity);

            if (item is null)
            {
                ProcessUnexpectedReturnedItem(parts, returnedQuantity);
                return;
            }

            if (!string.IsNullOrWhiteSpace(item.GroupId))
            {
                var stackItems = _allItems
                    .Where(candidate => !candidate.IsContainer
                                        && string.Equals(candidate.GroupId, item.GroupId, StringComparison.OrdinalIgnoreCase)
                                        && string.Equals(candidate.ContainerId ?? string.Empty, item.ContainerId ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (stackItems.Count > 1)
                {
                    ProcessReturnedStackRow(stackItems, returnedQuantity, parts);
                    return;
                }
            }

            var expectedQuantity = item.Quantity;
            var missingQuantity = Math.Max(0, expectedQuantity - returnedQuantity);
            var extraQuantity = Math.Max(0, returnedQuantity - expectedQuantity);
            var returnedKnownQuantity = Math.Min(expectedQuantity, returnedQuantity);

            if (parts.Length >= 5 && !string.IsNullOrWhiteSpace(parts[4]))
                item.Location = parts[4];

            if (missingQuantity > 0)
                ProcessMissingReturnedItem(item, missingQuantity);

            if (extraQuantity > 0)
                ProcessExtraReturnedItem(item, extraQuantity, parts);

            SetSelected(item, false);
            if (returnedKnownQuantity == 0)
            {
                _allItems.Remove(item);
                return;
            }

            item.Quantity = returnedKnownQuantity;
            item.Status = InventoryStatus.Beschikbaar;
        }

        private void ProcessReturnedStackRow(List<InventoryItem> stackItems, int returnedQuantity, string[] parts)
        {
            if (stackItems.Count == 0)
                return;

            var sourceItem = stackItems[0];
            var expectedQuantity = stackItems.Sum(item => Math.Max(1, item.Quantity));
            var missingQuantity = Math.Max(0, expectedQuantity - returnedQuantity);
            var extraQuantity = Math.Max(0, returnedQuantity - expectedQuantity);
            var returnedKnownQuantity = Math.Min(expectedQuantity, returnedQuantity);

            if (parts.Length >= 5 && !string.IsNullOrWhiteSpace(parts[4]))
            {
                foreach (var stackItem in stackItems)
                    stackItem.Location = parts[4];
            }

            if (missingQuantity > 0)
                ProcessMissingReturnedItem(sourceItem, missingQuantity);

            if (extraQuantity > 0)
                ProcessExtraReturnedItem(sourceItem, extraQuantity, parts);

            var remainingReturned = returnedKnownQuantity;
            foreach (var stackItem in stackItems)
            {
                SetSelected(stackItem, false);
                var quantity = Math.Max(1, stackItem.Quantity);
                if (remainingReturned >= quantity)
                {
                    stackItem.Status = InventoryStatus.Beschikbaar;
                    remainingReturned -= quantity;
                    continue;
                }

                if (remainingReturned > 0)
                {
                    stackItem.Quantity = remainingReturned;
                    stackItem.Status = InventoryStatus.Beschikbaar;
                    remainingReturned = 0;
                    continue;
                }

                _allItems.Remove(stackItem);
            }
        }

        private void ProcessMissingReturnedItem(InventoryItem sourceItem, int missingQuantity)
        {
            var missingId = GetMissingItemId(sourceItem.Id);
            var missingItem = _allItems.FirstOrDefault(i => string.Equals(i.Id, missingId, StringComparison.OrdinalIgnoreCase))
                ?? new InventoryItem(sourceItem.Name, sourceItem.Code, InventoryStatus.Vermist,
                    sourceItem.Location, missingId, missingQuantity,
                    $"{missingQuantity} stuk(s) ontbreken bij retour.");

            missingItem.Quantity = missingQuantity;
            missingItem.Status = InventoryStatus.Vermist;
            if (string.IsNullOrWhiteSpace(missingItem.Description))
                missingItem.Description = $"{missingQuantity} stuk(s) ontbreken bij retour.";

            if (ShowReturnItemResolution(missingItem, isMissing: true, InventoryStatus.Vermist))
            {
                if (!_allItems.Contains(missingItem))
                    _allItems.Add(missingItem);
            }
        }

        private void ProcessExtraReturnedItem(InventoryItem sourceItem, int extraQuantity, string[] parts)
        {
            var extraId = GetExtraItemId(sourceItem.Id);
            var extraDescription = parts.Length >= 6 && !string.IsNullOrWhiteSpace(parts[5])
                ? parts[5]
                : $"{extraQuantity} stuk(s) teveel ingeleverd bij retour.";
            var extraItem = new InventoryItem(sourceItem.Name, sourceItem.Code, InventoryStatus.Beschikbaar,
                parts.Length >= 5 && !string.IsNullOrWhiteSpace(parts[4]) ? parts[4] : sourceItem.Location,
                extraId, extraQuantity, extraDescription);

            if (ShowReturnItemResolution(extraItem, isMissing: false, InventoryStatus.Beschikbaar))
                _allItems.Add(extraItem);
        }

        private void ProcessUnexpectedReturnedItem(string[] parts, int returnedQuantity)
        {
            var id = parts[0].Trim();
            var name = parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : "Onbekend item";
            var code = parts.Length >= 3 ? parts[2].Trim() : string.Empty;
            var location = parts.Length >= 5 && !string.IsNullOrWhiteSpace(parts[4]) ? parts[4].Trim() : "Onbekend";
            var description = parts.Length >= 6 && !string.IsNullOrWhiteSpace(parts[5])
                ? parts[5].Trim()
                : "Onverwacht item aangetroffen bij retour.";
            var extraItem = new InventoryItem(name, code, InventoryStatus.Beschikbaar, location, id, Math.Max(1, returnedQuantity), description);

            if (ShowReturnItemResolution(extraItem, isMissing: false, InventoryStatus.Beschikbaar))
                _allItems.Add(extraItem);
        }

        private bool ShowReturnItemResolution(InventoryItem item, bool isMissing, InventoryStatus defaultStatus)
        {
            var window = new ReturnItemResolutionWindow(item, isMissing, defaultStatus, GetAvailableStatuses()) { Owner = this };
            if (window.ShowDialog() != true || !window.ShouldSave)
                return false;

            item.Status = window.SelectedStatus;
            item.Description = window.Description;
            return true;
        }

        private System.Collections.Generic.IEnumerable<InventoryStatus> GetAvailableStatuses()
        {
            return _allItems.Select(i => i.Status)
                .Concat(new[]
                {
                    InventoryStatus.Beschikbaar,
                    InventoryStatus.InOpslag,
                    InventoryStatus.InGebruik,
                    InventoryStatus.Bruikleen,
                    InventoryStatus.Onderhoud,
                    InventoryStatus.Kapot,
                    InventoryStatus.Vermist
                })
                .Where(status => status is not null)
                .GroupBy(status => status.Name, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First());
        }

        private string GetMissingItemId(string originalId)
        {
            var baseId = $"{originalId}-VERMIST";
            var existingId = _allItems.FirstOrDefault(i => i.Id.StartsWith(baseId + "-", StringComparison.OrdinalIgnoreCase))?.Id;
            if (existingId is not null)
                return existingId;

            return GetUniqueDerivedItemId(baseId);
        }

        private string GetExtraItemId(string originalId)
        {
            var baseId = $"{originalId}-TEVEEL";
            return GetUniqueDerivedItemId(baseId);
        }

        private string GetUniqueDerivedItemId(string baseId)
        {
            var index = 1;
            var id = $"{baseId}-{index}";
            while (_allItems.Any(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase)))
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

            var detailsWindow = new CompletionDetailsWindow(_asBruikleen) { Owner = this };
            if (detailsWindow.ShowDialog() != true)
                return;

            var exportItems = BuildExportItems(_paklijstItems);
            if (_asBruikleen)
            {
                var pdfDialog = new SaveFileDialog
                {
                    Filter = "PDF-contract (*.pdf)|*.pdf|Alle bestanden (*.*)|*.*",
                    FileName = "bruikleen-contract.pdf",
                    Title = "Bruikleencontract downloaden"
                };
                if (pdfDialog.ShowDialog() != true)
                    return;
                PdfExporter.ExportList(pdfDialog.FileName, "Bruikleen", exportItems, detailsWindow.Details);

                var excelDialog = new SaveFileDialog
                {
                    Filter = "Excel-retourbestand (*.xlsx)|*.xlsx|Alle bestanden (*.*)|*.*",
                    FileName = "bruikleen-retour.xlsx",
                    Title = "Bruikleen retourbestand downloaden"
                };
                if (excelDialog.ShowDialog() != true)
                    return;
                WriteExcelWorkbook(excelDialog.FileName, exportItems, detailsWindow.Details, true);
            }
            else
            {
                var excelDialog = new SaveFileDialog
                {
                    Filter = "Excel-bestand (*.xlsx)|*.xlsx|Alle bestanden (*.*)|*.*",
                    FileName = "paklijst.xlsx",
                    Title = "Paklijst Excel-bestand downloaden"
                };
                if (excelDialog.ShowDialog() != true)
                    return;

                var pdfDialog = new SaveFileDialog
                {
                    Filter = "PDF-bestand (*.pdf)|*.pdf|Alle bestanden (*.*)|*.*",
                    FileName = Path.ChangeExtension(Path.GetFileName(excelDialog.FileName), ".pdf"),
                    InitialDirectory = Path.GetDirectoryName(excelDialog.FileName),
                    Title = "Paklijst PDF downloaden"
                };
                if (pdfDialog.ShowDialog() != true)
                    return;

                WriteExcelWorkbook(excelDialog.FileName, exportItems, detailsWindow.Details, false);
                PdfExporter.ExportList(pdfDialog.FileName, "Paklijst", exportItems, detailsWindow.Details);
            }

            var targetStatus = _asBruikleen ? InventoryStatus.Bruikleen : InventoryStatus.InGebruik;
            foreach (var item in _paklijstItems.ToList())
            {
                item.Status = targetStatus;
                SetSelected(item, false);
            }
            Completed = true;
            CompletedSummary = $"{(_asBruikleen ? "Bruikleen" : "Paklijst")} met {_paklijstItems.Count} item(s) voltooid.";
            RefreshLists();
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