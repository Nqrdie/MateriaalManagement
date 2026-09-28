using System.ComponentModel;
using System.Windows.Media;

namespace MeteriaalManagement
{
    public sealed class InventoryStatus : INotifyPropertyChanged
    {
        private string _name;
        private string _colorHex;
        private Brush _brush;
        private bool _isUsableForLists = true;

        public int Id { get; }
        public string Name { get => _name; set { if (_name != value) { _name = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name))); } } }
        public string ColorHex
        {
            get => _colorHex;
            set
            {
                if (_colorHex == value) return;
                _colorHex = value;
                if (new BrushConverter().ConvertFromString(value) is Brush brush)
                    _brush = brush;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ColorHex)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Brush)));
            }
        }
        public Brush Brush => _brush;
        public bool IsUsableForLists { get => _isUsableForLists; set { if (_isUsableForLists != value) { _isUsableForLists = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsUsableForLists))); } } }

        public static InventoryStatus InOpslag { get; } = new(1, "In opslag", "Green");
        public static InventoryStatus Beschikbaar { get; } = new(2, "Beschikbaar", "LimeGreen");
        public static InventoryStatus InGebruik { get; } = new(3, "In gebruik", "Purple");
        public static InventoryStatus Bruikleen { get; } = new(4, "Bruikleen", "Blue");
        public static InventoryStatus Onderhoud { get; } = new(5, "Onderhoud", "Orange");
        public static InventoryStatus Kapot { get; } = new(6, "Kapot", "DarkRed");
        public static InventoryStatus Vermist { get; } = new(7, "Vermist", "Red");

        public InventoryStatus(int id, string name, string colorHex, bool isUsableForLists = true)
        {
            Id = id;
            _name = name;
            _colorHex = colorHex;
            _isUsableForLists = isUsableForLists;
            _brush = (Brush)new BrushConverter().ConvertFromString(colorHex)!;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        public override string ToString() => Name;
    }
}
