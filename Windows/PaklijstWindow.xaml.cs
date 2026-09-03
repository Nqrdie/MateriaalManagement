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

            // Clear any previous UI-only flags
            foreach (var i in _allItems)
                i.InPaklijst = false;

            RefreshLists();

            AvailableList.ItemsSource = _availableItems;
            PaklijstList.ItemsSource = _paklijstItems;

            _availableView = CollectionViewSource.GetDefaultView(_availableItems);
            if (_availableView is not null)
                _availableView.Filter = AvailableFilter;

            Closed -= PaklijstWindow_Closed;
            Closed += PaklijstWindow_Closed;

            if (_asBruikleen)
                Title = "Nieuwe bruikleen";
        }

        private void PaklijstWindow_Closed(object? sender, EventArgs e)
        {
            foreach (var it in _paklijstItems.ToList())
                it.InPaklijst = false;
            _paklijstItems.Clear();
            RefreshLists();
        }

        private bool AvailableFilter(object obj)
        {
            if (obj is not InventoryItem it) return false;

            if (it.Status != InventoryStatus.Beschikbaar && !it.InPaklijst)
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

            foreach (var it in _allItems)
            {
                if (it.Status == InventoryStatus.Beschikbaar && !it.InPaklijst)
                    _availableItems.Add(it);

                if (it.InPaklijst)
                    _paklijstItems.Add(it);
            }

            _availableView?.Refresh();
        }

        private void AddToPaklijst(InventoryItem sel)
        {
            if (sel is null) return;
            sel.InPaklijst = true;
            if (!_paklijstItems.Contains(sel))
                _paklijstItems.Add(sel);
            _availableItems.Remove(sel);
            _availableView?.Refresh();
        }

        private void RemoveFromPaklijst(InventoryItem sel)
        {
            if (sel is null) return;
            sel.InPaklijst = false;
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
            foreach (var it in items) it.InPaklijst = false;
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
                sb.AppendLine("Id,Name,Code,Status,Quantity,Location,Description");
                foreach (var it in _paklijstItems.ToList())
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

                    if (_asBruikleen)
                    {
                        // Exporting as bruikleen -> set status to Bruikleen
                        it.Status = InventoryStatus.Bruikleen;
                    }
                    else
                    {
                        // Exporting a normal paklijst -> mark items as In gebruik so they won't be available for next paklijst
                        it.Status = InventoryStatus.InGebruik;
                    }

                    // clear temporary selection flag
                    it.InPaklijst = false;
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