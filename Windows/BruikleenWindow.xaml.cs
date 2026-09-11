using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Data;
using Microsoft.Win32;
using System.Linq;

namespace MeteriaalManagement
{
    public partial class BruikleenWindow : Window
    {
        private ObservableCollection<InventoryItem> _items;
        private ICollectionView _availableView;
        private string _searchText = string.Empty;

        private readonly HashSet<string> _paklijstIds = new();
        private readonly IEnumerable<string> _locations;
        private readonly IEnumerable<InventoryStatus> _statuses;

        public BruikleenWindow(ObservableCollection<InventoryItem> items, IEnumerable<string> locations, IEnumerable<InventoryStatus> statuses)
        {
            InitializeComponent();
            _items = items;
            _locations = locations;
            _statuses = statuses;

            foreach (var i in _items)
                i.InPaklijst = false;
            _paklijstIds.Clear();

            _availableView = new ListCollectionView(_items);
            _availableView.Filter = FilterPredicate;

            ItemsList.ItemsSource = _availableView;
            Title = "Nieuwe bruikleen";

            ItemsList.MouseDoubleClick -= ItemsList_MouseDoubleClick;
            ItemsList.MouseDoubleClick += ItemsList_MouseDoubleClick;

            Closed -= BruikleenWindow_Closed;
            Closed += BruikleenWindow_Closed;
        }

        private void BruikleenWindow_Closed(object? sender, EventArgs e)
        {
            foreach (var id in _paklijstIds.ToList())
            {
                var it = _items.FirstOrDefault(x => x.Id == id);
                if (it is not null)
                    it.InPaklijst = false;
            }
            _paklijstIds.Clear();
        }

        private bool FilterPredicate(object obj)
        {
            if (obj is not InventoryItem it) return false;

            var matchesSearch = string.IsNullOrEmpty(_searchText)
                                || (it.Name?.Contains(_searchText, System.StringComparison.OrdinalIgnoreCase) ?? false)
                                || (it.Code?.Contains(_searchText, System.StringComparison.OrdinalIgnoreCase) ?? false)
                                || (it.Location?.Contains(_searchText, System.StringComparison.OrdinalIgnoreCase) ?? false)
                                || (it.Id?.Contains(_searchText, System.StringComparison.OrdinalIgnoreCase) ?? false)
                                || (it.Description?.Contains(_searchText, System.StringComparison.OrdinalIgnoreCase) ?? false);

            var isAvailableOrInSession = string.Equals(it.Status?.Name, InventoryStatus.Beschikbaar.Name, System.StringComparison.OrdinalIgnoreCase)
                                         || (!string.IsNullOrEmpty(it.Id) && _paklijstIds.Contains(it.Id));

            return matchesSearch && isAvailableOrInSession;
        }

        private void SearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (sender is System.Windows.Controls.TextBox tb)
            {
                _searchText = tb.Text?.Trim() ?? string.Empty;
                _availableView.Refresh();
            }
        }

        private void ExportCsv_Click(object sender, RoutedEventArgs e)
        {
            var pakItems = _items.Where(i => _paklijstIds.Contains(i.Id)).ToList();
            if (pakItems.Count == 0)
            {
                MessageBox.Show("Er zijn geen items in de bruikleen. Voeg eerst items toe (dubbelklik of vink aan).", "Geen items", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                FileName = "bruikleen.csv",
                Title = "Opslaan als CSV"
            };

            if (sfd.ShowDialog() != true)
                return;

            var sb = new StringBuilder();
            sb.AppendLine("Id,Name,Code,Description,Status,Location,Quantity");
            foreach (var it in pakItems)
            {
                string Escape(string v) => v?.Replace("\"", "\"\"") ?? "";
                sb.AppendLine($"\"{Escape(it.Id)}\",\"{Escape(it.Name)}\",\"{Escape(it.Code)}\",\"{Escape(it.Description)}\",\"{Escape(it.StatusText)}\",\"{Escape(it.Location)}\",\"{it.Quantity}\"");
            }

            File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);

            // Mark exported items as Bruikleen and clear temporary selection
            foreach (var it in pakItems)
            {
                it.Status = InventoryStatus.Bruikleen;
                it.InPaklijst = false;
                _paklijstIds.Remove(it.Id);
            }

            _availableView.Refresh();

            MessageBox.Show("Bruikleen is opgeslagen als CSV.", "Export voltooid", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ImportReturnCsv_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                Title = "Open returned bruikleen (CSV)"
            };

            if (ofd.ShowDialog() != true)
                return;

            try
            {
                var lines = File.ReadAllLines(ofd.FileName, Encoding.UTF8);
                foreach (var line in lines.Skip(1))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var parts = ParseCsvLine(line);
                    if (parts.Length < 1) continue;
                    var id = parts[0];
                    var item = _items.FirstOrDefault(i => i.Id == id);
                    if (item is not null)
                    {
                        // returned -> available again and removed from any session membership
                        item.Status = InventoryStatus.Beschikbaar;
                        if (_paklijstIds.Remove(item.Id))
                            item.InPaklijst = false;

                        if (parts.Length >= 6)
                        {
                            var loc = parts[5];
                            if (!string.IsNullOrWhiteSpace(loc))
                                item.Location = loc;
                        }
                    }
                }

                MessageBox.Show("Bruikleen ingelezen en items bijgewerkt.", "Import voltooid", MessageBoxButton.OK, MessageBoxImage.Information);
                _availableView.Refresh();
            }
            catch (System.Exception ex)
            {
                MessageBox.Show($"Fout bij importeren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Replaced PDF export with a simple text export to avoid adding external PDF libraries
        private void ExportBruikleenPdf_Click(object sender, RoutedEventArgs e)
        {
            var items = _items.Where(i => _paklijstIds.Contains(i.Id)).ToList();
            if (items.Count == 0)
            {
                MessageBox.Show("Selecteer eerst items voor de bruikleen.", "Geen items", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
                FileName = "Bruikleen_overeenkomst.txt",
                Title = "Opslaan als tekstbestand"
            };

            if (sfd.ShowDialog() != true)
                return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Bruikleen overeenkomst");
                sb.AppendLine("----------------------");
                sb.AppendLine();
                foreach (var it in items)
                {
                    sb.AppendLine($"{it.Id} - {it.Name} ({it.Code}) - {it.Quantity} stuks - Locatie: {it.Location}");
                }
                sb.AppendLine();
                sb.AppendLine($"Datum bruikleen: {System.DateTime.Now:yyyy-MM-dd}");

                File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);

                // Mark exported items as Bruikleen and clear temporary selection
                foreach (var it in items)
                {
                    it.Status = InventoryStatus.Bruikleen;
                    it.InPaklijst = false;
                    _paklijstIds.Remove(it.Id);
                }

                _availableView.Refresh();

                MessageBox.Show("Bruikleen overeenkomst opgeslagen (tekstbestand).", "Gereed", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                MessageBox.Show($"Fout bij opslaan: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AddToPaklijst_Click(object sender, RoutedEventArgs e)
        {
            var selected = ItemsList.SelectedItems.Cast<InventoryItem>().ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Selecteer eerst items om toe te voegen (klik of gebruik Ctrl/Shift).", "Geen selectie", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            foreach (var it in selected)
            {
                if (!_paklijstIds.Contains(it.Id))
                {
                    _paklijstIds.Add(it.Id);
                    it.InPaklijst = true;
                    // Do NOT change status here — only mark for the paklijst/bruikleen session
                }
            }

            _availableView.Refresh();
        }

        private void RemoveFromPaklijst_Click(object sender, RoutedEventArgs e)
        {
            var selected = ItemsList.SelectedItems.Cast<InventoryItem>().ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Selecteer eerst items om te verwijderen uit de bruikleen.", "Geen selectie", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            foreach (var it in selected)
            {
                _paklijstIds.Remove(it.Id);
                it.InPaklijst = false;
                // Do NOT change status here; removal is only from the temporary paklijst
            }

            _availableView.Refresh();
        }

        private void EditSelected_Click(object sender, RoutedEventArgs e)
        {
            var sel = ItemsList.SelectedItems.Cast<InventoryItem>().FirstOrDefault();
            if (sel is null)
            {
                MessageBox.Show("Selecteer een item om te bewerken.", "Geen selectie", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new ItemDetailsWindow(sel, _locations, _statuses) { Owner = this.Owner ?? this };
            dlg.ShowDialog();

            if (dlg.IsDeleted)
            {
                if (MessageBox.Show($"Verwijder item '{sel.Name}' (ID: {sel.Id}) permanent?", "Bevestig verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    _items.Remove(sel);
                    _paklijstIds.Remove(sel.Id);
                }
            }

            _availableView.Refresh();
        }

        private void ReturnSelected_Click(object sender, RoutedEventArgs e)
        {
            var selected = ItemsList.SelectedItems.Cast<InventoryItem>().ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Selecteer eerst items om te retourneren.", "Geen selectie", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            foreach (var it in selected)
            {
                it.Status = InventoryStatus.Beschikbaar;
                it.InPaklijst = false;
                _paklijstIds.Remove(it.Id);
            }

            _availableView.Refresh();
        }

        private void ReturnAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var id in _paklijstIds.ToList())
            {
                var it = _items.FirstOrDefault(i => i.Id == id);
                if (it is not null)
                {
                    it.Status = InventoryStatus.Beschikbaar;
                    it.InPaklijst = false;
                }
            }
            _paklijstIds.Clear();
            _availableView.Refresh();
        }

        private void PaklijstCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.CheckBox cb && cb.DataContext is InventoryItem it)
            {
                if (!_paklijstIds.Contains(it.Id))
                    _paklijstIds.Add(it.Id);
                it.InPaklijst = true;
                // Do NOT set status here
                _availableView.Refresh();
            }
        }

        private void PaklijstCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.CheckBox cb && cb.DataContext is InventoryItem it)
            {
                if (_paklijstIds.Remove(it.Id))
                    it.InPaklijst = false;
                // Do NOT set status here
                _availableView.Refresh();
            }
        }

        private void ItemsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ItemsList.SelectedItem is InventoryItem item)
            {
                if (_paklijstIds.Contains(item.Id))
                {
                    _paklijstIds.Remove(item.Id);
                    item.InPaklijst = false;
                    // keep status unchanged
                }
                else
                {
                    _paklijstIds.Add(item.Id);
                    item.InPaklijst = true;
                    // keep status unchanged
                }
                _availableView.Refresh();
            }
        }

        private static string[] ParseCsvLine(string line)
        {
            var result = new List<string>();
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

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}