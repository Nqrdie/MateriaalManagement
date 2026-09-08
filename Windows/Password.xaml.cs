using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MateriaalManagement.Windows
{
    public partial class Password : Window
    {
        string password = "1234";

        public Password()
        {
            InitializeComponent();
            enterButton.IsEnabled = false;
        }

        private void passwordInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            if(passwordInput.Text.Length >= 4)
            {
                enterButton.IsEnabled = true;
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            enterPassword();
        }

        private void enterButton_Click(object sender, KeyEventArgs e)
        {
            if(e.Key == Key.Enter)
            {
                enterPassword();
            }
        }

        private void enterPassword()
        {
            if (passwordInput.Text == password)
            {
                this.DialogResult = true;
                this.Close();
            }
            else
            {
                MessageBox.Show("Incorrect password. Please try again.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                passwordInput.Clear();
                enterButton.IsEnabled = false;
            }
        }
    }
}
