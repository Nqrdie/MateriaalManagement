using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using System.IO;
using System.Text;
using System.Text.Json;
using System;
using System.Collections.Specialized;
using ClosedXML.Excel;
using MateriaalManagement.Windows;

namespace MeteriaalManagement
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        public ObservableCollection<InventoryStatus> Statuses { get; } = new()
        {
            InventoryStatus.Beschikbaar,
            InventoryStatus.InOpslag,
            InventoryStatus.InGebruik,
            InventoryStatus.Bruikleen,
            InventoryStatus.Onderhoud,
            InventoryStatus.Kapot,
            InventoryStatus.Vermist
        };
        // Known locations used for navigation and dropdowns
        public ObservableCollection<string> Locations { get; } = new()
        {
            "X0.12",
            "X2.05 Kantoor P&I",
            "X2.13",
            "Container",
            "K11",
            "Oirschot",
            "Harskamp",
            "MSI laptops SN",
            "Stage Kantoren"
        };

        public ObservableCollection<InventoryItem> InventoryItems { get; } = new()
        {
        };
        public ObservableCollection<InventoryContainer> Containers { get; } = new();

        private ICollectionView? _inventoryView;
        private ItemsControl? _itemsControl;
        private string _searchText = string.Empty;
        private string? _locationFilter;
        private string? _activeContainerId;
        private string? _activeStackKey;
        private string? _containerReturnStackKey;
        private string? _containerReturnStackTitle;
        private int _sortIndex = 0;
        private bool _showOnlyContainers;
        private bool _stacksEnabled = false;
        private bool _isHomeScreen = true;
        private bool _isLogsScreen;
        private string _inventoryTitle = "Start";
        private string _selectedLogUser = "Alle gebruikers";
        private readonly ObservableCollection<ChangeLogEntry> _changeLogs = new();
        public ObservableCollection<string> LogUsers { get; } = new();
        public ObservableCollection<ChangeLogEntry> VisibleLogs { get; } = new();

        private readonly string _localFolder;
        private string _localJsonFile;
        private string _locationsJsonFile;
        private string _logsJsonFile;
        private UserAccount? _currentAccount;
        private bool _isLoadingAccountData;

        // Statistics backing fields
        private int _totalCount;
        private int _inUseCount;
        private int _availableCount;
        private int _maintenanceCount;

        public int TotalCount { get => _totalCount; private set { if (_totalCount != value) { _totalCount = value; RaisePropertyChanged(nameof(TotalCount)); } } }
        public int InUseCount { get => _inUseCount; private set { if (_inUseCount != value) { _inUseCount = value; RaisePropertyChanged(nameof(InUseCount)); } } }
        public int AvailableCount { get => _availableCount; private set { if (_availableCount != value) { _availableCount = value; RaisePropertyChanged(nameof(AvailableCount)); } } }
        public int MaintenanceCount { get => _maintenanceCount; private set { if (_maintenanceCount != value) { _maintenanceCount = value; RaisePropertyChanged(nameof(MaintenanceCount)); } } }
        public string InventoryTitle { get => _inventoryTitle; private set { if (_inventoryTitle != value) { _inventoryTitle = value; RaisePropertyChanged(nameof(InventoryTitle)); } } }
        public bool IsInsideContainer => !string.IsNullOrWhiteSpace(_activeContainerId) || !string.IsNullOrWhiteSpace(_activeStackKey);
        public bool IsInsideActiveContainer => !string.IsNullOrWhiteSpace(_activeContainerId);
        public bool IsHomeScreen { get => _isHomeScreen; private set { if (_isHomeScreen != value) { _isHomeScreen = value; RaisePropertyChanged(nameof(IsHomeScreen)); RaisePropertyChanged(nameof(IsInventoryVisible)); RaisePropertyChanged(nameof(IsMainChromeHidden)); } } }
        public bool IsLogsScreen { get => _isLogsScreen; private set { if (_isLogsScreen != value) { _isLogsScreen = value; RaisePropertyChanged(nameof(IsLogsScreen)); RaisePropertyChanged(nameof(IsInventoryVisible)); RaisePropertyChanged(nameof(IsMainChromeHidden)); } } }
        public bool IsMainChromeHidden => IsHomeScreen || IsLogsScreen;
        public bool IsInventoryVisible => !IsHomeScreen && !IsLogsScreen;
        public string SelectedLogUser { get => _selectedLogUser; set { if (_selectedLogUser != value) { _selectedLogUser = value; RaisePropertyChanged(nameof(SelectedLogUser)); RefreshVisibleLogs(); } } }
        public string CurrentAccountName => _currentAccount?.Username ?? "Niet ingelogd";
        public string CurrentAccountRole => _currentAccount?.RoleText ?? string.Empty;
        public bool CurrentAccountIsAdmin => _currentAccount?.IsAdmin == true;
        public bool CurrentAccountIsMainAdmin => CurrentAccountIsAdmin && _currentAccount?.Username.Equals(AccountService.AdminUsername, StringComparison.OrdinalIgnoreCase) == true;

        public MainWindow()
        {
            _localFolder = AccountService.LocalFolder;
            _localJsonFile = Path.Combine(_localFolder, "Volledige_spullendatalijst.json");
            _locationsJsonFile = Path.Combine(_localFolder, "locaties.json");
            _logsJsonFile = Path.Combine(_localFolder, "wijzigingslogboek.json");

            InitializeComponent();
            DataContext = this;

            // Ensure the main initialization runs on Loaded; the password dialog is shown first inside MainWindow_Loaded
            Loaded += MainWindow_Loaded;
        }


        private bool ShowLogin(string? prefillUsername = null)
        {
            AccountService.EnsureDefaultAdmin();
            var pw = new Password(prefillUsername) { Owner = this, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            if (pw.ShowDialog() != true || pw.AuthenticatedAccount is null)
                return false;

            _currentAccount = pw.AuthenticatedAccount;
            _localJsonFile = AccountService.GetInventoryFile(_currentAccount.Username);
            _locationsJsonFile = AccountService.GetLocationsFile(_currentAccount.Username);
            _logsJsonFile = AccountService.GetLogsFile(_currentAccount.Username);
            RaisePropertyChanged(nameof(CurrentAccountName));
            RaisePropertyChanged(nameof(CurrentAccountRole));
            RaisePropertyChanged(nameof(CurrentAccountIsAdmin));
            RaisePropertyChanged(nameof(CurrentAccountIsMainAdmin));
            return true;
        }

        private void MigrateLegacyDataForAdmin()
        {
            if (_currentAccount is null || !_currentAccount.Username.Equals(AccountService.AdminUsername, StringComparison.OrdinalIgnoreCase))
                return;

            var legacyInventory = Path.Combine(_localFolder, "Volledige_spullendatalijst.json");
            var legacyLocations = Path.Combine(_localFolder, "locaties.json");
            if (!File.Exists(_localJsonFile) && File.Exists(legacyInventory))
                File.Copy(legacyInventory, _localJsonFile, overwrite: false);
            if (!File.Exists(_locationsJsonFile) && File.Exists(legacyLocations))
                File.Copy(legacyLocations, _locationsJsonFile, overwrite: false);
        }

        private void ReloadForCurrentAccount()
        {
            _isLoadingAccountData = true;
            try
            {
                InventoryItems.Clear();
                Locations.Clear();
                Locations.Add("X0.12");
                Locations.Add("X2.05 Kantoor P&I");
                Locations.Add("X2.13");
                Locations.Add("Container");
                Locations.Add("K11");
                Locations.Add("Oirschot");
                Locations.Add("Harskamp");
                Locations.Add("MSI laptops SN");
                Locations.Add("Stage Kantoren");
                LoadLocationsFromLocalJson();
                LoadInventoryFromLocalJson();
            LoadLogsFromLocalJson();
            }
            finally
            {
                _isLoadingAccountData = false;
            }
            ShowHomeScreen();
            UpdateStatistics();
        }

        public void ExportFullInventory()
        {
            var dialog = new SaveFileDialog
            {
                Filter = "MateriaalManagement inventaris (*.json)|*.json|Alle bestanden (*.*)|*.*",
                FileName = "volledig-inventaris.json",
                Title = "Volledige inventaris exporteren"
            };

            if (dialog.ShowDialog() != true)
                return;

            var transfer = new InventoryTransferDto
            {
                Locations = Locations.ToList(),
                Statuses = Statuses.Select(s => new InventoryStatusTransferDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    ColorHex = s.ColorHex,
                    IsUsableForLists = s.IsUsableForLists
                }).ToList(),
                Items = InventoryItems.Select(i => new InventoryItemDto
                {
                    Name = i.Name,
                    Code = i.Code,
                    StatusName = i.Status?.Name ?? string.Empty,
                    Location = i.Location,
                    Id = i.Id,
                    Quantity = 1,
                    ContainerId = i.ContainerId,
                    GroupId = i.GroupId,
                    Description = i.Description,
                    IsContainer = i.IsContainer
                }).ToList()
            };

            try
            {
                ObfuscatedJsonStore.WriteJson(dialog.FileName,
                    JsonSerializer.Serialize(transfer, new JsonSerializerOptions { WriteIndented = true }));
                // Export voltooid.
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fout bij exporteren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void ImportFullInventory()
        {
            var dialog = new OpenFileDialog
            {
                Filter = "MateriaalManagement inventaris (*.json)|*.json|Alle bestanden (*.*)|*.*",
                Title = "Volledig inventaris importeren"
            };

            if (dialog.ShowDialog() != true)
                return;

            if (!Confirm("Volledige inventaris importeren en huidige data aanpassen?", "Bevestig import"))
                return;

            try
            {
                var transfer = JsonSerializer.Deserialize<InventoryTransferDto>(
                    ObfuscatedJsonStore.ReadJson(dialog.FileName));
                if (transfer is null)
                    throw new InvalidDataException("Het inventarisbestand bevat geen gegevens.");

                Locations.Clear();
                foreach (var location in transfer.Locations.Where(l => !string.IsNullOrWhiteSpace(l)).Distinct())
                    Locations.Add(location);

                if (transfer.Statuses.Count > 0)
                {
                    Statuses.Clear();
                    foreach (var status in transfer.Statuses)
                        Statuses.Add(new InventoryStatus(status.Id, status.Name ?? "Onbekend", status.ColorHex ?? "Gray", status.IsUsableForLists));
                }

                InventoryItems.Clear();
                foreach (var item in transfer.Items)
                {
                    var status = Statuses.FirstOrDefault(s => s.Name == item.StatusName) ?? InventoryStatus.Beschikbaar;
                    var inventoryItem = new InventoryItem(item.Name ?? string.Empty, item.Code ?? string.Empty,
                        status, item.Location ?? "Onbekend", item.Id ?? string.Empty, 1,
                        item.Description ?? string.Empty) { ContainerId = item.ContainerId, GroupId = item.GroupId, IsContainer = item.IsContainer };
                    InventoryItems.Add(inventoryItem);
                    SubscribeToItemChanges(inventoryItem);
                }

                RefreshInventoryView();
                UpdateStatistics();
                AppendLog("Import", $"Volledige inventaris geïmporteerd uit {Path.GetFileName(dialog.FileName)}");
                SaveInventoryToLocalJson();
                SaveLocationsToLocalJson();
                // Import voltooid.
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fout bij importeren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void ClearFullInventory(Window owner)
        {
            if (!CurrentAccountIsAdmin || !_currentAccount!.Username.Equals(AccountService.AdminUsername, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Alleen het hoofdaccount admin mag de inventaris verwijderen.", "Niet toegestaan", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var itemCount = InventoryItems.Count;
            if (itemCount == 0)
            {
                MessageBox.Show("De inventaris is al leeg.", "Geen items", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirmation = new ClearInventoryConfirmationWindow(itemCount) { Owner = owner };
            if (confirmation.ShowDialog() != true)
                return;

            var authenticatedAccount = AccountService.Authenticate(AccountService.AdminUsername, confirmation.EnteredPassword);
            if (authenticatedAccount?.IsAdmin != true)
            {
                MessageBox.Show("Het adminwachtwoord is onjuist. Er zijn geen items verwijderd.", "Onjuist wachtwoord", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            InventoryItems.Clear();
            AppendLog("Inventaris gewist", $"Alle {itemCount} items uit de inventaris verwijderd.");
        }

        private void MainWindow_Loaded(object? sender, RoutedEventArgs e)
        {
            // Show password dialog first. If user cancels or fails, close main window and skip initialization.
            if (!ShowLogin())
            {
                Close();
                return;
            }

            // Prepare a view for filtering/sorting
            _inventoryView = CollectionViewSource.GetDefaultView(InventoryItems);
            _inventoryView.Filter = InventoryFilter;
            ApplyInventoryGrouping();
            ApplyInventorySort();

            // Subscribe to collection / item changes so we persist locally
            InventoryItems.CollectionChanged -= InventoryItems_CollectionChanged;
            InventoryItems.CollectionChanged += InventoryItems_CollectionChanged;
            Locations.CollectionChanged -= Locations_CollectionChanged;
            Locations.CollectionChanged += Locations_CollectionChanged;
            foreach (var it in InventoryItems)
                SubscribeToItemChanges(it);

            // Load local JSON if present
            LoadLocationsFromLocalJson();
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

            RefreshInventoryView();
            if (!_isLoadingAccountData)
                SaveInventoryToLocalJson();
            UpdateStatistics();
        }

        private void Locations_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (!_isLoadingAccountData)
                SaveLocationsToLocalJson();
        }

        private void SubscribeToItemChanges(InventoryItem item)
        {
            item.PropertyChanged -= Item_PropertyChanged;
            item.PropertyChanged += Item_PropertyChanged;
        }

        private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            // Persist whenever an item property changes
            RefreshInventoryView();
            if (!_isLoadingAccountData)
                SaveInventoryToLocalJson();
            UpdateStatistics();
        }

        private void UpdateStatistics()
        {
            var scopedItems = InventoryItems.Where(IsInCurrentStatisticsScope).ToList();
            TotalCount = scopedItems.Count;
            InUseCount = scopedItems.Count(i => string.Equals(i.Status?.Name, InventoryStatus.InGebruik.Name, StringComparison.OrdinalIgnoreCase));
            AvailableCount = scopedItems.Count(i => string.Equals(i.Status?.Name, InventoryStatus.Beschikbaar.Name, StringComparison.OrdinalIgnoreCase));
            MaintenanceCount = scopedItems.Count(i => string.Equals(i.Status?.Name, InventoryStatus.Onderhoud.Name, StringComparison.OrdinalIgnoreCase));
        }

        private bool IsInCurrentStatisticsScope(InventoryItem item)
        {
            if (IsHomeScreen) return false;
            if (!string.IsNullOrWhiteSpace(_activeContainerId))
                return string.Equals(item.ContainerId, _activeContainerId, StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(_activeStackKey))
                return string.Equals(item.GroupKey, _activeStackKey, StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(_locationFilter))
                return string.Equals(item.Location, _locationFilter, StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(item.ContainerId);
            return string.IsNullOrWhiteSpace(item.ContainerId);
        }

        private void RefreshLocationButtonHighlights()
        {
            // Highlight only sidebar navigation buttons. Header/action buttons keep their own primary background.
            var navStyle = TryFindResource("NavItemStyle") as Style;
            foreach (var btn in FindVisualChildren<Button>(this))
            {
                if (navStyle is not null && !ReferenceEquals(btn.Style, navStyle))
                    continue;

                var txt = ExtractButtonText(btn)?.Trim() ?? string.Empty;
                var primaryBrush = TryFindResource("PrimaryBrush") as Brush;
                if (string.IsNullOrEmpty(txt)) continue;

                bool isSelected;
                if (IsLogsScreen)
                    isSelected = txt.Equals("Logs", StringComparison.OrdinalIgnoreCase);
                else if (IsHomeScreen)
                    isSelected = txt.Equals("Home", StringComparison.OrdinalIgnoreCase);
                else if (string.IsNullOrEmpty(_locationFilter))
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
                RefreshInventoryView();
            }
        }

        private void ShowOnlyContainersToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton toggle)
            {
                _showOnlyContainers = toggle.IsChecked == true;
                RefreshInventoryView();
            }
        }

        private void StacksEnabledToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton toggle)
            {
                _stacksEnabled = toggle.IsChecked == true;
                if (!_stacksEnabled && !string.IsNullOrWhiteSpace(_activeStackKey))
                {
                    _activeStackKey = null;
                    _containerReturnStackKey = null;
                    _containerReturnStackTitle = null;
                    InventoryTitle = string.IsNullOrWhiteSpace(_locationFilter) ? "Alle items" : _locationFilter;
                    RaisePropertyChanged(nameof(IsInsideContainer));
            RaisePropertyChanged(nameof(IsInsideActiveContainer));
                    RefreshLocationButtonHighlights();
                }

                ApplyInventoryGrouping();
                RefreshInventoryView();
            }
        }


        private void ApplyInventoryGrouping()
        {
            if (_inventoryView is null)
                return;

            _inventoryView.GroupDescriptions.Clear();
            if (_stacksEnabled && string.IsNullOrWhiteSpace(_activeStackKey))
                _inventoryView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(InventoryItem.GroupKey)));
        }

        private void ApplyInventorySort()
        {
            if (_inventoryView is null)
                return;

            _inventoryView.SortDescriptions.Clear();
            switch (_sortIndex)
            {
                case 1:
                    _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Location), ListSortDirection.Ascending));
                    _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Name), ListSortDirection.Ascending));
                    _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Code), ListSortDirection.Ascending));
                    break;
                case 2:
                    _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.StatusSortKey), ListSortDirection.Ascending));
                    _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Name), ListSortDirection.Ascending));
                    _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Code), ListSortDirection.Ascending));
                    break;
                default:
                    _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Name), ListSortDirection.Ascending));
                    _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Code), ListSortDirection.Ascending));
                    _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Location), ListSortDirection.Ascending));
                    break;
            }
            _inventoryView.SortDescriptions.Add(new SortDescription(nameof(InventoryItem.Id), ListSortDirection.Ascending));
        }

        private void RefreshInventoryView()
        {
            ApplyInventorySort();
            _inventoryView?.Refresh();
        }

        private void ResetInventoryScope()
        {
            IsHomeScreen = false;
            IsLogsScreen = false;
            _locationFilter = null;
            _activeContainerId = null;
            _activeStackKey = null;
            _containerReturnStackKey = null;
            _containerReturnStackTitle = null;
            InventoryTitle = "Alle items";
            ApplyInventoryGrouping();
            RaisePropertyChanged(nameof(IsInsideContainer));
            RaisePropertyChanged(nameof(IsInsideActiveContainer));
            RefreshInventoryView();
            UpdateStatistics();
            RefreshLocationButtonHighlights();
        }

        private void ShowHomeScreen()
        {
            IsLogsScreen = false;
            IsHomeScreen = true;
            _locationFilter = null;
            _activeContainerId = null;
            _activeStackKey = null;
            _containerReturnStackKey = null;
            _containerReturnStackTitle = null;
            InventoryTitle = "Start";
            ApplyInventoryGrouping();
            RaisePropertyChanged(nameof(IsInsideContainer));
            RaisePropertyChanged(nameof(IsInsideActiveContainer));
            RefreshInventoryView();
            UpdateStatistics();
            RefreshLocationButtonHighlights();
        }

        private void OpenStack(System.Windows.Data.CollectionViewGroup group)
        {
            if (group.ItemCount <= 1 || group.Items.Count == 0)
                return;

            if (group.Items[0] is not InventoryItem first)
                return;

            _activeStackKey = group.Name?.ToString();
            _activeContainerId = null;
            _locationFilter = null;
            InventoryTitle = $"Stack: {first.Name} ({group.ItemCount} stuks)";
            ApplyInventoryGrouping();
            RaisePropertyChanged(nameof(IsInsideContainer));
            RaisePropertyChanged(nameof(IsInsideActiveContainer));
            RefreshInventoryView();
            RefreshLocationButtonHighlights();
        }

        private void StackHeader_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: System.Windows.Data.CollectionViewGroup group })
            {
                OpenStack(group);
                e.Handled = true;
            }
        }

        private void GenericButton_Click(object? sender, RoutedEventArgs e)
        {
            if (sender is not Button btn)
                return;

            if (btn.Tag is InventoryItem || btn.Name == "AccountButton" || btn.Name == "AddItemsToContainerButton")
                return;

            var text = ExtractButtonText(btn)?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(text))
                return;

            var txtLower = text.ToLowerInvariant();

            if (txtLower.Contains("terug"))
                return;

            if (txtLower == "home" || txtLower == "start")
            {
                ShowHomeScreen();
                return;
            }

            if (txtLower.Contains("logboek") || txtLower.Contains("logs"))
            {
                ShowLogViewer();
                return;
            }

            // Primary actions
            if (txtLower.Contains("nieuw item"))
            {
                ShowAddItemWindow();
                return;
            }

            if (txtLower.Contains("nieuwe kist") || txtLower.Contains("kist aanmaken"))
            {
                ShowAddContainerWindow();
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
                ImportReturnedPaklijst(isBruikleen: true);
                return;
            }

            if (txtLower == "statussen beheren")
                return;

            if (txtLower == "locaties beheren")
                return;

            if (txtLower.Contains("volledig inventaris"))
            {
                var window = new InventoryTransferWindow(this) { Owner = this };
                window.ShowDialog();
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
                ResetInventoryScope();
                return;
            }

            IsLogsScreen = false;
            IsHomeScreen = false;
            _locationFilter = text;
            _activeContainerId = null;
            _activeStackKey = null;
            InventoryTitle = text;
            ApplyInventoryGrouping();
            RaisePropertyChanged(nameof(IsInsideContainer));
            RaisePropertyChanged(nameof(IsInsideActiveContainer));
            RefreshInventoryView();
            UpdateStatistics();
            RefreshLocationButtonHighlights();
        }

        private void ShowAddItemWindow()
        {
            var keepHome = IsHomeScreen;
            // pass known locations so user chooses from dropdown
            var dlg = new AddEditItemWindow(Locations) { Owner = this };
            if (dlg.ShowDialog() == true && dlg.Results.Count > 0)
            {
                var nextNumber = InventoryItems.Select(i => int.TryParse(i.Id, out var value) ? value : 0).DefaultIfEmpty(1000).Max() + 1;
                foreach (var newItem in dlg.Results)
                {
                    if (string.IsNullOrWhiteSpace(newItem.Id))
                        newItem.Id = newItem.IsContainer ? $"KIST-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}" : (nextNumber++).ToString();
                    newItem.ContainerId = null;
                    InventoryItems.Insert(0, newItem);
                    AppendLog("Toegevoegd", $"Item '{newItem.Name}' (ID: {newItem.Id}) toegevoegd");
                }
                IsHomeScreen = keepHome;
                IsLogsScreen = false;
                RefreshInventoryView();
                // Persist immediately
                SaveInventoryToLocalJson();
                UpdateStatistics();
            }
        }


        private void ShowAddContainerWindow()
        {
            var keepHome = IsHomeScreen;
            var dlg = new AddEditItemWindow(Locations, asContainer: true) { Owner = this };
            if (dlg.ShowDialog() == true && dlg.Results.Count > 0)
            {
                foreach (var container in dlg.Results)
                {
                    if (string.IsNullOrWhiteSpace(container.Id))
                        container.Id = $"KIST-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
                    container.IsContainer = true;
                    container.Status = InventoryStatus.Beschikbaar;
                    InventoryItems.Insert(0, container);
                    AppendLog("Toegevoegd", $"Kist '{container.Name}' (ID: {container.Id}) aangemaakt");
                }
                IsHomeScreen = keepHome;
                IsLogsScreen = false;
                RefreshInventoryView();
                SaveInventoryToLocalJson();
                UpdateStatistics();
            }
        }

        private void OpenContainer(InventoryItem container)
        {
            if (!string.IsNullOrWhiteSpace(_activeStackKey))
            {
                _containerReturnStackKey = _activeStackKey;
                _containerReturnStackTitle = InventoryTitle;
            }
            else
            {
                _containerReturnStackKey = null;
                _containerReturnStackTitle = null;
            }

            IsLogsScreen = false;
            IsHomeScreen = false;
            _activeContainerId = container.Id;
            _activeStackKey = null;
            _locationFilter = null;
            _searchText = string.Empty;
            if (FindName("SearchBox") is TextBox searchBox) searchBox.Text = string.Empty;
            InventoryTitle = $"Kist: {container.Name}";
            ApplyInventoryGrouping();
            RaisePropertyChanged(nameof(IsInsideContainer));
            RaisePropertyChanged(nameof(IsInsideActiveContainer));
            RefreshInventoryView();
            RefreshLocationButtonHighlights();
        }


        private void AddItemsToActiveContainer_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_activeContainerId))
                return;
            var container = InventoryItems.FirstOrDefault(i => string.Equals(i.Id, _activeContainerId, StringComparison.OrdinalIgnoreCase));
            if (container is not null)
                AddExistingItemsToContainer(container);
        }

        private void BackToAllItems_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_activeContainerId) && !string.IsNullOrWhiteSpace(_containerReturnStackKey))
            {
                _activeContainerId = null;
                _activeStackKey = _containerReturnStackKey;
                InventoryTitle = string.IsNullOrWhiteSpace(_containerReturnStackTitle) ? "Stack" : _containerReturnStackTitle;
                _containerReturnStackKey = null;
                _containerReturnStackTitle = null;
                ApplyInventoryGrouping();
                RaisePropertyChanged(nameof(IsInsideContainer));
            RaisePropertyChanged(nameof(IsInsideActiveContainer));
                RefreshInventoryView();
                RefreshLocationButtonHighlights();
                return;
            }

            ResetInventoryScope();
        }

        private void DuplicateItem(InventoryItem source)
        {
            var nextNumber = InventoryItems.Select(i => int.TryParse(i.Id, out var value) ? value : 0).DefaultIfEmpty(1000).Max() + 1;
            var copyName = GetNextCopyName(source.Name);
            var copy = new InventoryItem(copyName, source.Code, InventoryStatus.Beschikbaar, source.Location, source.IsContainer ? $"KIST-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}" : nextNumber.ToString(), 1, source.Description)
            {
                ContainerId = source.ContainerId,
                GroupId = null,
                IsContainer = source.IsContainer
            };
            InventoryItems.Insert(0, copy);
            var copiedContents = source.IsContainer
                ? DuplicateContainerContents(source, copy, ref nextNumber, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), new HashSet<InventoryItem> { source })
                : 0;
            AppendLog("Gekopieerd", $"'{source.Name}' (ID: {source.Id}) gekopieerd naar '{copy.Name}' (ID: {copy.Id}) met {copiedContents} item(s) in de kist");
            RefreshInventoryView();
            SaveInventoryToLocalJson();
            UpdateStatistics();
        }

        private int DuplicateContainerContents(
            InventoryItem sourceContainer,
            InventoryItem copiedContainer,
            ref int nextNumber,
            Dictionary<string, string> groupIdMap,
            HashSet<InventoryItem> visitedItems)
        {
            var copiedCount = 0;
            var children = InventoryItems
                .Where(child => string.Equals(child.ContainerId, sourceContainer.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var child in children)
            {
                if (!visitedItems.Add(child))
                    continue;

                string? groupId = null;
                if (!string.IsNullOrWhiteSpace(child.GroupId))
                {
                    if (!groupIdMap.TryGetValue(child.GroupId, out groupId))
                    {
                        groupId = "G-" + Guid.NewGuid().ToString("N");
                        groupIdMap[child.GroupId] = groupId;
                    }
                }

                var childId = child.IsContainer
                    ? $"KIST-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}"
                    : (nextNumber++).ToString();
                var childCopy = new InventoryItem(child.Name, child.Code, child.Status, copiedContainer.Location, childId, 1, child.Description)
                {
                    ContainerId = copiedContainer.Id,
                    GroupId = groupId,
                    IsContainer = child.IsContainer
                };
                InventoryItems.Add(childCopy);
                copiedCount++;

                if (child.IsContainer)
                    copiedCount += DuplicateContainerContents(child, childCopy, ref nextNumber, groupIdMap, visitedItems);
            }

            return copiedCount;
        }

        private string GetNextCopyName(string originalName)
        {
            var baseName = System.Text.RegularExpressions.Regex.Replace(originalName, @"\s\(\d+\)$", string.Empty).Trim();
            if (!InventoryItems.Any(i => string.Equals(i.Name, baseName, StringComparison.OrdinalIgnoreCase)))
                return baseName;

            var index = 1;
            string candidate;
            do
            {
                candidate = $"{baseName} ({index++})";
            } while (InventoryItems.Any(i => string.Equals(i.Name, candidate, StringComparison.OrdinalIgnoreCase)));
            return candidate;
        }

        private void DuplicateItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: InventoryItem item } && Confirm($"'{item.Name}' kopiëren?", "Bevestig kopiëren"))
                DuplicateItem(item);
        }


        private ContextMenu CreateThemedContextMenu()
        {
            var surface = TryFindResource("SurfaceBrush") as Brush ?? Brushes.Black;
            var hover = TryFindResource("SurfaceHoverBrush") as Brush ?? surface;
            var text = TryFindResource("TextBrush") as Brush ?? Brushes.White;
            var border = TryFindResource("BorderBrushCustom") as Brush ?? Brushes.Orange;

            var menu = new ContextMenu
            {
                Background = surface,
                Foreground = text,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(0)
            };

            var itemStyle = new Style(typeof(MenuItem));
            itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, text));
            itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, surface));
            itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(14, 9, 14, 9)));
            itemStyle.Setters.Add(new Setter(Control.MinWidthProperty, 220.0));
            itemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));

            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "MenuItemBorder";
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            presenterFactory.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            presenterFactory.SetValue(System.Windows.Documents.TextElement.ForegroundProperty, text);
            presenterFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(presenterFactory);

            var template = new ControlTemplate(typeof(MenuItem)) { VisualTree = borderFactory };
            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Control.BackgroundProperty, hover, "MenuItemBorder"));
            template.Triggers.Add(hoverTrigger);
            itemStyle.Setters.Add(new Setter(Control.TemplateProperty, template));
            menu.Resources.Add(typeof(MenuItem), itemStyle);

            var separatorStyle = new Style(typeof(Separator));
            separatorStyle.Setters.Add(new Setter(Control.BackgroundProperty, border));
            separatorStyle.Setters.Add(new Setter(FrameworkElement.HeightProperty, 1.0));
            separatorStyle.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(8, 4, 8, 4)));
            menu.Resources.Add(typeof(Separator), separatorStyle);

            return menu;
        }

        private void CardAddButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: InventoryItem item } button)
                return;
            var isContainer = item.IsContainer;
            var menu = CreateThemedContextMenu();
            if (isContainer)
            {
                var edit = new MenuItem { Header = "Kist bewerken" };
                edit.Click += (_, _) => OpenItemDetails(item);
                menu.Items.Add(edit);
                var addItems = new MenuItem { Header = "Items toevoegen aan deze kist" };
                addItems.Click += (_, _) => AddExistingItemsToContainer(item);
                menu.Items.Add(addItems);
                menu.Items.Add(new Separator());
            }
            if (!isContainer && !string.IsNullOrWhiteSpace(item.ContainerId))
            {
                var removeFromContainer = new MenuItem { Header = "Uit kist halen" };
                removeFromContainer.Click += (_, _) => RemoveItemFromContainer(item);
                menu.Items.Add(removeFromContainer);
                menu.Items.Add(new Separator());
            }
            var pak = new MenuItem { Header = isContainer ? "Kist toevoegen aan paklijst" : "Toevoegen aan paklijst" };
            pak.Click += (_, _) => { if (CanSelectItem(item)) { item.InPaklijst = true; item.InBruikleen = false; } };
            var bruik = new MenuItem { Header = isContainer ? "Kist toevoegen aan bruikleen" : "Toevoegen aan bruikleen" };
            bruik.Click += (_, _) => { if (CanSelectItem(item)) { item.InBruikleen = true; item.InPaklijst = false; } };
            menu.Items.Add(pak);
            menu.Items.Add(bruik);
            button.ContextMenu = menu;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void RemoveItemFromContainer(InventoryItem item)
        {
            if (string.IsNullOrWhiteSpace(item.ContainerId))
                return;

            var container = InventoryItems.FirstOrDefault(i => string.Equals(i.Id, item.ContainerId, StringComparison.OrdinalIgnoreCase));
            var containerName = container?.Name ?? "onbekende kist";
            if (!Confirm($"'{item.Name}' uit kist '{containerName}' halen? Het item wordt niet verwijderd en blijft op dezelfde locatie staan.", "Bevestig uit kist halen"))
                return;

            var oldContainerId = item.ContainerId;
            item.ContainerId = null;
            if (container is not null && string.IsNullOrWhiteSpace(item.Location))
                item.Location = container.Location;

            AppendLog("Uit kist gehaald", $"{DescribeItem(item)} uit kist '{containerName}' (ID: {oldContainerId}) gehaald");
            RefreshInventoryView();
            SaveInventoryToLocalJson();
            UpdateStatistics();
        }

        private bool CanSelectItem(InventoryItem item)
        {
            if (item.Status?.IsUsableForLists != true)
            {
                MessageBox.Show("Deze status is niet bruikbaar voor paklijsten of bruikleen. Pas dit aan bij Statussen beheren.", "Niet bruikbaar", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }
            return true;
        }


        private void AccountButton_Click(object sender, RoutedEventArgs e)
        {
            var menu = CreateThemedContextMenu();

            var switchAccount = new MenuItem { Header = "Veranderen van account" };
            switchAccount.Click += (_, _) => SwitchAccount();
            var logout = new MenuItem { Header = "Uitloggen" };
            logout.Click += (_, _) => { if (SwitchAccount() == false) Close(); };
            menu.Items.Add(switchAccount);
            menu.Items.Add(logout);

            if (CurrentAccountIsAdmin)
            {
                menu.Items.Add(new Separator());
                var users = new MenuItem { Header = "Gebruikers en rechten beheren" };
                users.Click += (_, _) => new UserManagerWindow { Owner = this }.ShowDialog();
                menu.Items.Add(users);
            }

            AccountButton.ContextMenu = menu;
            menu.IsOpen = true;
        }

        private bool SwitchAccount()
        {
            SaveInventoryToLocalJson();
            SaveLocationsToLocalJson();
            var previousUsername = _currentAccount?.Username;
            if (!ShowLogin(previousUsername))
                return false;
            ReloadForCurrentAccount();
            return true;
        }

        private void ManageContainers_Click(object sender, RoutedEventArgs e)
        {
            ShowAddContainerWindow();
        }

        private void AddItemToPaklijst_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: InventoryItem item })
            {
                if (item.Status?.IsUsableForLists != true)
                {
                    MessageBox.Show("Deze status is niet bruikbaar voor paklijsten.", "Paklijst", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                item.InPaklijst = true;
                ShowPaklijstWindow();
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


        private void OpenItemDetails(InventoryItem item)
        {
            var before = DescribeItem(item);
            var originalLocation = item.Location;
            var wasContainer = item.IsContainer;
            var dlg = new ItemDetailsWindow(item, Locations, Statuses) { Owner = this };
            dlg.ShowDialog();

            if (dlg.IsDeleted)
            {
                InventoryItems.Remove(item);
                AppendLog("Verwijderd", $"{before}");
            }
            else
            {
                if (item.IsContainer)
                    ExpandContainerQuantity(item);
                else
                    ExpandItemQuantity(item);

                if (wasContainer && !string.Equals(originalLocation, item.Location, StringComparison.OrdinalIgnoreCase))
                    UpdateContainerContentsLocation(item);
            }

            if (dlg.IsDuplicated)
            {
                DuplicateItem(item);
            }
            else if (dlg.DialogResult == true && before != DescribeItem(item))
            {
                AppendLog("Aangepast", $"{before} => {DescribeItem(item)}");
            }

            RefreshInventoryView();
            SaveInventoryToLocalJson();
            UpdateStatistics();
        }

        private void UpdateContainerContentsLocation(InventoryItem container)
        {
            var visited = new HashSet<InventoryItem> { container };
            var containers = new Stack<InventoryItem>();
            containers.Push(container);

            while (containers.Count > 0)
            {
                var parent = containers.Pop();
                var children = InventoryItems
                    .Where(child => string.Equals(child.ContainerId, parent.Id, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                foreach (var child in children)
                {
                    if (!visited.Add(child))
                        continue;

                    child.Location = container.Location;
                    if (child.IsContainer)
                        containers.Push(child);
                }
            }
        }

        private void ExpandItemQuantity(InventoryItem item)
        {
            var requestedQuantity = Math.Max(1, item.Quantity);
            item.Quantity = 1;
            if (requestedQuantity <= 1)
                return;

            var nextNumber = InventoryItems.Select(i => int.TryParse(i.Id, out var value) ? value : 0).DefaultIfEmpty(1000).Max() + 1;
            var groupId = string.IsNullOrWhiteSpace(item.GroupId) ? "G-" + Guid.NewGuid().ToString("N") : item.GroupId;
            item.GroupId = groupId;

            for (var index = 1; index < requestedQuantity; index++)
            {
                InventoryItems.Add(new InventoryItem(item.Name, item.Code, item.Status, item.Location, (nextNumber++).ToString(), 1, item.Description)
                {
                    ContainerId = item.ContainerId,
                    GroupId = groupId,
                    IsContainer = item.IsContainer,
                    InPaklijst = item.InPaklijst,
                    InBruikleen = item.InBruikleen
                });
            }
        }

        private void ExpandContainerQuantity(InventoryItem container)
        {
            var requestedQuantity = Math.Max(1, container.Quantity);
            container.Quantity = 1;
            if (requestedQuantity <= 1)
                return;

            var sourceChildren = InventoryItems
                .Where(child => string.Equals(child.ContainerId, container.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var nextNumber = InventoryItems.Select(i => int.TryParse(i.Id, out var value) ? value : 0).DefaultIfEmpty(1000).Max() + 1;
            var groupId = string.IsNullOrWhiteSpace(container.GroupId) ? "G-" + Guid.NewGuid().ToString("N") : container.GroupId;
            container.GroupId = groupId;

            for (var index = 1; index < requestedQuantity; index++)
            {
                var newContainer = new InventoryItem(container.Name, container.Code, InventoryStatus.Beschikbaar, container.Location,
                    $"KIST-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}", 1, container.Description)
                {
                    IsContainer = true,
                    GroupId = groupId
                };
                InventoryItems.Add(newContainer);

                var childGroupMap = new Dictionary<string, string>();
                foreach (var child in sourceChildren)
                {
                    string? childGroupId = null;
                    if (!string.IsNullOrWhiteSpace(child.GroupId))
                    {
                        if (!childGroupMap.TryGetValue(child.GroupId, out childGroupId))
                        {
                            childGroupId = "G-" + Guid.NewGuid().ToString("N");
                            childGroupMap[child.GroupId] = childGroupId;
                        }
                    }

                    InventoryItems.Add(new InventoryItem(child.Name, child.Code, child.Status, child.Location, (nextNumber++).ToString(), 1, child.Description)
                    {
                        ContainerId = newContainer.Id,
                        GroupId = childGroupId,
                        IsContainer = child.IsContainer,
                        InPaklijst = child.InPaklijst,
                        InBruikleen = child.InBruikleen
                    });
                }
            }
        }

        private void ItemsControl_PreviewMouseLeftButtonUp(object? sender, MouseButtonEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            if (FindVisualParent<Button>(source) is not null)
                return;
            var border = FindVisualParent<Border>(source);
            if (border is null)
                return;

            if (border.DataContext is InventoryItem item)
            {
                if (item.IsContainer && e.ClickCount < 2)
                {
                    OpenContainer(item);
                    return;
                }

                OpenItemDetails(item);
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

            if (IsHomeScreen || IsLogsScreen)
                return false;

            if (!string.IsNullOrEmpty(_activeStackKey))
            {
                if (!string.Equals(item.GroupKey, _activeStackKey, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            else if (!string.IsNullOrEmpty(_activeContainerId))
            {
                if (!string.Equals(item.ContainerId, _activeContainerId, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            else if (!string.IsNullOrEmpty(item.ContainerId))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(_locationFilter) && string.IsNullOrEmpty(_activeContainerId) && !string.Equals(item.Location, _locationFilter, StringComparison.OrdinalIgnoreCase))
                return false;

            if (_showOnlyContainers && string.IsNullOrEmpty(_activeContainerId) && !item.IsContainer)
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
            if (sender is ComboBox cb)
                _sortIndex = cb.SelectedIndex < 0 ? 0 : cb.SelectedIndex;

            RefreshInventoryView();
        }

        private void ManageStatuses_Click(object sender, RoutedEventArgs e)
        {
            var before = string.Join(", ", Statuses.Select(s => $"{s.Name}:{s.ColorHex}:{s.IsUsableForLists}"));
            var window = new StatusManagerWindow(Statuses) { Owner = this };
            window.ShowDialog();
            var after = string.Join(", ", Statuses.Select(s => $"{s.Name}:{s.ColorHex}:{s.IsUsableForLists}"));
            if (before != after) AppendLog("Statussen aangepast", after);
            RefreshInventoryView();
            SaveInventoryToLocalJson();
        }

        private void ManageLocations_Click(object sender, RoutedEventArgs e)
        {
            var before = string.Join(", ", Locations);
            var window = new LocationManagerWindow(Locations) { Owner = this };
            window.ShowDialog();
            var after = string.Join(", ", Locations);
            if (before != after) AppendLog("Locaties aangepast", after);

            if (_locationFilter is not null && !Locations.Contains(_locationFilter))
                _locationFilter = null;

            RefreshInventoryView();
            RefreshLocationButtonHighlights();
        }

        private void ShowPaklijstWindow(bool asBruikleen = false)
        {
            var dlg = new PaklijstWindow(InventoryItems, asBruikleen) { Owner = this };
            dlg.ShowDialog();
            if (dlg.Completed) AppendLog(asBruikleen ? "Bruikleen voltooid" : "Paklijst voltooid", dlg.CompletedSummary);
            RefreshInventoryView();

            // Persist any status changes made in paklijst window
            SaveInventoryToLocalJson();
            UpdateStatistics();
        }

        private void ImportReturnedPaklijst(bool isBruikleen = false)
        {
            var ofd = new OpenFileDialog
            {
                Filter = "Excel- of CSV-bestand (*.xlsx;*.csv)|*.xlsx;*.csv|Excel-bestand (*.xlsx)|*.xlsx|CSV-bestand (*.csv)|*.csv|Alle bestanden (*.*)|*.*",
                Title = "Open returned paklijst"
            };

            if (ofd.ShowDialog() != true)
                return;

            try
            {
                var returnedCount = 0;
                if (string.Equals(Path.GetExtension(ofd.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
                {
                    using var workbook = new XLWorkbook(ofd.FileName);
                    foreach (var row in workbook.Worksheet(1).RowsUsed().Skip(1))
                    {
                        returnedCount += ProcessReturnedPaklijstRow(Enumerable.Range(1, 7).Select(column => row.Cell(column).GetString()).ToArray());
                    }
                }
                else
                {
                    var lines = File.ReadAllLines(ofd.FileName, Encoding.UTF8);
                    foreach (var line in lines.Skip(1))
                    {
                        if (!string.IsNullOrWhiteSpace(line))
                            returnedCount += ProcessReturnedPaklijstRow(ParseCsvLine(line));
                    }
                }

                RefreshInventoryView();
                SaveInventoryToLocalJson();
                StyledMessageBox.Show($"Retour verwerken gelukt. Er zijn {returnedCount} item(s) teruggekomen.",
                    isBruikleen ? "Bruikleen retour voltooid" : "Paklijst retour voltooid",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                MessageBox.Show($"Fout bij importeren: {ex.Message}", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private int ProcessReturnedPaklijstRow(string[] parts)
        {
            if (parts.Length < 1)
                return 0;

            var id = parts[0];
            var item = InventoryItems.FirstOrDefault(i => i.Id == id);
            if (item is null)
                return 0;

            var expectedQuantity = Math.Max(1, item.Quantity);
            var returnedQuantity = expectedQuantity;
            if (parts.Length >= 4 && int.TryParse(parts[3], out var parsedQuantity))
                returnedQuantity = Math.Max(0, parsedQuantity);

            var missingQuantity = Math.Max(0, expectedQuantity - returnedQuantity);

            if (parts.Length >= 5 && !string.IsNullOrWhiteSpace(parts[4]))
                item.Location = parts[4];

            if (missingQuantity > 0)
            {
                var missingId = GetMissingItemId(id);
                var missingItem = InventoryItems.FirstOrDefault(i => i.Id == missingId);
                if (missingItem is null)
                {
                    for (var index = 0; index < missingQuantity; index++)
                        InventoryItems.Add(new InventoryItem(item.Name, item.Code, InventoryStatus.Vermist,
                            item.Location, index == 0 ? missingId : $"{missingId}-{index + 1}", 1,
                            "Ontbreekt bij retour."));
                }
                else
                {
                    missingItem.Status = InventoryStatus.Vermist;
                }
            }

            if (returnedQuantity == 0)
            {
                InventoryItems.Remove(item);
                return 0;
            }

            item.Quantity = returnedQuantity;
            item.Status = InventoryStatus.Beschikbaar;
            return Math.Min(expectedQuantity, returnedQuantity);
        }

        private string GetMissingItemId(string originalId)
        {
            var baseId = $"{originalId}-VERMIST";
            var existingId = InventoryItems
                .FirstOrDefault(i => i.Id.StartsWith(baseId + "-", StringComparison.OrdinalIgnoreCase))?.Id;
            if (existingId is not null)
                return existingId;

            var index = 1;
            var id = $"{baseId}-{index}";
            while (InventoryItems.Any(i => i.Id == id))
                id = $"{baseId}-{++index}";

            return id;
        }

        private static string[] ParseCsvLine(string line)
        {
            var result = new List<string>();
            var sb = new StringBuilder();
            var inQuotes = false;
            var delimiter = line.Contains(';') ? ';' : ',';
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
                else if (c == delimiter && !inQuotes)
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
                    Quantity = 1,
                    ContainerId = i.ContainerId,
                    GroupId = i.GroupId,
                    Description = i.Description,
                    IsContainer = i.IsContainer
                }).ToList();

                var data = new InventoryDataFile
                {
                    Items = dto,
                    Statuses = Statuses.Select(s => new InventoryStatusTransferDto { Id = s.Id, Name = s.Name, ColorHex = s.ColorHex, IsUsableForLists = s.IsUsableForLists }).ToList(),
                    Logs = _changeLogs.ToList()
                };
                var opts = new JsonSerializerOptions { WriteIndented = true };
                var txt = JsonSerializer.Serialize(data, opts);
                ObfuscatedJsonStore.WriteJson(_localJsonFile, txt);
                SaveLogsToLocalJson();
            }
            catch
            {
                // swallow IO errors silently; user can still export manually
            }
        }

        private void SaveLocationsToLocalJson()
        {
            try
            {
                EnsureLocalFolder();
                ObfuscatedJsonStore.WriteJson(_locationsJsonFile,
                    JsonSerializer.Serialize(Locations.ToList(), new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
            }
        }

        private void LoadLocationsFromLocalJson()
        {
            try
            {
                if (!File.Exists(_locationsJsonFile))
                    return;

                var locations = JsonSerializer.Deserialize<List<string>>(
                    ObfuscatedJsonStore.ReadJson(_locationsJsonFile));

                if (locations is null)
                    return;

                Locations.Clear();
                foreach (var location in locations.Where(l => !string.IsNullOrWhiteSpace(l)).Distinct())
                    Locations.Add(location);
            }
            catch
            {
            }
        }

        private void LoadInventoryFromLocalJson()
        {
            try
            {
                if (!File.Exists(_localJsonFile)) return;

                var txt = ObfuscatedJsonStore.ReadJson(_localJsonFile);
                List<InventoryItemDto>? dto;
                if (txt.TrimStart().StartsWith("[", StringComparison.Ordinal))
                {
                    dto = JsonSerializer.Deserialize<List<InventoryItemDto>>(txt);
                }
                else
                {
                    var data = JsonSerializer.Deserialize<InventoryDataFile>(txt);
                    dto = data?.Items;
                    if (data?.Statuses.Count > 0)
                    {
                        Statuses.Clear();
                        foreach (var status in data.Statuses)
                            Statuses.Add(new InventoryStatus(status.Id, status.Name ?? "Onbekend", status.ColorHex ?? "Gray", status.IsUsableForLists));
                    }
                    if (data?.Logs.Count > 0)
                    {
                        _changeLogs.Clear();
                        foreach (var log in data.Logs) _changeLogs.Add(log);
                    }
                }
                if (dto is null) return;

                InventoryItems.Clear();
                foreach (var d in dto)
                {
                    // find matching status by name
                    var status = Statuses.FirstOrDefault(s => s.Name == d.StatusName) ?? InventoryStatus.Beschikbaar;
                    var quantity = Math.Max(1, d.Quantity);
                    var groupId = d.GroupId ?? (quantity > 1 ? d.Id : null);
                    for (var index = 0; index < quantity; index++)
                    {
                        var id = quantity == 1 ? d.Id ?? string.Empty : $"{d.Id ?? Guid.NewGuid().ToString("N")}-{index + 1}";
                        var item = new InventoryItem(d.Name ?? string.Empty, d.Code ?? string.Empty, status, string.IsNullOrWhiteSpace(d.Location) ? "Onbekend" : d.Location, id, 1, d.Description ?? string.Empty) { ContainerId = d.ContainerId, GroupId = groupId, IsContainer = d.IsContainer };
                        InventoryItems.Add(item);
                        SubscribeToItemChanges(item);
                    }
                }

                RefreshInventoryView();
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
                    Description = i.Description,
                    IsContainer = i.IsContainer
                }).ToList();

                var opts = new JsonSerializerOptions { WriteIndented = true };
                var txt = JsonSerializer.Serialize(dto, opts);
                ObfuscatedJsonStore.WriteJson(sfd.FileName, txt);
                // Export voltooid.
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
            public string? ContainerId { get; set; }
            public string? GroupId { get; set; }
            public string? Description { get; set; }
            public bool IsContainer { get; set; }
        }

        private sealed class InventoryDataFile
        {
            public List<InventoryItemDto> Items { get; set; } = new();
            public List<InventoryStatusTransferDto> Statuses { get; set; } = new();
            public List<ChangeLogEntry> Logs { get; set; } = new();
        }

        private sealed class InventoryTransferDto
        {
            public List<InventoryItemDto> Items { get; set; } = new();
            public List<InventoryStatusTransferDto> Statuses { get; set; } = new();
            public List<string> Locations { get; set; } = new();
        }

        private sealed class InventoryStatusTransferDto
        {
            public int Id { get; set; }
            public string? Name { get; set; }
            public string? ColorHex { get; set; }
            public bool IsUsableForLists { get; set; } = true;
        }

        #endregion


        private void AddExistingItemsToContainer(InventoryItem container)
        {
            var dlg = new ContainerItemPickerWindow(InventoryItems, container) { Owner = this };
            if (dlg.ShowDialog() != true || dlg.SelectedItems.Count == 0) return;
            if (!Confirm($"{dlg.SelectedItems.Count} item(s) toevoegen aan kist '{container.Name}'?", "Bevestig toevoegen")) return;
            var addedCount = 0;
            foreach (var selected in dlg.SelectedItems)
            {
                var item = InventoryItems.FirstOrDefault(i => string.Equals(i.Id, selected.Id, StringComparison.OrdinalIgnoreCase));
                if (item is null)
                    continue;
                item.ContainerId = container.Id;
                item.Location = container.Location;
                addedCount++;
            }
            _activeContainerId = container.Id;
            _activeStackKey = null;
            _locationFilter = null;
            _searchText = string.Empty;
            if (FindName("SearchBox") is TextBox searchBox) searchBox.Text = string.Empty;
            IsHomeScreen = false;
            IsLogsScreen = false;
            InventoryTitle = $"Kist: {container.Name}";
            RaisePropertyChanged(nameof(IsInsideContainer));
            RaisePropertyChanged(nameof(IsInsideActiveContainer));
            AppendLog("Kist gevuld", $"{addedCount} item(s) toegevoegd aan kist '{container.Name}' (ID: {container.Id})");
            RefreshInventoryView();
            SaveInventoryToLocalJson();
            UpdateStatistics();
        }

        private bool Confirm(string message, string title = "Bevestig actie") =>
            MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

        private static string DescribeItem(InventoryItem item) =>
            $"'{item.Name}' (ID: {item.Id}, code: {item.Code}, status: {item.StatusText}, locatie: {item.Location})";

        private void AppendLog(string action, string details)
        {
            if (_isLoadingAccountData) return;
            _changeLogs.Insert(0, new ChangeLogEntry
            {
                Timestamp = DateTime.Now,
                User = CurrentAccountName,
                Action = action,
                Details = details
            });

            // Sla logs direct op in beide plekken: los logbestand én hoofd-JSON.
            // Eerder werd alleen het losse logbestand direct bijgewerkt, waardoor het hoofdbestand
            // pas later logs kreeg als er nog een aparte inventory-save gebeurde.
            SaveLogsToLocalJson();
            SaveInventoryToLocalJson();
            if (IsLogsScreen)
            {
                RefreshLogUsers();
                RefreshVisibleLogs();
            }
        }

        private void SaveLogsToLocalJson()
        {
            try
            {
                EnsureLocalFolder();
                ObfuscatedJsonStore.WriteJson(_logsJsonFile, JsonSerializer.Serialize(_changeLogs.ToList(), new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        private void LoadLogsFromLocalJson()
        {
            try
            {
                if (!File.Exists(_logsJsonFile)) return;
                var logs = JsonSerializer.Deserialize<List<ChangeLogEntry>>(ObfuscatedJsonStore.ReadJson(_logsJsonFile));
                if (logs is null) return;
                _changeLogs.Clear();
                foreach (var log in logs.OrderByDescending(l => l.Timestamp)) _changeLogs.Add(log);
                RefreshLogUsers();
                RefreshVisibleLogs();
            }
            catch { }
        }

        private void ShowLogViewer()
        {
            IsHomeScreen = false;
            IsLogsScreen = true;
            _locationFilter = null;
            _activeContainerId = null;
            _activeStackKey = null;
            InventoryTitle = "Logs";
            RefreshLogUsers();
            RefreshVisibleLogs();
            RaisePropertyChanged(nameof(IsInsideContainer));
            RaisePropertyChanged(nameof(IsInsideActiveContainer));
            RefreshLocationButtonHighlights();
        }

        private void RefreshLogUsers()
        {
            var current = SelectedLogUser;
            LogUsers.Clear();
            LogUsers.Add("Alle gebruikers");
            foreach (var user in AccountService.LoadAccounts().Select(a => a.Username)
                         .Concat(_changeLogs.Select(l => l.User))
                         .Where(u => !string.IsNullOrWhiteSpace(u))
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(u => u))
                LogUsers.Add(user);
            SelectedLogUser = LogUsers.Contains(current) ? current : "Alle gebruikers";
        }

        private void RefreshVisibleLogs()
        {
            VisibleLogs.Clear();
            foreach (var log in _changeLogs
                         .Where(l => SelectedLogUser == "Alle gebruikers" || string.Equals(l.User, SelectedLogUser, StringComparison.OrdinalIgnoreCase))
                         .OrderByDescending(l => l.Timestamp))
                VisibleLogs.Add(log);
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

        public event PropertyChangedEventHandler? PropertyChanged;

        private void RaisePropertyChanged(string prop)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
        }
    }

    public sealed class ChangeLogEntry
    {
        public DateTime Timestamp { get; set; }
        public string User { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public string TimestampText => Timestamp.ToString("dd-MM-yyyy HH:mm:ss");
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
        private string? _containerId;
        private string? _groupId;
        private bool _inPaklijst;
        private bool _inBruikleen;
        private bool _isContainer;

        public string Name { get => _name; set { if (_name != value) { _name = value; RaisePropertyChanged(nameof(Name)); RaisePropertyChanged(nameof(GroupKey)); RaisePropertyChanged(nameof(PaklijstName)); } } }
        public string Code { get => _code; set { if (_code != value) { _code = value; RaisePropertyChanged(nameof(Code)); RaisePropertyChanged(nameof(GroupKey)); } } }
        public InventoryStatus Status { get => _status; set { if (_status != value) { _status = value; RaisePropertyChanged(nameof(Status)); RaisePropertyChanged(nameof(StatusText)); RaisePropertyChanged(nameof(StatusSortKey)); } } }
        public int StatusSortKey => Status?.Name switch
        {
            "Beschikbaar" => 0,
            "In opslag" => 1,
            _ => Status?.Id + 10 ?? int.MaxValue
        };

        public string StatusText => IsContainer ? "Kist" : (Status?.Name ?? "Onbekend");
        public string GroupKey => IsContainer
            ? $"CONTAINER|{Location}|{Name}|{Code}"
            : !string.IsNullOrWhiteSpace(GroupId)
                ? $"GROUP|{ContainerId ?? string.Empty}|{Location}|{Name}|{Code}|{GroupId}"
                : $"ITEM|{ContainerId ?? string.Empty}|{Location}|{Name}|{Code}";

        public string Location { get => _location; set { if (_location != value) { _location = value; RaisePropertyChanged(nameof(Location)); RaisePropertyChanged(nameof(GroupKey)); } } }
        public string? ContainerId { get => _containerId; set { if (_containerId != value) { _containerId = value; RaisePropertyChanged(nameof(ContainerId)); RaisePropertyChanged(nameof(GroupKey)); RaisePropertyChanged(nameof(PaklijstName)); } } }
        public string? GroupId { get => _groupId; set { if (_groupId != value) { _groupId = value; RaisePropertyChanged(nameof(GroupId)); RaisePropertyChanged(nameof(GroupKey)); } } }
        public string Id { get => _id; set { if (_id != value) { _id = value; RaisePropertyChanged(nameof(Id)); } } }
        public int Quantity { get => _quantity; set { if (_quantity != value) { _quantity = value; RaisePropertyChanged(nameof(Quantity)); } } }
        public string Description { get => _description; set { if (_description != value) { _description = value; RaisePropertyChanged(nameof(Description)); } } }

        // New: whether this item is currently selected for a paklijst/bruikleen in UI
        public bool InPaklijst { get => _inPaklijst; set { if (_inPaklijst != value) { _inPaklijst = value; RaisePropertyChanged(nameof(InPaklijst)); RaisePropertyChanged(nameof(SelectionBadge)); } } }
        public bool InBruikleen { get => _inBruikleen; set { if (_inBruikleen != value) { _inBruikleen = value; RaisePropertyChanged(nameof(InBruikleen)); RaisePropertyChanged(nameof(SelectionBadge)); } } }
        public bool IsContainer { get => _isContainer; set { if (_isContainer != value) { _isContainer = value; RaisePropertyChanged(nameof(IsContainer)); RaisePropertyChanged(nameof(StatusText)); RaisePropertyChanged(nameof(Icon)); RaisePropertyChanged(nameof(GroupKey)); RaisePropertyChanged(nameof(PaklijstName)); } } }
        public string PaklijstName => IsContainer ? $"▣ {Name}" : (!string.IsNullOrWhiteSpace(ContainerId) ? $"   ↳ {Name}" : Name);
        public string SelectionBadge => InPaklijst ? "Paklijst" : (InBruikleen ? "Bruikleen" : string.Empty);

        // Simple icon indicator based on first letter of Name or Code
        public string Icon => IsContainer ? "▣" : (!string.IsNullOrWhiteSpace(Name) ? Name.Substring(0, 1).ToUpperInvariant() : (!string.IsNullOrWhiteSpace(Code) ? Code.Substring(0, 1).ToUpperInvariant() : "•"));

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
            _inBruikleen = false;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void RaisePropertyChanged(string prop) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }
}