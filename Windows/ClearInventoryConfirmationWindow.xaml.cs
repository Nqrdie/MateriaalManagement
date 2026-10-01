using System.Windows;

namespace MeteriaalManagement
{
    public partial class ClearInventoryConfirmationWindow : Window
    {
        public string EnteredPassword => PasswordInput.Password;

        public ClearInventoryConfirmationWindow(int itemCount)
        {
            InitializeComponent();
            ConfirmationText.Text = $"Je staat op het punt om alle {itemCount} items permanent te verwijderen. Dit kan niet ongedaan worden gemaakt.";
            DeleteButton.IsEnabled = false;
        }

        private void PasswordInput_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DeleteButton is not null && PasswordInput is not null)
                DeleteButton.IsEnabled = !string.IsNullOrEmpty(PasswordInput.Password);
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(PasswordInput.Password))
                return;

            DialogResult = true;
        }
    }
}
