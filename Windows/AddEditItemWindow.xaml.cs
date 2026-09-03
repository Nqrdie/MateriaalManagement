using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MeteriaalManagement
{
    public partial class AddEditItemWindow : Window
    {
        public InventoryItem? Result { get; private set; }

        public AddEditItemWindow(IEnumerable<string> locations)
        {
            InitializeComponent();
            // Populate location combobox
            LocationBox.ItemsSource = locations.ToList();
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

            Result = new InventoryItem(name, code, InventoryStatus.Beschikbaar, string.IsNullOrWhiteSpace(location) ? "Onbekend" : location, string.Empty, qty, desc);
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