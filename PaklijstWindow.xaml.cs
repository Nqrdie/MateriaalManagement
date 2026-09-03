using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using Microsoft.Win32;
using System.IO;
using System.Text;
using System.Windows.Input;
using System.ComponentModel;
using System.Windows.Data;

namespace MeteriaalManagement
{
    public partial class PaklijstWindow : Window
    {
        private ObservableCollection<InventoryItem> _items;
        private ICollectionView _availableView;
        private bool _asBruikleen;

        public PaklijstWindow(ObservableCollection<InventoryItem> items, bool asBruikleen = false)
        {
            InitializeComponent();
            _items = items;
            _asBruikleen = asBruikleen;

            // Show only available items in the selectable list
            _availableView = CollectionViewSource.GetDefaultView(_items);
            _availableView.Filter = obj => (obj as InventoryItem)?.Status == InventoryStatus.Beschikbaar;

            ItemsList.ItemsSource = _availableView;
            Title = asBruikleen ? "Nieuwe bruikleen / paklijst" : "Paklijst";

            // Allow double-click to add/select an item
            ItemsList.MouseDoubleClick -= ItemsList_MouseDoubleClick;
            ItemsList.MouseDoubleClick += ItemsList_MouseDoubleClick;
        }

        private void ExportCsv_Click(object sender, RoutedEventArgs e)
        {
            var selected = ItemsList.SelectedItems.Cast<InventoryItem>().ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Selecteer eerst items in de lijst (use Ctrl/Shift).", "Geen selectie", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                FileName = "paklijst.csv",
                Title = "Opslaan als CSV"
            };

            if (sfd.ShowDialog() != true)
                return;

            var sb = new StringBuilder();
            sb.AppendLine("Id,Name,Code,Description,Status,Location,Quantity");
            foreach (var it in selected)
            {
                string Escape(string v) => v?.Replace("\"", "\"\"") ?? "";
                sb.AppendLine($"\"{Escape(it.Id)}\",\"{Escape(it.Name)}\",\"{Escape(it.Code)}\",\"{Escape(it.Description)}\",\"{Escape(it.StatusText)}\",\"{Escape(it.Location)}\",\"{it.Quantity}\"");
            }

            File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
            MessageBox.Show("Paklijst is opgeslagen.", "Export voltooid", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MarkAsTaken_Click(object sender, RoutedEventArgs e)
        {
            var selected = ItemsList.SelectedItems.Cast<InventoryItem>().ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Selecteer eerst items die genomen zijn.", "Geen selectie", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            foreach (var it in selected)
            {
                it.Status = _asBruikleen ? InventoryStatus.Bruikleen : InventoryStatus.InGebruik;
            }

            MessageBox.Show("Status van geselecteerde items bijgewerkt.", "Klaar", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ImportReturnCsv_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                Title = "Open returned paklijst (CSV)"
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
                        item.Status = InventoryStatus.Beschikbaar;
                        if (parts.Length >= 6)
                        {
                            var loc = parts[5];
                            if (!string.IsNullOrWhiteSpace(loc))
                                item.Location = loc;
                        }
                    }
                }

                MessageBox.Show("Ingelezen en items bijgewerkt.", "Import voltooid", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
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
                if (c == '"' )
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

        private void ItemsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ItemsList.SelectedItem is InventoryItem item)
            {
                // Ensure item is selected (adds to SelectedItems if single click selection mode)
                if (!ItemsList.SelectedItems.Contains(item))
                {
                    ItemsList.SelectedItems.Add(item);
                }
            }
        }
    }
}