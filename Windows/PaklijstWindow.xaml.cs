using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MeteriaalManagement
{
    public partial class PaklijstWindow : Window
    {
        private readonly ObservableCollection<InventoryItem> _allItems;
        private readonly bool _asBruikleen;

        private readonly ObservableCollection<InventoryItem> _availableItems = new();
        private readonly ObservableCollection<InventoryItem> _paklijstItems = new();

        public PaklijstWindow(ObservableCollection<InventoryItem> allItems, bool asBruikleen = false)
        {
            InitializeComponent();
            _allItems = allItems ?? throw new ArgumentNullException(nameof(allItems));
            _asBruikleen = asBruikleen;

            // Fill lists using the same InventoryItem instances for live updates
            RefreshLists();

            AvailableList.ItemsSource = _availableItems;
            PaklijstList.ItemsSource = _paklijstItems;
        }

        private void RefreshLists()
        {
            _availableItems.Clear();
            _paklijstItems.Clear();

            foreach (var it in _allItems)
            {
                // Available = Beschikbaar and not already marked in paklijst
                if (it.Status == InventoryStatus.Beschikbaar && !it.InPaklijst)
                    _availableItems.Add(it);

                if (it.InPaklijst)
                    _paklijstItems.Add(it);
            }
        }

        private void AddSelectedToPaklijst()
        {
            var sel = AvailableList.SelectedItem as InventoryItem;
            if (sel is null)
                return;

            sel.InPaklijst = true;
            // add to paklijst view
            if (!_paklijstItems.Contains(sel))
                _paklijstItems.Add(sel);
            _availableItems.Remove(sel);
        }

        private void RemoveSelectedFromPaklijst()
        {
            var sel = PaklijstList.SelectedItem as InventoryItem;
            if (sel is null)
                return;

            sel.InPaklijst = false;
            if (!_availableItems.Contains(sel) && sel.Status == InventoryStatus.Beschikbaar)
                _availableItems.Add(sel);
            _paklijstItems.Remove(sel);
        }

        private void AddButton_Click(object sender, RoutedEventArgs e) => AddSelectedToPaklijst();

        private void RemoveButton_Click(object sender, RoutedEventArgs e) => RemoveSelectedFromPaklijst();

        private void AvailableList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => AddSelectedToPaklijst();

        private void PaklijstList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => RemoveSelectedFromPaklijst();

        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            // Clear selected items in paklijst (unmark them)
            var items = _paklijstItems.ToList();
            foreach (var it in items)
            {
                it.InPaklijst = false;
            }
            RefreshLists();
        }

        private void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            if (_paklijstItems.Count == 0)
            {
                MessageBox.Show("Er zijn geen items in de paklijst om te downloaden.", "Leeg", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                FileName = _asBruikleen ? "bruikleen.csv" : "paklijst.csv",
                Title = _asBruikleen ? "Bruikleen downloaden" : "Paklijst downloaden"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                var sb = new StringBuilder();
                // Header: Id,Name,Code,Status,Quantity,Location,Description
                sb.AppendLine("Id,Name,Code,Status,Quantity,Location,Description");
                foreach (var it in _paklijstItems)
                {
                    var fields = new[]
                    {
                        EscapeCsv(it.Id),
                        EscapeCsv(it.Name),
                        EscapeCsv(it.Code),
                        EscapeCsv(it.StatusText),
                        EscapeCsv(it.Quantity.ToString()),
                        EscapeCsv(it.Location),
                        EscapeCsv(it.Description)
                    };
                    sb.AppendLine(string.Join(",", fields));

                    // If exporting as bruikleen, set their status to Bruikleen now
                    if (_asBruikleen)
                        it.Status = InventoryStatus.Bruikleen;
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                MessageBox.Show("CSV opgeslagen.", "Gereed", MessageBoxButton.OK, MessageBoxImage.Information);
                RefreshLists();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fout bij exporteren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string EscapeCsv(string? s)
        {
            if (s is null) return "";
            if (s.Contains('"')) s = s.Replace("\"", "\"\"");
            if (s.Contains(',') || s.Contains('"') || s.Contains('\n')) return $"\"{s}\"";
            return s;
        }

        private void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            // allow user to import a returned paklijst (CSV) and mark items Beschikbaar
            var ofd = new OpenFileDialog
            {
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                Title = "Open returned paklijst (CSV)"
            };

            if (ofd.ShowDialog() != true) return;

            try
            {
                var lines = File.ReadAllLines(ofd.FileName, Encoding.UTF8);
                foreach (var line in lines.Skip(1))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var parts = ParseCsvLine(line);
                    if (parts.Length < 1) continue;
                    var id = parts[0];
                    var item = _allItems.FirstOrDefault(i => i.Id == id);
                    if (item is not null)
                    {
                        item.Status = InventoryStatus.Beschikbaar;
                        item.InPaklijst = false;
                        if (parts.Length >= 6)
                        {
                            var loc = parts[5];
                            if (!string.IsNullOrWhiteSpace(loc))
                                item.Location = loc;
                        }
                    }
                }

                RefreshLists();
                MessageBox.Show("Paklijst ingelezen en items bijgewerkt.", "Import voltooid", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fout bij importeren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // CSV parser copied to match MainWindow Import expectations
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
                else if (c == ',' && !inQuotes)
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

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}