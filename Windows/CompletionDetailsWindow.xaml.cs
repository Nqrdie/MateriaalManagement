using System;
using System.Windows;
using System.Windows.Shapes;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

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
            StartDatePicker.CalendarOpened += DatePicker_CalendarOpened;
            EndDatePicker.CalendarOpened += DatePicker_CalendarOpened;
        }

        private void DatePicker_CalendarOpened(object? sender, RoutedEventArgs e)
        {
            if (sender is not DatePicker datePicker)
                return;

            Dispatcher.BeginInvoke(() => ThemeDatePickerPopup(datePicker), DispatcherPriority.Loaded);
            Dispatcher.BeginInvoke(() => ThemeDatePickerPopup(datePicker), DispatcherPriority.ContextIdle);
        }

        private void ThemeDatePickerPopup(DatePicker datePicker)
        {
            datePicker.ApplyTemplate();
            if (datePicker.Template.FindName("PART_Popup", datePicker) is Popup { Child: DependencyObject popupChild })
            {
                ApplyDarkCalendarTheme(popupChild);
            }
        }

        private void ApplyDarkCalendarTheme(DependencyObject root)
        {
            var surface = FindBrush("SurfaceBrush", new SolidColorBrush(Color.FromRgb(0x32, 0x32, 0x32)));
            var hover = FindBrush("SurfaceHoverBrush", new SolidColorBrush(Color.FromRgb(0x20, 0x25, 0x1F)));
            var border = FindBrush("BorderBrushCustom", Brushes.Orange);
            var text = FindBrush("TextBrush", Brushes.White);
            var muted = FindBrush("MutedTextBrush", Brushes.Gray);
            var primary = FindBrush("PrimaryBrush", Brushes.DarkBlue);

            WalkVisualTree(root, element =>
            {
                switch (element)
                {
                    case Border b:
                        b.Background = surface;
                        if (b.BorderThickness.Left > 0 || b.BorderThickness.Top > 0 || b.BorderThickness.Right > 0 || b.BorderThickness.Bottom > 0)
                            b.BorderBrush = border;
                        break;
                    case Panel p:
                        p.Background = surface;
                        break;
                    case Calendar c:
                        c.Background = surface;
                        c.Foreground = text;
                        c.BorderBrush = border;
                        break;
                    case CalendarDayButton dayButton:
                        dayButton.Background = surface;
                        dayButton.Foreground = dayButton.IsInactive ? muted : text;
                        dayButton.BorderBrush = Brushes.Transparent;
                        dayButton.MouseEnter -= CalendarButton_MouseEnter;
                        dayButton.MouseLeave -= CalendarButton_MouseLeave;
                        dayButton.MouseEnter += CalendarButton_MouseEnter;
                        dayButton.MouseLeave += CalendarButton_MouseLeave;
                        if (dayButton.IsSelected)
                        {
                            dayButton.Background = primary;
                            dayButton.Foreground = Brushes.White;
                        }
                        break;
                    case CalendarButton calendarButton:
                        calendarButton.Background = surface;
                        calendarButton.Foreground = calendarButton.IsInactive ? muted : text;
                        calendarButton.BorderBrush = Brushes.Transparent;
                        calendarButton.MouseEnter -= CalendarButton_MouseEnter;
                        calendarButton.MouseLeave -= CalendarButton_MouseLeave;
                        calendarButton.MouseEnter += CalendarButton_MouseEnter;
                        calendarButton.MouseLeave += CalendarButton_MouseLeave;
                        break;
                    case Button button:
                        if (IsCalendarNavigationButton(button))
                        {
                            StyleCalendarNavigationButton(button);
                        }
                        else
                        {
                            button.Background = surface;
                            button.Foreground = text;
                            button.BorderBrush = Brushes.Transparent;
                            button.MouseEnter -= CalendarButton_MouseEnter;
                            button.MouseLeave -= CalendarButton_MouseLeave;
                            button.MouseEnter += CalendarButton_MouseEnter;
                            button.MouseLeave += CalendarButton_MouseLeave;
                        }
                        break;
                    case TextBlock tb:
                        tb.Foreground = text;
                        break;
                    case Control control:
                        control.Background = primary;
                        control.Foreground = text;
                        control.BorderBrush = border;
                        break;
                }
            });
            WalkVisualTree(root, element =>
            {
                if (element is Button button && IsCalendarNavigationButton(button))
                    StyleCalendarNavigationButton(button);
            });
        }

        private void CalendarButton_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (sender is Control control)
            {
                if (control is Button button && IsCalendarNavigationButton(button))
                {
                    StyleCalendarNavigationButton(button, FindBrush("TextBrush", Brushes.White));
                    return;
                }

                control.Background = FindBrush("SurfaceHoverBrush", new SolidColorBrush(Color.FromRgb(0x20, 0x25, 0x1F)));
                control.Foreground = FindBrush("TextBrush", Brushes.White);
                control.BorderBrush = FindBrush("BorderHoverBrush", Brushes.DarkOrange);
            }
        }

        private void CalendarButton_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (sender is CalendarDayButton { IsSelected: true } selectedDay)
            {
                selectedDay.Background = FindBrush("PrimaryBrush", Brushes.DarkBlue);
                selectedDay.Foreground = Brushes.White;
                return;
            }

            if (sender is Control control)
            {
                if (control is Button button && IsCalendarNavigationButton(button))
                {
                    StyleCalendarNavigationButton(button);
                    return;
                }

                control.Background = FindBrush("SurfaceBrush", new SolidColorBrush(Color.FromRgb(0x32, 0x32, 0x32)));
                control.Foreground = FindBrush("TextBrush", Brushes.White);
                control.BorderBrush = Brushes.Transparent;
            }
        }

        private bool IsCalendarNavigationButton(Button button)
        {
            var name = button.Name ?? string.Empty;
            return name.Contains("Previous", StringComparison.OrdinalIgnoreCase) ||
                   name.Contains("Next", StringComparison.OrdinalIgnoreCase);
        }

        private void StyleCalendarNavigationButton(Button button, Brush? arrowBrush = null)
        {
            var surface = FindBrush("SurfaceBrush", new SolidColorBrush(Color.FromRgb(0x32, 0x32, 0x32)));
            var arrow = arrowBrush ?? FindBrush("TextBrush", Brushes.White);
            button.ApplyTemplate();
            button.Background = surface;
            button.Foreground = arrow;
            button.BorderBrush = Brushes.Transparent;
            button.MouseEnter -= CalendarButton_MouseEnter;
            button.MouseLeave -= CalendarButton_MouseLeave;
            button.MouseEnter += CalendarButton_MouseEnter;
            button.MouseLeave += CalendarButton_MouseLeave;

            WalkVisualTree(button, element =>
            {
                switch (element)
                {
                    case Border border:
                        border.Background = surface;
                        border.BorderBrush = Brushes.Transparent;
                        break;
                    case Panel panel:
                        panel.Background = surface;
                        break;
                    case Shape shape:
                        shape.Fill = arrow;
                        shape.Stroke = arrow;
                        break;
                    case TextBlock textBlock:
                        textBlock.Foreground = arrow;
                        break;
                }
            });
        }

        private Brush FindBrush(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

        private static void WalkVisualTree(DependencyObject root, Action<DependencyObject> action)
        {
            action(root);
            var childCount = VisualTreeHelper.GetChildrenCount(root);
            for (var index = 0; index < childCount; index++)
                WalkVisualTree(VisualTreeHelper.GetChild(root, index), action);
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
