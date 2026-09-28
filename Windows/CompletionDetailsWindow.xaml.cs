using System;
using System.Windows;

namespace MeteriaalManagement
{
    public partial class CompletionDetailsWindow : Window
    {
        private readonly bool _asBruikleen;
        public ListExportDetails Details { get; private set; } = new("", "", null, null);

        public CompletionDetailsWindow(bool asBruikleen)
        {
            InitializeComponent();
            _asBruikleen = asBruikleen;
            HeaderText.Text = asBruikleen ? "Bruikleen voltooien" : "Paklijst voltooien";
            TitleBox.Text = asBruikleen ? "Bruikleen" : "Paklijst";
            DatePanel.Visibility = asBruikleen ? Visibility.Visible : Visibility.Collapsed;
            StartDatePicker.SelectedDate = DateTime.Today;
            EndDatePicker.SelectedDate = DateTime.Today;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TitleBox.Text))
            {
                MessageBox.Show("Vul een titel in.", "Validatie", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Details = new ListExportDetails(TitleBox.Text.Trim(), DescriptionBox.Text.Trim(), _asBruikleen ? StartDatePicker.SelectedDate : null, _asBruikleen ? EndDatePicker.SelectedDate : null);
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
