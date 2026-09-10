using System.Collections.ObjectModel;
using System.ComponentModel;

namespace MeteriaalManagement
{
    public sealed class InventoryContainer : INotifyPropertyChanged
    {
        private string _id;
        private string _name;
        private string _location;
        private string _description;

        public string Id { get => _id; set { if (_id != value) { _id = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Id))); } } }
        public string Name { get => _name; set { if (_name != value) { _name = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name))); } } }
        public string Location { get => _location; set { if (_location != value) { _location = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Location))); } } }
        public string Description { get => _description; set { if (_description != value) { _description = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Description))); } } }
        public ObservableCollection<string> ItemIds { get; } = new();

        public InventoryContainer(string id, string name, string location, string description = "")
        {
            _id = id;
            _name = name;
            _location = location;
            _description = description;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
