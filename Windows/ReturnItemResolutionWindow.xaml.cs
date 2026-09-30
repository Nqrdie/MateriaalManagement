using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MeteriaalManagement
{
    public partial class ReturnItemResolutionWindow : Window
    {
        public ObservableCollection<InventoryStatus> AvailableStatuses { get; }
        public InventoryStatus SelectedStatus { get; set; }
        public string Description => DescriptionBox.Text.Trim();
        public bool ShouldSave { get; private set; }

        private readonly InventoryItem _item;

        public ReturnItemResolutionWindow(InventoryItem item, bool isMissing, InventoryStatus defaultStatus, System.Collections.Generic.IEnumerable<InventoryStatus> availableStatuses)
        {
            InitializeComponent();
            _item = item ?? throw new ArgumentNullException(nameof(item));
            AvailableStatuses = new ObservableCollection<InventoryStatus>(availableStatuses
                .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First()));

            SelectedStatus = AvailableStatuses.FirstOrDefault(s => string.Equals(s.Name, defaultStatus.Name, StringComparison.OrdinalIgnoreCase))
                ?? defaultStatus;
            if (!AvailableStatuses.Any(s => string.Equals(s.Name, SelectedStatus.Name, StringComparison.OrdinalIgnoreCase)))
                AvailableStatuses.Insert(0, SelectedStatus);

            DataContext = this;
            StatusComboBox.SelectedItem = SelectedStatus;

            HeaderText.Text = isMissing ? "Ontbrekend item verwerken" : "Teveel item verwerken";
            SubHeaderText.Text = isMissing
                ? "Dit item mist bij het inleveren. Voeg eventueel een beschrijving toe, pas de status aan of verwijder het uit de verwerking."
                : "Er is een item teveel ingeleverd. Voeg eventueel een beschrijving toe, pas de status aan of verwijder het uit de verwerking.";

            IconText.Text = item.Icon;
            NameText.Text = item.PaklijstName;
            CodeText.Text = string.IsNullOrWhiteSpace(item.Code) ? "Geen code" : item.Code;
            LocationText.Text = string.IsNullOrWhiteSpace(item.Location) ? "Onbekend" : item.Location;
            IdText.Text = $"ID: {item.Id}";
            QuantityText.Text = $"{item.Quantity} stuk(s)";
            DescriptionBox.Text = item.Description ?? string.Empty;
            RefreshStatusBadge();
        }

        private void StatusComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (StatusComboBox.SelectedItem is InventoryStatus status)
                SelectedStatus = status;
            RefreshStatusBadge();
        }

        private void RefreshStatusBadge()
        {
            StatusBadgeText.Text = SelectedStatus?.Name ?? "Onbekend";
            StatusBadgeBorder.Background = SelectedStatus?.Brush;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            ShouldSave = true;
            DialogResult = true;
            Close();
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            ShouldSave = false;
            DialogResult = true;
            Close();
        }
    }
}
