using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MeteriaalManagement
{
    public partial class ItemDetailsWindow : Window
    {
        public InventoryItem Item { get; }
        private InventoryItem _editingItem;
        public bool IsDeleted { get; private set; }
        public bool IsDuplicated { get; private set; }

        public ItemDetailsWindow(InventoryItem item, IEnumerable<string> locations, IEnumerable<InventoryStatus> statuses)
        {
            InitializeComponent();
            Item = item ?? throw new ArgumentNullException(nameof(item));

            // Create an in-memory copy for editing so changes are only committed on Save.
            _editingItem = new InventoryItem(item.Name, item.Code, item.Status, item.Location, item.Id, item.Quantity, item.Description)
            {
                ContainerId = item.ContainerId,
                GroupId = item.GroupId,
                IsContainer = item.IsContainer
            };

            // Use the editing copy as DataContext so Cancel truly discards changes
            DataContext = _editingItem;

            // Populate location list and ensure current location is available
            LocationCombo.ItemsSource = locations;
            if (!LocationCombo.Items.Contains(_editingItem.Location))
                LocationCombo.Items.Add(_editingItem.Location);
            LocationCombo.SelectedItem = _editingItem.Location;

            // Populate status combobox
            StatusCombo.ItemsSource = statuses.ToList();
            StatusCombo.SelectedItem = _editingItem.Status;
        }

        private void AddToPaklijst_Click(object sender, RoutedEventArgs e)
        {
            if (Item.Status?.IsUsableForLists != true)
            {
                MessageBox.Show("Deze status is niet bruikbaar voor paklijsten.", "Paklijst", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Item.InPaklijst = true;
            // Toegevoegd zonder extra popup.
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show($"Wijzigingen aan '{Item.Name}' opslaan?", "Bevestig aanpassen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            // Commit edited values back to the real item
            Item.Name = _editingItem.Name;
            Item.Code = _editingItem.Code;
            Item.Status = _editingItem.Status;
            Item.Location = _editingItem.Location;
            Item.Id = _editingItem.Id;
            Item.Quantity = Math.Max(1, _editingItem.Quantity);
            Item.ContainerId = _editingItem.ContainerId;
            Item.GroupId = _editingItem.GroupId;
            Item.IsContainer = _editingItem.IsContainer;
            Item.Description = _editingItem.Description;

            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            // Discard edits by simply closing; original Item was not modified.
            DialogResult = false;
            Close();
        }

        private void Duplicate_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show($"'{Item.Name}' kopiëren?", "Bevestig kopiëren", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            IsDuplicated = true;
            DialogResult = true;
            Close();
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            var res = MessageBox.Show($"Weet je zeker dat je '{Item.Name}' (ID: {Item.Id}) wilt verwijderen? Dit is permanent.", "Bevestig verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (res == MessageBoxResult.Yes)
            {
                IsDeleted = true;
                DialogResult = true;
                Close();
            }
        }
    }
}