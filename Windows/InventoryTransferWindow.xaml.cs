using System.Windows;

namespace MeteriaalManagement
{
    public partial class InventoryTransferWindow : Window
    {
        private readonly MainWindow _mainWindow;

        public InventoryTransferWindow(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            DataContext = mainWindow;
        }

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ExportFullInventory();
        }

        private void Import_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ImportFullInventory();
        }

        private void ClearInventory_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ClearFullInventory(this);
        }
    }
}
