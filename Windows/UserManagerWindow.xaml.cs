using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace MeteriaalManagement
{
    public partial class UserManagerWindow : Window
    {
        private readonly ObservableCollection<UserAccount> _accounts;

        public UserManagerWindow()
        {
            InitializeComponent();
            _accounts = AccountService.LoadAccounts();
            UsersGrid.ItemsSource = _accounts;
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            var username = UsernameBox.Text.Trim();
            var password = PasswordBox.Password;
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Vul een gebruikersnaam en wachtwoord in.", "Validatie", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_accounts.Any(a => a.Username.Equals(username, System.StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("Deze gebruiker bestaat al.", "Validatie", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _accounts.Add(AccountService.CreateAccount(username, password, AdminBox.IsChecked == true));
            AccountService.SaveAccounts(_accounts);
            UsernameBox.Clear();
            PasswordBox.Clear();
            AdminBox.IsChecked = false;
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (UsersGrid.SelectedItem is not UserAccount account)
                return;

            if (account.Username.Equals(AccountService.AdminUsername, System.StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Het hoofdaccount admin kan niet verwijderd worden.", "Niet toegestaan", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (MessageBox.Show($"Gebruiker '{account.Username}' verwijderen?", "Bevestig verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            _accounts.Remove(account);
            AccountService.SaveAccounts(_accounts);
        }

        protected override void OnClosed(System.EventArgs e)
        {
            AccountService.SaveAccounts(_accounts);
            base.OnClosed(e);
        }
    }
}
