using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MeteriaalManagement
{
    public partial class ItemDetailsWindow : Window
    {
        public InventoryItem Item { get; }
        public bool IsDeleted { get; private set; }

        public ItemDetailsWindow(InventoryItem item, IEnumerable<string> locations, IEnumerable<InventoryStatus> statuses)
        {
            InitializeComponent();
            Item = item ?? throw new ArgumentNullException(nameof(item));
            // DataContext is set in XAML root grid binding; ensure the location list and status list are populated
            LocationCombo.ItemsSource = locations.ToList();
            if (!LocationCombo.Items.Contains(Item.Location))
                LocationCombo.Items.Add(Item.Location);
            LocationCombo.SelectedItem = Item.Location;

            // Populate status combobox from the editable status collection
            StatusCombo.ItemsSource = statuses.ToList();
            StatusCombo.SelectedItem = Item.Status;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            // Two-way bindings already updated properties on save because UpdateSourceTrigger=PropertyChanged
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            // No changes are reverted automatically; if you need to revert, copy original values before open.
            DialogResult = false;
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