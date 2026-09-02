using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace MeteriaalManagement
{
    public partial class StatusManagerWindow : Window
    {
        private readonly ObservableCollection<InventoryStatus> _statuses;

        public StatusManagerWindow(ObservableCollection<InventoryStatus> statuses)
        {
            InitializeComponent();
            _statuses = statuses;
            DataContext = statuses;
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            var id = _statuses.Any() ? _statuses.Max(s => s.Id) + 1 : 1;
            var status = new InventoryStatus(id, "Nieuwe status", "Gray");
            _statuses.Add(status);
            StatusGrid.SelectedItem = status;
            StatusGrid.ScrollIntoView(status);
            StatusGrid.BeginEdit();
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (StatusGrid.SelectedItem is InventoryStatus status)
                _statuses.Remove(status);
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
