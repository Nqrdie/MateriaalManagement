using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace MeteriaalManagement
{
    public partial class LocationManagerWindow : Window
    {
        private readonly ObservableCollection<string> _locations;

        public LocationManagerWindow(ObservableCollection<string> locations)
        {
            InitializeComponent();
            _locations = locations;
            DataContext = locations;
        }

        private void LocationList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            LocationNameBox.Text = LocationList.SelectedItem as string ?? string.Empty;
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            var name = LocationNameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
                return;

            if (!_locations.Contains(name))
            {
                if (MessageBox.Show($"Locatie '{name}' toevoegen?", "Bevestig toevoegen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;
                _locations.Add(name);
            }

            LocationList.SelectedItem = name;
            LocationNameBox.Clear();
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
        {
            if (LocationList.SelectedItem is not string selected)
                return;

            var name = LocationNameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name) || _locations.Contains(name))
                return;

            var index = _locations.IndexOf(selected);
            if (index >= 0)
            {
                if (MessageBox.Show($"Locatie '{selected}' aanpassen naar '{name}'?", "Bevestig aanpassen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;
                _locations[index] = name;
                LocationList.SelectedItem = name;
            }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (LocationList.SelectedItem is string selected)
            {
                if (MessageBox.Show($"Locatie '{selected}' verwijderen?", "Bevestig verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                    return;
                _locations.Remove(selected);
                LocationNameBox.Clear();
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
