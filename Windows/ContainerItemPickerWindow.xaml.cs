using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MeteriaalManagement
{
    public partial class ContainerItemPickerWindow : Window
    {
        private readonly List<InventoryItem> _candidateItems;
        private readonly ObservableCollection<InventoryItem> _visibleItems = new();
        private string _searchText = string.Empty;

        public List<InventoryItem> SelectedItems { get; private set; } = new();

        public ContainerItemPickerWindow(ObservableCollection<InventoryItem> allItems, InventoryItem container)
        {
            InitializeComponent();
            HeaderText.Text = $"Items toevoegen aan kist: {container.Name}";
            _candidateItems = allItems
                .Where(i => !i.IsContainer
                            && string.IsNullOrWhiteSpace(i.ContainerId)
                            && !string.Equals(i.Id, container.Id, StringComparison.OrdinalIgnoreCase))
                .OrderBy(i => i.Name)
                .ThenBy(i => i.Code)
                .ToList();
            ItemsList.ItemsSource = _visibleItems;
            RefreshVisibleItems();
        }

        private void RefreshVisibleItems()
        {
            _visibleItems.Clear();
            foreach (var item in _candidateItems.Where(MatchesSearch))
                _visibleItems.Add(item);
        }

        private bool MatchesSearch(InventoryItem item)
        {
            if (string.IsNullOrWhiteSpace(_searchText)) return true;
            var q = _searchText.Trim();
            return (item.Name?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || (item.Code?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || (item.Location?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || (item.StatusText?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || (item.Id?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                   || (item.Description?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchText = SearchBox.Text ?? string.Empty;
            RefreshVisibleItems();
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            SelectedItems = ItemsList.SelectedItems.Cast<InventoryItem>().ToList();
            if (SelectedItems.Count == 0)
            {
                MessageBox.Show("Selecteer eerst een of meerdere items.", "Geen selectie", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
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
