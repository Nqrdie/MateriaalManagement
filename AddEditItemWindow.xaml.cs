using System.Windows;

namespace MeteriaalManagement
{
    public partial class AddEditItemWindow : Window
    {
        public InventoryItem? Result { get; private set; }

        public AddEditItemWindow()
        {
            InitializeComponent();
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            var name = NameBox.Text.Trim();
            var code = CodeBox.Text.Trim();
            var location = LocationBox.Text.Trim();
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