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
using System.Text.Json;
using System;
using System.Collections.Specialized;

namespace MeteriaalManagement
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        public ObservableCollection<InventoryStatus> Statuses { get; } = new()
        {
            InventoryStatus.InOpslag,
            InventoryStatus.Beschikbaar,
            InventoryStatus.InGebruik,
            InventoryStatus.Bruikleen,
            InventoryStatus.Onderhoud,
            InventoryStatus.Kapot,
            InventoryStatus.Vermist
        };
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
        };

        private ICollectionView? _inventoryView;
        private ItemsControl? _itemsControl;
        private string _searchText = string.Empty;
        private string? _locationFilter;

        private readonly string _localFolder;
        private readonly string _localJsonFile;

        // Statistics backing fields
        private int _totalCount;
        private int _inUseCount;
        private int _availableCount;
        private int _maintenanceCount;

        public int TotalCount { get => _totalCount; private set { if (_totalCount != value) { _totalCount = value; RaisePropertyChanged(nameof(TotalCount)); } } }
        public int InUseCount { get => _inUseCount; private set { if (_inUseCount != value) { _inUseCount = value; RaisePropertyChanged(nameof(InUseCount)); } } }
        public int AvailableCount { get => _availableCount; private set { if (_availableCount != value) { _availableCount = value; RaisePropertyChanged(nameof(AvailableCount)); } } }
        public int MaintenanceCount { get => _maintenanceCount; private set { if (_maintenanceCount != value) { _maintenanceCount = value; RaisePropertyChanged(nameof(MaintenanceCount)); } } }

        public MainWindow()
        {
            _localFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MateriaalManagement");
            _localJsonFile = Path.Combine(_localFolder, "Volledige_spullendatalijst.json");

            InitializeComponent();
            DataContext = this;

            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object? sender, RoutedEventArgs e)
        {
            // Prepare a view for filtering/sorting
            _inventoryView = CollectionViewSource.GetDefaultView(InventoryItems);
            _inventoryView.Filter = InventoryFilter;

            // Subscribe to collection / item changes so we persist locally
            InventoryItems.CollectionChanged -= InventoryItems_CollectionChanged;
            InventoryItems.CollectionChanged += InventoryItems_CollectionChanged;
            foreach (var it in InventoryItems)
                SubscribeToItemChanges(it);

            // Load local JSON if present
            LoadInventoryFromLocalJson();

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

            UpdateStatistics();
            // Keep initial location button highlight consistent (XAML had Alle Locaties highlighted by default)
            RefreshLocationButtonHighlights();
        }

        private void InventoryItems_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            // Subscribe to new items' PropertyChanged so we persist on changes
            if (e.NewItems != null)
            {
                foreach (InventoryItem it in e.NewItems)
                    SubscribeToItemChanges(it);
            }

            // Optionally unsubscribe removed items
            if (e.OldItems != null)
            {
                foreach (InventoryItem it in e.OldItems)
                    it.PropertyChanged -= Item_PropertyChanged;
            }

            SaveInventoryToLocalJson();
            UpdateStatistics();
        }

        private void SubscribeToItemChanges(InventoryItem item)
        {
            item.PropertyChanged -= Item_PropertyChanged;
            item.PropertyChanged += Item_PropertyChanged;
        }

        private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            // Persist whenever an item property changes
            SaveInventoryToLocalJson();
            UpdateStatistics();
        }

        private void UpdateStatistics()
        {
            TotalCount = InventoryItems.Count;
            InUseCount = InventoryItems.Count(i => i.Status == InventoryStatus.InGebruik);
            AvailableCount = InventoryItems.Count(i => i.Status == InventoryStatus.Beschikbaar);
            MaintenanceCount = InventoryItems.Count(i => i.Status == InventoryStatus.Onderhoud);
        }

        private void RefreshLocationButtonHighlights()
        {
            // Highlight the button that matches current _locationFilter; if null, highlight "Alle Locaties" button.
            foreach (var btn in FindVisualChildren<Button>(this))
            {
                var txt = ExtractButtonText(btn)?.Trim() ?? string.Empty;
                var primaryBrush = TryFindResource("PrimaryBrush") as Brush;
                if (string.IsNullOrEmpty(txt)) continue;

                bool isSelected;
                if (string.IsNullOrEmpty(_locationFilter))
                    isSelected = txt.Equals("Alle Locaties", StringComparison.OrdinalIgnoreCase);
                else
                    isSelected = txt.Equals(_locationFilter, StringComparison.OrdinalIgnoreCase);

                btn.Background = isSelected ? (primaryBrush ?? Brushes.Transparent) : Brushes.Transparent;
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

            var txtLower = text.ToLowerInvariant();

            // Primary actions
            if (txtLower.Contains("nieuw item"))
            {
                ShowAddItemWindow();
                return;
            }

            // Header buttons: allow exact short labels ("Paklijst", "Bruikleen") as well as longer ones
            if (txtLower == "paklijst" || txtLower.Contains("paklijst aanmaken"))
            {
                ShowPaklijstWindow();
                return;
            }

            if (txtLower.Contains("paklijst indienen"))
            {
                ImportReturnedPaklijst();
                return;
            }

            if (txtLower == "bruikleen" || txtLower.Contains("nieuwe bruikleen"))
            {
                ShowPaklijstWindow(asBruikleen: true);
                return;
            }

            if (txtLower.Contains("bruikleen indienen"))
            {
                ImportReturnedPaklijst();
                return;
            }

            if (txtLower.Contains("volledige spullendatalijst downloaden") || txtLower.Contains("volledige_spullendatalijst"))
            {
                ExportInventoryJsonToFile();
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
                RefreshLocationButtonHighlights();
                return;
            }

            _locationFilter = text;
            _inventoryView?.Refresh();
            RefreshLocationButtonHighlights();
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

                // Persist immediately
                SaveInventoryToLocalJson();
                UpdateStatistics();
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
                var dlg = new ItemDetailsWindow(item, Locations, Statuses) { Owner = this };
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

                // Persist after possible delete / edit
                SaveInventoryToLocalJson();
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
                        _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.StatusSortKey), ListSortDirection.Ascending));
                        break;
                    default:
                        break;
                }

                _inventoryView.Refresh();
            }
        }

        private void ManageStatuses_Click(object sender, RoutedEventArgs e)
        {
            var window = new StatusManagerWindow(Statuses) { Owner = this };
            window.ShowDialog();
            _inventoryView?.Refresh();

            // Persist in case a status name/id changed (rare)
            SaveInventoryToLocalJson();
        }

        private void ShowPaklijstWindow(bool asBruikleen = false)
        {
            var dlg = new PaklijstWindow(InventoryItems, asBruikleen) { Owner = this };
            dlg.ShowDialog();
            _inventoryView?.Refresh();

            // Persist any status changes made in paklijst window
            SaveInventoryToLocalJson();
            UpdateStatistics();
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
                SaveInventoryToLocalJson();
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

        #region Local JSON persistence

        private void EnsureLocalFolder()
        {
            try
            {
                if (!Directory.Exists(_localFolder))
                    Directory.CreateDirectory(_localFolder);
            }
            catch
            {
                // ignore failures for now; export will still be available via SaveFileDialog
            }
        }

        private void SaveInventoryToLocalJson()
        {
            try
            {
                EnsureLocalFolder();
                var dto = InventoryItems.Select(i => new InventoryItemDto
                {
                    Name = i.Name,
                    Code = i.Code,
                    StatusName = i.Status?.Name ?? string.Empty,
                    Location = i.Location,
                    Id = i.Id,
                    Quantity = i.Quantity,
                    Description = i.Description
                }).ToList();

                var opts = new JsonSerializerOptions { WriteIndented = true };
                var txt = JsonSerializer.Serialize(dto, opts);
                File.WriteAllText(_localJsonFile, txt, Encoding.UTF8);
            }
            catch
            {
                // swallow IO errors silently; user can still export manually
            }
        }

        private void LoadInventoryFromLocalJson()
        {
            try
            {
                if (!File.Exists(_localJsonFile)) return;

                var txt = File.ReadAllText(_localJsonFile, Encoding.UTF8);
                var dto = JsonSerializer.Deserialize<List<InventoryItemDto>>(txt);
                if (dto is null) return;

                InventoryItems.Clear();
                foreach (var d in dto)
                {
                    // find matching status by name
                    var status = Statuses.FirstOrDefault(s => s.Name == d.StatusName) ?? InventoryStatus.Beschikbaar;
                    var item = new InventoryItem(d.Name, d.Code, status, string.IsNullOrWhiteSpace(d.Location) ? "Onbekend" : d.Location, d.Id ?? string.Empty, d.Quantity, d.Description ?? string.Empty);
                    InventoryItems.Add(item);
                    SubscribeToItemChanges(item);
                }

                _inventoryView?.Refresh();
            }
            catch
            {
                // ignore errors but don't crash UI
            }
        }

        private void ExportInventoryJsonToFile()
        {
            var sfd = new SaveFileDialog
            {
                Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
                FileName = "Volledige_spullendatalijst.json",
                Title = "Volledige spullendatalijst downloaden"
            };

            if (sfd.ShowDialog() != true)
                return;

            try
            {
                var dto = InventoryItems.Select(i => new InventoryItemDto
                {
                    Name = i.Name,
                    Code = i.Code,
                    StatusName = i.Status?.Name ?? string.Empty,
                    Location = i.Location,
                    Id = i.Id,
                    Quantity = i.Quantity,
                    Description = i.Description
                }).ToList();

                var opts = new JsonSerializerOptions { WriteIndented = true };
                var txt = JsonSerializer.Serialize(dto, opts);
                File.WriteAllText(sfd.FileName, txt, Encoding.UTF8);
                MessageBox.Show("JSON export opgeslagen.", "Export voltooid", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                MessageBox.Show($"Fout bij exporteren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private sealed class InventoryItemDto
        {
            public string? Name { get; set; }
            public string? Code { get; set; }
            public string? StatusName { get; set; }
            public string? Location { get; set; }
            public string? Id { get; set; }
            public int Quantity { get; set; }
            public string? Description { get; set; }
        }

        #endregion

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

        public event PropertyChangedEventHandler? PropertyChanged;

        private void RaisePropertyChanged(string prop)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
        }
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
        private bool _inPaklijst;

        public string Name { get => _name; set { if (_name != value) { _name = value; RaisePropertyChanged(nameof(Name)); } } }
        public string Code { get => _code; set { if (_code != value) { _code = value; RaisePropertyChanged(nameof(Code)); } } }
        public InventoryStatus Status { get => _status; set { if (_status != value) { _status = value; RaisePropertyChanged(nameof(Status)); RaisePropertyChanged(nameof(StatusText)); RaisePropertyChanged(nameof(StatusSortKey)); } } }
        public int StatusSortKey => Status?.Id ?? int.MaxValue;

        public string StatusText => Status?.Name ?? "Onbekend";

        public string Location { get => _location; set { if (_location != value) { _location = value; RaisePropertyChanged(nameof(Location)); } } }
        public string Id { get => _id; set { if (_id != value) { _id = value; RaisePropertyChanged(nameof(Id)); } } }
        public int Quantity { get => _quantity; set { if (_quantity != value) { _quantity = value; RaisePropertyChanged(nameof(Quantity)); } } }
        public string Description { get => _description; set { if (_description != value) { _description = value; RaisePropertyChanged(nameof(Description)); } } }

        // New: whether this item is currently selected for a paklijst/bruikleen in UI
        public bool InPaklijst { get => _inPaklijst; set { if (_inPaklijst != value) { _inPaklijst = value; RaisePropertyChanged(nameof(InPaklijst)); } } }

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
            _inPaklijst = false;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void RaisePropertyChanged(string prop) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }
}