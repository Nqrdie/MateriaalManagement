using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MeteriaalManagement;

namespace MateriaalManagement.Windows
{
    public partial class Password : Window
    {
        public UserAccount? AuthenticatedAccount { get; private set; }

        public Password(string? prefillUsername = null)
        {
            InitializeComponent();
            AccountService.EnsureDefaultAdmin();
            enterButton.IsEnabled = false;
            if (!string.IsNullOrWhiteSpace(prefillUsername))
            {
                usernameInput.Text = prefillUsername;
                passwordInput.Focus();
            }
            else
            {
                usernameInput.Focus();
            }
        }

        private void passwordInput_PasswordChanged(object sender, RoutedEventArgs e) => UpdateButtonState();
        private void Input_Changed(object sender, TextChangedEventArgs e) => UpdateButtonState();

        private void UpdateButtonState()
        {
            // TextChanged can fire while InitializeComponent is still creating controls.
            // Guard against partially initialized XAML so the login window never crashes on startup.
            if (enterButton is null || usernameInput is null || passwordInput is null)
                return;

            enterButton.IsEnabled = !string.IsNullOrWhiteSpace(usernameInput.Text) && !string.IsNullOrEmpty(passwordInput.Password);
        }

        private void Button_Click(object sender, RoutedEventArgs e) => EnterPassword();

        private void enterButton_Click(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                EnterPassword();
        }

        private void EnterPassword()
        {
            var account = AccountService.Authenticate(usernameInput.Text, passwordInput.Password);
            if (account is not null)
            {
                AuthenticatedAccount = account;
                DialogResult = true;
                Close();
                return;
            }

            MessageBox.Show("Incorrecte gebruikersnaam of wachtwoord.", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
            passwordInput.Clear();
            UpdateButtonState();
            passwordInput.Focus();
        }
    }
}
