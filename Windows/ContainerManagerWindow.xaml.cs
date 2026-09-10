using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MeteriaalManagement
{
    public partial class ContainerManagerWindow : Window
    {
        private readonly ObservableCollection<InventoryContainer> _containers;
        private readonly ObservableCollection<string> _locations;
        private readonly ObservableCollection<InventoryItem> _items;

        public ContainerManagerWindow(ObservableCollection<InventoryContainer> containers, ObservableCollection<string> locations, ObservableCollection<InventoryItem> items)
        {
            InitializeComponent();
            _containers = containers;
            _locations = locations;
            _items = items;
            ContainerList.ItemsSource = _containers;
            LocationBox.ItemsSource = _locations;
            if (_locations.Count > 0) LocationBox.SelectedIndex = 0;
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            var name = NameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Vul een naam voor de kist in.", "Validatie", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var id = "KIST-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
            _containers.Add(new InventoryContainer(id, name, LocationBox.SelectedItem as string ?? "Onbekend", DescriptionBox.Text.Trim()));
            NameBox.Clear();
            DescriptionBox.Clear();
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: InventoryContainer container }) return;
            foreach (var item in _items.Where(i => i.ContainerId == container.Id))
                item.ContainerId = null;
            _containers.Remove(container);
        }
    }
}
