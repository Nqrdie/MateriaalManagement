using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;

namespace MeteriaalManagement
{
    public partial class MainWindow : Window
    {
        private bool _isDark = true;

        private readonly SolidColorBrush _darkWindow = new(Color.FromRgb(15, 17, 16));
        private readonly SolidColorBrush _darkSidebar = new(Color.FromRgb(21, 24, 21));
        private readonly SolidColorBrush _darkSurface = new(Color.FromRgb(23, 26, 24));
        private readonly SolidColorBrush _darkHover = new(Color.FromRgb(32, 37, 31));
        private readonly SolidColorBrush _darkBorder = new(Color.FromRgb(48, 53, 47));
        private readonly SolidColorBrush _darkBorderHover = new(Color.FromRgb(104, 115, 71));
        private readonly SolidColorBrush _darkPrimary = new(Color.FromRgb(104, 115, 71));
        private readonly SolidColorBrush _darkPrimaryHover = new(Color.FromRgb(123, 135, 84));
        private readonly SolidColorBrush _darkText = new(Color.FromRgb(241, 241, 236));
        private readonly SolidColorBrush _darkInverseText = new(Color.FromRgb(0, 0, 0));
        private readonly SolidColorBrush _darkSecondary = new(Color.FromRgb(165, 168, 159));
        private readonly SolidColorBrush _darkMuted = new(Color.FromRgb(119, 124, 116));
        private readonly SolidColorBrush _darkGood = new(Color.FromRgb(136, 184, 90));
        private readonly SolidColorBrush _darkWarning = new(Color.FromRgb(210, 163, 59));

        private readonly SolidColorBrush _lightWindow = new(Color.FromRgb(242, 243, 239));
        private readonly SolidColorBrush _lightSidebar = new(Color.FromRgb(231, 233, 226));
        private readonly SolidColorBrush _lightSurface = new(Color.FromRgb(255, 255, 252));
        private readonly SolidColorBrush _lightHover = new(Color.FromRgb(236, 239, 229));
        private readonly SolidColorBrush _lightBorder = new(Color.FromRgb(205, 210, 199));
        private readonly SolidColorBrush _lightBorderHover = new(Color.FromRgb(150, 160, 120));
        private readonly SolidColorBrush _lightPrimary = new(Color.FromRgb(104, 115, 71));
        private readonly SolidColorBrush _lightPrimaryHover = new(Color.FromRgb(123, 135, 84));
        private readonly SolidColorBrush _lightText = new(Color.FromRgb(33, 37, 32));
        private readonly SolidColorBrush _lightInverseText = new(Color.FromRgb(255, 255, 255));
        private readonly SolidColorBrush _lightSecondary = new(Color.FromRgb(91, 97, 88));
        private readonly SolidColorBrush _lightMuted = new(Color.FromRgb(118, 124, 115));
        private readonly SolidColorBrush _lightGood = new(Color.FromRgb(136, 184, 90));
        private readonly SolidColorBrush _lightWarning = new(Color.FromRgb(210, 163, 59));

        public ObservableCollection<InventoryItem> InventoryItems { get; } = new()
        {
            new("Kevlar Helm", "KL-2000", "In gebruik", "Kazerne Alpha", "1001", 1, new SolidColorBrush(Color.FromRgb(136, 184, 90))),
            new("Kevlar Helm", "KL-2000", "In gebruik", "Kazerne Alpha", "1001", 1, new SolidColorBrush(Color.FromRgb(136, 184, 90))),
            new("Kevlar Helm", "KL-2000", "In gebruik", "Kazerne Alpha", "1001", 1, new SolidColorBrush(Color.FromRgb(136, 184, 90))),
            new("Kevlar Helm", "KL-2000", "In gebruik", "Kazerne Alpha", "1001", 1, new SolidColorBrush(Color.FromRgb(136, 184, 90))),
            new("Kevlar Helm", "KL-2000", "In gebruik", "Kazerne Alpha", "1001", 1, new SolidColorBrush(Color.FromRgb(136, 184, 90))),
        };

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;
            ApplyDarkTheme();
        }

        private void ThemeToggle_Checked(object sender, RoutedEventArgs e)
        {
            _isDark = false;
            ApplyLightTheme();
        }

        private void ThemeToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            _isDark = true;
            ApplyDarkTheme();
        }

        private void ApplyDarkTheme()
        {
            Resources["WindowBackgroundBrush"] = _darkWindow;
            Resources["SidebarBrush"] = _darkSidebar;
            Resources["SurfaceBrush"] = _darkSurface;
            Resources["SurfaceHoverBrush"] = _darkHover;
            Resources["BorderBrushCustom"] = _darkBorder;
            Resources["BorderHoverBrush"] = _darkBorderHover;
            Resources["PrimaryBrush"] = _darkPrimary;
            Resources["PrimaryHoverBrush"] = _darkPrimaryHover;
            Resources["PrimaryTextBrush"] = _darkText;
            Resources["SecondaryTextBrush"] = _darkSecondary;
            Resources["MutedTextBrush"] = _darkMuted;
            Resources["GoodBrush"] = _darkGood;
            Resources["WarningBrush"] = _darkWarning;
            Resources["InverseTextBrush"] = _darkInverseText;
        }

        private void ApplyLightTheme()
        {
            Resources["WindowBackgroundBrush"] = _lightWindow;
            Resources["SidebarBrush"] = _lightSidebar;
            Resources["SurfaceBrush"] = _lightSurface;
            Resources["SurfaceHoverBrush"] = _lightHover;
            Resources["BorderBrushCustom"] = _lightBorder;
            Resources["BorderHoverBrush"] = _lightBorderHover;
            Resources["PrimaryBrush"] = _lightPrimary;
            Resources["PrimaryHoverBrush"] = _lightPrimaryHover;
            Resources["PrimaryTextBrush"] = _lightText;
            Resources["SecondaryTextBrush"] = _lightSecondary;
            Resources["MutedTextBrush"] = _lightMuted;
            Resources["GoodBrush"] = _lightGood;
            Resources["WarningBrush"] = _lightWarning;
            Resources["InverseTextBrush"] = _lightInverseText;
        }
    }

    public sealed class InventoryItem
    {
        public string Name { get; }
        public string Code { get; }
        public string Status { get; }
        public string Location { get; }
        public string Id { get; }
        public int Quantity { get; }
        public Brush StatusBrush { get; }

        public InventoryItem(string name, string code, string status, string location, string id, int quantity, Brush statusBrush)
        {
            Name = name;
            Code = code;
            Status = status;
            Location = location;
            Id = id;
            Quantity = quantity;
            StatusBrush = statusBrush;
        }
    }
}