using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MateriaalManagement.Windows
{
    public partial class Password : Window
    {
        private readonly string password = "1234";

        public Password()
        {
            InitializeComponent();
            enterButton.IsEnabled = false;
        }

        private void passwordInput_PasswordChanged(object sender, RoutedEventArgs e)
        {
            var pb = (PasswordBox)sender;
            enterButton.IsEnabled = !string.IsNullOrEmpty(pb.Password) && pb.Password.Length >= 4;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            enterPassword();
        }

        private void enterButton_Click(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                enterPassword();
            }
        }

        private void enterPassword()
        {
            if (passwordInput.Password == password)
            {
                this.DialogResult = true;
                this.Close();
            }
            else
            {
                MessageBox.Show("Incorrect wachtwoord. Probeer opnieuw.", "Fout", MessageBoxButton.OK, MessageBoxImage.Error);
                passwordInput.Clear();
                enterButton.IsEnabled = false;
            }
        }
    }
}
