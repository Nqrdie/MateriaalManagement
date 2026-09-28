using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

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
            StatusTextBlock.Text = "Selecteer een gebruiker om te bewerken of vul het formulier in voor een nieuwe gebruiker.";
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

            if (MessageBox.Show($"Gebruiker '{username}' toevoegen?", "Bevestig toevoegen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            var account = AccountService.CreateAccount(username, password, false);
            _accounts.Add(account);
            AccountService.SaveAccounts(_accounts);
            UsersGrid.SelectedItem = account;
            ClearPasswordOnly();
            StatusTextBlock.Text = $"Gebruiker '{account.Username}' is toegevoegd.";
        }

        private void SaveSelected_Click(object sender, RoutedEventArgs e)
        {
            if (UsersGrid.SelectedItem is not UserAccount account)
            {
                MessageBox.Show("Selecteer eerst een gebruiker om aan te passen.", "Geen selectie", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var username = UsernameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(username))
            {
                MessageBox.Show("Vul een gebruikersnaam in.", "Validatie", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var isHeadAdmin = account.Username.Equals(AccountService.AdminUsername, System.StringComparison.OrdinalIgnoreCase);
            if (isHeadAdmin && !username.Equals(AccountService.AdminUsername, System.StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Het hoofdaccount admin kan niet hernoemd worden.", "Niet toegestaan", MessageBoxButton.OK, MessageBoxImage.Warning);
                UsernameBox.Text = account.Username;
                return;
            }

            if (_accounts.Any(a => !ReferenceEquals(a, account) && a.Username.Equals(username, System.StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("Deze gebruikersnaam bestaat al.", "Validatie", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (MessageBox.Show($"Wijzigingen voor '{account.Username}' opslaan?", "Bevestig aanpassen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            account.Username = username;
            account.IsAdmin = isHeadAdmin;
            if (!string.IsNullOrWhiteSpace(PasswordBox.Password))
                AccountService.SetPassword(account, PasswordBox.Password);

            AccountService.SaveAccounts(_accounts);
            UsersGrid.Items.Refresh();
            ClearPasswordOnly();
            StatusTextBlock.Text = $"Wijzigingen voor '{account.Username}' zijn opgeslagen.";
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
            ClearForm();
            StatusTextBlock.Text = $"Gebruiker '{account.Username}' is verwijderd.";
        }

        private void UsersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (UsersGrid.SelectedItem is not UserAccount account)
                return;

            UsernameBox.Text = account.Username;
            PasswordBox.Clear();
            StatusTextBlock.Text = account.Username.Equals(AccountService.AdminUsername, System.StringComparison.OrdinalIgnoreCase)
                ? "Hoofdaccount geselecteerd: naam, adminrecht en verwijderen zijn beschermd. Je kunt wel het wachtwoord wijzigen."
                : $"'{account.Username}' geselecteerd om aan te passen.";
        }

        private void ClearForm_Click(object sender, RoutedEventArgs e)
        {
            UsersGrid.SelectedItem = null;
            ClearForm();
            StatusTextBlock.Text = "Formulier gewist. Vul de gegevens in om een nieuwe gebruiker toe te voegen.";
        }

        private void ClearForm()
        {
            UsernameBox.Clear();
            PasswordBox.Clear();
            
        }

        private void ClearPasswordOnly()
        {
            PasswordBox.Clear();
        }

        protected override void OnClosed(System.EventArgs e)
        {
            foreach (var account in _accounts.Where(a => a.Username.Equals(AccountService.AdminUsername, System.StringComparison.OrdinalIgnoreCase)))
                account.IsAdmin = true;

            AccountService.SaveAccounts(_accounts);
            base.OnClosed(e);
        }
    }
}
