using System.Windows;

namespace MeteriaalManagement
{
    public partial class DownloadPromptWindow : Window
    {
        public bool ShouldDownload { get; private set; }

        public DownloadPromptWindow(string listName)
        {
            InitializeComponent();
            var name = string.IsNullOrWhiteSpace(listName) ? "lijst" : listName;
            Title = $"{name} downloaden";
            TitleText.Text = $"{name} downloaden?";
            SubtitleText.Text = $"Je staat op het punt de {name.ToLowerInvariant()} te voltooien.";
            MessageText.Text = $"Wil je eerst een Excel- of CSV-bestand opslaan? Daarna wordt de {name.ToLowerInvariant()} voltooid en verdwijnen de geselecteerde items uit deze lijst.";
        }

        private void Yes_Click(object sender, RoutedEventArgs e)
        {
            ShouldDownload = true;
            DialogResult = true;
            Close();
        }

        private void No_Click(object sender, RoutedEventArgs e)
        {
            ShouldDownload = false;
            DialogResult = true;
            Close();
        }
    }
}
