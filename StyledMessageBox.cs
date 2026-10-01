using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MeteriaalManagement
{
    public static class StyledMessageBox
    {
        public static MessageBoxResult Show(string message) => Show(message, string.Empty, MessageBoxButton.OK, MessageBoxImage.None);

        public static MessageBoxResult Show(string message, string caption) => Show(message, caption, MessageBoxButton.OK, MessageBoxImage.None);

        public static MessageBoxResult Show(string message, string caption, MessageBoxButton buttons) => Show(message, caption, buttons, MessageBoxImage.None);

        public static MessageBoxResult Show(string message, string caption, MessageBoxButton buttons, MessageBoxImage image) =>
            Show(GetActiveWindow(), message, caption, buttons, image);

        public static MessageBoxResult Show(Window? owner, string message, string caption, MessageBoxButton buttons, MessageBoxImage image)
        {
            owner ??= GetActiveWindow();
            var dialog = new StyledMessageDialog(message, caption, buttons, image, owner);
            dialog.ShowDialog();
            return dialog.Result;
        }

        private static Window? GetActiveWindow() => Application.Current?.Windows
            .OfType<Window>()
            .LastOrDefault(window => window.IsActive);

        private sealed class StyledMessageDialog : Window
        {
            private readonly MessageBoxButton _buttons;
            private readonly MessageBoxResult _closeResult;

            public MessageBoxResult Result { get; private set; }

            public StyledMessageDialog(string message, string caption, MessageBoxButton buttons, MessageBoxImage image, Window? owner)
            {
                _buttons = buttons;
                _closeResult = GetCloseResult(buttons);
                Result = _closeResult;
                Owner = owner;
                WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                ShowInTaskbar = false;
                Width = 500;
                SizeToContent = SizeToContent.Height;
                Background = Brushes.Transparent;
                FontFamily = new FontFamily("Segoe UI");
                PreviewKeyDown += Dialog_PreviewKeyDown;
                Content = CreateContent(message ?? string.Empty, caption, image);
            }

            private UIElement CreateContent(string message, string caption, MessageBoxImage image)
            {
                var content = new StackPanel { MinWidth = 430, MaxWidth = 560 };
                var header = new Grid { Margin = new Thickness(0, 0, 0, 16) };
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var icon = new Border
                {
                    Width = 40,
                    Height = 40,
                    CornerRadius = new CornerRadius(20),
                    Background = GetIconBrush(image),
                    Child = new TextBlock
                    {
                        Text = GetIconText(image),
                        FontSize = 21,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextAlignment = TextAlignment.Center
                    }
                };
                header.Children.Add(icon);

                var title = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(caption) ? "Melding" : caption,
                    FontSize = 19,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = GetBrush("TextBrush", Colors.White),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };
                Grid.SetColumn(title, 1);
                header.Children.Add(title);
                content.Children.Add(header);

                var messageText = new TextBlock
                {
                    Text = message,
                    FontSize = 14,
                    Foreground = GetBrush("SecondaryTextBrush", Colors.Gainsboro),
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 540,
                    LineHeight = 21
                };
                var messageScroll = new ScrollViewer
                {
                    Content = messageText,
                    MaxHeight = 280,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
                };
                content.Children.Add(messageScroll);

                var buttonsPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 22, 0, 0)
                };
                var buttons = GetButtons(_buttons);
                for (var index = 0; index < buttons.Count; index++)
                {
                    var buttonInfo = buttons[index];
                    var button = new Button
                    {
                        Content = buttonInfo.Text,
                        MinWidth = 92,
                        Height = 38,
                        Margin = new Thickness(index == 0 ? 0 : 8, 0, 0, 0),
                        Padding = new Thickness(14, 0, 14, 0),
                        Foreground = Brushes.White,
                        Cursor = Cursors.Hand,
                        IsDefault = index == 0
                    };

                    if (buttonInfo.IsPrimary)
                    {
                        button.Style = Application.Current?.TryFindResource("PrimaryButtonStyle") as Style;
                        button.Background = GetBrush("PrimaryBrush", Color.FromRgb(0, 62, 111));
                    }
                    else
                    {
                        button.Background = GetBrush("SurfaceBrush", Color.FromRgb(50, 50, 50));
                        button.BorderBrush = GetBrush("BorderBrushCustom", Color.FromRgb(228, 119, 37));
                        button.BorderThickness = new Thickness(1);
                    }

                    button.Click += (_, _) => Complete(buttonInfo.Result);
                    buttonsPanel.Children.Add(button);
                }
                content.Children.Add(buttonsPanel);

                return new Border
                {
                    Background = GetBrush("WindowBackgroundBrush", Color.FromRgb(38, 38, 38)),
                    BorderBrush = GetBrush("BorderBrushCustom", Color.FromRgb(228, 119, 37)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(26),
                    Child = content
                };
            }

            private void Dialog_PreviewKeyDown(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Complete(_closeResult);
                }
            }

            private void Complete(MessageBoxResult result)
            {
                Result = result;
                DialogResult = result is MessageBoxResult.OK or MessageBoxResult.Yes;
            }

            private static List<(string Text, MessageBoxResult Result, bool IsPrimary)> GetButtons(MessageBoxButton buttons) => buttons switch
            {
                MessageBoxButton.OK => new() { ("OK", MessageBoxResult.OK, true) },
                MessageBoxButton.OKCancel => new() { ("OK", MessageBoxResult.OK, true), ("Annuleren", MessageBoxResult.Cancel, false) },
                MessageBoxButton.YesNo => new() { ("Ja", MessageBoxResult.Yes, true), ("Nee", MessageBoxResult.No, false) },
                MessageBoxButton.YesNoCancel => new() { ("Ja", MessageBoxResult.Yes, true), ("Nee", MessageBoxResult.No, false), ("Annuleren", MessageBoxResult.Cancel, false) },
                _ => new() { ("OK", MessageBoxResult.OK, true) }
            };

            private static MessageBoxResult GetCloseResult(MessageBoxButton buttons) => buttons switch
            {
                MessageBoxButton.OKCancel => MessageBoxResult.Cancel,
                MessageBoxButton.YesNo => MessageBoxResult.No,
                MessageBoxButton.YesNoCancel => MessageBoxResult.Cancel,
                _ => MessageBoxResult.None
            };

            private static string GetIconText(MessageBoxImage image) => image switch
            {
                MessageBoxImage.Error => "x",
                MessageBoxImage.Warning => "!",
                MessageBoxImage.Question => "?",
                _ => "i"
            };

            private static Brush GetIconBrush(MessageBoxImage image) => image switch
            {
                MessageBoxImage.Error => GetBrush("DangerBrush", Colors.IndianRed),
                MessageBoxImage.Warning => GetBrush("WarningBrush", Colors.DarkGoldenrod),
                MessageBoxImage.Question => GetBrush("PrimaryBrush", Color.FromRgb(0, 62, 111)),
                _ => GetBrush("PrimaryBrush", Color.FromRgb(0, 62, 111))
            };

            private static Brush GetBrush(string key, Color fallback) =>
                Application.Current?.TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);
        }
    }
}
