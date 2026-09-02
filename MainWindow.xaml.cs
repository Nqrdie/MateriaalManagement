using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using System.IO;
using System.Text;

namespace MeteriaalManagement
{
    public enum InventoryStatus
    {
        Beschikbaar = 0,
        InOpslag = 1,
        InGebruik = 2,
        Bruikleen = 3,
        Onderhoud = 4,
        Kapot = 5,
        Vermist = 6,
        Overig1 = 7,
        Overig2 = 8,
        Overig3 = 9,
        Overig4 = 10,
        Overig5 = 11,
        Overig6 = 12,
        Overig7 = 13,
        Overig8 = 14,
        Overig9 = 15,
        Overig10 = 16
    }

    public partial class MainWindow : Window
    {
        // Known locations used for navigation and dropdowns
        public ObservableCollection<string> Locations { get; } = new()
        {
            "Kazerne Alpha",
            "X0.12",
            "X2.05 Kantoor P&I",
            "X2.13",
            "Container",
            "Oirschot",
            "Harskamp",
            "MSI laptops SN",
            "Stage Kantoren"
        };

        public ObservableCollection<InventoryItem> InventoryItems { get; } = new()
        {
            new InventoryItem("Kevlar Helm", "KL-2000", InventoryStatus.InOpslag, "Kazerne Alpha", "1001", 1, "Standaard kevlar helm"),
            new InventoryItem("Kevlar Helm", "KL-2000", InventoryStatus.Beschikbaar, "Kazerne Alpha", "1001", 1, "Standaard kevlar helm"),
            new InventoryItem("Kevlar Helm", "KL-2000", InventoryStatus.InGebruik, "Kazerne Alpha", "1002", 1, "In gebruik door instructeur"),
            new InventoryItem("Kevlar Helm", "KL-2000", InventoryStatus.Onderhoud, "Kazerne Alpha", "1003", 1, "Geeft kras aan"),
            new InventoryItem("Kevlar Helm", "KL-2000", InventoryStatus.Bruikleen, "Kazerne Alpha", "1004", 1, "Uitgeleend aan stagiair"),
            new InventoryItem("Kevlar Helm", "KL-2000", InventoryStatus.Vermist, "Kazerne Alpha", "1005", 1, "Vermist sinds 2025-11-01"),
            new InventoryItem("Kevlar Helm", "KL-2000", InventoryStatus.Kapot, "Kazerne Alpha", "1005", 1, "Beschoten met een .50"),
            new InventoryItem("Kevlar Helm", "KL-2000", InventoryStatus.Overig1, "Kazerne Alpha", "1005", 1, "Niemand weet wat hier mee is gebeurd"),
        };

        private ICollectionView? _inventoryView;
        private ItemsControl? _itemsControl;
        private string _searchText = string.Empty;
        private string? _locationFilter;

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;

            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object? sender, RoutedEventArgs e)
        {
            // Prepare a view for filtering/sorting
            _inventoryView = CollectionViewSource.GetDefaultView(InventoryItems);
            _inventoryView.Filter = InventoryFilter;

            // Find the ItemsControl that shows the cards
            _itemsControl = FindVisualChildren<ItemsControl>(this).FirstOrDefault(ic => ic.ItemsSource == InventoryItems)
                            ?? FindVisualChildren<ItemsControl>(this).FirstOrDefault();

            // Hook interaction handlers
            if (FindName("SearchBox") is TextBox searchBox)
            {
                searchBox.TextChanged += SearchBox_TextChanged;
            }

            // Attach click handlers to visible buttons (some are wired in XAML too)
            foreach (var button in FindVisualChildren<Button>(this))
            {
                // Avoid attaching multiple times
                button.Click -= GenericButton_Click;
                button.Click += GenericButton_Click;
            }

            // Attach a mouse-up handler on the items control to detect clicks on cards
            if (_itemsControl is not null)
            {
                _itemsControl.PreviewMouseLeftButtonUp -= ItemsControl_PreviewMouseLeftButtonUp;
                _itemsControl.PreviewMouseLeftButtonUp += ItemsControl_PreviewMouseLeftButtonUp;
            }
        }

        private void SearchBox_TextChanged(object? sender, TextChangedEventArgs e)
        {
            if (sender is TextBox tb)
            {
                _searchText = tb.Text.Trim();
                _inventoryView?.Refresh();
            }
        }

        private void GenericButton_Click(object? sender, RoutedEventArgs e)
        {
            if (sender is not Button btn)
                return;

            var text = ExtractButtonText(btn)?.Trim() ?? string.Empty;

            if (string.IsNullOrEmpty(text))
                return;

            if (text.Contains("Nieuw item", StringComparison.OrdinalIgnoreCase))
            {
                ShowAddItemWindow();
                return;
            }

            if (text.Contains("Paklijst aanmaken", StringComparison.OrdinalIgnoreCase))
            {
                ShowPaklijstWindow();
                return;
            }

            if (text.Contains("Paklijst indienen", StringComparison.OrdinalIgnoreCase))
            {
                ImportReturnedPaklijst();
                return;
            }

            if (text.Contains("Nieuwe Bruikleen", StringComparison.OrdinalIgnoreCase))
            {
                ShowPaklijstWindow(asBruikleen: true);
                return;
            }

            if (text.Contains("Bruikleen indienen", StringComparison.OrdinalIgnoreCase))
            {
                ImportReturnedPaklijst();
                return;
            }

            if (text == "▦")
            {
                SetItemsPanelToWrapPanel();
                return;
            }

            if (text == "☷")
            {
                SetItemsPanelToStackPanel();
                return;
            }

            // Treat other nav buttons as location filters; "Alle Locaties" clears
            if (text.Equals("Alle Locaties", StringComparison.OrdinalIgnoreCase))
            {
                _locationFilter = null;
                _inventoryView?.Refresh();
                return;
            }

            _locationFilter = text;
            _inventoryView?.Refresh();
        }

        private void ShowAddItemWindow()
        {
            // pass known locations so user chooses from dropdown
            var dlg = new AddEditItemWindow(Locations) { Owner = this };
            if (dlg.ShowDialog() == true && dlg.Result is InventoryItem newItem)
            {
                // Ensure unique id if empty
                var nextId = (InventoryItems.Select(i =>
                {
                    if (int.TryParse(i.Id, out var v)) return v;
                    return 0;
                }).DefaultIfEmpty(1000).Max() + 1).ToString();

                if (string.IsNullOrWhiteSpace(newItem.Id))
                    newItem.Id = nextId;

                InventoryItems.Insert(0, newItem);
                _inventoryView?.Refresh();
                MessageBox.Show($"Nieuw item toegevoegd: {newItem.Name} (ID: {newItem.Id})", "Item toegevoegd", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void SetItemsPanelToWrapPanel()
        {
            if (_itemsControl is null)
                return;

            var factory = new FrameworkElementFactory(typeof(WrapPanel));
            factory.SetValue(WrapPanel.OrientationProperty, Orientation.Horizontal);
            factory.SetValue(WrapPanel.ItemWidthProperty, double.NaN);
            var tpl = new ItemsPanelTemplate(factory);
            _itemsControl.ItemsPanel = tpl;
        }

        private void SetItemsPanelToStackPanel()
        {
            if (_itemsControl is null)
                return;

            var factory = new FrameworkElementFactory(typeof(StackPanel));
            factory.SetValue(StackPanel.OrientationProperty, Orientation.Vertical);
            var tpl = new ItemsPanelTemplate(factory);
            _itemsControl.ItemsPanel = tpl;
        }

        private void ItemsControl_PreviewMouseLeftButtonUp(object? sender, MouseButtonEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            var border = FindVisualParent<Border>(source);
            if (border is null)
                return;

            if (border.DataContext is InventoryItem item)
            {
                // Open item details window (editable + delete)
                var dlg = new ItemDetailsWindow(item, Locations) { Owner = this };
                dlg.ShowDialog();

                // If deleted, remove from collection
                if (dlg.IsDeleted)
                {
                    if (MessageBox.Show($"Verwijder item '{item.Name}' (ID: {item.Id}) permanent?", "Bevestig verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                    {
                        InventoryItems.Remove(item);
                    }
                }

                _inventoryView?.Refresh();
            }
        }

        private static string? ExtractButtonText(Button btn)
        {
            // Button.Content could be a string, a TextBlock, or a Panel containing TextBlocks.
            // Prefer the most meaningful text (longer text or containing letters/digits).
            if (btn.Content is string s)
                return s;

            if (btn.Content is TextBlock tb)
                return tb.Text;

            if (btn.Content is Panel panel)
            {
                TextBlock? fallback = null;
                foreach (var child in panel.Children)
                {
                    if (child is TextBlock t)
                    {
                        var txt = (t.Text ?? string.Empty).Trim();
                        if (string.IsNullOrEmpty(txt))
                            continue;

                        // Prefer text with letters/digits or length > 1 (avoid single-symbol labels like "＋")
                        if (txt.Length > 1 || txt.Any(char.IsLetterOrDigit))
                            return txt;

                        // keep first non-empty as fallback
                        if (fallback is null)
                            fallback = t;
                    }
                }

                if (fallback is not null)
                    return fallback.Text;
            }

            // If template content or other cases, attempt visual tree search and apply same selection heuristic
            var texts = FindVisualChildren<TextBlock>(btn).Select(t => (t.Text ?? string.Empty).Trim()).Where(x => !string.IsNullOrEmpty(x)).ToList();
            if (texts.Count == 0)
                return null;

            // prefer text containing letters/digits or longer
            var best = texts.FirstOrDefault(x => x.Length > 1 || x.Any(char.IsLetterOrDigit));
            return best ?? texts.First();
        }

        private bool InventoryFilter(object obj)
        {
            if (obj is not InventoryItem item)
                return true;

            if (!string.IsNullOrEmpty(_locationFilter) && !string.Equals(item.Location, _locationFilter, StringComparison.OrdinalIgnoreCase))
                return false;

            if (!string.IsNullOrEmpty(_searchText))
            {
                var q = _searchText;
                return (item.Name?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                       || (item.Code?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                       || (item.Location?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                       || (item.Id?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                       || (item.Description?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
            }

            return true;
        }

        private void ComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_inventoryView is null)
                return;

            _inventoryView.SortDescriptions.Clear();

            if (sender is ComboBox cb)
            {
                var idx = cb.SelectedIndex;
                switch (idx)
                {
                    case 0:
                        _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Name), ListSortDirection.Ascending));
                        break;
                    case 1:
                        _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Location), ListSortDirection.Ascending));
                        break;
                    case 2:
                        _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Status), ListSortDirection.Ascending));
                        break;
                    default:
                        break;
                }

                _inventoryView.Refresh();
            }
        }

        private void ShowPaklijstWindow(bool asBruikleen = false)
        {
            var dlg = new PaklijstWindow(InventoryItems, asBruikleen) { Owner = this };
            dlg.ShowDialog();
            _inventoryView?.Refresh();
        }

        private void ImportReturnedPaklijst()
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
                    var item = InventoryItems.FirstOrDefault(i => i.Id == id);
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

                _inventoryView?.Refresh();
                MessageBox.Show("Paklijst ingelezen en items bijgewerkt.", "Import voltooid", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                MessageBox.Show($"Fout bij importeren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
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

        #region Visual tree helpers

        private static IEnumerable<T> FindVisualChildren<T>(DependencyObject? depObj) where T : DependencyObject
        {
            if (depObj is null)
                yield break;

            var queue = new Queue<DependencyObject>();
            queue.Enqueue(depObj);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                var count = VisualTreeHelper.GetChildrenCount(current);
                for (var i = 0; i < count; i++)
                {
                    var child = VisualTreeHelper.GetChild(current, i);
                    if (child is T t)
                        yield return t;

                    queue.Enqueue(child);
                }
            }
        }

        private static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
        {
            var current = child;
            while (current != null)
            {
                if (current is T t)
                    return t;
                current = VisualTreeHelper.GetParent(current);
            }

            return null;
        }

        #endregion
    }

    public sealed class InventoryItem : INotifyPropertyChanged
    {
        private string _name;
        private string _code;
        private InventoryStatus _status;
        private string _location;
        private string _id;
        private int _quantity;
        private string _description;

        public string Name { get => _name; set { if (_name != value) { _name = value; RaisePropertyChanged(nameof(Name)); } } }
        public string Code { get => _code; set { if (_code != value) { _code = value; RaisePropertyChanged(nameof(Code)); } } }
        public InventoryStatus Status { get => _status; set { if (_status != value) { _status = value; RaisePropertyChanged(nameof(Status)); RaisePropertyChanged(nameof(StatusText)); } } }

        public string StatusText => Status switch
        {
            InventoryStatus.InOpslag => "In opslag",
            InventoryStatus.Beschikbaar => "Beschikbaar",
            InventoryStatus.InGebruik => "In gebruik",
            InventoryStatus.Onderhoud => "Onderhoud",
            InventoryStatus.Bruikleen => "Bruikleen",
            InventoryStatus.Vermist => "Vermist",
            InventoryStatus.Kapot => "Kapot",
            InventoryStatus.Overig1 => "Overig",
            InventoryStatus.Overig2 => "Overig",
            InventoryStatus.Overig3 => "Overig",
            InventoryStatus.Overig4 => "Overig",
            InventoryStatus.Overig5 => "Overig",
            InventoryStatus.Overig6 => "Overig",
            InventoryStatus.Overig7 => "Overig",
            InventoryStatus.Overig8 => "Overig",
            InventoryStatus.Overig9 => "Overig",
            InventoryStatus.Overig10 => "Overig",
            _ => "Onbekend"
        };

        public string Location { get => _location; set { if (_location != value) { _location = value; RaisePropertyChanged(nameof(Location)); } } }
        public string Id { get => _id; set { if (_id != value) { _id = value; RaisePropertyChanged(nameof(Id)); } } }
        public int Quantity { get => _quantity; set { if (_quantity != value) { _quantity = value; RaisePropertyChanged(nameof(Quantity)); } } }
        public string Description { get => _description; set { if (_description != value) { _description = value; RaisePropertyChanged(nameof(Description)); } } }

        // Simple icon indicator based on first letter of Name or Code
        public string Icon => !string.IsNullOrWhiteSpace(Name) ? Name.Substring(0, 1).ToUpperInvariant() : (!string.IsNullOrWhiteSpace(Code) ? Code.Substring(0, 1).ToUpperInvariant() : "•");

        public InventoryItem(
            string name,
            string code,
            InventoryStatus status,
            string location,
            string id,
            int quantity,
            string description = "")
        {
            _name = name;
            _code = code;
            _status = status;
            _location = location;
            _id = id;
            _quantity = quantity;
            _description = description;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void RaisePropertyChanged(string prop) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }
}