using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MeteriaalManagement
{
    public class UserAccount : INotifyPropertyChangedShim
    {
        private string _username = string.Empty;
        private bool _isAdmin;

        public string Username
        {
            get => _username;
            set { if (_username != value) { _username = value; RaisePropertyChanged(nameof(Username)); } }
        }

        public bool IsAdmin
        {
            get => _isAdmin;
            set { if (_isAdmin != value) { _isAdmin = value; RaisePropertyChanged(nameof(IsAdmin)); RaisePropertyChanged(nameof(RoleText)); } }
        }

        public string RoleText => IsAdmin ? "admin" : "user";
        public string PasswordHash { get; set; } = string.Empty;
    }

    public static class AccountService
    {
        public const string AdminUsername = "admin";
        public const string DefaultAdminPassword = "Welkom01!";

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
        public static string LocalFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MateriaalManagement");
        public static string AccountsFile => Path.Combine(LocalFolder, "accounts.json");

        public static ObservableCollection<UserAccount> LoadAccounts()
        {
            Directory.CreateDirectory(LocalFolder);
            EnsureDefaultAdmin();
            try
            {
                var accounts = JsonSerializer.Deserialize<ObservableCollection<UserAccount>>(File.ReadAllText(AccountsFile, Encoding.UTF8));
                return accounts ?? new ObservableCollection<UserAccount>();
            }
            catch
            {
                return new ObservableCollection<UserAccount> { CreateAccount(AdminUsername, DefaultAdminPassword, true) };
            }
        }

        public static void SaveAccounts(ObservableCollection<UserAccount> accounts)
        {
            Directory.CreateDirectory(LocalFolder);
            foreach (var account in accounts)
                account.IsAdmin = account.Username.Equals(AdminUsername, StringComparison.OrdinalIgnoreCase);
            if (!accounts.Any(a => a.Username.Equals(AdminUsername, StringComparison.OrdinalIgnoreCase)))
                accounts.Insert(0, CreateAccount(AdminUsername, DefaultAdminPassword, true));
            File.WriteAllText(AccountsFile, JsonSerializer.Serialize(accounts, JsonOptions), Encoding.UTF8);
        }

        public static void EnsureDefaultAdmin()
        {
            Directory.CreateDirectory(LocalFolder);
            ObservableCollection<UserAccount> accounts;
            if (File.Exists(AccountsFile))
            {
                try
                {
                    accounts = JsonSerializer.Deserialize<ObservableCollection<UserAccount>>(File.ReadAllText(AccountsFile, Encoding.UTF8)) ?? new ObservableCollection<UserAccount>();
                }
                catch
                {
                    accounts = new ObservableCollection<UserAccount>();
                }
            }
            else
            {
                accounts = new ObservableCollection<UserAccount>();
            }

            var admin = accounts.FirstOrDefault(a => a.Username.Equals(AdminUsername, StringComparison.OrdinalIgnoreCase));
            if (admin is null)
                accounts.Insert(0, CreateAccount(AdminUsername, DefaultAdminPassword, true));
            else
            {
                admin.IsAdmin = true;
                if (string.IsNullOrWhiteSpace(admin.PasswordHash))
                    admin.PasswordHash = HashPassword(DefaultAdminPassword);
            }

            SaveAccounts(accounts);
        }

        public static UserAccount CreateAccount(string username, string password, bool isAdmin) => new()
        {
            Username = username.Trim(),
            IsAdmin = username.Trim().Equals(AdminUsername, StringComparison.OrdinalIgnoreCase),
            PasswordHash = HashPassword(password)
        };

        public static void SetPassword(UserAccount account, string password)
        {
            account.PasswordHash = HashPassword(password);
        }

        public static UserAccount? Authenticate(string username, string password)
        {
            var accounts = LoadAccounts();
            var account = accounts.FirstOrDefault(a => a.Username.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase));
            if (account is null)
                return null;
            return account.PasswordHash == HashPassword(password) ? account : null;
        }

        public static string GetInventoryFile(string username) => Path.Combine(LocalFolder, "Volledige_spullendatalijst.json");
        public static string GetLocationsFile(string username) => Path.Combine(LocalFolder, "locaties.json");
        public static string GetLogsFile(string username) => Path.Combine(LocalFolder, "wijzigingslogboek.json");

        private static string Sanitize(string value)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var cleaned = new string(value.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
            return string.IsNullOrWhiteSpace(cleaned) ? "user" : cleaned;
        }

        private static string HashPassword(string password)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
            return Convert.ToHexString(bytes);
        }
    }

    public abstract class INotifyPropertyChangedShim : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        protected void RaisePropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
    }
}
