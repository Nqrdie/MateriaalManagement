using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace MeteriaalManagement
{
    public enum InventoryStatus
    {
        Beschikbaar = 0,
        InGebruik = 1,
        Onderhoud = 2,
        Bruikleen = 3,
        Vermist = 4
    }

    public partial class MainWindow : Window
    {
        public ObservableCollection<InventoryItem> InventoryItems { get; } = new()
        {
            new("Kevlar Helm", "KL-2000", InventoryStatus.Beschikbaar, "Kazerne Alpha", "1001", 1),
            new("Kevlar Helm", "KL-2000", InventoryStatus.InGebruik, "Kazerne Alpha", "1002", 1),
            new("Kevlar Helm", "KL-2000", InventoryStatus.Onderhoud, "Kazerne Alpha", "1003", 1),
            new("Kevlar Helm", "KL-2000", InventoryStatus.Bruikleen, "Kazerne Alpha", "1004", 1),
            new("Kevlar Helm", "KL-2000", InventoryStatus.Vermist, "Kazerne Alpha", "1005", 1),
        };

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;
        }

        private void ComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {

        }
    }

    public sealed class InventoryItem
    {
        public string Name { get; }
        public string Code { get; }
        public InventoryStatus Status { get; }

        public string StatusText => Status switch
        {
            InventoryStatus.Beschikbaar => "Beschikbaar",
            InventoryStatus.InGebruik => "In gebruik",
            InventoryStatus.Onderhoud => "Onderhoud",
            InventoryStatus.Bruikleen => "Bruikleen",
            InventoryStatus.Vermist => "Vermist",
            _ => "Onbekend"
        };

        public string Location { get; }
        public string Id { get; }
        public int Quantity { get; }

        public InventoryItem(
            string name,
            string code,
            InventoryStatus status,
            string location,
            string id,
            int quantity)
        {
            Name = name;
            Code = code;
            Status = status;
            Location = location;
            Id = id;
            Quantity = quantity;
        }
    }
}