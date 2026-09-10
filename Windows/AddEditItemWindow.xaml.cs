using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MeteriaalManagement
{
    public partial class AddEditItemWindow : Window
    {
        public InventoryItem? Result { get; private set; }
        public List<InventoryItem> Results { get; } = new();

        public AddEditItemWindow(IEnumerable<string> locations)
        {
            InitializeComponent();
            // Populate location combobox
            LocationBox.ItemsSource = locations;
            if (LocationBox.Items.Count > 0)
                LocationBox.SelectedIndex = 0;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            var name = NameBox.Text.Trim();
            var code = CodeBox.Text.Trim();
            var location = (LocationBox.SelectedItem as string) ?? string.Empty;
            var desc = DescriptionBox.Text.Trim();
            if (!int.TryParse(QuantityBox.Text.Trim(), out var qty))
                qty = 1;

            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("Vul een naam in.", "Validatie", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            qty = Math.Max(1, qty);
            var resolvedLocation = string.IsNullOrWhiteSpace(location) ? "Onbekend" : location;
            var groupId = "G-" + Guid.NewGuid().ToString("N");
            for (var index = 0; index < qty; index++)
                Results.Add(new InventoryItem(name, code, InventoryStatus.Beschikbaar, resolvedLocation, string.Empty, 1, desc) { GroupId = groupId });

            Result = Results[0];
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}